
using Microsoft.AspNetCore.Mvc;
using rag_studio.Dtos;
using rag_studio.Services;

namespace rag_studio.Controllers;



[ApiController]
[Route("api/v1/documents")]
public class DocumentsController : ControllerBase
{
    private readonly DocumentService _documentService;
 
    public DocumentsController(DocumentService documentService)
        => _documentService = documentService;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<DocumentListResponse>>>> GetAll(CancellationToken ct)
        => Ok(ApiResponse<List<DocumentListResponse>>.Ok(await _documentService.GetAllAsync(ct)));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<DocumentResponse>>> GetById(int id, CancellationToken ct)
        => Ok(ApiResponse<DocumentResponse>.Ok(await _documentService.GetByIdAsync(id, ct)));

    [HttpPost]
    [RequestSizeLimit(10 * 1024 * 1024)] // 10 MB
    public async Task<ActionResult<ApiResponse<DocumentResponse>>> Upload(
        IFormFile file, CancellationToken ct)
    {
        var result = await _documentService.UploadAsync(file, ct);
        return StatusCode(202, ApiResponse<DocumentResponse>.Ok(result,
            "Document uploaded. Processing started in background. Poll GET /documents/{id} for status."));
    }

    [HttpDelete("{id:int}")]
    public async Task<ActionResult<ApiResponse<string>>> Delete(int id, CancellationToken ct)
    {
        await _documentService.DeleteAsync(id, ct);
        return Ok(ApiResponse<string>.Ok("deleted", "Document and all its chunks deleted."));
    }
    
}