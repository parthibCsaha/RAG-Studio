

namespace rag_studio.Dtos;

public record DocumentListResponse(
    int Id,
    string Title,
    string Status,
    int TotalChunks,
    DateTime CreatedAt
);