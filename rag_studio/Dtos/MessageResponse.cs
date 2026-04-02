
namespace rag_studio.Dtos;


public record MessageResponse(
    int Id,
    string Role,
    string Content,
    List<SourceChunk>? Sources,
    DateTime CreatedAt
);