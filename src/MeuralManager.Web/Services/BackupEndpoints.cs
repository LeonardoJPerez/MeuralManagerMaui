using MeuralManager.Infrastructure.Services;

namespace MeuralManager.Web.Services;

public static class BackupEndpoints
{
    public static void MapBackupEndpoints(this WebApplication app)
    {
        app.MapGet("/backups/{id}/download", async (string id, BackupArchiveService archive, HttpContext http, WebSessionFiles sessions) =>
        {
            var session = await RequestSession.LoadAsync(http, sessions);
            return session is not null && archive.TryGetDownload(id, session.Email, out var path, out var fileName)
                ? Results.File(path, "application/zip", fileName)
                : Results.NotFound();
        }).WithMetadata(new SkipStatusCodePages());
    }
}
