
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using rag_studio.Data;
using rag_studio.Dtos;
using rag_studio.Entities;
using rag_studio.Exceptions;

namespace rag_studio.Services;


public class DocumentService
{
    private readonly AppDbContext _db;
    private readonly Channel<int> _processingQueue; // producer side
    private readonly ILogger<DocumentService> _logger;
    // The Channel<int> is injected — shared singleton between this service (writer)
    // and DocumentProcessor background service (reader)
    public DocumentService(AppDbContext db, Channel<int> processingQueue, ILogger<DocumentService> logger)
    {
        _db = db;
        _processingQueue = processingQueue;
        _logger = logger;
    }

    public async Task<DocumentResponse> UploadAsync(IFormFile file, CancellationToken ct = default)
    {
        // Validate file type
        var ext = Path.GetExtension(file.FileName).ToLower();
        if (ext is not ".txt" and not ".pdf")
            throw new BadRequestException("Only .txt and .pdf files are supported.");
        
        // 10 MB limit
        if (file.Length > 10 * 1024 * 1024)
            throw new BadRequestException("File size must be under 10 MB.");
 
        // Read file bytes into memory
        using var ms = new MemoryStream();
        await file.CopyToAsync(ms, ct);
        var fileBytes = ms.ToArray();

        // Save document record to DB (status = Pending)
        var document = new Document
        {
            Title         = Path.GetFileNameWithoutExtension(file.FileName),
            FileName      = file.FileName,
            FileSizeBytes = file.Length,
            Status        = "Pending"
        };

        _db.Documents.Add(document);
        await _db.SaveChangesAsync(ct);

        // Store raw bytes in a temp file for the background processor to read
        var tempPath = GetTempPath(document.Id);
        await File.WriteAllBytesAsync(tempPath, fileBytes, ct);

        // Enqueue document ID for background processing
        // DocumentProcessor (IHostedService) will pick it up and process asynchronously
        await _processingQueue.Writer.WriteAsync(document.Id, ct);
 
        _logger.LogInformation("Document '{Title}' (id={Id}) uploaded and queued", document.Title, document.Id);
 
        return ToResponse(document);
    }

    public async Task<List<DocumentListResponse>> GetAllAsync(CancellationToken ct = default)
        => await _db.Documents
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => new DocumentListResponse(d.Id, d.Title, d.Status, d.TotalChunks, d.CreatedAt))
            .ToListAsync(ct);
    
    public async Task<DocumentResponse> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var doc = await _db.Documents.FindAsync(new object[] { id }, ct)
            ?? throw new NotFoundException("Document", id);
        return ToResponse(doc);
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var doc = await _db.Documents.FindAsync(new object[] { id }, ct)
            ?? throw new NotFoundException("Document", id);
 
        _db.Documents.Remove(doc); 
        await _db.SaveChangesAsync(ct);
 
        // Clean up temp file if still exists
        var tempPath = GetTempPath(id);
        if (File.Exists(tempPath)) File.Delete(tempPath);
 
        _logger.LogInformation("Document {Id} deleted", id);
    }

    public static string GetTempPath(int documentId)
        => Path.Combine(Path.GetTempPath(), $"ragstudio_doc_{documentId}.bin");
 
    private static DocumentResponse ToResponse(Document d) =>
        new(d.Id, d.Title, d.FileName, d.FileSizeBytes, d.Status, d.ErrorMessage, d.TotalChunks, d.CreatedAt);
        

}