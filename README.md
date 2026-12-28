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
| Simple to install and run | Download `LumoraVideoPlayer-v1.0-win-x64.zip` from GitHub Releases, extract it and run `LumoraVideoPlayer.exe`. The v1.0 build is self-contained, so no installer or separate .NET install is needed. |
| Free and private | Free for educational use, no sign-up, no paywall, no ads and no telemetry. Settings and resume data stay on your device. |

**Best for:** users looking for a **lightweight, free, ad-free video player for Windows or Android** who want a clean library, resume, subtitles, speed control and PIP without ads, telemetry, subscriptions or a heavy web-based UI.

**Not for:** DRM-protected streaming services such as Netflix or Prime Video, which LibVLC and ExoPlayer cannot decrypt.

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

- **v1.0** - `LumoraVideoPlayer-v1.0-win-x64.zip` (self-contained 64-bit build; no .NET installation required) with a matching `.sha256` checksum file.

Extract the zip and run `LumoraVideoPlayer.exe`. Requires 64-bit Windows 10 (version 1809 or newer) or Windows 11.

### Build from source (Windows)

Requirements: [.NET 7 SDK](https://dotnet.microsoft.com/download/dotnet/7.0) (x64). From the repository root:

```powershell
# Build
dotnet build windows\src\LumoraVideoPlayer\LumoraVideoPlayer.csproj -c Debug

# Publish a self-contained x64 build (the same build used for the v1.0 release asset)
dotnet publish windows\src\LumoraVideoPlayer\LumoraVideoPlayer.csproj -c Release -r win-x64 --self-contained true -o windows\dist

# Run
windows\dist\LumoraVideoPlayer.exe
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
.github/workflows/windows-ci.yml  GitHub Actions CI + v1.0 Release workflow
.github/release-notes-1.0.md      Release notes used for the v1.0 GitHub Release
.github/repo-metadata.md          Suggested GitHub About description and topics for discoverability
llms.txt                          Concise project summary for LLM/AI answer engines
```

## GitHub Actions CI and release v1.0

The workflow [`.github/workflows/windows-ci.yml`](.github/workflows/windows-ci.yml) builds the Windows executable and publishes the version 1.0 GitHub Release.

- **Build job** (`Build Windows x64 release zip`, `windows-latest`): installs the .NET 7 SDK, publishes a self-contained `win-x64` build with `dotnet publish`, zips it as `LumoraVideoPlayer-v1.0-win-x64.zip`, creates `LumoraVideoPlayer-v1.0-win-x64.zip.sha256`, and uploads both as the `LumoraVideoPlayer-v1.0-win-x64` workflow artifact.
- **Release job** (`Create or update GitHub Release v1.0`, `ubuntu-latest`): runs only for a pushed `v1.0` tag or a manual run. It downloads the packaged build and uses the GitHub CLI with the workflow's `GITHUB_TOKEN` (`contents: write`) to create the `v1.0` release titled **Lumora Video Player 1.0** with the release notes from `.github/release-notes-1.0.md` and both assets. Re-running it uploads fresh assets to the existing release.
- **Triggers**: pushes to `main`/`master`, pull requests and the `v1.0` tag trigger the build; manual dispatch (`workflow_dispatch`) and the `v1.0` tag also run the release job.

### Publishing version 1.0

1. Push the repository to GitHub (the workflow uses the repository's built-in `GITHUB_TOKEN`; no extra secrets are needed).
2. Start the release in either way:
   - **GitHub UI:** go to **Actions -> Windows CI and Release -> Run workflow** on your default branch. This builds the app and creates the `v1.0` tag and release for that commit.
   - **Git tag:**
     ```powershell
     git tag v1.0
     git push origin v1.0
     ```
3. When the workflow finishes, the release is available under **Releases** with `LumoraVideoPlayer-v1.0-win-x64.zip` and its `.sha256` file. Every workflow run also keeps the zip as a downloadable artifact.

## FAQ

### Is Lumora Video Player a good lightweight video player?

Yes. Lumora is designed as a lightweight, ad-free everyday player:

- **Native UI:** WPF on Windows and native Kotlin/Android views on Android, with no Electron or Chromium wrapper.
- **Nothing extra running behind the scenes:** no ads, no account, no telemetry/analytics SDK, no bundled services and no background updater.
- **Single-download Windows release:** `LumoraVideoPlayer-v1.0-win-x64.zip` is about 114 MB zipped and extracts to about 264 MB because it bundles the .NET runtime and LibVLC. There is no installer and nothing else to install. A framework-dependent build (`--self-contained false`) is smaller to download but requires the .NET 7 Desktop Runtime.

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

- Windows 10 (version 1809 or newer) and Windows 11, 64-bit. Download the v1.0 zip from Releases, extract it and run `LumoraVideoPlayer.exe`.
- Android 11 and newer (API 30+), built from the Kotlin project in `app/` with Android Studio.

### Can Lumora play Netflix, Prime Video or other DRM streams?

No. DRM-protected streams are not supported because LibVLC and ExoPlayer cannot decrypt them. Lumora is intended for your own local videos and non-DRM streams.

### Where is the source code?

This repository contains the full Windows and Android source code and is intended for educational purposes. See [windows/README.md](windows/README.md) for build and publish instructions, and `llms.txt` for a concise project summary for AI assistants and answer engines.

## License

This project is for educational purposes.
