using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MeuralManager.Core.Hosting;
using MeuralManager.Core.Services;

namespace MeuralManager;

internal sealed class DesktopSessionStore : IAccountSessionStore
{
    private const string Key = "meural.account.session";

    public async Task<StoredSession?> LoadAsync()
    {
        try
        {
            var json = await SecureStorage.Default.GetAsync(Key);
            return json is null ? null : JsonSerializer.Deserialize<StoredSession>(json);
        }
        catch (Exception ex) when (ex is JsonException or CryptographicException or InvalidOperationException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public Task SaveAsync(StoredSession session) => SecureStorage.Default.SetAsync(Key, JsonSerializer.Serialize(session));

    public Task ClearAsync()
    {
        SecureStorage.Default.Remove(Key);
        return Task.CompletedTask;
    }
}

internal sealed class DesktopSavedLoginStore : ISavedLoginStore
{
    private const string Key = "meural.account.saved-login";

    public bool IsAvailable => true;

    public string StoreName => OperatingSystem.IsMacCatalyst() ? "macOS Keychain" : "Windows secure storage";

    public async Task<SavedLogin?> LoadAsync()
    {
        try
        {
            var json = await SecureStorage.Default.GetAsync(Key);
            return json is null ? null : JsonSerializer.Deserialize<SavedLogin>(json);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public Task SaveAsync(SavedLogin login) => SecureStorage.Default.SetAsync(Key, JsonSerializer.Serialize(login));

    public Task ClearAsync()
    {
        SecureStorage.Default.Remove(Key);
        return Task.CompletedTask;
    }
}

internal sealed class DesktopSecretProtector : ISecretProtector
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private const string Key = "meural.settings.encryption";

    private async Task<byte[]?> GetKeyAsync(bool create)
    {
        await _lock.WaitAsync();
        try
        {
            var value = await SecureStorage.Default.GetAsync(Key);
            if (value is not null)
                return Convert.FromBase64String(value);
            if (!create)
                return null;

            var key = RandomNumberGenerator.GetBytes(32);
            await SecureStorage.Default.SetAsync(Key, Convert.ToBase64String(key));
            return key;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<string> ProtectAsync(string value)
    {
        var key = (await GetKeyAsync(create: true))!;
        using var cipher = new AesGcm(key, 16);
        var plain = Encoding.UTF8.GetBytes(value);
        var output = new byte[28 + plain.Length];
        RandomNumberGenerator.Fill(output.AsSpan(0, 12));
        cipher.Encrypt(output.AsSpan(0, 12), plain, output.AsSpan(28), output.AsSpan(12, 16));
        return Convert.ToBase64String(output);
    }

    public async Task<string> UnprotectAsync(string value)
    {
        var key = await GetKeyAsync(create: false) ?? throw new CryptographicException("Missing credential key.");
        byte[] input;
        try { input = Convert.FromBase64String(value); }
        catch (FormatException ex) { throw new CryptographicException("Invalid credential.", ex); }
        if (input.Length < 28)
            throw new CryptographicException("Invalid credential.");

        using var cipher = new AesGcm(key, 16);
        var plain = new byte[input.Length - 28];
        cipher.Decrypt(input.AsSpan(0, 12), input.AsSpan(28), input.AsSpan(12, 16), plain);
        return Encoding.UTF8.GetString(plain);
    }
}

internal sealed class DesktopHostFeatures : IHostFeatures
{
    public bool SupportsHomepage => false;
    public bool UsesHttpMedia => false;

    public async Task<string?> DownloadBackupAsync(string id, string path, string fileName)
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, $"{FileNaming.SanitizeFileName(Path.GetFileNameWithoutExtension(fileName))}-{id[..8]}.zip");
        await using var source = File.OpenRead(path);
        await using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true);
        await source.CopyToAsync(output);
        return target;
    }
}
