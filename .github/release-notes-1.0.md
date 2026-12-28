# Lumora Video Player 1.0 for Windows

**Lightweight, free, ad-free video player for Windows** - native WPF/.NET 7 desktop edition of Lumora Video Player, powered by LibVLC (VLC 3.x), with no ads, no account and no telemetry.

## Download

| Asset | Description |
| --- | --- |
| `LumoraVideoPlayer-v1.0-win-x64.zip` | Self-contained 64-bit Windows build. The .NET runtime and LibVLC are bundled; no separate installs are required. |
| `LumoraVideoPlayer-v1.0-win-x64.zip.sha256` | SHA-256 checksum of the zip file. |

## Requirements

- 64-bit Windows 10 (version 1809 or newer) or Windows 11.
- An internet connection for online streams (local playback works offline).

## Run

1. (Optional) Verify the download in PowerShell:
   `(Get-FileHash .\LumoraVideoPlayer-v1.0-win-x64.zip -Algorithm SHA256).Hash.ToLower()`
   and compare it with the hash in the `.sha256` file.
2. Extract the zip to any folder.
3. Run `LumoraVideoPlayer.exe`.

You can also pass files, folders or stream URLs as arguments, for example:

```powershell
.\LumoraVideoPlayer.exe "D:\Movies"
.\LumoraVideoPlayer.exe "D:\Movies\Sintel.mp4" "https://example.com/video.mp4"
```

## Highlights

- **Lightweight and private:** native WPF UI with no Electron/web wrapper, no ads, no account, no analytics or telemetry SDKs and no background services. Self-contained download - no installer needed.
- Library scanning with cached thumbnails, duration/size metadata, search, recent-video resume, playback queues and optional auto-play next.
- LibVLC playback with playback speed, audio and subtitle tracks, external subtitle files, scale modes (Fit / Fill / Zoom / Crop), volume/mute memory and resume positions.
- Borderless title bars on every window, fullscreen, always-on-top mini player, Auto PIP on Close, auto-play next and independent player windows.
- Maximizing never covers the taskbar; per-monitor DPI and working-area aware placement on small or scaled displays.
- Dark and light themes, keyboard shortcuts, mouse/touchpad gestures and UI Automation names.

## Notes

- DRM-protected streaming services (Netflix, Prime Video, etc.) are not supported because VLC/LibVLC cannot decrypt them.
- Settings, resume positions and cached thumbnails are stored in `%LocalAppData%\LumoraVideoPlayer\`.
- Full documentation: see `windows/README.md` in the repository.
