using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PoliValko.Infrastructure.Persistence;

namespace PoliValko.Infrastructure.Media;

internal sealed class DatabaseMediaStorage(PoliValkoDbContext db, IOptions<MediaOptions> options, TimeProvider time) : IMediaStorage
{
    public async Task<StoredMedia> SaveImageAsync(string folder, Stream content, CancellationToken ct)
    {
        var settings = options.Value;
        var image = await ImageUpload.ReadAsync(folder, content, settings.MaxUploadBytes, time.GetUtcNow(), ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO platform.media_files (name, content_type, data) VALUES ({image.Pathname}, {image.ContentType}, {image.Bytes})", ct);
        return new StoredMedia($"{settings.PublicPath.TrimEnd('/')}/{image.Pathname}", image.ContentType, image.Bytes.Length);
    }

    public async Task DeleteAsync(string url, CancellationToken ct)
    {
        var prefix = options.Value.PublicPath.TrimEnd('/') + "/";
        if (url.StartsWith(prefix, StringComparison.Ordinal))
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM platform.media_files WHERE name = {url.Substring(prefix.Length)}", ct);
    }

    public static async Task<IResult> ReadAsync(string name, PoliValkoDbContext db, HttpContext http, CancellationToken ct)
    {
        var file = await db.Database.SqlQuery<MediaFile>($"SELECT content_type, data FROM platform.media_files WHERE name = {name}").FirstOrDefaultAsync(ct);
        if (file is null) return Results.NotFound();
        http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return Results.File(file.Data, file.ContentType);
    }

    private sealed record MediaFile(string ContentType, byte[] Data);
}
