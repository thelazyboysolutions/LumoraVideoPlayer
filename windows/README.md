# Lumora Video Player for Windows

A native Windows desktop rewrite of the Android app **Lumora Video Player**, built with WPF on .NET 7 and
powered by **LibVLCSharp** (VLC 3.x) for playback. It keeps the Android look and feature set (library,
search, resume, speed, audio/subtitle tracks, scale modes, gestures, PIP, auto-PIP on close, auto-play next,
themes and settings) and adapts them to a real Windows desktop application.

It is designed as a **lightweight, free, ad-free video player for Windows**: a native WPF UI with no
Electron/Chromium wrapper, no ads, no account, no analytics or telemetry SDKs and no background services.

**Why choose Lumora for Windows?**

- **Lightweight and clean:** native WPF UI, no web runtime, no ads, no sign-up and no telemetry.
- **Plays your library and streams:** LibVLC handles MP4, MKV, AVI, MOV, WebM, MPEG-TS and HTTP(S)/HLS/RTSP/RTMP streams.
- **Built for daily use:** library scan with thumbnails, search, resume, recent video, queue, auto-play next, speed, subtitles, PIP/mini player and full keyboard/mouse controls.
- **Good desktop citizenship:** taskbar-safe maximizing, per-monitor DPI awareness, always-on-top mini player and Auto PIP on Close.
- **Easy to get:** a self-contained Windows installer (about 76 MB) from GitHub Releases - run setup for a per-user install with a Start Menu shortcut and uninstaller. A portable single-file `.exe` (about 116 MB) and portable zip (about 111 MB) are also available if you prefer not to install.

---

## Quick start

| What | Where |
| --- | --- |
| GitHub Release v1.0 (recommended) | `LumoraVideoPlayer-Setup-v1.0-win-x64.exe` on the repository's Releases page — self-contained per-user installer; run it, follow the wizard, then launch Lumora from the Start Menu. Portable alternatives: `LumoraVideoPlayer-v1.0-win-x64.exe` (single-file; download and run directly) and `LumoraVideoPlayer-v1.0-win-x64.zip` (extract and run `LumoraVideoPlayer.exe`) |
| Local published build | `windows\dist\LumoraVideoPlayer.exe` |
| Solution | `windows\LumoraVideoPlayer.sln` |
| Project | `windows\src\LumoraVideoPlayer\LumoraVideoPlayer.csproj` |
| Local settings / data | `%LocalAppData%\LumoraVideoPlayer\` |

**Requirements**

- Windows 10 (1809 or newer) or Windows 11, **64-bit**.
- All three v1.0 GitHub Release downloads (the installer, the portable single-file `.exe` and the portable `.zip`) are **self-contained**
  (they bundle the .NET runtime and LibVLC), so no separate runtime install is needed. The installer needs no administrator prompt
  and installs for the current user in `%LocalAppData%\Programs\Lumora Video Player`.
- The local build in `dist\` is framework-dependent and needs the
  [.NET 7 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/7.0). Building from source needs
  the .NET 7 SDK.
- An internet connection for online streams.

**Run**

```powershell
windows\dist\LumoraVideoPlayer.exe
```

Or download the recommended `LumoraVideoPlayer-Setup-v1.0-win-x64.exe` installer from GitHub Releases,
run setup, and launch **Lumora Video Player** from the Start Menu (or the optional desktop shortcut). Uninstall it
later from Windows Settings > Apps (settings in `%LocalAppData%\LumoraVideoPlayer\` are kept).

Prefer not to install? Download `LumoraVideoPlayer-v1.0-win-x64.exe` and run it directly (the first launch
unpacks its bundled runtime and LibVLC to `%TEMP%\.net\` under the executable's name), or extract the portable
`LumoraVideoPlayer-v1.0-win-x64.zip` and run `LumoraVideoPlayer.exe`.

You can also pass files, folders or stream URLs on the command line — they start playing (or scanning)
straight away:

```powershell
LumoraVideoPlayer.exe "D:\Movies\Sintel.mp4" "D:\Movies\Other.mkv"
LumoraVideoPlayer.exe "D:\Movies"
LumoraVideoPlayer.exe "https://example.com/video.mp4"
```

**Build / publish from source** (run from `windows\`)

```powershell
dotnet build src\LumoraVideoPlayer\LumoraVideoPlayer.csproj -c Debug
# -> src\LumoraVideoPlayer\bin\Debug\net7.0-windows\win-x64\LumoraVideoPlayer.exe

dotnet publish src\LumoraVideoPlayer\LumoraVideoPlayer.csproj -c Release -r win-x64 --self-contained false -o dist
# -> dist\LumoraVideoPlayer.exe  (needs the .NET 7 Desktop Runtime, see above)

dotnet publish src\LumoraVideoPlayer\LumoraVideoPlayer.csproj -c Release -r win-x64 --self-contained true -o dist
# -> self-contained dist\LumoraVideoPlayer.exe + .NET runtime + LibVLC  (used for the installer and portable zip in the v1.0 GitHub Release)

dotnet publish src\LumoraVideoPlayer\LumoraVideoPlayer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o single
# -> single\LumoraVideoPlayer.exe  (single self-contained file; same build as the v1.0 portable .exe download)
```

To build the Windows installer locally, install [Inno Setup 6](https://jrsoftware.org/isdl.php) and compile
`installer\LumoraVideoPlayer.iss` after publishing the self-contained `dist\` folder above:

```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\LumoraVideoPlayer.iss
# -> installer\out\LumoraVideoPlayer-Setup-v1.0-win-x64.exe
```

The installer packages `dist\`, installs per-user into `%LocalAppData%\Programs\Lumora Video Player`, and adds a
Start Menu shortcut, optional desktop shortcut and uninstaller (no administrator prompt).

**GitHub Release v1.0** — the workflow [`.github/workflows/windows-ci.yml`](../.github/workflows/windows-ci.yml)
builds the app on `windows-latest` and creates the Inno Setup installer `LumoraVideoPlayer-Setup-v1.0-win-x64.exe`,
the portable single-file `LumoraVideoPlayer-v1.0-win-x64.exe`, the portable `LumoraVideoPlayer-v1.0-win-x64.zip`,
and a `.sha256` checksum for each. A push to `main` or the `v1.0` tag publishes or updates the **v1.0** GitHub
Release titled *Lumora Video Player 1.0*. See the [root README](../README.md#github-actions-ci-and-release-v10)
for the publishing steps.

---

## Features

### Library & browsing

- Scans your **Videos** folder automatically on startup (`.mp4 .m4v .mkv .avi .mov .wmv .flv .webm .mpg
  .mpeg .ts .m2ts .mts .3gp .3g2 .ogv .ogg .rmvb .rm .vob .divx .f4v .asf .amv .mxf .wtv .dav`), including
  sub-folders, and shows poster cards with thumbnail, duration, size, folder and a **Resume m:ss** badge.
- Thumbnails and durations are produced by the Windows Shell and cached in
  `%LocalAppData%\LumoraVideoPlayer\thumbnails\`, so large libraries load quickly on later launches.
- **Open File…** plays any selection of local videos as a queue (the open dialog supports multi-select).
- **Open Folder…** temporarily browses another folder without changing your default library folder
  (change the default in *Settings → Scan Directory → Choose Folder*).
- **Open URL…** plays HTTP(S), HLS (`.m3u8`), RTSP, RTMP and other streams supported by VLC.
- **Search** page filters the library by file name, folder or path as you type.
- **Dark / Light theme** toggle in the title bar and in Settings; the choice is remembered.
- **Play Recent Video** (floating button) resumes the last played file or stream; if that item is gone
  it tells you instead of failing silently.

### Playback

- Hardware-accelerated VLC playback (H.264, HEVC, VP9, AV1, MKV, MP4, AVI, transport streams, …).
- Queue support: **Previous / Next**, "Video N of M" indicator, **Auto Play Next** (optional, see Settings),
  media keys (Play/Pause, Next, Previous).
- **Resume**: progress is remembered (≥ 1.5 s in and more than 5 s from the end, same rule as Android),
  offered when you reopen the video and cleared when it ends. Can be switched off in Settings.
- **Speed** menu (0.5×, 0.75×, 1.0×, 1.25×, 1.5×, 2.0×) and **Scale** menu (Fit Screen, Fill Screen,
  Zoom / Crop) — scale modes are also cycled with `Ctrl + mouse wheel`.
- **Audio track** and **Subtitle track** menus, plus **Load subtitle file…** (`.srt .ass .ssa .vtt .sub .idx .sup`)
  for external subtitles. An externally loaded subtitle stays attached when you replay the same video.
- **Volume** slider, mute toggle, keyboard volume, wheel volume; volume/mute are remembered.
- Explicit error screens for missing files, unsupported formats and offline streams, with a retry button.
- Built-in **fullscreen** (borderless, covers the taskbar) and **mini player** (compact, always-on-top,
  draggable, remembers where you were).

### Windows desktop integration

- Real borderless title bar on every window: drag to move, double-click to maximize/restore, and
  **Minimize / Maximize-Restore / Close** buttons (plus the Settings gear in the player).
- **Maximizing never covers the taskbar.** A `WM_GETMINMAXINFO` hook confines every maximized window to the
  monitor's *working area* (taskbar excluded, works with the taskbar on any edge and on any monitor).
- **DPI & resolution aware** (Per-Monitor V2):
  - Startup sizes/positions are computed from the monitor's live DPI and working area in device-independent
    pixels, so the window is centered and fits at 100 %, 125 %, 150 %, 175 %, 200 % scaling and on small
    screens (minimum sizes relax automatically when the working area is smaller than the design minimum).
  - Dragging to another monitor, or changing display scaling while running (`WM_DPICHANGED`), re-clamps
    normal, maximized, fullscreen and mini windows into the new working area.
  - After dragging, windows settle fully inside the working area so the bottom controls and the
    *Play Recent Video* button can never hide under the taskbar.
- **Auto PIP on close** (Settings → *Auto PIP on Close*): closing a playing video with `Esc`, the close
  button or `Alt+F4` shrinks it to the always-on-top mini player instead of stopping playback. Close the
  mini player to really stop. Turn the option off to make Close always exit.
- Each video opens in its own independent player window; closing the main window closes all players.
- Closing the main window while a scan or thumbnails are still loading cancels the work cleanly.
- UI Automation names on icon buttons for screen readers and automation.

### Settings (stored in `%LocalAppData%\LumoraVideoPlayer\settings.json`)

| Setting | Default | Notes |
| --- | --- | --- |
| Dark Mode | On | Live theme switch |
| Scan Directory | All Videos (your Videos folder) | *Choose Folder* / *Reset*; any folder, scanned recursively |
| Fast Forward / Rewind | 10 s | 5 / 10 / 15 / 30 s — used by double-click seek, `←` / `→` and the ± buttons |
| Default Playback Speed | 1.0× | 0.5× / 0.75× / 1.0× / 1.25× / 1.5× / 2.0× |
| Picture-in-Picture | On | Enables `P` and the PIP button |
| Auto PIP on Close | On | Close while playing → mini player |
| Default Landscape | On | New players open as 16:9 windows (off: closer to 4:3) |
| Video Scale Mode | Fit Screen | Fit Screen / Fill Screen / Zoom / Crop |
| Auto Play Next | Off | Automatically start the next queue item when a video ends |
| Remember Position | On | |
| Enable Gestures | On | Master switch; the four gesture toggles below follow it |
| Double-Click to Seek | On | Double-click left / right half to seek backward / forward |
| Drag for Brightness | On | Vertical drag = software brightness (left half) |
| Drag for Volume | On | Vertical drag = volume (right half) |
| Pinch to Fit / Fill | On | `Ctrl` + mouse wheel cycles scale modes |

Settings are written immediately and shared by every open window.

---

## Player controls

### Keyboard (player window focused)

| Key | Action |
| --- | --- |
| `Space` / `K` | Play / Pause (or Replay when ended) |
| `←` / `→` | Seek backward / forward by the skip interval |
| `↑` / `↓` | Volume +5 / −5 |
| `M` | Mute / Unmute |
| `F` / `F11` | Toggle fullscreen |
| `P` | Toggle mini player |
| `Esc` | Leave fullscreen → leave mini player → close (honours Auto PIP on close) |
| `Alt`+`F4` | Close (honours Auto PIP on close) |
| Media keys | Play/Pause, Next, Previous |

### Mouse & touchpad

| Input | Action |
| --- | --- |
| Click video | Show / hide controls |
| Double-click video (left / right half) | Seek − / + skip interval |
| Drag vertically, left half | Brightness (software, VLC adjustments) |
| Drag vertically, right half | Volume |
| Horizontal drag | Seek with preview while dragging |
| Mouse wheel | Volume ±5 |
| `Ctrl` + mouse wheel | Cycle video scale mode |
| Double-click title bar | Maximize / restore (leaves fullscreen) |
| Drag title bar from maximized | Restores under the cursor and keeps dragging |
| Double-click mini player | Restore the full player |

Title-bar buttons are clickable in restored, maximized and mini states; minimize from fullscreen returns
to a normal window first so the player remains reachable from the taskbar.

---

## Project layout

```
windows\
  LumoraVideoPlayer.sln
  README.md
  dist\                                  published, ready-to-run build
  installer\LumoraVideoPlayer.iss        Inno Setup script for the Windows installer
  src\LumoraVideoPlayer\
    App.xaml(.cs)                        startup, LibVLC init, crash logging
    MainWindow.xaml(.cs)                 library / search / settings host, sidebar, title bar
    PlayerWindow.xaml(.cs)               player: overlay controls, menus, gestures, fullscreen, mini
    Models\                              AppSettings, VideoItem, PlayerRequest
    Services\
      SettingsService.cs                 JSON persistence + resume rules
      LibraryService.cs                  recursive video scan
      ThumbnailService.cs                Shell thumbnails + duration cache (STA worker)
      ShellProperties.cs, ShellWorker.cs Windows Shell interop
      ThemeService.cs                    dark/light resource dictionaries
      StreamUrlGuard.cs                  DRM / YouTube link detection and messages
      WindowPlacement.cs                 DPI & working-area placement, work-area maximize hook
    Views\
      SettingsView.xaml(.cs)             settings page
      SettingsWindow.xaml(.cs)           standalone Settings window (title bar, maximize, Esc)
      UrlDialog.xaml(.cs)                Open Network Stream dialog
    Controls\                            IconButton, SeekBar
    Themes\                              Dark / Light colors, Styles, vector Icons
    Assets\                              app icon & logo
```

## Data files

| Path | Purpose |
| --- | --- |
| `%LocalAppData%\LumoraVideoPlayer\settings.json` | Preferences, last played video, resume positions |
| `%LocalAppData%\LumoraVideoPlayer\thumbnails\` | Cached thumbnails (PNG) |
| `%LocalAppData%\LumoraVideoPlayer\crash.log` | Written only if an unexpected exception occurs |

Delete `settings.json` to reset the app to first-run defaults.

## Notes & limitations

- **Brightness gestures** adjust the video output in software (LibVLC adjustments); they do not change
  the display's hardware brightness.
- **External subtitles** loaded with *Load subtitle file…* are attached to the current playback session
  and re-attached on Replay; choosing another queue item clears them (use *Load subtitle file…* again).
- **DRM-protected streams** (Netflix, Prime Video, Disney+, Hulu, Max and similar) are not supported — VLC/LibVLC cannot decrypt them. Pasting one of these service links shows a clear explanation instead of hanging at 0:00; use the official app or browser for those services.
- **YouTube links** (`youtube.com`, `youtu.be`, Shorts and live pages) are web pages, not direct video streams; LibVLC cannot open the YouTube player and Lumora does not extract YouTube's streams. These links are rejected with a clear message — use YouTube's app or browser. Direct media/stream URLs (such as `.mp4`, `.m3u8`, RTSP or RTMP) still work.
- The local build in `windows\dist\` is framework-dependent (x64) and needs the .NET 7 Desktop Runtime.
  The **v1.0 GitHub Release** assets are published self-contained, and you can create a self-contained local
  build with `--self-contained true`.
- The gesture controls mirror the Android swipe/pinch gestures with mouse and touchpad drags, `Ctrl` +
  wheel, double-clicks and wheel volume.
