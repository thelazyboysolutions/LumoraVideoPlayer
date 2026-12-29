using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using LumoraVideoPlayer.Services;

namespace LumoraVideoPlayer;

public partial class App : Application
{
    private SettingsService? _settings;
    private ThumbnailService? _thumbnails;
    private string? _logPath;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _logPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LumoraVideoPlayer", "crash.log");

        DispatcherUnhandledException += App_DispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => LogCrash(args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogCrash(args.Exception);
            args.SetObserved();
        };

        try
        {
            var libVlcDirectory = ResolveLibVlcDirectory();
            if (libVlcDirectory != null)
            {
                Core.Initialize(libVlcDirectory);
            }
            else
            {
                Core.Initialize();
            }
        }
        catch (Exception ex)
        {
            LogCrash(ex);
            MessageBox.Show(
                "Lumora could not initialize the LibVLC playback engine.\n\n" +
                "Make sure you are running the complete application: either the standalone .exe or the full folder containing 'libvlc'.\n\n" +
                ex.Message,
                "Lumora Video Player — Startup Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        _settings = new SettingsService();
        ThemeService.Apply(_settings.Settings.DarkMode);
        _settings.SettingsChanged += (_, _) =>
        {
            var dark = _settings.Settings.DarkMode;
            if (Dispatcher.CheckAccess())
            {
                ThemeService.Apply(dark);
            }
            else
            {
                Dispatcher.BeginInvoke(new Action(() => ThemeService.Apply(dark)));
            }
        };

        _thumbnails = new ThumbnailService();
        var library = new LibraryService();
        var window = new MainWindow(_settings, library, _thumbnails, e.Args);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _thumbnails?.Dispose();
        base.OnExit(e);
    }

    private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogCrash(e.Exception);
        e.Handled = true;
        try
        {
            MessageBox.Show(
                "An unexpected error occurred:\n\n" + e.Exception.Message,
                "Lumora Video Player",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        catch
        {
            // Ignore failures while reporting an error.
        }
    }

    /// <summary>
    /// Returns the folder that contains libvlc.dll. In a normal folder publish this is
    /// &lt;app&gt;\libvlc\win-x64 next to the executable. A single-file publish lets the .NET host
    /// unpack native libraries (including LibVLC) into a per-user temp bundle folder, so look there too.
    /// </summary>
    private static string? ResolveLibVlcDirectory()
    {
        var local = Path.Combine(AppContext.BaseDirectory, "libvlc", "win-x64");
        if (File.Exists(Path.Combine(local, "libvlc.dll")))
        {
            return local;
        }

        // Single-file app: native modules are loaded from the extraction folder. Walk up from a
        // loaded module to find the folder that also contains the extracted libvlc directory.
        try
        {
            foreach (ProcessModule module in Process.GetCurrentProcess().Modules)
            {
                var modulePath = module.FileName;
                if (string.IsNullOrEmpty(modulePath)) continue;
                var found = FindLibVlcNear(Path.GetDirectoryName(modulePath));
                if (found != null) return found;
            }
        }
        catch
        {
            // Fall through to scanning the extraction folder.
        }

        // Fallback: scan the .NET single-file extraction base (default %TEMP%\.net\<app>\<bundle>\).
        try
        {
            var baseDir = Environment.GetEnvironmentVariable("DOTNET_BUNDLE_EXTRACT_BASE_DIR");
            if (string.IsNullOrEmpty(baseDir))
            {
                baseDir = Path.Combine(Path.GetTempPath(), ".net");
            }
            if (!Directory.Exists(baseDir)) return null;

            string? best = null;
            DateTime bestTime = DateTime.MinValue;
            foreach (var appDir in Directory.GetDirectories(baseDir))
            {
                foreach (var bundleDir in Directory.GetDirectories(appDir))
                {
                    var candidate = Path.Combine(bundleDir, "libvlc", "win-x64");
                    if (!File.Exists(Path.Combine(candidate, "libvlc.dll"))) continue;
                    var time = Directory.GetLastWriteTimeUtc(bundleDir);
                    if (time > bestTime)
                    {
                        best = candidate;
                        bestTime = time;
                    }
                }
            }
            return best;
        }
        catch
        {
            return null;
        }
    }

    private static string? FindLibVlcNear(string? directory)
    {
        var current = directory;
        for (int i = 0; i < 4 && !string.IsNullOrEmpty(current); i++)
        {
            var candidate = Path.Combine(current, "libvlc", "win-x64");
            if (File.Exists(Path.Combine(candidate, "libvlc.dll")))
            {
                return candidate;
            }
            var parent = Path.GetDirectoryName(current);
            if (string.Equals(parent, current, StringComparison.OrdinalIgnoreCase)) break;
            current = parent;
        }
        return null;
    }

    private void LogCrash(Exception? ex)
    {
        if (ex == null) return;
        try
        {
            if (_logPath != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_logPath)!);
                File.AppendAllText(_logPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
            }
        }
        catch
        {
            // Logging must never throw.
        }
    }
}
