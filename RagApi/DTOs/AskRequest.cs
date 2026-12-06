namespace RagApi.DTOs
{
    public record AskRequest
    {
        public string Question { get; init; } = string.Empty;
    }
}
