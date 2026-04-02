
namespace rag_studio.Exceptions;


public class DocumentNotReadyException : Exception
{
    public DocumentNotReadyException(string status)
        : base($"Document is not ready for search. Current status: {status}. Wait for it to finish processing.") { }
}