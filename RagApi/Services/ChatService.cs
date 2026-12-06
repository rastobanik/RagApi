using Microsoft.Extensions.AI;
using Qdrant.Client;
using RagApi.DTOs;
using System.Text;

namespace RagApi.Services
{
    public class ChatService
    {
        private readonly IChatClient _chatClient;
        private readonly IEmbeddingGenerator<string, Embedding<float>> _embedder;

        private readonly QdrantClient _qdrant;

        private const string CollectionName = "documents";

        public ChatService(IChatClient chatClient,
                    IEmbeddingGenerator<string, Embedding<float>> embedder,
                    QdrantClient qdrant)
        {
            _chatClient = chatClient;
            _embedder = embedder;
            _qdrant = qdrant;
        }

        public async Task<DTOs.ChatResponse> AskAsync(string question)
        {
            // 1. Prevod otázky na vektor
            var queryEmbedding = await _embedder.GenerateAsync([question]);
            var queryVector = queryEmbedding[0].Vector.ToArray();

            // 2. Vyhľadanie top 8 najpodobnejších blokov v Qdrante
            var searchResults = await _qdrant.SearchAsync(
                collectionName: CollectionName,
                vector: queryVector,
                limit: 3,
                scoreThreshold: 0.45f // Odfiltruje úplne nesúvisiace výsledky
            );

            if (searchResults.Count == 0)
            {
                return new DTOs.ChatResponse(
                    "V nahratých dokumentoch som nenašiel žiadne relevantné informácie k tejto otázke.",
                    []
                );
            }

            // 3. Poskladanie kontextu a zoznamu zdrojov
            var contextBuilder = new StringBuilder();
            var sources = new List<Source>();

            //foreach (var hit in searchResults)
            //{
            //    var fileName = hit.Payload["fileName"].StringValue;
            //    var page = (int)hit.Payload["page"].IntegerValue;
            //    var text = hit.Payload["text"].StringValue;

            //    contextBuilder.AppendLine($"--- Zdroj: {fileName} (strana {page}) ---");
            //    contextBuilder.AppendLine(text);
            //    contextBuilder.AppendLine();

            //    sources.Add(new Source(fileName, page, hit.Score));
            //}

            foreach (var hit in searchResults)
            {
                var fileName = hit.Payload.TryGetValue("fileName", out var fn) ? fn.StringValue : "Neznámy dokument";
                var text = hit.Payload.TryGetValue("text", out var txt) ? txt.StringValue : string.Empty;

                // Podpora pre "page" (staré PDF) aj "chunkIndex" (Docling Markdown)
                int locationIndex = 0;
                string locationLabel = "časť";
                if (hit.Payload.TryGetValue("page", out var pageVal))
                {
                    locationIndex = (int)pageVal.IntegerValue;
                    locationLabel = "strana";
                }
                else if (hit.Payload.TryGetValue("chunkIndex", out var chunkVal))
                {
                    locationIndex = (int)chunkVal.IntegerValue + 1; // +1 aby sme neukazovali "časť 0"
                    locationLabel = "sekcia";
                }

                contextBuilder.AppendLine($"--- Zdroj: {fileName} ({locationLabel} {locationIndex}) ---");
                contextBuilder.AppendLine(text);
                contextBuilder.AppendLine();

                sources.Add(new Source(fileName, locationIndex, hit.Score));
            }

            // 4. Príprava správ pre LLM (prísny systémový prompt proti halucináciám)
            var messages = new List<ChatMessage>
        {
            new(ChatRole.System, """
                Si presný firemný asistent. Odpovedaj v slovenskom jazyku a VÝHRADNE na základe nižšie uvedeného kontextu z dokumentov.
                Ak odpoveď v kontexte nie je jednoznačne uvedená, napíš: "V poskytnutých dokumentoch sa táto informácia nenachádza."
                Nevymýšľaj si fakty a na konci odpovede stručne uveď, z z ktorého dokumentu a sekcie/strany si čerpal.
                """),
            new(ChatRole.User, $"""
                Kontext z dokumentov:
                {contextBuilder}

                Otázka používateľa:
                {question}
                """)
        };

            //// 5. Zavolanie modelu qwen3.5:4b
            //var response = await _chatClient.GetResponseAsync(messages);
            //var answerText = response.Text ?? "Nepodarilo sa vygenerovať odpoveď.";

            var chatOptions = new ChatOptions
            {
                Temperature = 0.2f, // Nízka teplota = presnejšie držanie sa faktov z dokumentu
                MaxOutputTokens = 1024,
                AdditionalProperties = new AdditionalPropertiesDictionary
                {
                    ["num_ctx"] = 8192,
                    ["think"] = false // Vypne dlhý monológ modelu qwen3.5, aby hneď písal odpoveď
                }
            };

            var response = await _chatClient.GetResponseAsync(messages, chatOptions);

            // Bezpečné vytiahnutie textu zo všetkých TextContent blokov
            var answerText = string.Join("", response.Messages
                .SelectMany(m => m.Contents)
                .OfType<TextContent>()
                .Select(c => c.Text))
                .Trim();

            if (string.IsNullOrWhiteSpace(answerText))
            {
                answerText = response.Text ?? "Model nevrátil žiadny textový výstup.";
            }

            return new DTOs.ChatResponse(answerText, sources);
        }
    }
}
