using MeuralManager.Core.Hosting;

namespace MeuralManager.Web.Services;

internal static class RequestSession
{
    public static async Task<StoredSession?> LoadAsync(HttpContext context, WebSessionFiles files) =>
        context.User.FindFirst(WebAccess.SessionClaim)?.Value is { } id ? await files.LoadAsync(id) : null;
}
