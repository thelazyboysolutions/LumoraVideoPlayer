using System;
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
            Core.Initialize();
        }
        catch (Exception ex)
        {
            LogCrash(ex);
            MessageBox.Show(
                "Lumora could not initialize the LibVLC playback engine.\n\n" +
                "Make sure the application folder contains the complete 'libvlc' directory that is copied during build.\n\n" +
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
