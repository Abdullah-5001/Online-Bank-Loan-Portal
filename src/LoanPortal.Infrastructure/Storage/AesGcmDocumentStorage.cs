using System.Security.Cryptography;
using LoanPortal.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace LoanPortal.Infrastructure.Storage;

public sealed class DocumentStorageOptions
{
    public const string SectionName = "DocumentStorage";

    /// <summary>Base64-encoded 32-byte AES-256 key. Supply via User Secrets / environment variables only.</summary>
    public string EncryptionKey { get; set; } = string.Empty;
    /// <summary>Folder for encrypted blobs; relative paths are resolved against the application's content root.</summary>
    public string Path { get; set; } = "App_Data/EncryptedDocuments";

    public byte[] GetKey()
    {
        try
        {
            var key = Convert.FromBase64String(EncryptionKey);
            if (key.Length == 32) return key;
        }
        catch (FormatException) { }
        throw new InvalidOperationException("DocumentStorage:EncryptionKey must be a Base64-encoded 32-byte key (User Secrets or environment variable).");
    }
}

/// <summary>
/// AES-256-GCM authenticated encryption at rest (NFR-2.3). Every file gets a unique 96-bit nonce;
/// the 128-bit tag detects tampering, and a SHA-256 of the plaintext is verified on read.
/// No decrypted copy is ever written to disk.
/// </summary>
public sealed class AesGcmDocumentStorage : IDocumentStorage
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _key;
    private readonly string _root;

    public AesGcmDocumentStorage(IOptions<DocumentStorageOptions> options, string contentRoot)
    {
        _key = options.Value.GetKey();
        _root = System.IO.Path.IsPathRooted(options.Value.Path) ? options.Value.Path : System.IO.Path.Combine(contentRoot, options.Value.Path);
        Directory.CreateDirectory(_root);
    }

    public async Task<StoredFile> SaveAsync(byte[] plaintext, CancellationToken ct = default)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var tag = new byte[TagSize];
        var ciphertext = new byte[plaintext.Length];
        using (var aes = new AesGcm(_key, TagSize)) aes.Encrypt(nonce, plaintext, ciphertext, tag);

        var key = $"{Guid.NewGuid():N}.bin";
        var temp = System.IO.Path.Combine(_root, key + ".tmp");
        await File.WriteAllBytesAsync(temp, ciphertext, ct);
        File.Move(temp, System.IO.Path.Combine(_root, key)); // atomic publish: no half-written blobs

        var metadata = new byte[NonceSize + TagSize];
        nonce.CopyTo(metadata, 0);
        tag.CopyTo(metadata, NonceSize);
        return new StoredFile(key, Convert.ToBase64String(metadata), Convert.ToHexString(SHA256.HashData(plaintext)), plaintext.LongLength);
    }

    public async Task<byte[]> ReadAsync(string storageKey, string encryptionMetadata, string expectedSha256, CancellationToken ct = default)
    {
        var path = ResolveSafe(storageKey);
        if (!File.Exists(path)) throw new FileNotFoundException("The encrypted document could not be found in storage.");

        var metadata = Convert.FromBase64String(encryptionMetadata);
        if (metadata.Length != NonceSize + TagSize) throw new CryptographicException("Document encryption metadata is invalid.");

        var ciphertext = await File.ReadAllBytesAsync(path, ct);
        var plaintext = new byte[ciphertext.Length];
        using (var aes = new AesGcm(_key, TagSize))
            aes.Decrypt(metadata.AsSpan(0, NonceSize), ciphertext, metadata.AsSpan(NonceSize, TagSize), plaintext);

        if (!string.Equals(Convert.ToHexString(SHA256.HashData(plaintext)), expectedSha256, StringComparison.OrdinalIgnoreCase))
            throw new CryptographicException("Document integrity check failed.");
        return plaintext;
    }

    public Task DeleteAsync(string storageKey, CancellationToken ct = default)
    {
        var path = ResolveSafe(storageKey);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private string ResolveSafe(string storageKey)
    {
        // Storage keys are generated GUID names; reject anything that could escape the storage folder.
        if (storageKey.Contains('/') || storageKey.Contains('\\') || storageKey.Contains(".."))
            throw new CryptographicException("Invalid storage key.");
        return System.IO.Path.Combine(_root, storageKey);
    }
}
