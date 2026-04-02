

using System.Threading.Channels;
using Pgvector;
using rag_studio.Data;
using rag_studio.Entities;
using rag_studio.Services;

namespace rag_studio.BackgroundServices;

public class DocumentProcessor : BackgroundService
{
    private readonly Channel<int> _queue;           // reads from here
    private readonly IServiceScopeFactory _scope;  // needed to resolve Scoped services from Singleton
    private readonly ILogger<DocumentProcessor> _logger;
    public DocumentProcessor(Channel<int> queue, IServiceScopeFactory scope, ILogger<DocumentProcessor> logger)
    {
        _queue = queue;
        _scope = scope;
        _logger = logger;
    }

    // ExecuteAsync runs for the entire lifetime of the app
    // It loops forever, waiting for document IDs to process
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        _logger.LogInformation("DocumentProcessor started — waiting for documents...");
 
        // ReadAllAsync blocks until an item is available, then yields it
        // Automatically stops when the channel is closed or CT is cancelled
        await foreach (var documentId in _queue.Reader.ReadAllAsync(ct))
        {
            _logger.LogInformation("Processing document {Id}", documentId);
            await ProcessDocumentAsync(documentId, ct);
        }
    }

    private async Task ProcessDocumentAsync(int documentId, CancellationToken ct)
    {
        // Create a fresh DI scope for each document
        // This gives us a new DbContext and services — avoids concurrency issues
        using var scope         = _scope.CreateScope();
        var db                  = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var chunkingService     = scope.ServiceProvider.GetRequiredService<ChunkingService>();
        var embeddingService    = scope.ServiceProvider.GetRequiredService<EmbeddingService>();
 
        var document = await db.Documents.FindAsync(new object[] { documentId }, ct);
        if (document is null)
        {
            _logger.LogWarning("Document {Id} not found — skipping", documentId);
            return;
        }
 
        try
        {
            // Step 1: Mark as Processing
            document.Status = "Processing";
            await db.SaveChangesAsync(ct);
 
            // Step 2: Read file from temp storage
            var tempPath = DocumentService.GetTempPath(documentId);
            if (!File.Exists(tempPath))
                throw new FileNotFoundException($"Temp file not found for document {documentId}");
 
            var fileBytes = await File.ReadAllBytesAsync(tempPath, ct);
 
            // Step 3: Extract text
            var text = chunkingService.ExtractText(fileBytes, "", document.FileName);
            if (string.IsNullOrWhiteSpace(text))
                throw new InvalidOperationException("No text could be extracted from the document.");
 
            // Step 4: Chunk using sliding window algorithm
            var chunks = chunkingService.ChunkTest(text);
            _logger.LogInformation("Document {Id}: extracted {ChunkCount} chunks", documentId, chunks.Count);
 
            // Step 5: Embed each chunk and save to DB
            for (int i = 0; i < chunks.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
 
                var chunkText = chunks[i];
 
                // Call HuggingFace → returns float[384]
                var embedding = await embeddingService.GetEmbeddingAsync(chunkText, ct);
 
                db.DocumentChunks.Add(new DocumentChunk
                {
                    DocumentId = documentId,
                    ChunkIndex = i,
                    Content    = chunkText,
                    Embedding  = new Vector(embedding) // store as pgvector type
                });
 
                // Save every 10 chunks to avoid giant transactions
                if ((i + 1) % 10 == 0 || i == chunks.Count - 1)
                    await db.SaveChangesAsync(ct);
 
                _logger.LogDebug("Document {Id}: embedded chunk {I}/{Total}", documentId, i + 1, chunks.Count);
            }
 
            // Step 6: Mark as Ready
            document.Status      = "Ready";
            document.TotalChunks = chunks.Count;
            await db.SaveChangesAsync(ct);
 
            // Clean up temp file
            File.Delete(tempPath);
 
            _logger.LogInformation("Document {Id} processing complete. {Count} chunks embedded.", documentId, chunks.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process document {Id}", documentId);
 
            document.Status       = "Failed";
            document.ErrorMessage = ex.Message;
            await db.SaveChangesAsync(ct);
        }
    }

}
