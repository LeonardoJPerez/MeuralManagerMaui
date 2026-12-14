using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace MeuralManager.Web.Services;

internal sealed class WebAccess(RequestDelegate next, IConfiguration configuration)
{
    internal const string SessionClaim = "meural-session";
    private const string CookieName = "meuralmanager.sid";
    private readonly string? _password = configuration["Meural:AccessPassword"];
    private readonly bool _allowLan = configuration.GetValue<bool>("Meural:AllowLan");

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var remote = context.Connection.RemoteIpAddress;
        var loopback = remote is not null && IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote);
        var loopbackHost = request.Host.Host is "localhost" or "127.0.0.1" or "[::1]";
        var local = loopback && loopbackHost;
        var origin = request.Headers.Origin.ToString();
        if (request.Headers["Sec-Fetch-Site"] == "cross-site" ||
            (origin.Length > 0 && !origin.Equals($"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase)))
        {
            context.Response.StatusCode = 403;
            return;
        }

        if (!local && (!_allowLan || !request.IsHttps || _password is not { Length: >= 16 }))
        {
            context.Response.StatusCode = 403;
            return;
        }

        if (request.Path == "/api/homepage/stats")
        {
            await next(context);
            return;
        }

        if (!local && !HasAccess(request))
        {
            context.Response.Headers.WWWAuthenticate = "Basic realm=\"MeuralManager\", charset=\"UTF-8\"";
            context.Response.StatusCode = 401;
            return;
        }

        var id = request.Cookies[CookieName];
        if (id is null || id.Length != 64 || !id.All(Uri.IsHexDigit))
        {
            id = RandomNumberGenerator.GetHexString(64, lowercase: true);
            context.Response.Cookies.Append(CookieName, id, new CookieOptions
            {
                HttpOnly = true,
                Secure = request.IsHttps,
                SameSite = SameSiteMode.Strict,
                MaxAge = TimeSpan.FromDays(30),
                Path = "/"
            });
        }

        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(SessionClaim, id)], "MeuralHost"));
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.XFrameOptions = "DENY";
        await next(context);
    }

    private bool HasAccess(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase) || header.Length > 4096)
            return false;

        try
        {
            var supplied = Convert.FromBase64String(header[6..]);
            var expected = Encoding.UTF8.GetBytes($"meural:{_password}");
            return CryptographicOperations.FixedTimeEquals(SHA256.HashData(supplied), SHA256.HashData(expected));
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
