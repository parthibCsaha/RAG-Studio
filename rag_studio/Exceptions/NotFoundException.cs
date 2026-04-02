
namespace rag_studio.Exceptions;

public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message) { }
    public NotFoundException(string resource, int id) : base($"{resource} not found with id: {id}") { }
}