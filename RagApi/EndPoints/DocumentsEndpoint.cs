using Microsoft.AspNetCore.Mvc;
using RagApi.Services;

namespace RagApi.EndPoints
{
    public static class DocumentsEndpoint
    {
        public static void MapDocumentsEndpoint(this WebApplication app)
        {
            // V .NET Minimal API každý endpoint prijímajúci IFormFile automaticky vyžaduje anti-forgery middleware,
            // pokiaľ na ňom nie je správne zavolané DisableAntiforgery
            var chats = app.MapGroup("api/documents");

            chats.MapPost("/upload", PostUploadAsync).DisableAntiforgery();

            chats.MapPost("/upload-docling", PostUploadDoclingAsync)
                .DisableAntiforgery() // Povinné pre IFormFile v Minimal API bez CSRF tokenu
                .WithName("UploadDocumentDocling")
                .WithSummary("Spracuje PDF cez Docling a uloží vektory do Qdrantu"); ;
        }

        private static async Task<IResult> PostUploadAsync([FromServices] DocumentService documentService, IFormFile file)
        {
            var answer = await documentService.UploadAsync(file);
            return Results.Ok(answer);
        }

        private static async Task<IResult> PostUploadDoclingAsync([FromServices] DocumentService documentService, IFormFile file, CancellationToken ct)
        {
            if (file is null || file.Length == 0)
                return Results.BadRequest("Súbor je prázdny.");

            var chunksCount = await documentService.UploadWithDoclingAsync(file, ct);

            return Results.Ok(new
            {
                FileName = file.FileName,
                ChunksIndexed = chunksCount,
                Parser = "Docling"
            });
        }
    }
}
