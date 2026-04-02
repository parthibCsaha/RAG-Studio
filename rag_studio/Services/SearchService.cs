
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using rag_studio.Data;
using rag_studio.Entities;

namespace rag_studio.Services;


public class SearchService
{
    private readonly AppDbContext _db;
    private readonly EmbeddingService _embeddingService;
    public SearchService(AppDbContext db, EmbeddingService embeddingService)
    {
        _db = db;
        _embeddingService = embeddingService;
    }

    public async Task<List<DocumentChunk>> SearchAsync(string question, int topK = 5, CancellationToken ct = default)
    {
        // Step 1: Embed the question into the same 384-dim vector space as chunks
        var questionEmbedding = await _embeddingService.GetEmbeddingAsync(question, ct);
        var queryVector       = new Vector(questionEmbedding);

        // Step 2: KNN search — pgvector sorts by cosine distance and returns top-K
        // This is the semantic search: find chunks with SIMILAR MEANING to the question
        // even if they don't share exact keywords
        var results = await _db.DocumentChunks
            .Include(c => c.Document)
            .Where(c => c.Document.Status == "Ready" && c.Embedding != null)
            .OrderBy(c => c.Embedding!.CosineDistance(queryVector))
            .Take(topK)
            .ToListAsync(ct);

        return results;
    }

    // Filter search to specific documents only
    public async Task<List<DocumentChunk>> SearchInDocumentsAsync(
        string question,
        List<int> documentIds,
        int topK = 5,
        CancellationToken ct = default)
    {
        var questionEmbedding = await _embeddingService.GetEmbeddingAsync(question, ct);
        var queryVector       = new Vector(questionEmbedding);
 
        return await _db.DocumentChunks
            .Include(c => c.Document)
            .Where(c => documentIds.Contains(c.DocumentId)
                     && c.Document.Status == "Ready"
                     && c.Embedding != null)
            .OrderBy(c => c.Embedding!.CosineDistance(queryVector))
            .Take(topK)
            .ToListAsync(ct);
    }


}