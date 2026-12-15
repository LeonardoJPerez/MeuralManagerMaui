# Meural Manager

Meural Manager helps you organize the pictures and playlists in your Meural account and manage your Canvas frames. Sign in with your Meural account to get started.

## Desktop apps

### macOS

Extract the download and open `MeuralManager.app`. If macOS asks, allow Meural Manager to access your local network so it can contact Canvas frames. Move the app to Applications if you want it there.

### Windows

Extract the download and run `MeuralManager.exe`. Windows needs the Microsoft Edge WebView2 Runtime. Most Windows 11 installations already include it; install the runtime from Microsoft if Windows prompts you.

## Web app

Extract the package and start the server from its folder:

```sh
./start-web.sh --urls http://127.0.0.1:5080
```

On Windows, run `start-web.ps1 --urls http://127.0.0.1:5080` in PowerShell. Then open [http://127.0.0.1:5080](http://127.0.0.1:5080) in a browser. Stop the server with Ctrl+C. The package includes the .NET runtime.

The web server listens on this computer only by default. Use HTTPS, an operator password, and a trusted network configuration before enabling access from other devices.

## What you can do

- Create and manage playlists; add, remove, rename, and crop images.
- Browse all pictures, orphan uploads, and playlists not installed on a frame.
- Use the Canvas controls to change the current picture, power, and loaded playlist.
- Browse optional Immich or MeuralImageBackup photo libraries and upload pictures.
- Get image title suggestions using Claude, ChatGPT, or Ollama. Ollama model names can be loaded from its configured server in Settings; choose a vision-capable model.

Canvas controls contact the frame over your local network. Link frames to your Meural account or enter a frame's local IP in **Settings → Local frame addresses**. The computer running the desktop app, or the machine hosting the web app, must be able to reach that IP.

## Local data

Desktop and web installations keep separate caches and settings on the machine running each app. On macOS, select **Remember email and password in macOS Keychain** on the sign-in screen to save the Meural login securely and refill it next time. Sign in with the option unchecked to remove a previously saved login. The signed-in session token is also stored securely. Windows uses operating system secure storage. The web app does not save the Meural password; its sessions are held by the server and represented in the browser by a protected session cookie.

## License and trademarks

This application is provided under the MIT License; see `LICENSE`. Meural is a trademark of its owner. Meural Manager is an unofficial application and is not affiliated with or endorsed by Netgear or Meural.
