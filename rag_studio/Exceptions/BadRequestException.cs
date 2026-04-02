
namespace rag_studio.Exceptions;


public class BadRequestException : Exception
{
    public BadRequestException(string message) : base(message) { }
}