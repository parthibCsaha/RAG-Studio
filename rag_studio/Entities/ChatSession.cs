
namespace rag_studio.Entities;

public class ChatSession
{
    public int Id { get; set; }
    public string Title { get; set; } = "New Chat";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
 
    public ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
    
}