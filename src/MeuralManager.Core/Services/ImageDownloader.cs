using MeuralManager.Core.Hosting;

namespace MeuralManager.Core.Services;

public static class ImageDownloader
{
    private static readonly HttpClient Http = new(NetworkTargets.DirectHandler())
    {
        Timeout = TimeSpan.FromSeconds(30),
        MaxResponseContentBufferSize = 35_000_000
    };

    public static async Task<byte[]> DownloadAsync(string url, CancellationToken ct = default) =>
        (await DownloadImageAsync(url, ct)).Bytes;

    internal static async Task<(byte[] Bytes, string? ContentType)> DownloadImageAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length != 0)
            throw new HttpRequestException("The image source must be an HTTPS address.");

        using var response = await Http.GetAsync(uri, ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadAsByteArrayAsync(ct), response.Content.Headers.ContentType?.MediaType);
    }
}
