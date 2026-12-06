using Microsoft.AspNetCore.Mvc;
using RagApi.DTOs;
using RagApi.Services;

namespace RagApi.EndPoints
{
    public static class ChatsEndpoint
    {
        public static void MapChatsEndpoint(this WebApplication app)
        {

            var chats = app.MapGroup("api/chats");

            chats.MapPost("/ask", PostAskAsync);

        }

        private static async Task<IResult> PostAskAsync([FromServices] ChatService chatService, [FromBody] AskRequest request)
        {
            var answer = await chatService.AskAsync(request.Question);
            return Results.Ok(answer);
        }
    }
}
