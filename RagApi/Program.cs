using Microsoft.Extensions.AI;
using OllamaSharp;
using Qdrant.Client;
using Qdrant.Client.Grpc;
using RagApi.EndPoints;
using RagApi.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Konfigurácia z Environment Variables
var ollamaUri = new Uri(builder.Configuration["Ollama:Uri"] ?? "http://localhost:11434");
var chatModel = builder.Configuration["Ollama:ChatModel"] ?? "qwen3.5:4b";
var embedModel = builder.Configuration["Ollama:EmbedModel"] ?? "bge-m3";
var qdrantHost = builder.Configuration["Qdrant:Host"] ?? "localhost";
var qdrantPort = int.Parse(builder.Configuration["Qdrant:Port"] ?? "6334");

// Registrácia Ollama služieb cez Microsoft.Extensions.AI
builder.Services.AddSingleton<IChatClient>(_ => new OllamaApiClient(ollamaUri, chatModel));
builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(_ => new OllamaApiClient(ollamaUri, embedModel));

builder.Services.AddHttpClient<DoclingClientService>(client =>
{
    client.BaseAddress = new Uri("http://docling-serve:5001");
    client.Timeout = TimeSpan.FromMinutes(10); // Dôležité pre väčšie PDF dokumenty
});

// Registrácia Qdrant klienta (gRPC)
builder.Services.AddSingleton(_ => new QdrantClient(qdrantHost, qdrantPort));

// Aplikačné služby
builder.Services.AddScoped<DocumentService>();
builder.Services.AddScoped<ChatService>();

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

// Automatické vytvorenie kolekcie v Qdrante pri štarte
using (var scope = app.Services.CreateScope())
{
    var qdrant = scope.ServiceProvider.GetRequiredService<QdrantClient>();
    const string collectionName = "documents";

    if (!await qdrant.CollectionExistsAsync(collectionName))
    {
        // 1024 pre bge-m3, 768 pre nomic-embed-text
        await qdrant.CreateCollectionAsync(collectionName, new VectorParams
        {
            Size = 1024,
            Distance = Distance.Cosine
        });
    }
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.Title = "RAG API (.NET 10 + Ollama + Qdrant)";
    });
}

app.UseHttpsRedirection();

app.MapChatsEndpoint();

app.MapDocumentsEndpoint();

app.Run();