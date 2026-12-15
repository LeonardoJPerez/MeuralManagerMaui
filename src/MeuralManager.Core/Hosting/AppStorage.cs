namespace MeuralManager.Core.Hosting;

public sealed record AppPaths(string DataRoot, string CacheRoot);

public sealed record StoredSession(string Email, string RefreshToken, string TrustId, double ExpiresAt);

public interface IAccountSessionStore
{
    Task<StoredSession?> LoadAsync();
    Task SaveAsync(StoredSession session);
    Task ClearAsync();
}

public sealed record SavedLogin(string Email, string Password);

public interface ISavedLoginStore
{
    bool IsAvailable { get; }
    string StoreName { get; }
    Task<SavedLogin?> LoadAsync();
    Task SaveAsync(SavedLogin login);
    Task ClearAsync();
}

public interface ISecretProtector
{
    Task<string> ProtectAsync(string value);
    Task<string> UnprotectAsync(string value);
}

public interface IHostFeatures
{
    bool SupportsHomepage { get; }
    bool UsesHttpMedia { get; }
    Task<string?> DownloadBackupAsync(string id, string path, string fileName);
}
