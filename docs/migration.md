# Standalone migration

## Upstream and baseline

The fork's tracked starting tree and [upstream HEAD](https://github.com/geeForceOne/MeuralManager/commit/ccc88a17a32cd7505da9acb1e3b07ee0e88629a8) resolved to commit `ccc88a17a32cd7505da9acb1e3b07ee0e88629a8` (1.17.0). The workspace also contained an untracked `MeuralManager/` MAUI template with Counter and Weather samples. It was left in place. The production MAUI host under `src/` uses its desktop bootstrap pattern and the migrated Meural screens.

The upstream app already used C#, ASP.NET Core Blazor Interactive Server, Razor, CSS and JavaScript. Its core library handled Meural and Immich HTTP calls, authentication, filesystem access, and a SQLite account cache. Its single Docker service supplied Kestrel's runtime environment, port mapping, and volumes for cache and Data Protection keys. The original source also ran directly with .NET. Before migration, the 85 tests passed on Apple Silicon and the original process served an HTTP response on localhost. The baseline did not exercise an actual Meural account.

## Architecture and dependencies

| Area | Implementation |
| --- | --- |
| Core | Models, target and upload validation, host contracts, and the existing portable Meural protocol and data code |
| Infrastructure | Shared session coordination, image-cache workers, photo-library policy and clients, ZIP lifecycle, and per-host service registration |
| Shared Razor library | Upstream pages, layout, responsive CSS, JavaScript Canvas cropper, preview and upload workflows, and host integration components |
| MAUI | Mac Catalyst or WinUI with a BlazorWebView. Direct .NET networking and OS-protected desktop storage. Binary image previews cross the WebView as streams and are released when their components unmount |
| Web | Kestrel and Interactive Server. Browser-visible media is served by account-authorized endpoints. Media URLs carry item identifiers or scoped photo proxy identifiers, while upstream credentials and signed CDN URLs stay server-side |

Docker and the ASP.NET runtime image were packaging conveniences, so both hosts now run directly. SQLite remains embedded because cache scans, playlist and item membership, and per-account settings already use its relational schema and transactional writes. A JSON-only replacement would lose a tested migration path. System.Text.Json handles REST payloads and persisted frame overrides. Markdig renders the existing changelog. The Anthropic SDK remains for optional Claude naming, and OpenAI naming uses HttpClient. The browser/WebView provides image decode and crop through its built-in Canvas API. No Node.js, Python, external database, or child backend process is required by either host. The Meural, Netgear, and CDN endpoints are inherent to Meural cloud account operations. Immich, MeuralImageBackup, Anthropic and OpenAI remain optional.

The source is MIT licensed. The desktop and web packages include the license notice and a separate end-user README. The pinned MAUI, BlazorWebView, Microsoft.Data.Sqlite and Anthropic packages declare MIT. Markdig declares BSD-2-Clause. Preserve dependency notices when distributing binaries, including the notices that accompany the .NET and Windows App SDK runtimes. Windows uses WebView2 and macOS uses the system WebKit. Consult the [upstream repository](https://github.com/geeForceOne/MeuralManager) and [LICENSE](../LICENSE).

## Meural network behavior

The cloud account scan retrieves registered frame IDs, aliases, and the last `localIp` reported by each frame. Cloud discovery therefore needs a Meural sign-in and current service connectivity. Local status and remote control reuse the unauthenticated Canvas HTTP API at port 80 with fixed `/remote/` routes for sleep status, current gallery, key navigation, suspend, resume, and gallery selection. Calls time out after six seconds, close connections, and recover on the next status poll. They accept private IPv4 literals and disallow redirects and proxies. The same form tests an address and supports a saved override or IP-only registration. It does not pair or modify firmware.

Upstream contains no UDP broadcast, multicast, SSDP, Bonjour, or mDNS discovery. The reference local integration implements the Canvas HTTP protocol; the investigation did not establish a first-party Canvas discovery service type or broadcast format. Discovery therefore retains the cloud roster and uses manual IP entry when that information is missing or stale. LAN-only autodiscovery remains open pending a verifiable firmware protocol. See the [reference Home Assistant integration](https://github.com/GuySie/ha-meural).

Configurable photo-source connections disable redirects and proxy traversal and connect to vetted IPv4 addresses. LAN web mode also requires exact operator-approved photo-source URLs. Signed cloud image downloads use direct HTTPS to public IPv4 endpoints. Uploads are limited to 25 MB and checked for supported raster signatures before Meural receives multipart data. Cloud access tokens and optional integration keys are not returned from saved settings to browser forms.

## Feature parity

“Shared” means the same implementation is used in both hosts. Account workflows require live service verification where indicated in the validation section.

| Workflow | Original 1.17.0 | MAUI desktop | Standalone web |
| --- | --- | --- | --- |
| Netgear login, verification challenge, session restore | Yes | Shared flow, OS credential storage | Shared flow, protected server-side session |
| Registered-frame discovery and local HTTP controls | Account scan, status and toolbar | Shared, plus manual IP | Shared, plus manual IP |
| Device configuration | Frame orientation, toolbar and loaded playlists | Shared, plus saved overrides and local-only entries | Shared, plus saved overrides and local-only entries |
| LAN broadcast and Bonjour discovery | Absent | Pending verified firmware protocol | Pending verified firmware protocol |
| Upload browser | Search, sort, rename, delete, playlist references | Shared | Shared |
| Playlists | Create, rename, delete, add items, install/remove on frames | Shared | Shared |
| Upload, 16:9/9:16 crop and revert | File picker, Canvas, backup of original, Meural upload | Shared | Shared |
| Orphan and unused-playlist cleanup, ZIP backup | Yes | Shared, export to Downloads | Shared, authenticated HTTP download |
| Immich | Albums, people, dates, search, basket, comparison, upload | Shared | Shared |
| MeuralImageBackup | Gallery/date filtering, search, basket and restore as playlist | Shared | Shared |
| AI naming and timeout recovery | Optional Claude or OpenAI, guarded mutation retries | Shared | Shared |
| Region, time zone, theme and pane widths | Yes | Shared, per-host preferences | Shared, with browser-specific pane widths |
| Homepage custom widget | Token-protected HTTP endpoint | Available from the independent web host | Retained |

## Validation and remaining work

- Original suite passed 85 tests. The migrated suite passed 102 tests including shared Razor rendering, mock account discovery and multipart upload, mock Canvas status and command paths, network-target policy, backup authorization, and database reopening.
- Self-contained web publishes completed for macOS ARM64 and x64, Linux ARM64 and x64, and Windows x64. The macOS ARM64 published executable ran with `DOTNET_ROOT` set to a nonexistent directory. Its shared sign-in rendered in Firefox. The HTTP checks exercised localhost startup, fingerprinted assets, cross-site and nonlocal blocking, anonymous media rejection, HTTPS operator authentication, and graceful shutdown and restart while retaining the Data Protection keys.
- Apple Silicon, Intel and universal MAUI release ZIPs were produced locally. Bundle signatures and architecture slices were verified. The Apple Silicon app process launched. The process remained running after the web host shut down and had no TCP listener. The desktop login window was not independently confirmed by the accessibility inspection. Physical Canvas hardware and a Meural test account were unavailable. Authenticated Meural sessions, real uploads, firmware-specific behavior, and optional remote services remain unverified.
- The attempted WinUI build on the Apple Silicon workstation could not restore Windows-target assets. A Windows build script is provided for use on a Windows host. Windows desktop build and startup remain unverified. Intel execution, notarized public distribution, and DMG/MSIX packaging remain outside the verified release.
- The format decisions are to retain `.slnx` and one test project, use an unpackaged Windows release, distribute directory-based web outputs, and expose the Homepage widget only from the web process. The former Docker deployment files and workflow were removed. No artifacts were externally released.
