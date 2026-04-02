
namespace rag_studio.Entities;

public class ChatMessage
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public ChatSession Session { get; set; } = null!;

    public string Role { get; set; } = string.Empty;    // "user" | "assistant"
    public string Content { get; set; } = string.Empty;

    public string? SourceChunkIds { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;


}

