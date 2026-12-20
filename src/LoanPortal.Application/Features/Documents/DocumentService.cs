using LoanPortal.Application.Abstractions;
using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Applications;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Application.Features.Documents;

public sealed record DocumentUpload(byte[] Content, string FileName, DocumentType DocumentType);

public sealed record DocumentDownload(byte[] Content, string ContentType, string FileName);

public interface IDocumentService
{
    Task<DocumentDto> UploadAsync(DocumentUpload upload, CancellationToken ct = default);
    Task<DocumentDownload> DownloadAsync(Guid documentId, CancellationToken ct = default);
}

/// <summary>UC-07: validated, AES-256-GCM encrypted document storage with role-scoped access.</summary>
public sealed class DocumentService(
    IDocumentRepository documents,
    ILoanApplicationRepository applications,
    IDocumentStorage storage,
    ICurrentUser currentUser,
    IUnitOfWork uow,
    IClock clock) : IDocumentService
{
    public const int MaxFileBytes = 5 * 1024 * 1024;

    public async Task<DocumentDto> UploadAsync(DocumentUpload u, CancellationToken ct = default)
    {
        if (currentUser.Role != UserRole.Customer) throw new ForbiddenException("Only customers upload documents.");

        var safeName = Path.GetFileName(u.FileName ?? string.Empty).Trim();
        new Validator()
            .Rule(u.Content is { Length: > 0 }, "file", "Choose a file to upload.")
            .Rule(u.Content is null || u.Content.Length <= MaxFileBytes, "file", "Files must be 5 MB or smaller.")
            .Required(safeName, "file", "File name", 200)
            .Defined(u.DocumentType, "documentType", "document type")
            .ThrowIfInvalid();

        var contentType = FileSignature.Detect(u.Content!, safeName)
            ?? throw ValidationException.For("file", "Only genuine PDF, JPG and PNG files are accepted.");

        var stored = await storage.SaveAsync(u.Content!, ct);
        var doc = new EncryptedDocument(currentUser.UserId, u.DocumentType, safeName, contentType, u.Content!.LongLength,
            stored.StorageKey, stored.EncryptionMetadata, stored.Sha256, clock.UtcNow);
        doc.SetCreatedAt(clock.UtcNow);
        documents.Add(doc);
        try
        {
            await uow.SaveChangesAsync(ct);
        }
        catch
        {
            await storage.DeleteAsync(stored.StorageKey, CancellationToken.None); // no orphan encrypted files (Week 6, challenge 4)
            throw;
        }
        return ApplicationMapper.ToDocument(doc);
    }

    public async Task<DocumentDownload> DownloadAsync(Guid documentId, CancellationToken ct = default)
    {
        var doc = await documents.GetByIdAsync(documentId, ct) ?? throw new NotFoundException("Document", documentId);

        var allowed = currentUser.Role == UserRole.Administrator || doc.UploadedByUserId == currentUser.UserId;
        if (!allowed && doc.LoanApplicationId is { } appId)
        {
            var app = await applications.GetByIdAsync(appId, ct);
            allowed = app is not null && (app.CustomerId == currentUser.UserId ||
                (currentUser.Role == UserRole.LoanOfficer && app.Assignments.Any(a => a.LoanOfficerId == currentUser.UserId)));
        }
        if (!allowed) throw new NotFoundException("Document", documentId);

        var bytes = await storage.ReadAsync(doc.StorageKey, doc.EncryptionMetadata, doc.Sha256, ct);
        return new DocumentDownload(bytes, doc.ContentType, doc.OriginalFileName);
    }
}
