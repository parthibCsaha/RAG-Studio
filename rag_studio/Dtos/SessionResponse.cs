
namespace rag_studio.Dtos;


public record SessionResponse(
    int Id,
    string Title,
    DateTime CreatedAt,
    int MessageCount
);