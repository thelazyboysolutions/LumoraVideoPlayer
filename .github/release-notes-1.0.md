# Lumora Video Player 1.0 for Windows

**Lightweight, free, ad-free video player for Windows** - native WPF/.NET 7 desktop edition of Lumora Video Player, powered by LibVLC (VLC 3.x), with no ads, no account and no telemetry.

## Download

| Asset | Description |
| --- | --- |
| `LumoraVideoPlayer-Setup-v1.0-win-x64.exe` | **Recommended installer.** Self-contained 64-bit Windows setup (about 76 MB) for the current user. Installs to `%LocalAppData%\Programs\Lumora Video Player`, adds a Start Menu shortcut (optional desktop shortcut) and an uninstaller - no administrator prompt and no separate .NET install needed. |
| `LumoraVideoPlayer-Setup-v1.0-win-x64.exe.sha256` | SHA-256 checksum of the installer. |
| `LumoraVideoPlayer-v1.0-win-x64.exe` | Single-file portable app (about 116 MB). No installation - download and run it directly. On first launch it unpacks its bundled runtime and LibVLC to `%TEMP%\.net\` under the executable's name. |
| `LumoraVideoPlayer-v1.0-win-x64.exe.sha256` | SHA-256 checksum of the portable `.exe` file. |
| `LumoraVideoPlayer-v1.0-win-x64.zip` | Portable folder build (about 111 MB zipped, about 264 MB extracted). Extract the zip and run `LumoraVideoPlayer.exe`. |
| `LumoraVideoPlayer-v1.0-win-x64.zip.sha256` | SHA-256 checksum of the zip file. |

All downloads contain the same self-contained app with the .NET runtime and LibVLC bundled. Choose the installer if you want Lumora installed like a normal Windows app with Start Menu and uninstall support; choose the single-file `.exe` or portable zip to run it without installing.

## Requirements

- 64-bit Windows 10 (version 1809 or newer) or Windows 11.
- An internet connection for online streams (local playback works offline).

## Install and run

### Option 1: Windows installer (recommended)

1. Download `LumoraVideoPlayer-Setup-v1.0-win-x64.exe`.
2. (Optional) Verify the download in PowerShell and compare it with the `.sha256` file:
   `(Get-FileHash .\LumoraVideoPlayer-Setup-v1.0-win-x64.exe -Algorithm SHA256).Hash.ToLower()`
3. Run `LumoraVideoPlayer-Setup-v1.0-win-x64.exe` and follow the setup wizard.
4. Launch **Lumora Video Player** from the Start Menu (or the desktop shortcut if selected). The installer installs for the current user without an administrator prompt; no separate .NET install is needed.

To remove Lumora later, uninstall **Lumora Video Player** from Windows Settings > Apps (or Apps & Features). Your settings and resume history in `%LocalAppData%\LumoraVideoPlayer\` are kept.

If Windows shows a SmartScreen warning because the build is not code-signed, choose **More info -> Run anyway**.

### Option 2: single-file portable `.exe` (no installation)

1. Download `LumoraVideoPlayer-v1.0-win-x64.exe`.
2. (Optional) Verify the download:
   `(Get-FileHash .\LumoraVideoPlayer-v1.0-win-x64.exe -Algorithm SHA256).Hash.ToLower()`
3. Run `LumoraVideoPlayer-v1.0-win-x64.exe` (you can rename it to `LumoraVideoPlayer.exe`). The first launch takes a few extra seconds while it unpacks its runtime and LibVLC to `%TEMP%\.net\` under the executable's name (for example `%TEMP%\.net\LumoraVideoPlayer-v1.0-win-x64`).

### Option 3: portable zip

1. (Optional) Verify the zip:
   `(Get-FileHash .\LumoraVideoPlayer-v1.0-win-x64.zip -Algorithm SHA256).Hash.ToLower()`
2. Extract the zip to any folder.
3. Run `LumoraVideoPlayer.exe`.

You can also pass files, folders or stream URLs as arguments, for example:

```powershell
.\LumoraVideoPlayer.exe "D:\Movies"
.\LumoraVideoPlayer.exe "D:\Movies\Sintel.mp4" "https://example.com/video.mp4"
```

## Highlights

- **Lightweight and private:** native WPF UI with no Electron/web wrapper, no ads, no account, no analytics or telemetry SDKs and no background services. Windows installer (per-user, Start Menu shortcut, clean uninstaller) plus portable single-file `.exe` and zip options.
- Library scanning with cached thumbnails, duration/size metadata, search, recent-video resume, playback queues and optional auto-play next.
- LibVLC playback with playback speed, audio and subtitle tracks, external subtitle files, scale modes (Fit / Fill / Zoom / Crop), volume/mute memory and resume positions.
- Borderless title bars on every window, fullscreen, always-on-top mini player, Auto PIP on Close, auto-play next and independent player windows.
- Maximizing never covers the taskbar; per-monitor DPI and working-area aware placement on small or scaled displays.
- Dark and light themes, keyboard shortcuts, mouse/touchpad gestures and UI Automation names.
- Text inputs in the Open URL dialog and Search show typed text correctly in both dark and light themes.

## Notes

- DRM-protected streaming services (Netflix, Prime Video, Disney+, Hulu, Max and similar) are not supported because VLC/LibVLC cannot decrypt them. Links to these services are rejected with a clear explanation in the app instead of spinning at 0:00; use their official app or browser.
- YouTube watch, Shorts and live links are web pages, not direct streams, and are rejected with a clear explanation for the same reason; use YouTube's app or browser. Direct `.mp4`/`.m3u8`/RTSP/RTMP URLs still play normally.
- Settings, resume positions and cached thumbnails are stored in `%LocalAppData%\LumoraVideoPlayer\`.
- Full documentation: see `windows/README.md` in the repository.
