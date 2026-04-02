
using rag_studio.Exceptions;
using UglyToad.PdfPig;

namespace rag_studio.Services;


public class ChunkingService
{
    private const int ChunkSizeWords = 200; 
    private const int OverlapWords = 30;
    public List<string> ChunkTest(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new List<string>();

        // Normalize whitespace: trim and replace multiple spaces/newlines with single space
        var normalized = System.Text.RegularExpressions.Regex
            .Replace(text.Trim(), @"\s+", " ");

        var words = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0) return new List<string>();

        if (words.Length <= ChunkSizeWords)
            return new List<string> { string.Join(" ", words) };

        var chunks = new List<string>();
        var step = ChunkSizeWords - OverlapWords; // how far to advance the window each time
        var i = 0;
 
        while (i < words.Length)
        {
            // Window: words[i .. i + ChunkSizeWords]
            var end = Math.Min(i + ChunkSizeWords, words.Length);
            var chunkWords = words[i..end];
            chunks.Add(string.Join(" ", chunkWords));
 
            // If we've reached the end, stop
            if (end == words.Length) break;
 
            // Slide the window forward by `step` words
            i += step;
        }
 
        return chunks;
        
    }


    // Extract plain text from uploaded file bytes
    // Supports .txt and .pdf
    public string ExtractText(byte[] fileBytes, string contentType, string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLower();
 
        return extension switch
        {
            ".txt" => System.Text.Encoding.UTF8.GetString(fileBytes),
            ".pdf" => ExtractTextFromPdf(fileBytes),
            _      => throw new BadRequestException($"Unsupported file type: {extension}. Supported: .txt, .pdf")
        };
    }

    private static string ExtractTextFromPdf(byte[] fileBytes)
    {
        using var stream = new MemoryStream(fileBytes);
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(stream);
 
        // Extract all words from all pages, join into a single text
        var words = pdf.GetPages()
            .SelectMany(page => page.GetWords())
            .Select(word => word.Text);
 
        return string.Join(" ", words);
    }

}
