using MeuralManager.Core.Api;
using MeuralManager.Core.Hosting;

namespace MeuralManager.Infrastructure.Services;

public sealed class PhotoLibraryPolicy(IReadOnlyList<string>? allowedUrls = null)
{
    public string Validate(string url)
    {
        var uri = NetworkTargets.PhotoSourceUri(ImmichApiClient.NormalizeServerUrl(url));
        if (allowedUrls is not null && !allowedUrls.Any(candidate =>
            Uri.TryCreate(ImmichApiClient.NormalizeServerUrl(candidate), UriKind.Absolute, out var allowed) && allowed == uri))
            throw new InvalidOperationException("Ask the server operator to allow this exact photo library base URL.");

        return uri.AbsoluteUri.TrimEnd('/');
    }
}
