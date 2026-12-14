namespace MeuralManager.Core.Services;

public static class ImageUploadValidation
{
    public const int MaximumBytes = 25_000_000;

    public static async Task<string> GetContentTypeAsync(string path, CancellationToken ct = default)
    {
        await using var file = File.OpenRead(path);
        if (file.Length is < 12 or > MaximumBytes)
            throw new InvalidDataException("Choose an image smaller than 25 MB.");

        var header = new byte[12];
        await file.ReadExactlyAsync(header, ct);
        return Detect(header) ?? throw new InvalidDataException("Choose a JPEG, PNG, GIF, WebP, or BMP image.");
    }

    private static string? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(new byte[] { 0xff, 0xd8, 0xff })) return "image/jpeg";
        if (header.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a })) return "image/png";
        if (header.StartsWith("GIF87a"u8) || header.StartsWith("GIF89a"u8)) return "image/gif";
        if (header.StartsWith("RIFF"u8) && header[8..].StartsWith("WEBP"u8)) return "image/webp";
        if (header.StartsWith("BM"u8)) return "image/bmp";
        return null;
    }
}
