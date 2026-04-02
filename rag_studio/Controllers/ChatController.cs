

using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using rag_studio.Dtos;
using rag_studio.Services;

namespace rag_studio.Controllers;

[ApiController]
[Route("api/v1/chat")]
public class ChatController : ControllerBase
{
    private readonly ChatService _chatService;
    private readonly ILogger<ChatController> _logger;
 
    public ChatController(ChatService chatService, ILogger<ChatController> logger) {
         _chatService = chatService;
         _logger = logger;
    }

    [HttpGet("sessions")]
    public async Task<ActionResult<ApiResponse<List<SessionResponse>>>> GetSessions(CancellationToken ct)
        => Ok(ApiResponse<List<SessionResponse>>.Ok(await _chatService.GetSessionsAsync(ct)));

    [HttpPost("sessions")]
    public async Task<ActionResult<ApiResponse<SessionResponse>>> CreateSession(
        [FromBody] CreateSessionRequest req, CancellationToken ct)
    {
        var session = await _chatService.CreateSessionAsync(req.Title, ct);
        return StatusCode(201, ApiResponse<SessionResponse>.Ok(session, "Session created"));
    }

    [HttpGet("sessions/{sessionId:int}/messages")]
    public async Task<ActionResult<ApiResponse<List<MessageResponse>>>> GetMessages(int sessionId, CancellationToken ct)
        => Ok(ApiResponse<List<MessageResponse>>.Ok(await _chatService.GetMessagesAsync(sessionId, ct)));

    [HttpPost("sessions/{sessionId:int}/ask")]
    public async Task<ActionResult<ApiResponse<AskResponse>>> Ask(
        int sessionId, [FromBody] AskRequest req, CancellationToken ct)
    {
        var result = await _chatService.AskAsync(sessionId, req.Question, ct);
        return Ok(ApiResponse<AskResponse>.Ok(result));
    }

    // Returns Server-Sent Events (SSE) — text/event-stream
    // Each line: "data: {"token":"Hello"}\n\n"
    // Final line: "data: [DONE]\n\n"
    [HttpPost("sessions/{sessionId:int}/ask/stream")]
    public async Task AskStreaming(int sessionId, [FromBody] AskRequest req, CancellationToken ct)
    {
        Response.ContentType = "text/event-stream";
        Response.Headers["Cache-Control"]    = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no"; // disable nginx buffering

        try
        {
            await foreach (var token in _chatService.AskStreamingAsync(sessionId, req.Question, ct))
            {
                // SSE format: "data: {json}\n\n"
                var payload = JsonSerializer.Serialize(new { token });
                var line    = $"data: {payload}\n\n";
 
                await Response.WriteAsync(line, Encoding.UTF8, ct);
                await Response.Body.FlushAsync(ct); // push immediately — don't buffer
            }
 
            // Signal end of stream
            await Response.WriteAsync("data: [DONE]\n\n", ct);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("SSE stream cancelled for session {SessionId}", sessionId);
        }
        catch (Exception ex)
        {
            var error = JsonSerializer.Serialize(new { error = ex.Message });
            await Response.WriteAsync($"data: {error}\n\n", ct);
        }
 
        await Response.Body.FlushAsync(ct);

    }

}