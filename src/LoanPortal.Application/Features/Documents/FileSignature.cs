namespace LoanPortal.Application.Features.Documents;

/// <summary>
/// Detects the real file format from its leading "magic bytes". The extension and the
/// browser-supplied Content-Type can be forged; the bytes cannot (Week 6, §3.3).
/// </summary>
public static class FileSignature
{
    private static readonly (byte[] Magic, string ContentType, string[] Extensions)[] Allowed =
    {
        (new byte[] { 0x25, 0x50, 0x44, 0x46 }, "application/pdf", new[] { ".pdf" }),
        (new byte[] { 0xFF, 0xD8, 0xFF }, "image/jpeg", new[] { ".jpg", ".jpeg" }),
        (new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "image/png", new[] { ".png" }),
    };

    /// <summary>Returns the verified content type, or null when the bytes do not match an allowed format with a matching extension.</summary>
    public static string? Detect(ReadOnlySpan<byte> header, string fileName)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        foreach (var (magic, contentType, extensions) in Allowed)
        {
            if (header.Length >= magic.Length && header[..magic.Length].SequenceEqual(magic) && extensions.Contains(ext))
                return contentType;
        }
        return null;
    }
}
