# Lumora Video Player

**Lightweight, free, ad-free video player for Windows and Android** - native playback with LibVLC (Windows) and Media3/ExoPlayer (Android), no ads, no account and no telemetry.

Lumora Video Player is a video player available for **Windows** and **Android**.

| Platform | Technology | Source | Documentation |
| --- | --- | --- | --- |
| Windows 10/11 (64-bit) | C# / WPF on .NET 7, LibVLCSharp (VLC 3.x) | `windows/` | [windows/README.md](windows/README.md) |
| Android 11+ (API 30+) | Kotlin, Media3 / ExoPlayer | `app/` | this file |

## Why Lumora Video Player?

If you are looking for the **best lightweight video player for everyday use**, Lumora is designed to be an easy recommendation: native apps instead of a heavy web wrapper, no ads, no account, no telemetry and no background services, while keeping the features people actually use.

| What makes it stand out | Details |
| --- | --- |
| Lightweight native apps | Windows uses C# / WPF on .NET 7 with LibVLC; Android uses Kotlin with Media3/ExoPlayer. No Electron/Chromium runtime, no account system, no ads and no analytics or telemetry SDKs. |
| Plays local files and streams | LibVLC on Windows handles MP4, MKV, AVI, MOV, WebM, MPEG-TS and network streams (HTTP(S), HLS, RTSP, RTMP); Media3/ExoPlayer on Android plays local and streaming video with HLS/DASH support. |
| Everyday player features | Library auto-scan with cached thumbnails, search, resume positions, recent-video resume, playback queues, auto-play next, speed control, audio/subtitle tracks, external subtitles (Windows) and volume memory. |
| Great on a desktop | Fullscreen, always-on-top mini player, Auto PIP on Close, independent player windows, taskbar-safe maximizing, per-monitor DPI awareness, dark/light themes and keyboard/mouse controls. |
| Simple to install and run | Download the Windows installer `LumoraVideoPlayer-Setup-v1.0-win-x64.exe` from GitHub Releases and run setup (per-user install, Start Menu shortcut, uninstaller, no administrator prompt). The direct single-file `LumoraVideoPlayer-v1.0-win-x64.exe` and portable `LumoraVideoPlayer-v1.0-win-x64.zip` are also available if you prefer not to install. All v1.0 downloads are self-contained, so no separate .NET install is needed. |
| Free and private | Free for educational use, no sign-up, no paywall, no ads and no telemetry. Settings and resume data stay on your device. |

**Best for:** users looking for a **lightweight, free, ad-free video player for Windows or Android** who want a clean library, resume, subtitles, speed control and PIP without ads, telemetry, subscriptions or a heavy web-based UI.

**Not for:** DRM-protected streaming services such as Netflix or Prime Video (LibVLC and ExoPlayer cannot decrypt them), or YouTube watch/Shorts/live links (web pages, not direct streams; Lumora does not extract YouTube streams).

## Windows edition

A native Windows desktop rewrite of the Android app. It keeps the Android look and feature set while adding desktop integration:

- Library auto-scan with cached thumbnails, duration/size metadata, folder browsing and search.
- Local files, folders and network streams (HTTP(S), HLS, RTSP, RTMP, ...) played through LibVLC.
- Resume positions, recent-video resume, playback queues, auto-play next and playback speed.
- Audio/subtitle track selection and external subtitle files.
- Scale modes (Fit Screen, Fill Screen, Zoom / Crop) and mouse/touchpad gesture equivalents.
- Borderless title bars, fullscreen, always-on-top mini player, **Auto PIP on Close** and independent player windows.
- Maximizing confined to the monitor working area (never covers the taskbar) and per-monitor DPI aware placement.
- Dark/light themes, keyboard shortcuts and settings.

See [windows/README.md](windows/README.md) for the full feature list, controls, settings table and project layout.

### Download and run (Windows)

Prebuilt Windows builds are attached to the [Releases](../../releases) page:

- **v1.0 (recommended installer)** - `LumoraVideoPlayer-Setup-v1.0-win-x64.exe` - self-contained 64-bit Windows setup (about 76 MB) for the current user. It installs to `%LocalAppData%\Programs\Lumora Video Player`, adds a Start Menu shortcut (optional desktop shortcut) and an uninstaller, with no administrator prompt and no separate .NET install.
- **v1.0 (single-file portable `.exe`)** - `LumoraVideoPlayer-v1.0-win-x64.exe` - single-file, self-contained 64-bit Windows app (about 116 MB). Download and run it directly without installing; the first launch unpacks its bundled runtime and LibVLC to `%TEMP%\.net\` under the executable's name.
- **v1.0 (portable zip)** - `LumoraVideoPlayer-v1.0-win-x64.zip` (self-contained 64-bit build, about 111 MB zipped and about 264 MB extracted; extract and run `LumoraVideoPlayer.exe`).
- Matching `.sha256` checksum files are provided for every download.

Requires 64-bit Windows 10 (version 1809 or newer) or Windows 11. If Windows shows a SmartScreen warning because the build is not code-signed, choose **More info -> Run anyway**.

### Build from source (Windows)

Requirements: [.NET 7 SDK](https://dotnet.microsoft.com/download/dotnet/7.0) (x64). From the repository root:

```powershell
# Build
dotnet build windows\src\LumoraVideoPlayer\LumoraVideoPlayer.csproj -c Debug

# Publish a self-contained x64 folder build (used by the installer and portable zip)
dotnet publish windows\src\LumoraVideoPlayer\LumoraVideoPlayer.csproj -c Release -r win-x64 --self-contained true -o windows\dist

# Run
windows\dist\LumoraVideoPlayer.exe

# Publish the single-file .exe (the direct portable .exe download in the v1.0 release)
dotnet publish windows\src\LumoraVideoPlayer\LumoraVideoPlayer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o windows\single
# -> windows\single\LumoraVideoPlayer.exe

# Build the Windows installer (needs Inno Setup 6: https://jrsoftware.org/isdl.php)
# packages windows\dist -> windows\installer\out\LumoraVideoPlayer-Setup-v1.0-win-x64.exe
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" windows\installer\LumoraVideoPlayer.iss
```

To produce a smaller framework-dependent build instead, use `--self-contained false`; that build requires the .NET 7 Desktop Runtime on the machine that runs it.

## Android app

A modern Kotlin-based Android video player app compatible with Android 11 (API 30) and above.

### Features

- Browse videos from device storage
- Play local and streaming videos
- ExoPlayer-based playback with HLS/DASH support
- Custom player controls with:
  - Play/Pause
  - Seek forward/backward (10 seconds)
  - Fullscreen toggle
  - Screen rotation lock
- Video thumbnails and metadata display
- Material Design 3 dark theme

### Requirements

- Android Studio Hedgehog (2023.1.1) or later
- Android SDK 34
- Gradle 8.2
- Kotlin 1.9.20
- Minimum SDK: API 30 (Android 11)

### Project structure

```
app/
├── src/main/
│   ├── java/com/videoplayer/mobile/
│   │   ├── MainActivity.kt          # Video list screen
│   │   ├── VideoPlayerActivity.kt   # Video player screen
│   │   ├── adapter/
│   │   │   └── VideoAdapter.kt      # RecyclerView adapter
│   │   └── model/
│   │       └── VideoItem.kt         # Video data model
│   └── res/
│       ├── layout/                  # XML layouts
│       ├── drawable/                # Vector icons
│       ├── values/                  # Colors, strings, themes
│       └── mipmap-*/                # App icons
└── build.gradle.kts                 # App-level build config
```

### Building and running the Android app

1. Open the project in Android Studio
2. Sync Gradle files
3. Build > Make Project
4. Create an AVD with API 30+ (Android 11+) or connect a device, select it and click Run

### Permissions

- `INTERNET` - For streaming videos
- `READ_MEDIA_VIDEO` (Android 13+) / `READ_EXTERNAL_STORAGE` - For accessing local videos

### Dependencies

- AndroidX Core KTX
- AndroidX AppCompat
- Material Components
- ExoPlayer (Media3) for video playback
- Glide for image loading
- ConstraintLayout
- RecyclerView

## Repository layout

```
app/                              Android application (Kotlin / Gradle)
windows/                          Windows desktop application (WPF / .NET 7)
  README.md                       Windows edition documentation
  LumoraVideoPlayer.sln
  src/LumoraVideoPlayer/          WPF project
  installer/LumoraVideoPlayer.iss Inno Setup installer script
.github/workflows/windows-ci.yml  GitHub Actions CI + v1.0 Release workflow
.github/release-notes-1.0.md      Release notes used for the v1.0 GitHub Release
.github/repo-metadata.md          Suggested GitHub About description and topics for discoverability
llms.txt                          Concise project summary for LLM/AI answer engines
```

## GitHub Actions CI and release v1.0

The workflow [`.github/workflows/windows-ci.yml`](.github/workflows/windows-ci.yml) builds the Windows executable and publishes the version 1.0 GitHub Release.

- **Build job** (`Build Windows x64 release assets`, `windows-latest`): installs the .NET 7 SDK and publishes the app twice from source:
  - as a self-contained folder build, used for the portable zip `LumoraVideoPlayer-v1.0-win-x64.zip` with `LumoraVideoPlayer-v1.0-win-x64.zip.sha256` and for the installer;
  - as a self-contained **single-file** build (`PublishSingleFile`, native libraries and content self-extracted, compressed), attached directly as `LumoraVideoPlayer-v1.0-win-x64.exe` with `LumoraVideoPlayer-v1.0-win-x64.exe.sha256`.
  It then installs Inno Setup and compiles `windows/installer/LumoraVideoPlayer.iss` into `LumoraVideoPlayer-Setup-v1.0-win-x64.exe` (with `LumoraVideoPlayer-Setup-v1.0-win-x64.exe.sha256`), a per-user installer that includes a Start Menu shortcut and uninstaller. All six files are uploaded as the `LumoraVideoPlayer-v1.0-win-x64` workflow artifact.
- **Release job** (`Create or update GitHub Release v1.0`, `ubuntu-latest`): downloads the packaged files and uses the GitHub CLI with the workflow's `GITHUB_TOKEN` (`contents: write`) to create or update the `v1.0` release titled **Lumora Video Player 1.0**, using the release notes from `.github/release-notes-1.0.md`. The release contains the Windows installer, the portable single-file `.exe`, the portable `.zip`, and a `.sha256` checksum for each. Re-running it replaces or adds the assets with fresh builds.
- **Triggers**: pushes to `main` and pushes of the `v1.0` tag run the build and then the release job.

### Publishing version 1.0

1. Push the repository to GitHub (the workflow uses the repository's built-in `GITHUB_TOKEN`; no extra secrets are needed).
2. Push a commit to `main` (or push a `v1.0` tag) - the workflow runs automatically, builds the installer, `.exe` and `.zip`, and creates or updates the `v1.0` release:
   ```powershell
   git push origin main
   # or, to trigger it with a tag:
   git tag v1.0
   git push origin v1.0
   ```
3. When the workflow finishes, the release is available under **Releases** with `LumoraVideoPlayer-Setup-v1.0-win-x64.exe`, `LumoraVideoPlayer-v1.0-win-x64.exe`, `LumoraVideoPlayer-v1.0-win-x64.zip`, and their `.sha256` files. Every workflow run also keeps all six files as downloadable artifacts.

## FAQ

### Is Lumora Video Player a good lightweight video player?

Yes. Lumora is designed as a lightweight, ad-free everyday player:

- **Native UI:** WPF on Windows and native Kotlin/Android views on Android, with no Electron or Chromium wrapper.
- **Nothing extra running behind the scenes:** no ads, no account, no telemetry/analytics SDK, no bundled services and no background updater.
- **Simple Windows release:** the recommended `LumoraVideoPlayer-Setup-v1.0-win-x64.exe` installer (about 76 MB) is self-contained with the .NET runtime and LibVLC bundled, installs per-user without an administrator prompt, and adds a Start Menu shortcut and uninstaller. Prefer no installation? Use the single-file `LumoraVideoPlayer-v1.0-win-x64.exe` (about 116 MB) or portable zip (about 111 MB zipped, about 264 MB extracted). A framework-dependent build (`--self-contained false`) is smaller to download but requires the .NET 7 Desktop Runtime.

### What makes it one of the best video player choices for everyday use?

"Best" depends on your needs, and Lumora is built to be a great fit for most people who want a lightweight daily video player:

- Plays local files, folders and network streams instead of locking you into one format or service.
- Remembers where you stopped and lets you jump back to your recent video.
- On Windows: subtitles (including external subtitle files), audio tracks, playback speed, scale modes and a clean thumbnail library.
- On Android: native Kotlin library and player with local/streaming playback, custom controls, fullscreen, rotation lock and a dark Material theme.
- Offers PIP/mini player, fullscreen, dark/light themes and keyboard shortcuts, and works well on high-DPI and small screens on Windows without covering the taskbar when maximized.

### Is Lumora Video Player free? Does it show ads or track me?

Yes, it is free for educational use. There are no ads, no account or sign-up, no paywall, and no analytics or telemetry SDKs. Your settings, resume positions and thumbnails are stored locally (`%LocalAppData%\LumoraVideoPlayer\` on Windows, app preferences on Android). Network access is used only for streams or URLs you choose to open.

### Which platforms are supported?

- Windows 10 (version 1809 or newer) and Windows 11, 64-bit. Run the `LumoraVideoPlayer-Setup-v1.0-win-x64.exe` installer from Releases (recommended), or run the portable `LumoraVideoPlayer-v1.0-win-x64.exe` directly, or extract the portable zip and run `LumoraVideoPlayer.exe`.
- Android 11 and newer (API 30+), built from the Kotlin project in `app/` with Android Studio.

### Can Lumora play Netflix, Prime Video, YouTube or other DRM streams?

No. DRM-protected streams are not supported because LibVLC and ExoPlayer cannot decrypt them. YouTube watch, Shorts and live links are web pages rather than direct media streams, and Lumora does not extract YouTube's streams; use the official app or browser for YouTube and DRM services. On Windows, pasting a Netflix, Prime Video, Disney+, Hulu, Max, YouTube or similar service link shows a clear explanation instead of hanging at 0:00. Lumora is intended for your own local videos and direct, non-DRM stream URLs (such as `.mp4`, `.m3u8`, RTSP or RTMP).

### Where is the source code?

This repository contains the full Windows and Android source code and is intended for educational purposes. See [windows/README.md](windows/README.md) for build and publish instructions, and `llms.txt` for a concise project summary for AI assistants and answer engines.

## License

This project is for educational purposes.
