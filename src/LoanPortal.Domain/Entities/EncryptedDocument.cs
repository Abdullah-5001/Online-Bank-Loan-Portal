using LoanPortal.Domain.Common;
using LoanPortal.Domain.Enums;

namespace LoanPortal.Domain.Entities;

/// <summary>Metadata of a file encrypted at rest with AES-256-GCM (NFR-2.3). The key is never stored here.</summary>
public class EncryptedDocument : Entity
{
    private EncryptedDocument() { }

    public EncryptedDocument(Guid uploadedByUserId, DocumentType documentType, string originalFileName, string contentType,
        long sizeBytes, string storageKey, string encryptionMetadata, string sha256, DateTime nowUtc)
    {
        UploadedByUserId = uploadedByUserId;
        DocumentType = documentType;
        OriginalFileName = originalFileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        StorageKey = storageKey;
        EncryptionMetadata = encryptionMetadata;
        Sha256 = sha256;
        UploadedAt = nowUtc;
    }

    public Guid? LoanApplicationId { get; private set; }
    public Guid UploadedByUserId { get; private set; }
    public DocumentType DocumentType { get; private set; }
    public string OriginalFileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    /// <summary>Opaque file name in the encrypted store (a GUID — no PII in paths).</summary>
    public string StorageKey { get; private set; } = string.Empty;
    /// <summary>Base64 nonce + authentication tag.</summary>
    public string EncryptionMetadata { get; private set; } = string.Empty;
    /// <summary>SHA-256 of the plaintext for integrity verification.</summary>
    public string Sha256 { get; private set; } = string.Empty;
    public DateTime UploadedAt { get; private set; }

    public bool IsAttached => LoanApplicationId.HasValue;

    public void AttachTo(Guid loanApplicationId)
    {
        if (LoanApplicationId.HasValue && LoanApplicationId != loanApplicationId)
            throw new DomainException("This document is already attached to another application.");
        LoanApplicationId = loanApplicationId;
    }
}
