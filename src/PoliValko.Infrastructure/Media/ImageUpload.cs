namespace PoliValko.Infrastructure.Media;

internal sealed record ImageUpload(string Pathname, string ContentType, byte[] Bytes)
{
    public static async Task<ImageUpload> ReadAsync(string folder, Stream content, long limit, DateTimeOffset now, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await CopyLimitedAsync(content, buffer, limit, ct);
        var bytes = buffer.GetBuffer().AsSpan(0, (int)buffer.Length);

        var (extension, contentType) = Detect(bytes)
            ?? throw new MediaValidationException("Завантажте зображення у форматі JPEG, PNG або WebP.");

        var relative = Path.Combine(Sanitize(folder), now.ToString("yyyy"), now.ToString("MM"), $"{Guid.CreateVersion7(now):N}{extension}");
        return new ImageUpload(relative.Replace(Path.DirectorySeparatorChar, '/'), contentType, buffer.ToArray());
    }

    private static async Task CopyLimitedAsync(Stream source, MemoryStream target, long limit, CancellationToken ct)
    {
        var chunk = new byte[81920];
        int read;
        while ((read = await source.ReadAsync(chunk, ct)) > 0)
        {
            if (target.Length + read > limit)
            {
                throw new MediaValidationException($"Файл більший за {limit / 1024 / 1024} МБ.");
            }

            target.Write(chunk, 0, read);
        }
    }

    private static (string Extension, string ContentType)? Detect(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return (".jpg", "image/jpeg");
        }

        if (bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return (".png", "image/png");
        }

        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
        {
            return (".webp", "image/webp");
        }

        return null;
    }

    private static string Sanitize(string folder) =>
        new string(folder.Where(c => char.IsAsciiLetterOrDigit(c) || c == '-').ToArray()) is { Length: > 0 } clean ? clean : "misc";
}
