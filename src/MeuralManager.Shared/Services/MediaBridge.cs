using MeuralManager.Core.Api;
using MeuralManager.Core.Hosting;
using MeuralManager.Core.Models;
using MeuralManager.Core.Services;
using MeuralManager.Infrastructure.Services;
using Microsoft.JSInterop;

namespace MeuralManager.Shared.Services;

public sealed class MediaBridge(IHostFeatures host, MeuralSessionState session, ImageCacheManager cache, IJSRuntime js)
{
    public async Task<string?> ResolveAsync(string source, CancellationToken ct = default)
    {
        if (host.UsesHttpMedia || source.StartsWith("blob:", StringComparison.Ordinal))
            return source;

        if (session.Email is not { } email)
            return null;

        try
        {
            var parts = source.TrimStart('/').Split('/');
            if (parts is ["image-cache", var item] && long.TryParse(item, out var id))
            {
                if (await cache.GetOrDownloadImageAsync(email, id, ct) is not { } path)
                    return null;
                await using var file = File.OpenRead(path);
                return await CreateAsync(file, FileNaming.GuessContentType(path), ct);
            }

            if (parts.Length < 4 || parts[0] != "immich-proxy" ||
                session.GetRegisteredPhotoSource(parts[1]) is not { } client)
                return null;

            using var response = parts switch
            {
                [_, _, "asset", var asset, "thumbnail" or "preview" or "fullsize"] =>
                    await client.GetAssetThumbnailAsync(asset, parts[4], ct),
                [_, _, "person", var person] => await client.GetPersonThumbnailAsync(person, ct),
                [_, _, "image", var image] => await BestImageAsync(client, image, ct),
                _ => null,
            };
            if (response is null)
                return null;
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            return await CreateAsync(stream, response.Content.Headers.ContentType?.MediaType ?? "image/jpeg", ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or ImmichApiException or OperationCanceledException or JSException)
        {
            return null;
        }
    }

    private static Task<HttpResponseMessage> BestImageAsync(ImmichApiClient client, string path, CancellationToken ct)
    {
        var values = path.Split("?mime=", 2, StringSplitOptions.None);
        return client.GetBestImageAsync(new ImmichAsset
        {
            Id = values[0],
            OriginalMimeType = values.Length == 2 ? Uri.UnescapeDataString(values[1]) : null
        }, ct);
    }

    private async Task<string?> CreateAsync(Stream source, string type, CancellationToken ct)
    {
        if (type is not ("image/jpeg" or "image/png" or "image/webp" or "image/gif" or "image/bmp"))
            return null;

        const int limit = 25_000_000;
        using var data = new MemoryStream();
        var buffer = new byte[64 * 1024];
        while (await source.ReadAsync(buffer, ct) is var count && count > 0)
        {
            if (data.Length + count > limit)
                return null;
            data.Write(buffer, 0, count);
        }

        data.Position = 0;
        using var reference = new DotNetStreamReference(data, leaveOpen: true);
        return await js.InvokeAsync<string>("meuralMedia.create", ct, reference, type);
    }

    public async ValueTask ReleaseAsync(string? url)
    {
        if (url?.StartsWith("blob:", StringComparison.Ordinal) != true)
            return;
        try { await js.InvokeVoidAsync("meuralMedia.release", url); }
        catch (JSDisconnectedException) { }
    }
}
