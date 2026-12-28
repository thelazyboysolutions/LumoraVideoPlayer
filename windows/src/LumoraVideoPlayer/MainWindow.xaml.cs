using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using LumoraVideoPlayer.Models;
using LumoraVideoPlayer.Services;
using LumoraVideoPlayer.Views;
using Microsoft.Win32;

namespace LumoraVideoPlayer;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private const double DefaultWidth = 1320;
    private const double DefaultHeight = 840;
    private const double DefaultMinWidth = 1020;
    private const double DefaultMinHeight = 660;

    private enum MainPage { Library, Search, Settings }

    private readonly SettingsService _settings;
    private readonly LibraryService _library;
    private readonly ThumbnailService _thumbnails;
    private readonly ObservableCollection<VideoItem> _visibleVideos = new();
    private readonly List<VideoItem> _allVideos = new();
    private readonly HashSet<PlayerWindow> _players = new();
    private readonly DispatcherTimer _toastTimer;

    private MainPage _currentPage = MainPage.Library;
    private string _searchQuery = string.Empty;
    private string? _browseFolderOverride;
    private string? _browseFolderTitle;
    private string _lastScanDirectory;
    private CancellationTokenSource? _scanCts;
    private int _scanGeneration;
    private bool _isScanning;
    private bool _initialScanStarted;
    private bool _initialized;
    private bool _suppressNav;
    private bool _suppressSearch;
    private double _cardWidth = 248;

    private readonly string[] _startupArgs;

    public MainWindow(SettingsService settings, LibraryService library, ThumbnailService thumbnails, string[]? startupArgs = null)
    {
        _settings = settings;
        _library = library;
        _thumbnails = thumbnails;
        _lastScanDirectory = settings.Settings.ScanDirectory;
        _startupArgs = startupArgs ?? Array.Empty<string>();

        InitializeComponent();
        DataContext = this;

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.4) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastBorder.Visibility = Visibility.Collapsed;
        };

        VideosItemsControl.ItemsSource = _visibleVideos;
        SettingsPage.Initialize(_settings);
        SettingsPage.ToastRequested += (_, message) => ShowToast(message);

        _settings.SettingsChanged += SettingsService_SettingsChanged;
        _settings.PositionsChanged += SettingsService_PositionsChanged;

        Loaded += MainWindow_Loaded;

        // Confine maximize to the monitor working area (so the window never slides under the taskbar)
        // and size the window to fit the available resolution / display scaling.
        WindowPlacement.EnableWorkAreaMaximize(this);
        SourceInitialized += (_, _) => ApplyStartupPlacement();
        DpiChanged += MainWindow_DpiChanged;

        _initialized = true;
        NavLibrary.IsChecked = true;
    }

    private void ApplyStartupPlacement()
    {
        Rect work = WindowPlacement.GetWorkAreaDip(this);
        WindowPlacement.PlaceInWorkArea(this, work, DefaultWidth, DefaultHeight, DefaultMinWidth, DefaultMinHeight);
    }

    private void MainWindow_DpiChanged(object sender, DpiChangedEventArgs e)
    {
        // Moving to a monitor with a different scale (or resolution) can leave the window too large
        // or partly off-screen; pull it back into the new working area once WPF has applied the DPI.
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (WindowState == WindowState.Normal)
            {
                WindowPlacement.ConstrainToWorkArea(this, DefaultMinWidth, DefaultMinHeight);
            }
        }), DispatcherPriority.Background);
    }

    public double CardWidth
    {
        get => _cardWidth;
        private set
        {
            if (Math.Abs(_cardWidth - value) < 0.1) return;
            _cardWidth = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateCardWidth();
        Dispatcher.BeginInvoke(new Action(UpdateCardWidth), DispatcherPriority.Loaded);

        // Populate the library as soon as the window appears (previously the first scan only ran
        // after pressing Refresh or changing the folder, leaving a freshly started app empty).
        if (!_initialScanStarted)
        {
            _initialScanStarted = true;
            _ = LoadLibraryAsync();
        }

        // Files / URLs passed on the command line (for example "Open with" or a shell shortcut)
        // start playing straight away.
        StartFromCommandLine();
    }

    private void StartFromCommandLine()
    {
        if (_startupArgs.Length == 0) return;
        var files = new List<string>();
        foreach (var arg in _startupArgs)
        {
            var value = arg?.Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(value)) continue;
            if (File.Exists(value))
            {
                if (LibraryService.VideoExtensions.Contains(Path.GetExtension(value), StringComparer.OrdinalIgnoreCase))
                {
                    files.Add(Path.GetFullPath(value));
                }
            }
            else if (Directory.Exists(value))
            {
                _ = OpenFolderAsync(value, announce: false);
            }
            else if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri != null &&
                     (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == "rtsp" || uri.Scheme == "rtmp"))
            {
                LaunchPlayer(PlayerRequest.Single(VideoItem.FromNetwork(uri.AbsoluteUri)));
            }
        }

        if (files.Count > 0)
        {
            LaunchPlayer(new PlayerRequest(files.Select(VideoItem.FromFile).ToList(), 0));
        }
    }

    // ================================================================ Title bar / window chrome

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;

        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        if (WindowState == WindowState.Maximized)
        {
            // Restore under the cursor, then continue the drag.
            var mouseScreen = PointToScreen(e.GetPosition(this));
            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget != null)
            {
                mouseScreen = source.CompositionTarget.TransformFromDevice.Transform(mouseScreen);
            }

            var ratio = ActualWidth > 0 ? e.GetPosition(this).X / ActualWidth : 0.5;
            var restoreWidth = RestoreBounds.Width > 0 ? RestoreBounds.Width : Width;
            var work = WindowPlacement.GetWorkAreaDip(this);
            WindowState = WindowState.Normal;
            var left = mouseScreen.X - restoreWidth * ratio;
            // Keep a comfortable strip of the title bar inside the working area while dragging it off the maximized state.
            left = Math.Min(Math.Max(left, work.Left - restoreWidth + 160), work.Right - 160);
            Left = left;
            Top = Math.Max(work.Top, Math.Min(mouseScreen.Y - 20, work.Bottom - 80));
        }

        try { DragMove(); } catch { /* ignore */ }

        // Never leave the window parked partly underneath the taskbar or off-screen after a drag:
        // settle it fully inside the monitor's working area once the drag finishes.
        if (WindowState == WindowState.Normal)
        {
            WindowPlacement.ConstrainToWorkArea(this, DefaultMinWidth, DefaultMinHeight);
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void ToggleMaximize()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (MaximizeButton == null || RootGrid == null) return;
        MaximizeButton.Icon = WindowState == WindowState.Maximized
            ? TryFindResource("IconRestore") as System.Windows.Media.Geometry
            : TryFindResource("IconMaximize") as System.Windows.Media.Geometry;
        // The maximized window now fits the monitor working area exactly, so no inset is needed.
        RootGrid.Margin = new Thickness(0);
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _scanCts?.Cancel();
        _toastTimer.Stop();
        _settings.SettingsChanged -= SettingsService_SettingsChanged;
        _settings.PositionsChanged -= SettingsService_PositionsChanged;

        foreach (var player in _players.ToList())
        {
            player.SettingsRequested -= Player_SettingsRequested;
            player.Closed -= Player_Closed;
            player.CloseForShutdown();
        }
        _players.Clear();
    }

    private void ThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.Update(s => s.DarkMode = !s.DarkMode);
    }

    // ================================================================ Settings / positions change notifications

    private void SettingsService_SettingsChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(HandleSettingsChanged));
            return;
        }
        HandleSettingsChanged();
    }

    private void HandleSettingsChanged()
    {
        var scanDirectory = _settings.Settings.ScanDirectory;
        if (!string.Equals(scanDirectory, _lastScanDirectory, StringComparison.OrdinalIgnoreCase))
        {
            _lastScanDirectory = scanDirectory;
            _browseFolderOverride = null;
            _browseFolderTitle = null;
            _ = LoadLibraryAsync();
        }

        RefreshResumeIndicators();
        if (_currentPage != MainPage.Settings)
        {
            UpdateHeader();
        }
    }

    private void SettingsService_PositionsChanged(object? sender, string source)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => ApplyPositionChange(source)));
            return;
        }
        ApplyPositionChange(source);
    }

    private void ApplyPositionChange(string source)
    {
        if (string.IsNullOrEmpty(source))
        {
            RefreshResumeIndicators();
            return;
        }

        foreach (var item in _allVideos)
        {
            if (string.Equals(item.Source, source, StringComparison.OrdinalIgnoreCase))
            {
                item.ResumeMs = GetDisplayResume(item.Source);
            }
        }
    }

    private void RefreshResumeIndicators()
    {
        foreach (var item in _allVideos)
        {
            item.ResumeMs = GetDisplayResume(item.Source);
        }
    }

    private long GetDisplayResume(string source)
        => _settings.Settings.RememberPosition ? _settings.GetStoredPosition(source) : 0;

    // ================================================================ Navigation

    private void NavLibrary_Checked(object sender, RoutedEventArgs e)
    {
        if (!_initialized || _suppressNav) return;
        var hadOverride = _browseFolderOverride != null;
        _currentPage = MainPage.Library;
        _browseFolderOverride = null;
        _browseFolderTitle = null;
        ShowBrowse();
        ClearSearchSilently();
        ApplyFilter();
        if (hadOverride)
        {
            _ = LoadLibraryAsync();
        }
    }

    private void NavSearch_Checked(object sender, RoutedEventArgs e)
    {
        if (!_initialized || _suppressNav) return;
        _currentPage = MainPage.Search;
        ShowBrowse();
        ApplyFilter();
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_currentPage == MainPage.Search)
            {
                SearchBox.Focus();
                SearchBox.SelectAll();
            }
        }), DispatcherPriority.Input);
    }

    private void NavSettings_Checked(object sender, RoutedEventArgs e)
    {
        if (!_initialized || _suppressNav) return;
        _currentPage = MainPage.Settings;
        BrowseView.Visibility = Visibility.Collapsed;
        SettingsPage.Visibility = Visibility.Visible;
    }

    private void ShowBrowse()
    {
        SettingsPage.Visibility = Visibility.Collapsed;
        BrowseView.Visibility = Visibility.Visible;
    }

    private void SetNavQuietly(RadioButton button)
    {
        _suppressNav = true;
        try
        {
            if (button.IsChecked != true) button.IsChecked = true;
        }
        finally
        {
            _suppressNav = false;
        }
    }

    private void BackToLibrary_Click(object sender, RoutedEventArgs e)
    {
        _browseFolderOverride = null;
        _browseFolderTitle = null;
        _currentPage = MainPage.Library;
        SetNavQuietly(NavLibrary);
        ShowBrowse();
        ClearSearchSilently();
        _ = LoadLibraryAsync();
    }

    // ================================================================ Library loading and search

    private async Task LoadLibraryAsync(bool announceFolder = false)
    {
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        var cts = new CancellationTokenSource();
        _scanCts = cts;
        var generation = ++_scanGeneration;
        _isScanning = true;
        UpdateHeader();
        UpdateEmptyState();

        var folder = _browseFolderOverride;
        var configuredDirectory = _settings.Settings.ScanDirectory;

        try
        {
            var items = folder != null
                ? await _library.ScanFolderAsync(folder, cts.Token)
                : await _library.ScanAsync(configuredDirectory, cts.Token);

            if (cts.IsCancellationRequested || generation != _scanGeneration) return;

            _isScanning = false;
            _allVideos.Clear();
            foreach (var item in items)
            {
                item.ResumeMs = GetDisplayResume(item.Source);
                _allVideos.Add(item);
            }

            if (_currentPage != MainPage.Settings)
            {
                ApplyFilter();
            }

            if (announceFolder)
            {
                ShowToast(items.Count == 1 ? "Found 1 video" : $"Found {items.Count} videos");
            }

            foreach (var item in items)
            {
                _ = LoadMetadataAsync(item, generation, cts.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer scan superseded this one.
        }
        catch (Exception ex)
        {
            if (generation != _scanGeneration) return;
            _isScanning = false;
            if (_currentPage != MainPage.Settings) ApplyFilter();
            ShowToast("Could not scan for videos: " + ex.Message);
        }
    }

    private async Task LoadMetadataAsync(VideoItem item, int generation, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(item.FilePath)) return;
        try
        {
            var meta = await _thumbnails.GetMetadataAsync(item.FilePath, item.ModifiedTime, item.SizeBytes, cancellationToken);
            if (cancellationToken.IsCancellationRequested || generation != _scanGeneration) return;

            await Dispatcher.InvokeAsync(() =>
            {
                if (generation != _scanGeneration) return;
                if (meta.Thumbnail != null) item.Thumbnail = meta.Thumbnail;
                if (meta.Duration > TimeSpan.Zero) item.Duration = meta.Duration;
            }, DispatcherPriority.Background);
        }
        catch (OperationCanceledException)
        {
            // Ignore canceled metadata requests.
        }
        catch
        {
            // Leave the placeholder in place for files whose metadata cannot be read.
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressSearch) return;
        _searchQuery = SearchBox.Text ?? string.Empty;
        UpdateSearchBoxVisuals();
        if (_currentPage == MainPage.Search)
        {
            ApplyFilter();
        }
    }

    private void UpdateSearchBoxVisuals()
    {
        var hasText = !string.IsNullOrEmpty(SearchBox.Text);
        SearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        ClearSearchButton.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ClearSearchSilently()
    {
        _suppressSearch = true;
        try
        {
            SearchBox.Text = string.Empty;
            _searchQuery = string.Empty;
        }
        finally
        {
            _suppressSearch = false;
        }
        UpdateSearchBoxVisuals();
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        ClearSearchSilently();
        if (_currentPage == MainPage.Search)
        {
            ApplyFilter();
            SearchBox.Focus();
        }
    }

    private void ApplyFilter()
    {
        var query = _searchQuery.Trim();
        IEnumerable<VideoItem> source = _allVideos;
        if (_currentPage == MainPage.Search && query.Length > 0)
        {
            source = _allVideos.Where(v =>
                v.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                v.Source.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var filtered = source.ToList();
        _visibleVideos.Clear();
        foreach (var item in filtered)
        {
            _visibleVideos.Add(item);
        }

        UpdateHeader();
        UpdateEmptyState();
        if (_currentPage == MainPage.Library) VideosScroll.ScrollToTop();
    }

    private void UpdateHeader()
    {
        UpdatePlayRecentVisibility();
        if (_currentPage == MainPage.Search)
        {
            PageTitle.Text = "Search";
            SearchPanel.Visibility = Visibility.Visible;
            var query = _searchQuery.Trim();
            if (query.Length == 0)
            {
                PageSubtitle.Text = $"Search {_allVideos.Count} {(_allVideos.Count == 1 ? "video" : "videos")} by file name or path";
            }
            else
            {
                PageSubtitle.Text = $"{_visibleVideos.Count} {(_visibleVideos.Count == 1 ? "result" : "results")} for \"{query}\"";
            }
            BackToLibraryButton.Visibility = _browseFolderOverride != null ? Visibility.Visible : Visibility.Collapsed;
            return;
        }

        if (_currentPage == MainPage.Library)
        {
            SearchPanel.Visibility = Visibility.Collapsed;
            PageTitle.Text = _browseFolderTitle ?? "Your Library";
            if (_isScanning)
            {
                PageSubtitle.Text = "Scanning for videos…";
            }
            else
            {
                var libraryName = _browseFolderOverride != null
                    ? _browseFolderTitle!
                    : LibraryService.GetLibraryDisplayName(_settings.Settings.ScanDirectory);
                PageSubtitle.Text = $"{_allVideos.Count} {(_allVideos.Count == 1 ? "video" : "videos")}  •  {libraryName}";
            }
            BackToLibraryButton.Visibility = _browseFolderOverride != null ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void UpdatePlayRecentVisibility()
    {
        if (PlayRecentButton == null) return;
        // Nothing to resume and nothing in the library: don't offer an action that can only show a toast.
        var hasRecent = !string.IsNullOrWhiteSpace(_settings.Settings.LastVideoPath);
        PlayRecentButton.Visibility = hasRecent || _allVideos.Count > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void UpdateEmptyState()
    {
        var empty = _visibleVideos.Count == 0;
        VideosScroll.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        if (!empty) return;

        if (_isScanning)
        {
            EmptyTitle.Text = "Scanning for videos…";
            EmptyDescription.Text = "Looking for videos in your library.";
            EmptyActions.Visibility = Visibility.Collapsed;
            return;
        }

        EmptyActions.Visibility = Visibility.Visible;
        if (_currentPage == MainPage.Search)
        {
            EmptyTitle.Text = "No Matching Videos";
            EmptyDescription.Text = "Try another file name or folder, or clear the search.";
            EmptyPrimaryButton.Content = "Clear Search";
        }
        else
        {
            EmptyTitle.Text = "No Videos Found";
            EmptyDescription.Text = string.IsNullOrWhiteSpace(_settings.Settings.ScanDirectory) && _browseFolderOverride == null
                ? "Your videos will appear here.\nChoose Browse Videos to pick files, or Scan Folder to browse a folder."
                : "No videos were found in this folder.\nChoose another folder or browse for files.";
            EmptyPrimaryButton.Content = "Browse Videos";
        }
    }

    private void EmptyPrimary_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage == MainPage.Search)
        {
            ClearSearch_Click(sender, e);
            return;
        }
        BrowseVideos();
    }

    // ================================================================ Card grid sizing

    private void VideosScroll_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateCardWidth();
    }

    private void UpdateCardWidth()
    {
        var available = VideosScroll.ActualWidth - 20;
        if (available < 120) return;
        var columns = (int)Math.Round(available / 250.0, MidpointRounding.AwayFromZero);
        columns = Math.Clamp(columns, 1, 8);
        var width = Math.Max(150, available / columns - 16);
        CardWidth = width;
    }

    // ================================================================ Opening sources

    private void OpenFiles_Click(object sender, RoutedEventArgs e) => BrowseVideos();

    private void BrowseVideos()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select videos to play",
            Filter = LibraryService.FileDialogFilter,
            Multiselect = true,
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) == true)
        {
            var items = dialog.FileNames
                .Where(File.Exists)
                .Select(VideoItem.FromFile)
                .ToList();
            if (items.Count > 0)
            {
                LaunchPlayer(new PlayerRequest(items, 0));
            }
        }
    }

    private async void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = PickFolder("Choose a folder to browse for videos");
        if (!string.IsNullOrWhiteSpace(folder))
        {
            await OpenFolderAsync(folder, announce: true);
        }
    }

    private string? PickFolder(string description)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = description,
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true
        };

        var current = _browseFolderOverride ?? _settings.Settings.ScanDirectory;
        if (!string.IsNullOrWhiteSpace(current) && Directory.Exists(current))
        {
            dialog.SelectedPath = current;
        }
        else
        {
            var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if (Directory.Exists(videos)) dialog.SelectedPath = videos;
        }

        return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dialog.SelectedPath : null;
    }

    private async Task OpenFolderAsync(string folder, bool announce)
    {
        if (!Directory.Exists(folder))
        {
            ShowToast("That folder is no longer available.");
            return;
        }

        _browseFolderOverride = Path.GetFullPath(folder);
        _browseFolderTitle = LibraryService.GetLibraryDisplayName(_browseFolderOverride);
        _currentPage = MainPage.Library;
        SetNavQuietly(NavLibrary);
        ShowBrowse();
        ClearSearchSilently();
        await LoadLibraryAsync(announce);
    }

    private void OpenUrl_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new UrlDialog { Owner = this };
        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.StreamUrl))
        {
            LaunchPlayer(PlayerRequest.Single(VideoItem.FromNetwork(dialog.StreamUrl)));
        }
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        _ = LoadLibraryAsync(announceFolder: _browseFolderOverride != null);
    }

    // ================================================================ Opening videos in the player

    private void VideoCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: VideoItem item }) return;
        var queue = _visibleVideos.ToList();
        var index = queue.FindIndex(v => ReferenceEquals(v, item));
        if (index < 0)
        {
            LaunchPlayer(new PlayerRequest(new[] { item }, 0));
        }
        else
        {
            LaunchPlayer(new PlayerRequest(queue, index));
        }
    }

    private void PlayRecent_Click(object sender, RoutedEventArgs e)
    {
        var s = _settings.Settings;
        var lastSource = s.LastVideoPath;
        if (!string.IsNullOrWhiteSpace(lastSource))
        {
            VideoItem? recent = _allVideos.FirstOrDefault(v => string.Equals(v.Source, lastSource, StringComparison.OrdinalIgnoreCase));
            if (recent == null && Uri.TryCreate(lastSource, UriKind.Absolute, out var uri) && !uri.IsFile)
            {
                recent = VideoItem.FromNetwork(lastSource, string.IsNullOrWhiteSpace(s.LastVideoTitle) ? null : s.LastVideoTitle);
            }
            else if (recent == null && File.Exists(lastSource))
            {
                recent = VideoItem.FromFile(lastSource);
            }

            if (recent != null)
            {
                var queue = _visibleVideos.ToList();
                var index = queue.FindIndex(v => string.Equals(v.Source, recent.Source, StringComparison.OrdinalIgnoreCase));
                if (index >= 0)
                {
                    LaunchPlayer(new PlayerRequest(queue, index));
                }
                else
                {
                    LaunchPlayer(PlayerRequest.Single(recent));
                }
                return;
            }

            ShowToast("Recent video is no longer available. Choose a video from your library.");
            return;
        }

        if (_allVideos.Count > 0)
        {
            LaunchPlayer(new PlayerRequest(_allVideos.ToList(), 0));
        }
        else
        {
            ShowToast("Play a video once to create recent history");
        }
    }

    private void LaunchPlayer(PlayerRequest request)
    {
        if (request.Queue.Count == 0) return;
        var player = new PlayerWindow(_settings, request);
        _players.Add(player);
        player.SettingsRequested += Player_SettingsRequested;
        player.Closed += Player_Closed;
        player.Show();
        player.Activate();
    }

    private void Player_Closed(object? sender, EventArgs e)
    {
        if (sender is not PlayerWindow player) return;
        player.SettingsRequested -= Player_SettingsRequested;
        player.Closed -= Player_Closed;
        _players.Remove(player);
    }

    private void Player_SettingsRequested(object? sender, EventArgs e)
    {
        if (sender is not PlayerWindow player) return;
        var settingsWindow = new SettingsWindow(_settings)
        {
            Owner = player,
            Topmost = true
        };
        settingsWindow.ShowDialog();
    }

    // ================================================================ Drag and drop

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] paths || paths.Length == 0) return;
        e.Handled = true;

        var files = paths
            .Where(p => File.Exists(p) && LibraryService.VideoExtensions.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (files.Count > 0)
        {
            var items = files.Select(VideoItem.FromFile).ToList();
            LaunchPlayer(new PlayerRequest(items, 0));
            return;
        }

        var folder = paths.FirstOrDefault(Directory.Exists);
        if (folder != null)
        {
            _ = OpenFolderAsync(folder, announce: true);
        }
        else
        {
            ShowToast("Drop video files or a folder to play them.");
        }
    }

    // ================================================================ Toast

    private void ShowToast(string message)
    {
        ToastText.Text = message;
        ToastBorder.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }
}
