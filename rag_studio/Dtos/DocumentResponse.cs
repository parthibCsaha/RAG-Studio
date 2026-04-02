
namespace rag_studio.Dtos;


public record DocumentResponse(
    int Id,
    string Title,
    string FileName,
    long FileSizeBytes,
    string Status,          // "Pending" | "Processing" | "Ready" | "Failed"
    string? ErrorMessage,
    int TotalChunks,
    DateTime CreatedAt
);
