
using Pgvector;

namespace rag_studio.Entities;

public class DocumentChunk
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;

    public int ChunkIndex { get; set; }   // position in the document (0, 1, 2 ...)
    public string Content { get; set; } = string.Empty; 

    public Vector? Embedding { get; set; }  

}