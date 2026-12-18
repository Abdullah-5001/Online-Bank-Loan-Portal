using LoanPortal.API.Extensions;
using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Applications;
using LoanPortal.Application.Features.Documents;
using LoanPortal.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LoanPortal.API.Controllers;

/// <summary>UC-07: encrypted document upload and access-controlled, in-memory decrypted download.</summary>
[Route("api/v1/documents")]
public sealed class DocumentsController(IDocumentService documents) : ApiControllerBase
{
    [HttpPost]
    [Authorize(Policy = Policies.Customer)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Upload(IFormFile? file, [FromForm] DocumentType documentType, CancellationToken ct)
    {
        if (file is null) throw ValidationException.For("file", "Choose a file to upload.");
        if (file.Length > DocumentService.MaxFileBytes) throw ValidationException.For("file", "Files must be 5 MB or smaller.");

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        var dto = await documents.UploadAsync(new DocumentUpload(buffer.ToArray(), file.FileName, documentType), ct);
        return StatusCode(StatusCodes.Status201Created, dto);
    }

    /// <summary>Decrypts in memory and streams the file. Responses are never cached.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Download(Guid id, [FromQuery] bool inline = false, CancellationToken ct = default)
    {
        var file = await documents.DownloadAsync(id, ct);
        Response.Headers.CacheControl = "no-store";
        if (inline)
        {
            Response.Headers.ContentDisposition = $"inline; filename=\"{Uri.EscapeDataString(file.FileName)}\"";
            return File(file.Content, file.ContentType);
        }
        return File(file.Content, file.ContentType, file.FileName);
    }
}
