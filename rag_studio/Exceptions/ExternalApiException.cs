

namespace rag_studio.Exceptions;


public class ExternalApiException : Exception
{
    public ExternalApiException(string service, string message)
        : base($"{service} API error: {message}") { }
}

