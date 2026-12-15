# Meural Manager

MeuralManager manages Meural Canvas uploads, playlists, and frames. The MAUI desktop app is
available for macOS and Windows. The standalone web app runs on macOS, Linux, and Windows.
Both use your Meural account for cloud features and connect to Canvas frames directly from
the computer running the application.

## Run the app

### macOS desktop

Download and extract the Apple Silicon (`arm64`) package, then open `MeuralManager.app`.
To build and run it from a Mac, install the .NET 10 SDK, Xcode, and the Mac Catalyst
workload, then run these commands from the repository root:

```sh
dotnet workload install maui-maccatalyst
scripts/publish-macos.sh arm64
open publish/macos-arm64/MeuralManager.app
```

For development/debugging in VS Code, open the MAUI project, select the **MeuralManager
(Mac Catalyst)** launch profile and press F5. Or run:

```sh
dotnet run --project src/MeuralManager.Maui -c Debug -f net10.0-maccatalyst -r maccatalyst-arm64 --launch-profile "MeuralManager (Mac Catalyst)"
```

The publish script also accepts `x64` for Intel Macs and `universal` for a combined app
where the installed Xcode and workload support both architectures. Local builds use ad hoc
signing. See [macOS installation and distribution](docs/distribution.md#macos-desktop) for
public distribution and signing details. Grant Local Network access if macOS prompts when
you use the Canvas controls.

### Windows desktop

Extract the Windows desktop package and run `MeuralManager.exe`. Windows needs the Microsoft
Edge WebView2 Runtime. To build on Windows, install the .NET 10 SDK and MAUI Windows
workload, then run `pwsh ./scripts/publish-windows.ps1 x64` from the repository root. The
script also accepts `arm64` for Windows ARM devices. See [Windows desktop installation](docs/distribution.md#windows-desktop).

### Web app on macOS, Linux, or Windows

The web package includes .NET. Extract the archive for your operating system and start it
from the extracted directory:

```sh
./start-web.sh --urls http://127.0.0.1:5080
```

On Windows, run `start-web.ps1 --urls http://127.0.0.1:5080` in PowerShell, or launch
`MeuralManager.Web.exe` directly. Then open
[http://127.0.0.1:5080](http://127.0.0.1:5080). The web app defaults to localhost. To build
all currently packaged web targets (macOS ARM64/x64, Linux ARM64/x64, and Windows x64),
run `scripts/publish-web.sh` on a machine with the .NET 10 SDK. To build one target, pass
its runtime identifier, such as `scripts/publish-web.sh linux-arm64`. See
[web configuration and distribution](docs/distribution.md#self-contained-web-app) before
enabling access from other computers.

iOS and Android MAUI targets are not currently available; the supported mobile option is
the responsive web app in a mobile browser.

This is an unofficial tool, not affiliated with or endorsed by Netgear or Meural. "Meural" and the
Meural logo are trademarks of their owner.

![Dashboard](docs/images/mm-dashboard.png)

## Playlists

The main page: a three-pane browser (playlist list, item grid, preview) for full playlist
management.

![Playlists](docs/images/mm-playlist.png)

- Create, rename, and delete playlists; install one onto a Canvas frame, or remove one from a frame
- Add existing uploads or new local images to a playlist, or remove images from one
- Crop an image to 16:9 or 9:16 non-destructively — a Revert to original button restores it later.
  Set each frame's orientation in Settings and the crop tool opens on the right format for the
  frames a playlist is installed on
- Get an AI-suggested name for an image (Claude or ChatGPT)
- Configure Ollama as another AI naming provider in Settings, load the models available on its local/private server, and select a vision-capable model (no cloud API key needed)
- Select multiple images and download them as a ZIP
- Pane sizes are remembered across visits

## All Pictures

Every uploaded image in the account, searchable and sortable, with which playlist(s) it's in —
rename or delete from here too.

## Orphan Uploads

Uploaded images no longer referenced by any playlist (Meural doesn't clean these up when you
delete a playlist that contained them) — back them up as a ZIP, then delete them.

## Unused Playlists

Playlists that exist in the account but aren't loaded on any Canvas frame — same backup-then-
delete flow.

## Frame Remote Control

A toolbar at the bottom of the app for controlling a Canvas frame directly: next/previous image,
power on/off, switching its loaded playlist, and a thumbnail of what's currently showing. Add
another frame (or a second set of controls for the same one) with the `+` button; each has its
own frame picker. Turn it off in Settings if it doesn't apply to you.

Unlike the rest of the app, this talks directly to the frame over your local network instead of
through Meural's cloud, so it needs:

- Scan your Meural account from the Dashboard to find linked frames and their last reported
  local addresses. Under **Settings → Local frame addresses**, override a stale address or
  add a frame manually by private IPv4 address. An IP-only frame supports local status,
  power, and picture navigation. Cloud playlist operations use a linked Meural frame.
- The desktop or web host must be able to route to the frame. On macOS, grant local network
  access if prompted.

## Immich (optional)

If you run [Immich](https://immich.app) for your photos, this app can browse it (by date, album,
or person) and upload photos straight into a Meural playlist. It's off by default — turn it on in
Settings, then enter your server URL and an API key.

Photos you pick go into an upload basket next to a preview pane. Rename them there (AI suggestions
included), see what's already in the target playlist, and crop on upload.

Can't decide between two similar shots? "Compare" pins one photo and shows every photo you click
next beside it (or in the same spot, to flip back and forth), then keeps the one you pick.

## Image Backup (optional)

If you run [MeuralImageBackup](https://github.com/geeForceOne/MeuralImageBackup), which keeps a
copy of every image your frames show, this app can browse that backup (by date or gallery) and
send images back to Meural, with the same basket, preview and upload as Immich. An open gallery
also has **Restore as playlist**, which recreates the whole gallery as a Meural playlist in one
click. It's off by default — turn it on in Settings, then enter the backup's URL and the token
from its Settings page.

## Smarter timeout handling

Meural often makes a change but answers slowly, so a plain timeout would report a failure for
something that actually worked. The app checks on Meural while it waits, and only reports a
failure once Meural confirms the change didn't happen. Uploads get two minutes instead of 30
seconds.

## Dates and times

Pick a region format and time zone in Settings. Every date and time in the app follows them:
upload dates, the last scan, the Activity Log and photo dates. The first guess comes from your
browser.

## Web stats API

A small API that returns your playlist count, image count and last scan time, for dashboards like
[Homepage](https://gethomepage.dev). Create a token in Settings.

```powershell
Invoke-RestMethod http://127.0.0.1:5080/api/homepage/stats -Headers @{ 'X-API-Key' = '<token>' }
```

## Local data and web access

The desktop and web apps keep separate local storage. Both retain the upstream per-account
SQLite cache, configuration, and crop originals. The desktop uses OS secure storage for
remembered sessions and the credential-encryption key. The web server stores protected
sessions on disk and gives the browser an opaque HttpOnly cookie. Existing web users sign
in again on their first visit after migration.

The web host defaults to localhost. To share it on a trusted LAN, configure Kestrel HTTPS,
enable LAN access, and set an operator password. The server still requires Meural sign-in
for account workflows. See [web configuration](docs/distribution.md#web-configuration) for
the exact settings, data locations, and migration instructions.

## Development

```sh
dotnet build MeuralManager.slnx
dotnet test MeuralManager.slnx
dotnet run --project src/MeuralManager.Web --no-launch-profile
scripts/publish-macos.sh arm64
scripts/publish-web.sh
```

The main solution builds the portable libraries, web host, and tests. The MAUI project
builds separately with platform workloads. See [architecture, parity, dependencies, and
validation](docs/migration.md) and [build and distribution](docs/distribution.md).

## License

Released under the [MIT License](LICENSE).
