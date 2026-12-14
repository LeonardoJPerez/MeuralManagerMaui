using MeuralManager.Core.Hosting;
using Microsoft.JSInterop;

namespace MeuralManager.Web.Services;

internal sealed class WebHostFeatures(IJSRuntime js) : IHostFeatures
{
    public bool SupportsHomepage => true;
    public bool UsesHttpMedia => true;

    public async Task<string?> DownloadBackupAsync(string id, string path, string fileName)
    {
        await js.InvokeVoidAsync("meuralMedia.download", $"/backups/{id}/download");
        return null;
    }
}
