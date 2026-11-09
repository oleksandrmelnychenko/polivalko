using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace PoliValko.Infrastructure.Media;

internal sealed class LocalMediaStorage(IOptions<MediaOptions> options, IHostEnvironment environment, TimeProvider time) : IMediaStorage
{
    public async Task<StoredMedia> SaveImageAsync(string folder, Stream content, CancellationToken ct)
    {
        var settings = options.Value;
        var image = await ImageUpload.ReadAsync(folder, content, settings.MaxUploadBytes, time.GetUtcNow(), ct);
        var path = Path.Combine(RootPath(settings, environment), image.Pathname);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, image.Bytes, ct);

        return new StoredMedia($"{settings.PublicPath.TrimEnd('/')}/{image.Pathname}", image.ContentType, image.Bytes.Length);
    }

    public Task DeleteAsync(string url, CancellationToken ct)
    {
        var settings = options.Value;
        var prefix = settings.PublicPath.TrimEnd('/') + "/";
        if (!url.StartsWith(prefix, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        var root = Path.GetFullPath(RootPath(settings, environment));
        var path = Path.GetFullPath(Path.Combine(root, url[prefix.Length..]));
        if (path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal) && File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    internal static string RootPath(MediaOptions settings, IHostEnvironment environment) =>
        Path.IsPathRooted(settings.Root) ? settings.Root : Path.Combine(environment.ContentRootPath, settings.Root);
}
