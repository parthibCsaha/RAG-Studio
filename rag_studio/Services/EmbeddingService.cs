
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using rag_studio.Exceptions;

namespace rag_studio.Services;


public class EmbeddingService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<EmbeddingService> _logger;
    private readonly string _apiKey;

    private const string ModelUrl =
        "https://router.huggingface.co/hf-inference/models/BAAI/bge-small-en-v1.5";
    
    public EmbeddingService(HttpClient httpClient, ILogger<EmbeddingService> logger, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _logger = logger;
        _apiKey = configuration["HuggingFace:ApiKey"] 
            ?? throw new InvalidOperationException("HuggingFace API key not found in configuration.");
    }

    public async Task<float[]> GetEmbeddingAsync(string text, CancellationToken cancellationToken = default)
    {
        for (int attempt = 1; attempt <= 3; attempt ++)
        {
            try
            {
                return await CallApiAsync(text, cancellationToken);
            }
            catch (ExternalApiException ex) when (ex.Message.Contains("loading") && attempt < 3)
            {
                var waitSeconds = attempt * 10;
                _logger.LogWarning("HuggingFace model loading. Retrying in {Wait}s (attempt {Attempt}/3)",
                    waitSeconds, attempt);
                await Task.Delay(TimeSpan.FromSeconds(waitSeconds), cancellationToken);
            }
        }
        return await CallApiAsync(text, cancellationToken); 
    }

    private async Task<float[]> CallApiAsync(string text, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.Serialize(new { inputs = new[] { text } });

        var request = new HttpRequestMessage(HttpMethod.Post, ModelUrl)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
            Headers = { Authorization = new AuthenticationHeaderValue("Bearer", _apiKey) } 
        };
        var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cancellationToken);
 
            if (error.Contains("loading"))
                throw new ExternalApiException("HuggingFace", "Model is loading. Please wait.");
 
            throw new ExternalApiException("HuggingFace",
                $"Status {(int)response.StatusCode}: {error}");
        }
        
        var json = await response.Content.ReadAsStringAsync(cancellationToken);

        // Response is float[][] — one embedding per input
        // Since we send a single string, we get [[0.1, 0.2, ...]]
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        
        // bge model returns float[][][] — [batch][tokens][dims]
        if (root.ValueKind == JsonValueKind.Array &&
            root[0].ValueKind == JsonValueKind.Array &&
            root[0][0].ValueKind == JsonValueKind.Array)
        {
            // shape: [1][seq_len][384] — mean across tokens
            var tokenVectors = root[0].EnumerateArray().ToList();
            var dims = tokenVectors[0].GetArrayLength();
            var mean = new float[dims];

            foreach (var token in tokenVectors)
            {
                var values = token.EnumerateArray().ToArray();
                for (int i = 0; i < dims; i++)
                    mean[i] += values[i].GetSingle();
            }

            for (int i = 0; i < dims; i++)
                mean[i] /= tokenVectors.Count;

            return mean;
        }

        // shape: [1][384] — single embedding
        if (root[0].ValueKind == JsonValueKind.Array)
            return root[0].EnumerateArray().Select(e => e.GetSingle()).ToArray();

        // flat [384]
        return root.EnumerateArray().Select(e => e.GetSingle()).ToArray();

    }

}