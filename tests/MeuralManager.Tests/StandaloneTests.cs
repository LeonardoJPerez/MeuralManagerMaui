using System.Net;
using MeuralManager.Core.Api;
using MeuralManager.Core.Data;
using MeuralManager.Core.Hosting;
using MeuralManager.Core.Services;
using MeuralManager.Infrastructure.Services;
using MeuralManager.Shared.Components.Shared;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MeuralManager.Tests;

public sealed class StandaloneTests
{
    [Theory]
    [InlineData("192.168.1.12", true)]
    [InlineData("10.0.0.2", true)]
    [InlineData("172.31.255.1", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("127.0.0.1", false)]
    [InlineData("192.168.1.12:8080", false)]
    [InlineData("3232235788", false)]
    [InlineData("canvas.local", false)]
    public void FrameAddressMustBeLiteralPrivateIpv4(string address, bool allowed) =>
        Assert.Equal(allowed, NetworkTargets.TryFrameAddress(address, out _));

    [Fact]
    public async Task LocalFrameUsesExistingStatusAndControlPaths()
    {
        using var transport = new MockFrame();
        using var http = new HttpClient(transport);
        var frame = new MeuralLocalDeviceClient(http);
        Assert.False(await frame.GetSleepStatusAsync("192.168.1.12"));
        Assert.True(await frame.NextImageAsync("192.168.1.12"));
        Assert.Null(await frame.GetSleepStatusAsync("127.0.0.1"));
        Assert.Equal([
            "http://192.168.1.12/remote/control_check/sleep/",
            "http://192.168.1.12/remote/control_command/set_key/right/"
        ], transport.Requests);
    }

    [Fact]
    public async Task CloudDiscoveryReadsARegisteredFramesLocalAddress()
    {
        using var transport = new MockCloud();
        using var client = new MeuralApiClient(new HttpClient(transport, false), new HttpClient(transport, false));
        var device = Assert.Single(await client.GetAllDevicesAsync());
        Assert.Equal(9, device.Id);
        Assert.Equal("192.168.1.12", device.LocalIp);
    }

    [Fact]
    public async Task CloudUploadPostsValidatedBytesAsMultipartImage()
    {
        using var folder = TemporaryFolder.Create();
        var path = Path.Combine(folder.Path, "image.png");
        await File.WriteAllBytesAsync(path, [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0]);
        using var transport = new MockCloud();
        using var client = new MeuralApiClient(new HttpClient(transport, false), new HttpClient(transport, false));
        var uploaded = await client.UploadItemAsync(path, name: null);
        Assert.Equal(42, uploaded.Id);
        Assert.True(transport.PostedImage);
    }

    [Fact]
    public void LibrariesCanBeLimitedToExactOperatorConfiguredUrls()
    {
        var policy = new PhotoLibraryPolicy(["https://photos.example.test/library"]);
        Assert.Equal("https://photos.example.test/library", policy.Validate("https://photos.example.test/library/api/"));
        Assert.Throws<InvalidOperationException>(() => policy.Validate("https://photos.example.test/other"));
        Assert.Throws<UriFormatException>(() => policy.Validate("https://user:secret@photos.example.test/library"));
    }

    [Fact]
    public async Task UploadTypeComesFromFileBytesAndNonImagesAreRejected()
    {
        using var folder = TemporaryFolder.Create();
        var image = Path.Combine(folder.Path, "renamed.txt");
        await File.WriteAllBytesAsync(image, [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 0]);
        Assert.Equal("image/png", await ImageUploadValidation.GetContentTypeAsync(image));
        var other = Path.Combine(folder.Path, "fake.png");
        await File.WriteAllTextAsync(other, "<svg>fake PNG</svg>");
        await Assert.ThrowsAsync<InvalidDataException>(() => ImageUploadValidation.GetContentTypeAsync(other));
    }

    [Fact]
    public async Task CacheSettingsSurviveReopeningTheDatabase()
    {
        using var folder = TemporaryFolder.Create();
        var db = Path.Combine(folder.Path, "settings.db");
        await new PlaylistCacheStore(db).SetSettingAsync("LocalFrames", "[{\"id\":-1}]", CancellationToken.None);
        Assert.Equal("[{\"id\":-1}]", await new PlaylistCacheStore(db).GetSettingAsync("LocalFrames", CancellationToken.None));
    }

    [Fact]
    public void BackupCanOnlyBeOpenedForItsOwner()
    {
        using var folder = TemporaryFolder.Create();
        var archive = new BackupArchiveService(new AppPaths(folder.Path, folder.Path));
        var working = archive.BeginWorkingDirectory(out var id);
        File.WriteAllText(Path.Combine(working, "photo.txt"), "test");
        archive.FinishAsZip(id, working, "photos.zip", "first");
        Assert.False(archive.TryGetDownload(id, "second", out _, out _));
        Assert.True(archive.TryGetDownload(id, "first", out var path, out var name));
        Assert.True(File.Exists(path));
        Assert.Equal("photos.zip", name);
    }

    [Fact]
    public async Task SharedLoginRendersWithPlainDependencyInjection()
    {
        using var folder = TemporaryFolder.Create();
        var services = new ServiceCollection().AddLogging()
            .AddMeuralServices(new AppPaths(folder.Path, folder.Path))
            .AddSingleton(new PhotoLibraryPolicy())
            .AddSingleton<ISecretProtector, TestSecrets>()
            .AddSingleton<IAccountSessionStore, EmptyAccountStore>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await using var renderer = new HtmlRenderer(scope.ServiceProvider, provider.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<Login>()).ToHtmlString());
        Assert.Contains("Meural Manager", html);
        Assert.Contains("type=\"password\"", html);
    }

    private sealed class MockFrame : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.AbsoluteUri);
            Assert.True(request.Headers.ConnectionClose);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"response\":false}", System.Text.Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class MockCloud : HttpMessageHandler
    {
        public bool PostedImage { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.RequestUri!.AbsolutePath switch
            {
                "/v1/user/devices" => """{"isLast":true,"data":[{"id":9,"alias":"Canvas","localIp":"192.168.1.12"}]}""",
                "/v1/user/items" => """{"isLast":true,"data":[]}""",
                "/v1/items" when request.Method == HttpMethod.Post => AcceptUpload(request),
                _ => throw new InvalidOperationException($"Unexpected mock request: {request.Method} {request.RequestUri.AbsolutePath}")
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
            });
        }

        private string AcceptUpload(HttpRequestMessage request)
        {
            var file = Assert.Single(Assert.IsType<MultipartFormDataContent>(request.Content));
            Assert.Equal("image/png", file.Headers.ContentType?.MediaType);
            Assert.Equal("image", file.Headers.ContentDisposition?.Name?.Trim('"'));
            PostedImage = true;
            return """{"data":{"id":42}}""";
        }
    }

    private sealed class TestSecrets : ISecretProtector
    {
        public Task<string> ProtectAsync(string value) => Task.FromResult(value);
        public Task<string> UnprotectAsync(string value) => Task.FromResult(value);
    }

    private sealed class EmptyAccountStore : IAccountSessionStore
    {
        public Task<StoredSession?> LoadAsync() => Task.FromResult<StoredSession?>(null);
        public Task SaveAsync(StoredSession session) => Task.CompletedTask;
        public Task ClearAsync() => Task.CompletedTask;
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("meural-tests-").FullName;
        public static TemporaryFolder Create() => new();
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
