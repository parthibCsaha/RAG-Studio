

namespace rag_studio.Entities;

public class Document
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }

    public string Status { get; set; } = "Pending";
    public string? ErrorMessage { get; set; }

    public int TotalChunks { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
 
    public ICollection<DocumentChunk> Chunks { get; set; } = new List<DocumentChunk>();
    
}

