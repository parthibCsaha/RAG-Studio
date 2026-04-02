
namespace rag_studio.Dtos;


public record AskResponse(
    string Answer,
    List<SourceChunk> Sources,
    long ElapsedMs
);

