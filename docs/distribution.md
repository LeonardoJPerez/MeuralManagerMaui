# Build, install, and run

The .NET 10 SDK version is pinned in [global.json](../global.json). Run the commands from the repository root. The single GitHub Actions workflow builds the shared web solution, runs tests, and publishes desktop and web packages as downloadable workflow artifacts. After a successful run, open the run's **Summary** page and download its artifacts. Artifacts are retained for 14 days; they are not GitHub Releases and are not deployed to an app store or server. The workflow uses read-only repository permissions and needs no repository secrets.

## macOS desktop

1. Install the .NET SDK, an Xcode version compatible with the .NET Apple workload, and the Xcode command-line components. The local build used .NET SDK 10.0.405 and Xcode 27.2.
2. Run `dotnet workload install maui-maccatalyst`, then `scripts/publish-macos.sh arm64`.
3. Extract `publish/macos-arm64/MeuralManager-macos-arm64.zip` with Finder or `ditto -x -k`, move the app to Applications if desired, and open it. An app built locally can also be launched with `open publish/macos-arm64/MeuralManager.app`.
4. For the Canvas toolbar, enable Local Network access for MeuralManager in System Settings if prompted. SQLite and cached media live in the platform app-data directory. MAUI uses Keychain on Mac Catalyst and Windows data protection for stored credentials. See [MAUI secure storage](https://learn.microsoft.com/dotnet/maui/platform-integration/storage/secure-storage?view=net-maui-10.0). Backup ZIPs are saved to Downloads.

The same script accepts `x64` and `universal`. An Intel or universal build can be used where the chosen Xcode/workload still supports Intel Mac Catalyst. The universal script checks both slices with `lipo`. macOS 14 or newer is the deployment target. The Mac uses its system WKWebView and the runtime inside the bundle.

The Apple Silicon script uses the [MacOSArm64 publish profile](../src/MeuralManager.Maui/Properties/PublishProfiles/MacOSArm64.pubxml). To build and open the app directly from the repository root:

```sh
dotnet publish src/MeuralManager.Maui -c Release -f net10.0-maccatalyst -p:PublishProfile=MacOSArm64
open src/MeuralManager.Maui/bin/Release/net10.0-maccatalyst/maccatalyst-arm64/MeuralManager.app
```

Local builds use Xcode ad hoc signing and require no paid Apple account. Distributing to other users through Gatekeeper calls for a Developer ID Application certificate, a hardened runtime, suitable provisioning/entitlements, and notarization. Test macOS Keychain access and Local Network access with the actual distribution signature. Submit a signed archive with `xcrun notarytool` and staple the ticket to the signed bundle before packaging it. A DMG is an optional wrapper for the signed and stapled app. See [Microsoft's Mac Catalyst signing and distribution steps](https://learn.microsoft.com/dotnet/maui/mac-catalyst/deployment/publish-outside-app-store?view=net-maui-10.0).

### Debug on macOS

In VS Code with the .NET MAUI extension, open `src/MeuralManager.Maui` as the workspace, select `MeuralManager.Maui` as the startup project, pick your Mac as the debug target, and press F5 with the Debug configuration selected. The project provides a **MeuralManager (Mac Catalyst)** launch profile. Debug builds also enable WebView developer tools for inspecting the Razor UI. See [Microsoft's Mac Catalyst debugging walkthrough](https://learn.microsoft.com/dotnet/maui/get-started/first-app?pivots=devices-maccatalyst).

To launch the Debug build from a terminal on Apple Silicon:

```sh
dotnet run --project src/MeuralManager.Maui -c Debug -f net10.0-maccatalyst -r maccatalyst-arm64 --launch-profile "MeuralManager (Mac Catalyst)"
```

## Windows desktop

On a Windows development host with the matching Windows SDK, run `dotnet workload install maui-windows` and then `pwsh ./scripts/publish-windows.ps1 x64`. Extract `publish/windows-x64.zip` and run `MeuralManager.exe` from the extracted directory. The unpackaged build includes .NET and Windows App SDK files. Windows must have an appropriate Microsoft Edge WebView2 Runtime installed. The script accepts `arm64` for a Windows ARM64 build. MSIX is optional and requires packaging identity and a certificate trusted by the installation target. This repository ships the unpackaged workflow. See [Microsoft's unpackaged deployment steps](https://learn.microsoft.com/dotnet/maui/windows/deployment/publish-unpackaged-cli?view=net-maui-10.0).

The app currently targets desktop Mac Catalyst and WinUI. iOS and Android could reuse the shared Razor UI, but their local-network permissions, key storage, file exports, and UI need platform work and device validation.

## Self-contained web app

Run `scripts/publish-web.sh` from Bash on a development machine to produce the five supported runtime folders under `publish/`. To target one platform, pass a runtime identifier, for example `scripts/publish-web.sh linux-arm64`. Preserve the entire publish directory, including `wwwroot` and the bundled SQLite native library. Artifact archives from Actions preserve Unix executable permissions. A published directory can be run without installing .NET.

```sh
cd publish/web-osx-arm64
./start-web.sh --urls http://127.0.0.1:5080
```

For Windows, run `./start-web.ps1` or `./MeuralManager.Web.exe` in the extracted directory. Use Ctrl+C or the service manager's normal termination signal for graceful shutdown. Use a supported OS with its normal system libraries. For Linux that includes the distribution's .NET native dependencies, notably glibc, ICU, OpenSSL, and timezone data. These builds target glibc, so Alpine needs a separate musl build. Folder publishing keeps static web assets and SQLite's native library explicit. Single-file bundling would still need deployed assets or native extraction and offers little benefit here.

### Web configuration

The default URL is `http://127.0.0.1:5080`. Set `--urls`, `ASPNETCORE_URLS`, or Kestrel endpoints to change it. The host rejects nonlocal requests until HTTPS and LAN access are configured.

1. Copy [appsettings.Lan.example.json](../src/MeuralManager.Web/appsettings.Lan.example.json) to `appsettings.Production.json` in the publish folder. Configure the LAN hostname, port, and a certificate trusted by client devices. Use direct Kestrel HTTPS.
2. Set `Meural__AccessPassword` with a strong value of at least 16 characters and pass the certificate password via `Kestrel__Endpoints__Lan__Certificate__Password`. Keep these values in the service's private environment. The browser prompts for user `meural` and the operator password before showing the Meural sign-in.
3. If using Immich or Image Backup, list the exact allowed base URLs in `Meural:PhotoLibraryUrls`. The optional Homepage stats endpoint uses its separate per-account `X-API-Key` header over the same configured listener. Use the same host and port for Blazor and its WebSocket.
4. Run the web host under a dedicated OS account and restrict the port to the intended network. This configuration is for a household or another trusted operator.

The web host defaults to `<LocalApplicationData>/MeuralManager/Web`. Override the root with `Meural__DataRoot`. It contains protected account-session files, the ASP.NET Core protection key ring, and the local cache. Linux and macOS key files rely on restricted filesystem access. Back up the protection keys and cache together, and grant read/write access only to the service account. For an existing installation, point `CACHE_ROOT_PATH` and `DATA_PROTECTION_KEYS_PATH` at the previous cache and keys volumes. Ciphertexts in the old SQLite settings remain readable with the original protection keys. Sign in again in the browser to establish a server-side session. Old browser-only splitter dimensions reset on first use. Desktop keeps its own cache and credentials.

