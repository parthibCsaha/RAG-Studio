
namespace rag_studio.Dtos;


 
public record SourceChunk(
    int ChunkId,
    string DocumentTitle,
    int ChunkIndex,
    string Excerpt   // first 200 chars of the chunk — shows WHERE the answer came from
);