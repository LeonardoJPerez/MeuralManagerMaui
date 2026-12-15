using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MeuralManager.Core.Hosting;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;

namespace MeuralManager.Web.Services;

internal sealed class WebSessionFiles(AppPaths paths, IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = provider.CreateProtector("MeuralManager.Web.Session.v1");
    private readonly string _directory = Path.Combine(paths.DataRoot, "sessions");

    private string GetPath(string id) =>
        Path.Combine(_directory, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id))));

    public async Task<StoredSession?> LoadAsync(string id)
    {
        try
        {
            var path = GetPath(id);
            if (!File.Exists(path) || File.GetLastWriteTimeUtc(path) < DateTime.UtcNow.AddDays(-30))
                return null;
            return JsonSerializer.Deserialize<StoredSession>(_protector.Unprotect(await File.ReadAllTextAsync(path)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        {
            return null;
        }
    }

    public async Task SaveAsync(string id, StoredSession session)
    {
        Directory.CreateDirectory(_directory);
        var temporary = Path.Combine(_directory, Path.GetRandomFileName());
        try
        {
            await File.WriteAllTextAsync(temporary, _protector.Protect(JsonSerializer.Serialize(session)));
            File.Move(temporary, GetPath(id), overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public void Clear(string id) => File.Delete(GetPath(id));
}

internal sealed class WebSessionStore(AuthenticationStateProvider authentication, WebSessionFiles files) : IAccountSessionStore
{
    private async Task<string?> GetIdAsync() =>
        (await authentication.GetAuthenticationStateAsync()).User.FindFirst(WebAccess.SessionClaim)?.Value;

    public async Task<StoredSession?> LoadAsync() => await GetIdAsync() is { } id ? await files.LoadAsync(id) : null;

    public async Task SaveAsync(StoredSession session)
    {
        if (await GetIdAsync() is { } id)
            await files.SaveAsync(id, session);
    }

    public async Task ClearAsync()
    {
        if (await GetIdAsync() is { } id)
            files.Clear(id);
    }
}

internal sealed class UnavailableSavedLoginStore : ISavedLoginStore
{
    public bool IsAvailable => false;
    public string StoreName => "";
    public Task<SavedLogin?> LoadAsync() => Task.FromResult<SavedLogin?>(null);
    public Task SaveAsync(SavedLogin login) => Task.CompletedTask;
    public Task ClearAsync() => Task.CompletedTask;
}

internal sealed class WebSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("MeuralManager.Web.AiSettings");
    public Task<string> ProtectAsync(string value) => Task.FromResult(_protector.Protect(value));
    public Task<string> UnprotectAsync(string value) => Task.FromResult(_protector.Unprotect(value));
}
