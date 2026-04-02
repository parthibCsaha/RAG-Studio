
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using rag_studio.Data;
using rag_studio.Dtos;
using rag_studio.Entities;
using rag_studio.Exceptions;


namespace rag_studio.Services;


public class ChatService
{
    private readonly AppDbContext _db;
    private readonly SearchService _searchService;
    private readonly GroqService _groqService;
    private readonly ILogger<ChatService> _logger;
    public ChatService(AppDbContext db,SearchService searchService,GroqService groqService,ILogger<ChatService> logger)
    {
        _db            = db;
        _searchService = searchService;
        _groqService   = groqService;
        _logger        = logger;
    }

    public async Task<SessionResponse> CreateSessionAsync(string title, CancellationToken ct = default)
    {
        var session = new ChatSession { Title = title };
        _db.ChatSessions.Add(session);
        await _db.SaveChangesAsync(ct);
        return new SessionResponse(session.Id, session.Title, session.CreatedAt, 0);
    }

    public async Task<List<SessionResponse>> GetSessionsAsync(CancellationToken ct = default)
        => await _db.ChatSessions
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new SessionResponse(
                s.Id, s.Title, s.CreatedAt, s.Messages.Count))
            .ToListAsync(ct);

    public async Task<List<MessageResponse>> GetMessagesAsync(int sessionId, CancellationToken ct = default)
    {
        var session = await _db.ChatSessions.FindAsync(new object[] { sessionId }, ct)
            ?? throw new NotFoundException("Session", sessionId);
 
        var messages = await _db.ChatMessages
            .Where(m => m.SessionId == sessionId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync(ct);
 
        return messages.Select(m => ToMessageResponse(m)).ToList();
    }

    public async Task<AskResponse> AskAsync(int sessionId, string question, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();

        _ = await _db.ChatSessions.FindAsync(new object[] { sessionId }, ct)
            ?? throw new NotFoundException("Session", sessionId);

        // Save user message to DB
        _db.ChatMessages.Add(new ChatMessage
        {
            SessionId = sessionId, Role = "user", Content = question
        });
        await _db.SaveChangesAsync(ct);

        var relevantChunks = await _searchService.SearchAsync(question, topK: 5, ct);
 
        if (!relevantChunks.Any())
        {
            var noDocsAnswer = "No documents have been uploaded yet. Please upload a document first.";
            await SaveAssistantMessageAsync(sessionId, noDocsAnswer, new List<int>(), ct);
            return new AskResponse(noDocsAnswer, new List<SourceChunk>(), sw.ElapsedMilliseconds);
        }

        var contextTexts = relevantChunks.Select(c => c.Content).ToList();
        var systemPrompt = _groqService.BuildRagSystemPrompt(contextTexts);
 
        _logger.LogInformation("RAG: Found {Count} relevant chunks for question '{Q}'",
            relevantChunks.Count, question[..Math.Min(50, question.Length)]);

        var answer = await _groqService.ChatAsync(systemPrompt, question, ct);

        var sourceIds = relevantChunks.Select(c => c.Id).ToList();
        await SaveAssistantMessageAsync(sessionId, answer, sourceIds, ct);
 
        sw.Stop();
 
        // Build source references for the response
        var sources = relevantChunks.Select(c => new SourceChunk(
            c.Id,
            c.Document?.Title ?? "Unknown",
            c.ChunkIndex,
            c.Content[..Math.Min(200, c.Content.Length)] + "..."
        )).ToList();
 
        return new AskResponse(answer, sources, sw.ElapsedMilliseconds);

    }

    public async IAsyncEnumerable<string> AskStreamingAsync(
        int sessionId,
        string question,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        _ = await _db.ChatSessions.FindAsync(new object[] { sessionId }, ct)
            ?? throw new NotFoundException("Session", sessionId);
 
        // Save user message
        _db.ChatMessages.Add(new ChatMessage { SessionId = sessionId, Role = "user", Content = question });
        await _db.SaveChangesAsync(ct);
 
        // Search for relevant chunks
        var relevantChunks = await _searchService.SearchAsync(question, topK: 5, ct);
        var contextTexts   = relevantChunks.Select(c => c.Content).ToList();
        var systemPrompt   = _groqService.BuildRagSystemPrompt(contextTexts);
 
        // Collect full answer while streaming tokens
        var fullAnswer = new System.Text.StringBuilder();
 
        await foreach (var token in _groqService.StreamChatAsync(systemPrompt, question, ct))
        {
            fullAnswer.Append(token);
            yield return token; // stream each token to the client immediately
        }
 
        var sourceIds = relevantChunks.Select(c => c.Id).ToList();
        await SaveAssistantMessageAsync(sessionId, fullAnswer.ToString(), sourceIds, ct);
    }

    private async Task SaveAssistantMessageAsync(
        int sessionId, string answer, List<int> sourceChunkIds, CancellationToken ct)
    {
        _db.ChatMessages.Add(new ChatMessage
        {
            SessionId      = sessionId,
            Role           = "assistant",
            Content        = answer,
            SourceChunkIds = JsonSerializer.Serialize(sourceChunkIds)
        });
        await _db.SaveChangesAsync(ct);
    }
 
    private static MessageResponse ToMessageResponse(ChatMessage m)
    {
        List<int>? sourceIds = null;
        if (!string.IsNullOrEmpty(m.SourceChunkIds))
            sourceIds = JsonSerializer.Deserialize<List<int>>(m.SourceChunkIds);
 
        return new MessageResponse(m.Id, m.Role, m.Content, null, m.CreatedAt);
    }

}