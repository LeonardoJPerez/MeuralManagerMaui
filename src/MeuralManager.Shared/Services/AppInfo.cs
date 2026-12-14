using System.Reflection;

namespace MeuralManager.Shared.Services;

// Displays the assembly informational version. Local builds default to "dev".
public static class AppInfo
{
    public static string Version { get; } = ReadVersion();

    public static bool IsDevBuild => !char.IsDigit(Version[0]);

    // "v1.2.0" for a release, plain "dev" / "dev-abc1234" otherwise.
    public static string DisplayVersion => IsDevBuild ? Version : "v" + Version;

    private static string ReadVersion()
    {
        var info = typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        return string.IsNullOrWhiteSpace(info) ? "dev" : info.Split('+')[0];
    }
}
