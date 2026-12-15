using MeuralManager.Core.Hosting;
using MeuralManager.Infrastructure.Services;
using MeuralManager.Shared;
using MeuralManager.Shared.Services;
using MeuralManager.Web.Components;
using MeuralManager.Web.Services;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});
if (string.IsNullOrWhiteSpace(builder.Configuration["urls"]) &&
    !builder.Configuration.GetSection("Kestrel:Endpoints").Exists())
    builder.WebHost.UseUrls("http://127.0.0.1:5080");

var dataRoot = Path.GetFullPath(builder.Configuration["Meural:DataRoot"] ??
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MeuralManager", "Web"));
var legacyRoot = Directory.GetCurrentDirectory();
var cacheRoot = Path.GetFullPath(builder.Configuration["CACHE_ROOT_PATH"] ??
    (Directory.Exists(Path.Combine(legacyRoot, "cache"))
        ? Path.Combine(legacyRoot, "cache") : Path.Combine(dataRoot, "cache")));
var paths = new AppPaths(dataRoot, cacheRoot);
var keysPath = builder.Configuration["DATA_PROTECTION_KEYS_PATH"] ??
    (Directory.Exists(Path.Combine(legacyRoot, "keys"))
        ? Path.Combine(legacyRoot, "keys") : Path.Combine(dataRoot, "keys"));
if (OperatingSystem.IsWindows())
    Directory.CreateDirectory(keysPath);
else
    Directory.CreateDirectory(keysPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysPath))
    .SetApplicationName("MeuralManager.Web");
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddMeuralServices(paths);
var libraryUrls = builder.Configuration.GetSection("Meural:PhotoLibraryUrls").Get<string[]>();
builder.Services.AddSingleton(new PhotoLibraryPolicy(libraryUrls ??
    (builder.Configuration.GetValue<bool>("Meural:AllowLan") ? [] : null)));
builder.Services.AddScoped<UserPreferencesStore>();
builder.Services.AddScoped<MediaBridge>();

builder.Services.AddScoped<IHostFeatures, WebHostFeatures>();
builder.Services.AddSingleton<WebSessionFiles>();
builder.Services.AddScoped<IAccountSessionStore, WebSessionStore>();
builder.Services.AddScoped<ISavedLoginStore, UnavailableSavedLoginStore>();
builder.Services.AddSingleton<ISecretProtector, WebSecretProtector>();
builder.Services.AddHostedService<BackupCleanupService>();

var app = builder.Build();
if (!app.Environment.IsDevelopment())
    app.UseExceptionHandler("/Error", createScopeForErrors: true);

app.UseMiddleware<WebAccess>();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();
app.MapStaticAssets();
app.MapBackupEndpoints();
app.MapImageCacheEndpoints();
app.MapImmichEndpoints();
app.MapHomepageEndpoints(paths);
app.MapRazorComponents<App>().AddInteractiveServerRenderMode().AddAdditionalAssemblies(typeof(Routes).Assembly);
app.Run();
