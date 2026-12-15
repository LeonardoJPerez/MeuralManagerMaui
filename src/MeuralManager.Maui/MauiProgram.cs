using MeuralManager.Core.Hosting;
using MeuralManager.Infrastructure.Services;
using MeuralManager.Shared.Services;

namespace MeuralManager;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder().UseMauiApp<App>();
        builder.Services.AddMauiBlazorWebView();
#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
#endif

        var root = Path.Combine(FileSystem.AppDataDirectory, "MeuralManager");
        builder.Services.AddMeuralServices(new AppPaths(root, Path.Combine(root, "cache")));
        builder.Services.AddScoped<IAccountSessionStore, DesktopSessionStore>();
        builder.Services.AddScoped<ISavedLoginStore, DesktopSavedLoginStore>();
        builder.Services.AddSingleton<ISecretProtector, DesktopSecretProtector>();
        builder.Services.AddScoped<IHostFeatures, DesktopHostFeatures>();
        builder.Services.AddSingleton(new PhotoLibraryPolicy());
        builder.Services.AddScoped<UserPreferencesStore>();
        builder.Services.AddScoped<MediaBridge>();

        var app = builder.Build();
        app.Services.GetRequiredService<BackupArchiveService>().PurgeOlderThan(TimeSpan.FromHours(24));
        return app;
    }
}
