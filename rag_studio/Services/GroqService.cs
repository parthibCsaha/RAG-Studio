
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using rag_studio.Exceptions;

namespace rag_studio.Services;


public class GroqService
{
    private readonly HttpClient _http;
    private readonly ILogger<GroqService> _logger;
    private readonly string _apiKey;
    private const string BaseUrl = "https://api.groq.com/openai/v1/chat/completions";
    private const string Model   = "llama-3.3-70b-versatile";

    public GroqService(HttpClient http, IConfiguration config, ILogger<GroqService> logger)
    {
        _http   = http;
        _logger = logger;
        _apiKey = config["Groq:ApiKey"]
            ?? throw new InvalidOperationException("Groq:ApiKey not configured.");
    }

    public async Task<string> ChatAsync(string systemPrompt, string userMessage, CancellationToken ct = default)
    {
        var payload = new
        {
            model    = Model,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user",   content = userMessage  }
            },
            temperature = 0.2, 
            max_tokens  = 1024,
            stream      = false
        };
        var response = await SendRequestAsync(payload, ct);
        var json     = await response.Content.ReadAsStringAsync(ct);
 
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? string.Empty;
    }

    public async IAsyncEnumerable<string> StreamChatAsync(
        string systemPrompt,
        string userMessage,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var payload = new
        {
            model    = Model,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user",   content = userMessage  }
            },
            temperature = 0.2,
            max_tokens  = 1024,
            stream      = true // KEY: enables SSE streaming
        };
 
        var response = await SendRequestAsync(payload, ct);
        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
 
        // Groq sends: "data: {json}\n\n" for each token, then "data: [DONE]\n\n"
        while (!reader.EndOfStream && !ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (string.IsNullOrEmpty(line)) continue;
            if (!line.StartsWith("data: ")) continue;
 
            var data = line["data: ".Length..].Trim();
            if (data == "[DONE]") yield break;
 
            string? token = null;
            try
            {
                using var doc = JsonDocument.Parse(data);
                token = doc.RootElement
                    .GetProperty("choices")[0]
                    .GetProperty("delta")
                    .GetProperty("content")
                    .GetString();
            }
            catch { 
                // skip malformed chunks  
                _logger.LogWarning("Malformed chunk from Groq: {Data}", data);
            }
 
            if (!string.IsNullOrEmpty(token))
                yield return token;
        }
    }

    public string BuildRagSystemPrompt(List<string> contextChunks)
    {
        var context = string.Join("\n\n---\n\n", contextChunks);
 
        return $"""
            You are a helpful assistant that answers questions based ONLY on the provided document context.
            
            Rules:
            - Answer only from the context below. Do not use outside knowledge.
            - If the answer is not in the context, say "I couldn't find that in the uploaded documents."
            - Be concise and precise. Cite which part of the context supports your answer.
            - If the context contains partial information, share what you found and note the limitation.
            
            DOCUMENT CONTEXT:
            {context}
            """;
    }

    private async Task<HttpResponseMessage> SendRequestAsync(object payload, CancellationToken ct)
    {
        var json    = JsonSerializer.Serialize(payload);
        var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", _apiKey) }
        };
 
        var response = await _http.SendAsync(request,
            HttpCompletionOption.ResponseHeadersRead, ct);
 
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            _logger.LogError("Groq API error: {Error}", error);
            throw new ExternalApiException("Groq", $"Status {(int)response.StatusCode}: {error}");
        }
 
        return response;
    }

}