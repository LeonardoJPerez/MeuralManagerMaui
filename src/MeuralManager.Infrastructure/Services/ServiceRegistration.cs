using MeuralManager.Core.Hosting;
using MeuralManager.Core.Api;
using MeuralManager.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace MeuralManager.Infrastructure.Services;

public static class ServiceRegistration
{
    public static IServiceCollection AddMeuralServices(this IServiceCollection services, AppPaths paths)
    {
        services.AddSingleton(paths);
        services.AddSingleton<MeuralLocalDeviceClient>();
        services.AddSingleton<ImageCacheManager>();
        services.AddSingleton<ImmichProxyRegistry>();
        services.AddSingleton<BackupArchiveService>();
        services.AddScoped<DateDisplay>();
        services.AddScoped<MeuralSessionState>();
        return services;
    }
}
