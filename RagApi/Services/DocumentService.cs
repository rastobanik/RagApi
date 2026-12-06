using Microsoft.Extensions.AI;
using Qdrant.Client;
using Qdrant.Client.Grpc;
using UglyToad.PdfPig;

namespace RagApi.Services
{
    public class DocumentService
    {
        private readonly IEmbeddingGenerator<string, Embedding<float>> _embedder;
        private readonly QdrantClient _qdrant;
        private readonly DoclingClientService _docling;

        public DocumentService(DoclingClientService docling, IEmbeddingGenerator<string, Embedding<float>> embedder,
                                QdrantClient qdrant)
        {
            _embedder = embedder;
            _qdrant = qdrant;
            _docling = docling;
        }

        private const string CollectionName = "documents";

        public async Task<int> UploadWithDoclingAsync(IFormFile file, CancellationToken ct = default)
        {
            // 1. Konverzia PDF na čistý Markdown cez Docling
            var markdown = await _docling.ConvertToMarkdownAsync(file, ct);
            if (string.IsNullOrWhiteSpace(markdown)) return 0;

            // 2. Inteligentné rozdelenie Markdownu (zachová tabuľky a odseky)
            var chunks = ChunkMarkdown(markdown, maxChunkSize: 1000, overlapBlocks: 1);
            if (chunks.Count == 0) return 0;

            // 3. Hromadné vygenerovanie vektorov cez Ollama (oveľa rýchlejšie než po jednom)
            var embeddings = await _embedder.GenerateAsync(chunks, cancellationToken: ct);

            var points = new List<PointStruct>(chunks.Count);
            for (int i = 0; i < chunks.Count; i++)
            {
                points.Add(new PointStruct
                {
                    Id = Guid.NewGuid(),
                    Vectors = embeddings[i].Vector.ToArray(),
                    Payload =
                {
                    ["fileName"] = file.FileName,
                    ["chunkIndex"] = i,
                    ["text"] = chunks[i]
                }
                });
            }

            await _qdrant.UpsertAsync(CollectionName, points, cancellationToken: ct);
            return points.Count;
        }


        public async Task<int> UploadAsync(IFormFile file)
        {
            using var stream = file.OpenReadStream();
            using var pdf = PdfDocument.Open(stream);

            var points = new List<PointStruct>();

            foreach (var page in pdf.GetPages())
            {
                if (string.IsNullOrWhiteSpace(page.Text)) continue;

                // Rozdelenie textu strany na menšie bloky (cca 600 znakov s prekrytím 100 znakov)
                var chunks = ChunkText(page.Text, chunkSize: 600, overlap: 100);

                foreach (var chunk in chunks)
                {
                    // Vygenerovanie vektora cez Ollama (bge-m3 / nomic-embed-text)
                    var embeddingResult = await _embedder.GenerateAsync([chunk]);
                    var vector = embeddingResult[0].Vector.ToArray();

                    points.Add(new PointStruct
                    {
                        Id = Guid.NewGuid(),
                        Vectors = vector,
                        Payload =
                    {
                        ["fileName"] = file.FileName,
                        ["page"] = page.Number,
                        ["text"] = chunk
                    }
                    });
                }
            }

            if (points.Count > 0)
            {
                await _qdrant.UpsertAsync(CollectionName, points);
            }

            return points.Count;
        }

        private static List<string> ChunkMarkdown(string markdown, int maxChunkSize = 1000, int overlapBlocks = 1)
        {
            // Rozdelíme podľa prázdnych riadkov (odseky, nadpisy a tabuľky sú oddelené \n\n)
            var blocks = markdown.Split(["\r\n\r\n", "\n\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var chunks = new List<string>();
            var currentBlocks = new List<string>();
            int currentLength = 0;

            foreach (var block in blocks)
            {
                // Ak pridanie ďalšieho bloku presiahne limit a už máme nejaký obsah, uložíme chunk
                if (currentLength + block.Length > maxChunkSize && currentBlocks.Count > 0)
                {
                    chunks.Add(string.Join("\n\n", currentBlocks));

                    // Prekrytie: necháme si posledný blok (napr. nadpis) pre kontext ďalšieho chunku
                    currentBlocks = currentBlocks.TakeLast(overlapBlocks).ToList();
                    currentLength = currentBlocks.Sum(b => b.Length);
                }

                currentBlocks.Add(block);
                currentLength += block.Length + 2; // +2 za "\n\n"
            }

            if (currentBlocks.Count > 0)
            {
                chunks.Add(string.Join("\n\n", currentBlocks));
            }

            return chunks;
        }

        private static List<string> ChunkText(string text, int chunkSize, int overlap)
        {
            // Vyčistenie nadbytočných medzier a zalomení riadkov z PDF
            var cleaned = string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            var chunks = new List<string>();

            if (cleaned.Length <= chunkSize)
            {
                chunks.Add(cleaned);
                return chunks;
            }

            int step = chunkSize - overlap;
            for (int i = 0; i < cleaned.Length; i += step)
            {
                int length = Math.Min(chunkSize, cleaned.Length - i);
                chunks.Add(cleaned.Substring(i, length));

                if (i + length >= cleaned.Length) break;
            }

            return chunks;
        }
    }
}
