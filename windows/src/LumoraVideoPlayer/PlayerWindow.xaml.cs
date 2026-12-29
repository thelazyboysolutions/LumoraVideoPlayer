using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using VlcMediaPlayer = LibVLCSharp.Shared.MediaPlayer;
using LumoraVideoPlayer.Controls;
using LumoraVideoPlayer.Models;
using LumoraVideoPlayer.Services;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

namespace LumoraVideoPlayer;

/// <summary>
/// A self-contained LibVLC-backed playback window. Adapts the Android player's behaviour to Windows:
/// mini player (PIP), auto PIP on close, gestures, queue playback, resume support and track selection.
/// </summary>
public partial class PlayerWindow : Window
{
    private const long HorizontalSeekRangeMs = 120_000;
    private const int AutoHideDelayMs = 3300;
    private const int MiniAutoHideDelayMs = 2600;
    private const double GestureThreshold = 14.0;
    private const double DefaultMinWidth = 640;
    private const double DefaultMinHeight = 360;
    private const double MiniMinWidth = 260;
    private const double MiniMinHeight = 150;

    private enum GestureMode
    {
        None,
        Seek,
        Volume,
        Brightness
    }

    private sealed class MenuOption
    {
        public MenuOption(string label, bool isSelected, Action? invoke)
        {
            Label = label;
            IsSelected = isSelected;
            Invoke = invoke;
        }

        public string Label { get; }

        public bool IsSelected { get; }

        public Action? Invoke { get; }

        public bool IsEnabled => Invoke != null;
    }

    // ------------------------------------------------------------------ Services and engine
    private readonly SettingsService _settings;
    private readonly IReadOnlyList<VideoItem> _queue;
    private LibVLC? _libVLC;
    private VlcMediaPlayer? _mediaPlayer;
    private Media? _currentMedia;
    private Window? _overlayWindow;
    // External subtitle chosen during this player session; re-applied on replay of the same queue item.
    private string? _sessionSubtitlePath;
    private int _sessionSubtitleItemIndex = -1;
    private bool _pendingSubtitleReapply;

    // ------------------------------------------------------------------ Timers
    private readonly DispatcherTimer _progressTimer;
    private readonly DispatcherTimer _autoHideTimer;
    private readonly DispatcherTimer _miniHideTimer;
    private readonly DispatcherTimer _indicatorTimer;
    private readonly DispatcherTimer _autoNextTimer;
    private readonly DispatcherTimer _singleClickTimer;
    private readonly DispatcherTimer _resizeScaleTimer;

    // ------------------------------------------------------------------ Playback state
    private int _currentIndex;
    private VideoItem? _currentItem;
    private bool _startedPlayback;
    private bool _hasLoadedCurrent;
    private bool _hasPlayedCurrent;
    private bool _isOpening;
    private bool _ended;
    private bool _hasError;
    private bool _closing;
    private bool _cleanedUp;
    private bool _shutdownClosing;
    private bool _allowRealClose;
    private long _currentTimeMs;
    private long _durationMs;
    private long _lastAutoSaveMs;
    private int _pendingAutoNextIndex = -1;

    // ------------------------------------------------------------------ Player preferences (session)
    private int _volume;
    private bool _muted;
    private int _lastAudibleVolume;
    private bool _isVolumeScrubbing;
    private double _playbackSpeed;
    private int _scaleMode;
    private double _brightness = 0.5;

    // ------------------------------------------------------------------ Window modes
    private bool _isFullscreen;
    private bool _isMini;
    private bool _preMiniWasFullscreen;
    private bool _preMiniMaximized;
    private Rect _preMiniBounds;
    private bool _wasMaximizedBeforeFullscreen;
    private Rect _restoreBoundsBeforeFullscreen;
    // Effective minimum size of the normal player on the current monitor (relaxed on small work areas).
    private double _normalMinWidth = DefaultMinWidth;
    private double _normalMinHeight = DefaultMinHeight;

    // ------------------------------------------------------------------ Overlay state
    private bool _controlsVisible = true;
    private bool _miniControlsVisible;
    private bool _menuOpen;
    private bool _isScrubbing;
    private DateTime _lastMouseMoveUtc = DateTime.UtcNow;
    private int _indicatorVersion;

    // ------------------------------------------------------------------ Gesture state
    private bool _pointerDown;
    private bool _miniPointerCandidate;
    private bool _miniDragged;
    private bool _gestureMoved;
    private GestureMode _gestureMode = GestureMode.None;
    private Point _gestureStartPoint;
    private long _gestureStartPositionMs;
    private int _gestureStartVolume;
    private double _gestureStartBrightness;
    private long _gestureTargetMs;
    private long _lastGestureSeekSentMs = -1;
    private long _lastGestureSeekTick;

    /// <summary>Raised when the user asks to open the settings dialog from the player.</summary>
    public event EventHandler? SettingsRequested;

    public PlayerWindow(SettingsService settings, PlayerRequest request)
    {
        _settings = settings;
        _queue = request.Queue;
        _currentIndex = Math.Clamp(request.StartIndex, 0, Math.Max(0, _queue.Count - 1));

        _volume = Math.Clamp(settings.Settings.PlayerVolume, 0, 100);
        _muted = settings.Settings.PlayerMuted;
        _lastAudibleVolume = _volume > 0 ? _volume : 80;
        _playbackSpeed = settings.Settings.DefaultPlaybackSpeed;
        _scaleMode = ScaleModes.Clamp(settings.Settings.VideoScaleMode);

        string? engineError = null;
        try
        {
            _libVLC = new LibVLC("--no-video-title-show");
            _mediaPlayer = new VlcMediaPlayer(_libVLC)
            {
                EnableKeyInput = false,
                EnableMouseInput = false
            };
        }
        catch (Exception ex)
        {
            _libVLC = null;
            _mediaPlayer = null;
            engineError = ex.Message;
        }

        // Timers (always created so window lifecycle code can safely stop them)
        _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _progressTimer.Tick += ProgressTimer_Tick;

        _autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(AutoHideDelayMs) };
        _autoHideTimer.Tick += AutoHideTimer_Tick;

        _miniHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(MiniAutoHideDelayMs) };
        _miniHideTimer.Tick += MiniHideTimer_Tick;

        _indicatorTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1300) };
        _indicatorTimer.Tick += IndicatorTimer_Tick;

        _autoNextTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
        _autoNextTimer.Tick += AutoNextTimer_Tick;

        _singleClickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) };
        _singleClickTimer.Tick += SingleClickTimer_Tick;

        _resizeScaleTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        _resizeScaleTimer.Tick += ResizeScaleTimer_Tick;

        InitializeComponent();
        DataContext = this;

        // Borderless WindowChrome windows would otherwise maximize underneath the taskbar.
        WindowPlacement.EnableWorkAreaMaximize(this);
        DpiChanged += PlayerWindow_DpiChanged;

        // Attach the engine to the LibVLC WPF view.
        if (_mediaPlayer != null)
        {
            VideoView.MediaPlayer = _mediaPlayer;

            // Engine events (fired on LibVLC threads; every handler marshals to the UI thread).
            _mediaPlayer.Opening += Player_Opening;
            _mediaPlayer.Playing += Player_Playing;
            _mediaPlayer.Paused += Player_Paused;
            _mediaPlayer.Stopped += Player_Stopped;
            _mediaPlayer.Buffering += Player_Buffering;
            _mediaPlayer.EndReached += Player_EndReached;
            _mediaPlayer.EncounteredError += Player_EncounteredError;
            _mediaPlayer.TimeChanged += Player_TimeChanged;
            _mediaPlayer.LengthChanged += Player_LengthChanged;
            _mediaPlayer.Vout += Player_Vout;
        }

        _settings.SettingsChanged += SettingsService_SettingsChanged;

        // Loading spinner animation.
        SpinnerRotate.BeginAnimation(RotateTransform.AngleProperty,
            new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever });

        ApplyInitialSizing();
        UpdateSpeedUi();
        UpdateScaleUi();
        UpdateVolumeUi();
        UpdatePipUi();
        UpdateFullscreenUi();
        RefreshPlayPauseUi();

        if (engineError != null)
        {
            ShowError("The playback engine could not be initialized.\n" + engineError);
        }
    }

    private void ApplyInitialSizing()
    {
        // Size against the working area of the monitor that hosts the library window (falls back to
        // the primary monitor), in DIPs of that monitor's current display scale.
        IntPtr anchorHwnd = IntPtr.Zero;
        try
        {
            if (Application.Current?.MainWindow is { } anchor)
            {
                anchorHwnd = new WindowInteropHelper(anchor).Handle;
            }
        }
        catch
        {
            anchorHwnd = IntPtr.Zero;
        }
        var wa = WindowPlacement.GetWorkAreaDip(anchorHwnd);
        double width;
        double height;

        if (_settings.Settings.DefaultWidescreen)
        {
            // Windows counterpart of the Android app's default-landscape behaviour: open 16:9.
            width = Math.Min(1200, wa.Width * 0.78);
            height = width * 9.0 / 16.0;
            if (height > wa.Height * 0.88)
            {
                height = wa.Height * 0.88;
                width = height * 16.0 / 9.0;
            }
        }
        else
        {
            width = Math.Min(980, wa.Width * 0.74);
            height = Math.Min(width * 3.0 / 4.0, wa.Height * 0.88);
        }

        // Relax the minimum size on small screens / very high display scaling so the whole player
        // (control bar included) always fits inside the working area above the taskbar.
        _normalMinWidth = Math.Min(DefaultMinWidth, Math.Max(200, wa.Width));
        _normalMinHeight = Math.Min(DefaultMinHeight, Math.Max(120, wa.Height));
        MinWidth = _normalMinWidth;
        MinHeight = _normalMinHeight;

        width = Math.Max(MinWidth, Math.Min(width, wa.Width));
        height = Math.Max(MinHeight, Math.Min(height, wa.Height));
        WindowStartupLocation = WindowStartupLocation.Manual;
        Width = width;
        Height = height;
        Left = wa.Left + Math.Max(0, (wa.Width - width) / 2);
        Top = wa.Top + Math.Max(0, (wa.Height - height) / 2);
    }

    // ================================================================ Window lifecycle

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        HookOverlayWindow();

        if (_startedPlayback) return;
        _startedPlayback = true;

        if (_queue.Count == 0 || _mediaPlayer == null)
        {
            if (_queue.Count == 0) ShowError("No video was provided.");
            return;
        }

        _progressTimer.Start();
        PlayIndex(_currentIndex);
        FocusOverlay();
        if (IsActive) _ = OverlayRoot.Focus();
    }

    /// <summary>
    /// LibVLCSharp.WPF hosts the overlay content in its own transparent "foreground" window owned by the player.
    /// If the user closes that window directly (Alt+F4 while it is active) we must close the real player instead,
    /// so the overlay window's Closing event is redirected here (honouring Auto PIP on Close).
    /// </summary>
    private void HookOverlayWindow()
    {
        if (_overlayWindow != null || _cleanedUp) return;
        try
        {
            var w = Window.GetWindow(OverlayRoot);
            if (w == null || ReferenceEquals(w, this))
            {
                // The overlay window may not be shown yet; retry once layout has settled.
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
                {
                    if (_overlayWindow != null || _closing || _cleanedUp) return;
                    try
                    {
                        var later = Window.GetWindow(OverlayRoot);
                        if (later != null && !ReferenceEquals(later, this))
                        {
                            _overlayWindow = later;
                            _overlayWindow.Closing += OverlayWindow_Closing;
                        }
                    }
                    catch { /* ignore */ }
                }));
                return;
            }
            _overlayWindow = w;
            _overlayWindow.Closing += OverlayWindow_Closing;
        }
        catch
        {
            // Best effort; keyboard handling also lives on the player window itself.
        }
    }

    private void OverlayWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (_closing || _cleanedUp || _allowRealClose || _shutdownClosing) return;
        // Alt+F4 / system close on the transparent overlay window: cancel that and close the player normally.
        e.Cancel = true;
        Close();
    }

    private void Window_Activated(object? sender, EventArgs e)
    {
        if (_closing || _menuOpen) return;
        FocusOverlay();
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        // Let an open popup close naturally; nothing else to do while inactive.
    }

    /// <summary>Used by the main window when the whole application is closing.</summary>
    public void CloseForShutdown()
    {
        _shutdownClosing = true;
        _allowRealClose = true;
        if (_cleanedUp) return;
        try { Close(); } catch { /* ignore */ }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowRealClose && !_shutdownClosing && ShouldAutoPip())
        {
            // Android behaviour: closing while playing shrinks into the PIP window instead of exiting.
            e.Cancel = true;
            SaveCurrentProgress(notify: true);
            EnterMiniMode();
            ShowIndicator("Continuing in mini player", IconGeometry("IconPip"));
            return;
        }

        _closing = true;
        _progressTimer.Stop();
        _autoHideTimer.Stop();
        _miniHideTimer.Stop();
        _autoNextTimer.Stop();
        _singleClickTimer.Stop();
        _resizeScaleTimer.Stop();
        _indicatorTimer.Stop();
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        CleanupPlayer();
        base.OnClosed(e);
    }

    private bool ShouldAutoPip()
    {
        if (_isMini || _shutdownClosing || _allowRealClose) return false;
        var s = _settings.Settings;
        return s.PipEnabled && s.AutoPipOnClose && IsActivelyPlaying();
    }

    private void CleanupPlayer()
    {
        if (_cleanedUp) return;
        _cleanedUp = true;
        _closing = true;

        _progressTimer?.Stop();
        _autoHideTimer?.Stop();
        _miniHideTimer?.Stop();
        _autoNextTimer?.Stop();
        _singleClickTimer?.Stop();
        _resizeScaleTimer?.Stop();
        _indicatorTimer?.Stop();

        try { MenuPopup.IsOpen = false; } catch { /* ignore */ }
        _settings.SettingsChanged -= SettingsService_SettingsChanged;

        // Persist current position and audio preferences while the engine is still alive.
        try { SaveCurrentProgress(notify: true); } catch { /* ignore */ }
        try { PersistAudioSettings(); } catch { /* ignore */ }

        var mp = _mediaPlayer;
        _mediaPlayer = null;
        if (mp != null)
        {
            mp.Opening -= Player_Opening;
            mp.Playing -= Player_Playing;
            mp.Paused -= Player_Paused;
            mp.Stopped -= Player_Stopped;
            mp.Buffering -= Player_Buffering;
            mp.EndReached -= Player_EndReached;
            mp.EncounteredError -= Player_EncounteredError;
            mp.TimeChanged -= Player_TimeChanged;
            mp.LengthChanged -= Player_LengthChanged;
            mp.Vout -= Player_Vout;
            try { VideoView.MediaPlayer = null; } catch { /* ignore */ }
            try { mp.Stop(); } catch { /* ignore */ }
            try { mp.Dispose(); } catch { /* ignore */ }
        }

        try { _currentMedia?.Dispose(); } catch { /* ignore */ }
        _currentMedia = null;

        try { _libVLC?.Dispose(); } catch { /* ignore */ }
        _libVLC = null;
    }

    private void SettingsService_SettingsChanged(object? sender, EventArgs e)
    {
        if (_closing) return;
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(SyncSettingsFromService));
            return;
        }
        SyncSettingsFromService();
    }

    private void SyncSettingsFromService()
    {
        if (_closing) return;
        var s = _settings.Settings;
        var mode = ScaleModes.Clamp(s.VideoScaleMode);
        if (mode != _scaleMode)
        {
            _scaleMode = mode;
            ApplyScaleModeToPlayer();
            UpdateScaleUi();
        }
        UpdatePipUi();
    }

    // ================================================================ LibVLC event handlers

    private void PostUi(Action action)
    {
        if (_closing || _cleanedUp) return;
        var dispatcher = Dispatcher;
        if (dispatcher == null || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished) return;
        dispatcher.BeginInvoke(DispatcherPriority.Normal, action);
    }

    private void Player_Opening(object? sender, EventArgs e) => PostUi(HandleOpening);
    private void Player_Playing(object? sender, EventArgs e) => PostUi(HandlePlaying);
    private void Player_Paused(object? sender, EventArgs e) => PostUi(HandlePaused);
    private void Player_Stopped(object? sender, EventArgs e) => PostUi(HandleStopped);
    private void Player_EndReached(object? sender, EventArgs e) => PostUi(HandleEndReached);
    private void Player_EncounteredError(object? sender, EventArgs e) => PostUi(HandleEncounteredError);
    private void Player_Vout(object? sender, MediaPlayerVoutEventArgs e) => PostUi(ApplyVideoOutputOptions);

    private void Player_Buffering(object? sender, MediaPlayerBufferingEventArgs e)
    {
        var cache = e.Cache;
        PostUi(() => HandleBuffering(cache));
    }

    private void Player_TimeChanged(object? sender, MediaPlayerTimeChangedEventArgs e)
    {
        var time = e.Time;
        PostUi(() => HandleTimeChanged(time));
    }

    private void Player_LengthChanged(object? sender, MediaPlayerLengthChangedEventArgs e)
    {
        var length = e.Length;
        PostUi(() => HandleLengthChanged(length));
    }

    private void HandleOpening()
    {
        if (_closing || !_hasLoadedCurrent || _ended || _hasError) return;
        LoadingText.Text = "Opening video…";
        LoadingOverlay.Visibility = Visibility.Visible;
        RefreshPlayPauseUi();
    }

    private void HandlePlaying()
    {
        if (_closing || _hasError) return;
        _isOpening = false;
        _hasPlayedCurrent = true;
        HideLoading();
        ErrorOverlay.Visibility = Visibility.Collapsed;
        RefreshPlayPauseUi();
        ApplyVideoOutputOptions();

        if (_pendingSubtitleReapply && !string.IsNullOrEmpty(_sessionSubtitlePath))
        {
            _pendingSubtitleReapply = false;
            try
            {
                _mediaPlayer?.AddSlave(MediaSlaveType.Subtitle, new Uri(_sessionSubtitlePath).AbsoluteUri, true);
            }
            catch
            {
                // Best effort; the user can reload the subtitle file from the Subtitles menu.
            }
        }

        if (!_isMini)
        {
            ShowControls();
            ScheduleAutoHide();
        }
        else
        {
            ShowMiniControls();
        }
    }

    private void HandlePaused()
    {
        if (_closing) return;
        _isOpening = false;
        _hasPlayedCurrent = true;
        HideLoading();
        RefreshPlayPauseUi();
        if (!_ended && !_hasError)
        {
            SaveCurrentProgress(notify: true);
        }

        if (_isMini)
        {
            ShowMiniControls();
        }
        else
        {
            ShowControls(restartTimer: false);
        }
    }

    private void HandleStopped()
    {
        if (_closing) return;
        RefreshPlayPauseUi();
    }

    private void HandleBuffering(float cache)
    {
        if (_closing || _hasError || _ended || !_hasLoadedCurrent) return;
        var state = SafeState();
        if (state == VLCState.Paused) return;
        if (state == VLCState.Playing && !_isOpening) return;
        var percent = Math.Clamp(cache, 0f, 100f);
        LoadingText.Text = percent >= 1f ? $"Buffering…" : "Buffering…";
        LoadingOverlay.Visibility = Visibility.Visible;
        RefreshPlayPauseUi();
    }

    private void HandleTimeChanged(long time)
    {
        if (_closing || !_hasLoadedCurrent || _hasError) return;
        if (time < 0) time = 0;
        _currentTimeMs = time;
        if (time > 0) _hasPlayedCurrent = true;
        if (_ended) return;
        if (_isScrubbing || _gestureMode == GestureMode.Seek) return;

        var length = _durationMs > 0 ? _durationMs : SafeLength();
        if (_durationMs <= 0 && length > 0) _durationMs = length;
        UpdateTimeUi(time, length, force: false);
    }

    private void HandleLengthChanged(long length)
    {
        if (_closing || !_hasLoadedCurrent || _hasError) return;
        if (length <= 0) return;
        _durationMs = length;
        DurationText.Text = VideoItem.FormatDuration(length);
        if (_isScrubbing || _gestureMode == GestureMode.Seek) return;
        UpdateTimeUi(_currentTimeMs, length, force: false);
    }

    private void HandleEncounteredError()
    {
        if (_closing) return;
        // Ignore a late error from a media that has already been swapped out.
        if (SafeState() != VLCState.Error) return;
        _isOpening = false;
        _hasError = true;
        _ended = false;
        var title = _currentItem?.Title ?? "this video";
        ShowError($"Unable to play \"{title}\".\nThe file may have been moved, its format may not be supported, or the stream may be offline.");
    }

    private void HandleEndReached()
    {
        if (_closing || !_hasLoadedCurrent || _ended) return;
        var state = SafeState();
        if (state != VLCState.Ended && state != VLCState.Stopped) return;

        _isOpening = false;
        _hasPlayedCurrent = true;
        _ended = true;
        _gestureMode = GestureMode.None;
        _pointerDown = false;
        _isScrubbing = false;
        _isVolumeScrubbing = false;
        CancelPendingClick();
        HideLoading();

        if (_durationMs > 0) _currentTimeMs = _durationMs;
        UpdateTimeUi(_currentTimeMs, _durationMs, force: true);
        RefreshPlayPauseUi();

        // Reaching the end clears any saved resume position (Android semantics).
        SaveCurrentProgress(notify: true, forceClear: true);

        if (_isMini)
        {
            ShowMiniControls(restartTimer: false);
        }
        else
        {
            ShowControls(restartTimer: false);
        }

        var next = _currentIndex + 1;
        if (_settings.Settings.AutoPlayNext && next < _queue.Count)
        {
            _pendingAutoNextIndex = next;
            _autoNextTimer.Stop();
            _autoNextTimer.Start();
            ShowIndicator("Up next: " + _queue[next].Title, IconGeometry("IconSkipNext"));
        }
        else if (next < _queue.Count)
        {
            ShowIndicator("Playback ended — press Next for the next video", IconGeometry("IconReplay"));
        }
        else
        {
            ShowIndicator("Playback ended", IconGeometry("IconReplay"));
        }
    }

    private void AutoNextTimer_Tick(object? sender, EventArgs e)
    {
        _autoNextTimer.Stop();
        var next = _pendingAutoNextIndex;
        _pendingAutoNextIndex = -1;
        if (_closing || next < 0) return;
        if (!_ended || next != _currentIndex + 1) return;
        if (!_settings.Settings.AutoPlayNext) return;
        if (next >= _queue.Count) return;
        PlayIndex(next);
    }

    private void ProgressTimer_Tick(object? sender, EventArgs e)
    {
        if (_closing || !_hasLoadedCurrent || _currentItem == null || _ended || _hasError || !_hasPlayedCurrent) return;
        if (SafeState() != VLCState.Playing) return;
        var position = _currentTimeMs;
        if (position <= 0) return;
        if (Math.Abs(position - _lastAutoSaveMs) < 2000) return;

        _lastAutoSaveMs = position;
        var length = _durationMs > 0 ? _durationMs : SafeLength();
        _settings.SavePlaybackProgress(_currentItem.Source, _currentItem.Title, position, length, forceClear: false, notify: false);
    }

    // ================================================================ Opening media and saving progress

    private void PlayIndex(int index)
    {
        if (_closing || _mediaPlayer == null || _libVLC == null) return;
        if (index < 0 || index >= _queue.Count) return;

        _autoNextTimer.Stop();
        _pendingAutoNextIndex = -1;
        CancelPendingClick();

        if (_hasLoadedCurrent)
        {
            SaveCurrentProgress(notify: true);
        }

        _hasLoadedCurrent = false;
        _hasPlayedCurrent = false;
        _ended = false;
        _hasError = false;
        _isOpening = true;
        _isScrubbing = false;
        _isVolumeScrubbing = false;
        _gestureMode = GestureMode.None;
        _pointerDown = false;
        if (GestureLayer.IsMouseCaptured) { try { GestureLayer.ReleaseMouseCapture(); } catch { /* ignore */ } }

        if (_menuOpen) MenuPopup.IsOpen = false;
        ErrorOverlay.Visibility = Visibility.Collapsed;
        LoadingText.Text = "Opening video…";
        LoadingOverlay.Visibility = Visibility.Visible;

        _currentIndex = index;
        var item = _queue[index];
        _currentItem = item;

        // Keep an external subtitle only when replaying the same queue item; clear it when moving to another video.
        if (_sessionSubtitleItemIndex != index || string.IsNullOrEmpty(_sessionSubtitlePath))
        {
            _sessionSubtitlePath = null;
            _sessionSubtitleItemIndex = -1;
            _pendingSubtitleReapply = false;
        }
        else
        {
            _pendingSubtitleReapply = true;
        }

        TitleText.Text = item.Title;
        MiniTitleText.Text = item.Title;
        Title = item.Title + " — Lumora Video Player";
        QueueText.Text = _queue.Count > 1
            ? $"Video {index + 1} of {_queue.Count}"
            : (item.IsNetwork ? "Online stream" : (string.IsNullOrWhiteSpace(item.FolderName) ? "Local video" : item.FolderName));
        QueueText.Visibility = string.IsNullOrEmpty(QueueText.Text) ? Visibility.Collapsed : Visibility.Visible;

        var resumeMs = _settings.GetResumePosition(item.Source);
        _currentTimeMs = resumeMs;
        _durationMs = item.DurationMs > 0 ? item.DurationMs : 0;
        _lastAutoSaveMs = resumeMs;
        _brightness = 0.5;

        DurationText.Text = _durationMs > 0 ? VideoItem.FormatDuration(_durationMs) : "0:00";
        PositionText.Text = VideoItem.FormatDuration(resumeMs);
        var initialFraction = _durationMs > 0 ? Math.Clamp((double)resumeMs / _durationMs, 0, 1) : 0;
        SeekBar.Value = initialFraction;
        MiniSeekBar.Value = initialFraction;

        try
        {
            _mediaPlayer.Stop();
        }
        catch
        {
            // Ignore stop failures from an idle player.
        }

        try { _mediaPlayer.Media = null!; } catch { /* ignore */ }
        try { _currentMedia?.Dispose(); } catch { /* ignore */ }
        _currentMedia = null;

        // DRM streaming-service links and YouTube pages are not media streams; fail fast with an
        // explanation instead of leaving the player stuck at 0:00.
        if (item.IsNetwork && Uri.TryCreate(item.Source, UriKind.Absolute, out var streamUri))
        {
            if (StreamUrlGuard.TryGetDrmService(streamUri, out var drmService))
            {
                ShowError(StreamUrlGuard.BuildMessage(drmService));
                return;
            }
            if (StreamUrlGuard.IsYouTubeUrl(streamUri))
            {
                ShowError(StreamUrlGuard.BuildYouTubeMessage());
                return;
            }
        }

        Media media;
        try
        {
            media = new Media(_libVLC, item.Source,
                item.IsNetwork ? FromType.FromLocation : FromType.FromPath, Array.Empty<string>());
            if (resumeMs >= 1500)
            {
                var seconds = (resumeMs / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
                media.AddOption(":start-time=" + seconds);
            }
            if (item.IsNetwork)
            {
                media.AddOption(":network-caching=1500");
            }
        }
        catch (Exception ex)
        {
            _isOpening = false;
            ShowError($"Unable to open \"{item.Title}\".\n{ex.Message}");
            return;
        }

        _currentMedia = media;
        _hasLoadedCurrent = true;

        // Remember this as the most recent video immediately.
        try { _settings.TouchLastVideo(item.Source, item.Title, resumeMs); } catch { /* ignore */ }

        ApplyInitialPlaybackOptions();
        RefreshPlayPauseUi();
        UpdateNavButtons();

        bool started;
        try
        {
            started = _mediaPlayer.Play(media);
        }
        catch (Exception ex)
        {
            started = false;
            _isOpening = false;
            ShowError($"Unable to play \"{item.Title}\".\n{ex.Message}");
            return;
        }

        if (!started)
        {
            _isOpening = false;
            ShowError($"Unable to play \"{item.Title}\".\nThe file may be missing, its format may not be supported, or the stream may be offline.");
            return;
        }

        if (resumeMs >= 1500)
        {
            ShowIndicator("Resuming at " + VideoItem.FormatDuration(resumeMs), IconGeometry("IconHistory"));
        }

        if (!_isMini)
        {
            if (!_controlsVisible) ShowControls(restartTimer: false);
            ScheduleAutoHide();
        }
        else
        {
            ShowMiniControls();
        }
    }

    private void ApplyInitialPlaybackOptions()
    {
        var mp = _mediaPlayer;
        if (mp == null) return;
        try
        {
            mp.Volume = _volume;
            mp.Mute = _muted;
            mp.SetRate((float)_playbackSpeed);
        }
        catch
        {
            // Best effort; options are re-applied once playback starts.
        }
    }

    private void ApplyVideoOutputOptions()
    {
        var mp = _mediaPlayer;
        if (mp == null || _closing) return;
        try
        {
            mp.Volume = _volume;
            mp.Mute = _muted;
            mp.SetRate((float)_playbackSpeed);
        }
        catch
        {
            // Ignore transient engine state errors.
        }
        ApplyBrightnessToPlayer();
        ApplyScaleModeToPlayer();
    }

    private void SaveCurrentProgress(bool notify, bool forceClear = false)
    {
        var item = _currentItem;
        if (item == null || !_hasLoadedCurrent) return;

        var clear = forceClear || _ended;
        if (!_hasPlayedCurrent && !clear) return;

        var position = _currentTimeMs;
        var length = _durationMs;
        var mp = _mediaPlayer;
        if (mp != null)
        {
            try
            {
                var engineTime = mp.Time;
                if (engineTime > 0 || position <= 0) position = engineTime;
                var engineLength = mp.Length;
                if (engineLength > 0) length = engineLength;
            }
            catch
            {
                // Fall back to the values tracked from engine events.
            }
        }

        if (position < 0) position = 0;
        if (_ended && length > 0) position = length;
        if (clear) position = Math.Max(position, length > 0 ? length : position);

        try
        {
            _settings.SavePlaybackProgress(item.Source, item.Title, position, length, clear, notify);
        }
        catch
        {
            // Persistence is best-effort.
        }
    }

    // ================================================================ Playback controls

    private VLCState SafeState()
    {
        var mp = _mediaPlayer;
        if (mp == null) return VLCState.NothingSpecial;
        try { return mp.State; }
        catch { return VLCState.NothingSpecial; }
    }

    private long SafeLength()
    {
        var mp = _mediaPlayer;
        if (mp == null) return 0;
        try
        {
            var length = mp.Length;
            return length > 0 ? length : 0;
        }
        catch
        {
            return 0;
        }
    }

    private bool IsActivelyPlaying()
    {
        if (_hasError || _ended || _closing) return false;
        if (_isOpening) return true;
        var state = SafeState();
        return state == VLCState.Playing || state == VLCState.Buffering || state == VLCState.Opening;
    }

    private bool IsScrubbingAny => _isScrubbing || _isVolumeScrubbing;

    private void RefreshPlayPauseUi()
    {
        if (PlayPauseButton == null) return;
        var state = SafeState();
        Geometry icon;
        if (_ended)
        {
            icon = IconGeometry("IconReplay");
        }
        else if (_hasError)
        {
            icon = IconGeometry("IconPlay");
        }
        else if (_isOpening || state == VLCState.Playing || state == VLCState.Opening || state == VLCState.Buffering)
        {
            icon = IconGeometry("IconPause");
        }
        else
        {
            icon = IconGeometry("IconPlay");
        }
        PlayPauseButton.Icon = icon;
        MiniPlayButton.Icon = icon;
    }

    private void UpdateNavButtons()
    {
        PreviousButton.IsEnabled = _currentIndex > 0;
        NextButton.IsEnabled = _currentIndex < _queue.Count - 1;
    }

    private void UpdateSpeedUi()
    {
        SpeedText.Text = FormatSpeed(_playbackSpeed);
        SpeedButton.ToolTip = "Playback speed: " + FormatSpeed(_playbackSpeed);
    }

    private static string FormatSpeed(double speed)
        => speed.ToString("0.0#", CultureInfo.InvariantCulture) + "x";

    private void UpdateScaleUi()
    {
        ScaleText.Text = ScaleModes.ShortNames[_scaleMode];
        ScaleButton.ToolTip = ScaleModes.Names[_scaleMode] + " — click or Ctrl+Mouse wheel to change";
    }

    private void UpdateVolumeUi()
    {
        var fraction = Math.Clamp(_volume / 100.0, 0, 1);
        if (Math.Abs(VolumeBar.Value - fraction) > 0.0001)
        {
            VolumeBar.Value = fraction;
        }
        var silenced = _muted || _volume <= 0;
        VolumeText.Text = silenced ? "Muted" : _volume + "%";
        MuteButton.Icon = IconGeometry(silenced ? "IconVolumeOff" : "IconVolume");
        MuteButton.ToolTip = silenced ? "Unmute (M)" : "Mute (M)";
    }

    private void UpdatePipUi()
    {
        if (PipButton == null) return;
        var enabled = _settings.Settings.PipEnabled;
        PipButton.IsEnabled = enabled;
        PipButton.ToolTip = enabled ? "Mini player (P)" : "Mini player is disabled in Settings";
    }

    private void UpdateFullscreenUi()
    {
        FullscreenButton.Icon = IconGeometry(_isFullscreen ? "IconFullscreenExit" : "IconFullscreen");
        FullscreenButton.ToolTip = _isFullscreen ? "Exit fullscreen (F11 / Esc)" : "Fullscreen (F11)";
        // Minimizing or maximizing a fullscreen player is meaningless: hide those two while fullscreen.
        if (MinimizeButton != null) MinimizeButton.Visibility = _isFullscreen ? Visibility.Collapsed : Visibility.Visible;
        if (MaximizeButton != null) MaximizeButton.Visibility = _isFullscreen ? Visibility.Collapsed : Visibility.Visible;
    }

    private void UpdateTimeUi(long timeMs, long lengthMs, bool force)
    {
        if (timeMs < 0) timeMs = 0;
        if (lengthMs > 0)
        {
            _durationMs = lengthMs;
            DurationText.Text = VideoItem.FormatDuration(lengthMs);
        }
        else
        {
            DurationText.Text = "0:00";
        }

        var busyScrubbing = _gestureMode == GestureMode.Seek || SeekBar.IsDragging || MiniSeekBar.IsDragging;
        if (force || (!_isScrubbing && !busyScrubbing))
        {
            PositionText.Text = VideoItem.FormatDuration(timeMs);
            if (lengthMs > 0)
            {
                var fraction = Math.Clamp((double)timeMs / lengthMs, 0, 1);
                SeekBar.Value = fraction;
                MiniSeekBar.Value = fraction;
            }
            else
            {
                SeekBar.Value = 0;
                MiniSeekBar.Value = 0;
            }
        }
    }

    private void TogglePlayPause()
    {
        if (_closing) return;
        var mp = _mediaPlayer;
        if (mp == null) return;

        if (_hasError)
        {
            PlayIndex(_currentIndex);
            return;
        }
        if (_ended)
        {
            PlayIndex(_currentIndex);
            return;
        }

        var state = SafeState();
        try
        {
            if (state == VLCState.Paused)
            {
                mp.SetPause(false);
            }
            else if (state == VLCState.Stopped || state == VLCState.NothingSpecial || state == VLCState.Ended || state == VLCState.Error)
            {
                if (_currentItem != null) PlayIndex(_currentIndex);
            }
            else
            {
                mp.SetPause(true);
            }
        }
        catch
        {
            // Ignore transient engine state errors.
        }

        if (_isMini) ShowMiniControls();
        else ShowControls();
        FocusOverlay();
    }

    private void SeekRelative(long deltaMs)
    {
        if (_closing || !_hasLoadedCurrent || _hasError || _ended || _gestureMode == GestureMode.Seek) return;
        var state = SafeState();
        if (state != VLCState.Playing && state != VLCState.Paused && state != VLCState.Buffering)
        {
            ShowIndicator("Seek is available once playback starts", null);
            return;
        }

        var current = _currentTimeMs;
        var mp = _mediaPlayer;
        if (mp != null)
        {
            try
            {
                var engineTime = mp.Time;
                if (engineTime > 0) current = engineTime;
            }
            catch { /* ignore */ }
        }

        var length = _durationMs > 0 ? _durationMs : SafeLength();
        var target = current + deltaMs;
        if (target < 0) target = 0;
        if (length > 0 && target > length) target = length;

        TrySeekTo(target, updateUi: true);
        ShowIndicator((deltaMs >= 0 ? "+" : "-") + VideoItem.FormatDuration(Math.Abs(deltaMs)),
            IconGeometry(deltaMs >= 0 ? "IconForward" : "IconReplay"));
        EnsureControlsVisibleForAction();
    }

    private void TrySeekTo(long targetMs, bool updateUi)
    {
        var mp = _mediaPlayer;
        if (mp == null || !_hasLoadedCurrent || _hasError) return;
        if (targetMs < 0) targetMs = 0;
        var length = _durationMs > 0 ? _durationMs : SafeLength();
        if (length > 0 && targetMs > length) targetMs = length;

        try
        {
            mp.SeekTo(TimeSpan.FromMilliseconds(targetMs));
        }
        catch
        {
            return;
        }

        _currentTimeMs = targetMs;
        if (updateUi)
        {
            UpdateTimeUi(targetMs, length, force: true);
        }
    }

    private void SetPlaybackSpeed(double speed, bool showIndicator = true)
    {
        if (Array.FindIndex(PlaybackSpeeds.Values, v => Math.Abs(v - speed) < 0.001) < 0) return;
        _playbackSpeed = speed;
        try { _mediaPlayer?.SetRate((float)speed); } catch { /* ignore */ }
        UpdateSpeedUi();
        if (showIndicator) ShowIndicator("Speed: " + FormatSpeed(speed), IconGeometry("IconSpeed"));
    }

    private void SetVolume(int value, bool persist, bool showIndicator, bool unmute)
    {
        var volume = Math.Clamp(value, 0, 100);
        _volume = volume;
        if (volume > 0)
        {
            _lastAudibleVolume = volume;
            if (unmute) _muted = false;
        }

        var mp = _mediaPlayer;
        if (mp != null)
        {
            try
            {
                mp.Volume = _volume;
                mp.Mute = _muted;
            }
            catch { /* ignore */ }
        }

        UpdateVolumeUi();
        if (showIndicator)
        {
            ShowIndicator("Volume: " + _volume + "%", IconGeometry(_muted || _volume <= 0 ? "IconVolumeOff" : "IconVolume"));
        }
        if (persist) PersistAudioSettings();
    }

    private void ToggleMute()
    {
        _muted = !_muted;
        if (!_muted && _volume == 0)
        {
            _volume = Math.Clamp(_lastAudibleVolume, 10, 100);
        }

        var mp = _mediaPlayer;
        if (mp != null)
        {
            try
            {
                mp.Volume = _volume;
                mp.Mute = _muted;
            }
            catch { /* ignore */ }
        }

        UpdateVolumeUi();
        PersistAudioSettings();
        ShowIndicator(_muted ? "Muted" : "Volume: " + _volume + "%",
            IconGeometry(_muted || _volume <= 0 ? "IconVolumeOff" : "IconVolume"));
        EnsureControlsVisibleForAction();
    }

    private void PersistAudioSettings()
    {
        try
        {
            _settings.Update(s =>
            {
                s.PlayerVolume = _volume;
                s.PlayerMuted = _muted;
            }, notify: false);
        }
        catch
        {
            // Best effort.
        }
    }

    private void ApplyBrightnessToPlayer()
    {
        var mp = _mediaPlayer;
        if (mp == null) return;
        try
        {
            var adjusted = Math.Abs(_brightness - 0.5) > 0.001;
            mp.SetAdjustInt(VideoAdjustOption.Enable, adjusted ? 1 : 0);
            if (adjusted)
            {
                // 50% is the neutral default (factor 1.0); the usable range maps to 0.2 .. 1.8.
                mp.SetAdjustFloat(VideoAdjustOption.Brightness, (float)(0.2 + _brightness * 1.6));
            }
        }
        catch
        {
            // Video adjustments are not available for every output/format.
        }
    }

    // ================================================================ Scale modes

    private void SetScaleMode(int mode, bool persist, bool showIndicator)
    {
        mode = ScaleModes.Clamp(mode);
        _scaleMode = mode;
        ApplyScaleModeToPlayer();
        UpdateScaleUi();
        if (persist)
        {
            try { _settings.Update(s => s.VideoScaleMode = mode); } catch { /* ignore */ }
        }
        if (showIndicator)
        {
            ShowIndicator(ScaleModes.Names[mode], IconGeometry("IconAspect"));
        }
    }

    private void CycleScaleMode(int direction)
    {
        var next = (_scaleMode + direction) % 3;
        if (next < 0) next += 3;
        SetScaleMode(next, persist: true, showIndicator: true);
    }

    private void ApplyScaleModeToPlayer()
    {
        var mp = _mediaPlayer;
        if (mp == null) return;
        try
        {
            switch (_scaleMode)
            {
                case ScaleModes.Fill:
                    mp.CropGeometry = null!;
                    mp.AspectRatio = GetVideoAreaAspect();
                    break;
                case ScaleModes.Zoom:
                    mp.AspectRatio = null!;
                    mp.CropGeometry = GetVideoAreaAspect();
                    break;
                default:
                    mp.AspectRatio = null!;
                    mp.CropGeometry = null!;
                    break;
            }
        }
        catch
        {
            // Some outputs reject an aspect change while switching; it is re-applied on the next Vout.
        }
    }

    private string GetVideoAreaAspect()
    {
        var width = VideoView.ActualWidth > 0 ? VideoView.ActualWidth : ActualWidth;
        var height = VideoView.ActualHeight > 0 ? VideoView.ActualHeight : ActualHeight;
        if (width <= 0 || height <= 0) return "16:9";
        var w = Math.Max(1, (int)Math.Round(width));
        var h = Math.Max(1, (int)Math.Round(height));
        var g = GreatestCommonDivisor(w, h);
        return (w / g) + ":" + (h / g);
    }

    private static int GreatestCommonDivisor(int a, int b)
    {
        a = Math.Abs(a);
        b = Math.Abs(b);
        while (b != 0)
        {
            var t = a % b;
            a = b;
            b = t;
        }
        return a == 0 ? 1 : a;
    }

    private void ScheduleScaleReapply()
    {
        if (_scaleMode == ScaleModes.Fit) return;
        _resizeScaleTimer.Stop();
        _resizeScaleTimer.Start();
    }

    private void ResizeScaleTimer_Tick(object? sender, EventArgs e)
    {
        _resizeScaleTimer.Stop();
        if (_closing || _scaleMode == ScaleModes.Fit) return;
        if (!_hasLoadedCurrent || _hasError) return;
        ApplyScaleModeToPlayer();
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_scaleMode == ScaleModes.Fit) return;
        ScheduleScaleReapply();
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (_closing || WindowOutline == null) return;
        UpdateWindowChrome();
        UpdateMaximizeIcon();
        if (_isMini || _cleanedUp) return;
        // Maximizing / restoring changes the video surface size: re-apply Fill/Zoom/Crop geometry.
        if (_scaleMode != ScaleModes.Fit) ScheduleScaleReapply();
    }

    /// <summary>
    /// The normal player has a slim dark frame and outline; fullscreen and a maximized window draw the
    /// video edge to edge so the content fills the whole working area.
    /// </summary>
    private void UpdateWindowChrome()
    {
        if (_closing || WindowOutline == null) return;
        bool edgeToEdge = _isFullscreen || (!_isMini && WindowState == WindowState.Maximized);
        WindowOutline.Visibility = edgeToEdge ? Visibility.Collapsed : Visibility.Visible;
        if (!_isMini)
        {
            var margin = edgeToEdge ? new Thickness(0) : new Thickness(6);
            if (VideoView.Margin != margin) VideoView.Margin = margin;
        }
    }

    private void UpdateMaximizeIcon()
    {
        if (MaximizeButton == null) return;
        MaximizeButton.Icon = IconGeometry(WindowState == WindowState.Maximized ? "IconRestore" : "IconMaximize");
    }

    // ================================================================ Popup menus (speed / scale / audio / subtitles)

    private Geometry IconGeometry(string key) => (Geometry)FindResource(key);

    private void OpenMenu(UIElement anchor, string header, IReadOnlyList<MenuOption> options, bool placeBelow)
    {
        CancelPendingClick();
        _autoHideTimer.Stop();
        _miniHideTimer.Stop();

        MenuHeader.Text = header;
        MenuPanel.Children.Clear();

        foreach (var option in options)
        {
            var opt = option;
            var button = new Button
            {
                Style = (Style)FindResource("PopupMenuButtonStyle"),
                Focusable = false,
                IsTabStop = false,
                IsEnabled = opt.IsEnabled
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            if (opt.IsSelected)
            {
                var check = new System.Windows.Shapes.Path
                {
                    Data = IconGeometry("IconCheck"),
                    Width = 16,
                    Height = 16,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center
                };
                check.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "PrimaryLightBrush");
                Grid.SetColumn(check, 0);
                grid.Children.Add(check);
            }

            var label = new TextBlock
            {
                Text = opt.Label,
                FontSize = 13,
                FontWeight = opt.IsSelected ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            label.SetResourceReference(TextBlock.ForegroundProperty, opt.IsSelected ? "PrimaryLightBrush" : "TextPrimaryBrush");
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);

            button.Content = grid;
            button.Click += (_, _) =>
            {
                MenuPopup.IsOpen = false;
                opt.Invoke?.Invoke();
            };
            MenuPanel.Children.Add(button);
        }

        MenuPopup.PlacementTarget = anchor;
        MenuPopup.Placement = placeBelow ? PlacementMode.Bottom : PlacementMode.Top;
        MenuPopup.HorizontalOffset = 0;
        MenuPopup.VerticalOffset = 0;
        _menuOpen = true;
        MenuPopup.IsOpen = true;
    }

    private void MenuPopup_Closed(object? sender, EventArgs e)
    {
        _menuOpen = false;
        if (_closing) return;
        if (_isMini)
        {
            ShowMiniControls();
        }
        else if (_controlsVisible)
        {
            if (IsActivelyPlaying()) ScheduleAutoHide();
        }
        FocusOverlay();
    }

    private void Speed_Click(object sender, RoutedEventArgs e)
    {
        var options = new List<MenuOption>();
        for (var i = 0; i < PlaybackSpeeds.Values.Length; i++)
        {
            var speed = PlaybackSpeeds.Values[i];
            options.Add(new MenuOption(PlaybackSpeeds.Labels[i], Math.Abs(speed - _playbackSpeed) < 0.001,
                () => SetPlaybackSpeed(speed)));
        }
        OpenMenu((UIElement)sender, "Playback speed", options, placeBelow: false);
    }

    private void Scale_Click(object sender, RoutedEventArgs e)
    {
        var options = new List<MenuOption>
        {
            new(ScaleModes.Names[ScaleModes.Fit], _scaleMode == ScaleModes.Fit, () => SetScaleMode(ScaleModes.Fit, true, true)),
            new(ScaleModes.Names[ScaleModes.Fill], _scaleMode == ScaleModes.Fill, () => SetScaleMode(ScaleModes.Fill, true, true)),
            new(ScaleModes.Names[ScaleModes.Zoom], _scaleMode == ScaleModes.Zoom, () => SetScaleMode(ScaleModes.Zoom, true, true))
        };
        OpenMenu((UIElement)sender, "Video scale", options, placeBelow: false);
    }

    private void Audio_Click(object sender, RoutedEventArgs e)
    {
        var options = new List<MenuOption>();
        var mp = _mediaPlayer;
        if (mp != null)
        {
            try
            {
                var tracks = mp.AudioTrackDescription;
                var current = mp.AudioTrack;
                if (tracks != null && tracks.Length > 0)
                {
                    foreach (var track in tracks)
                    {
                        var id = track.Id;
                        var name = string.IsNullOrWhiteSpace(track.Name)
                            ? (id < 0 ? "Audio off" : "Audio track " + id)
                            : track.Name;
                        options.Add(new MenuOption(name, id == current, () => SelectAudioTrack(id, name)));
                    }
                }
            }
            catch
            {
                // Fall through to the empty placeholder below.
            }
        }

        if (options.Count == 0)
        {
            options.Add(new MenuOption("No audio tracks available", false, null));
        }
        OpenMenu((UIElement)sender, "Audio track", options, placeBelow: true);
    }

    private void SelectAudioTrack(int id, string name)
    {
        var mp = _mediaPlayer;
        if (mp == null) return;
        try
        {
            mp.SetAudioTrack(id);
            ShowIndicator(id < 0 ? "Audio off" : "Audio: " + name, IconGeometry("IconAudio"));
        }
        catch
        {
            ShowIndicator("Could not change the audio track", IconGeometry("IconAudio"));
        }
    }

    private static bool IsDisableTrackName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        return name.Contains("Disable", StringComparison.OrdinalIgnoreCase) ||
               name.Contains("None", StringComparison.OrdinalIgnoreCase);
    }

    private void Subtitles_Click(object sender, RoutedEventArgs e)
    {
        var options = new List<MenuOption>();
        var mp = _mediaPlayer;
        var current = -1;
        var tracks = new List<(int Id, string Name)>();

        if (mp != null)
        {
            try
            {
                current = mp.Spu;
                var descriptions = mp.SpuDescription;
                if (descriptions != null)
                {
                    foreach (var track in descriptions)
                    {
                        if (track.Id < 0 || IsDisableTrackName(track.Name)) continue;
                        var name = string.IsNullOrWhiteSpace(track.Name) ? "Subtitle " + track.Id : track.Name;
                        tracks.Add((track.Id, name));
                    }
                }
            }
            catch
            {
                // Treat as no embedded subtitle tracks.
            }
        }

        var selectedOff = current < 0 || !tracks.Any(t => t.Id == current);
        options.Add(new MenuOption("Subtitles off", selectedOff, () => SelectSubtitle(-1, "Subtitles off")));
        foreach (var track in tracks)
        {
            var id = track.Id;
            var name = track.Name;
            options.Add(new MenuOption(name, id == current, () => SelectSubtitle(id, name)));
        }
        options.Add(new MenuOption("Load subtitle file…", false, LoadExternalSubtitle));

        OpenMenu((UIElement)sender, "Subtitles", options, placeBelow: true);
    }

    private void SelectSubtitle(int id, string name)
    {
        var mp = _mediaPlayer;
        if (mp == null) return;
        try
        {
            mp.SetSpu(id);
            ShowIndicator(id < 0 ? "Subtitles off" : "Subtitles: " + name, IconGeometry("IconSubtitles"));
        }
        catch
        {
            ShowIndicator("Could not change the subtitle track", IconGeometry("IconSubtitles"));
        }
    }

    private void LoadExternalSubtitle()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Load subtitle file…",
            Filter = "Subtitle files (*.srt;*.ass;*.ssa;*.vtt;*.sub;*.idx;*.sup)|*.srt;*.ass;*.ssa;*.vtt;*.sub;*.idx;*.sup|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true) return;

        var mp = _mediaPlayer;
        if (mp == null) return;
        try
        {
            var fullPath = System.IO.Path.GetFullPath(dialog.FileName);
            var uri = new Uri(fullPath).AbsoluteUri;
            var ok = mp.AddSlave(MediaSlaveType.Subtitle, uri, true);
            if (ok)
            {
                _sessionSubtitlePath = fullPath;
                _sessionSubtitleItemIndex = _currentIndex;
                _pendingSubtitleReapply = false;
            }
            ShowIndicator(ok ? "Subtitle file loaded" : "Could not load subtitle file", IconGeometry("IconSubtitles"));
        }
        catch
        {
            ShowIndicator("Could not load subtitle file", IconGeometry("IconSubtitles"));
        }
        EnsureControlsVisibleForAction();
        FocusOverlay();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        _autoHideTimer.Stop();
        var wasPlaying = !_hasError && !_ended && !_isOpening &&
                         (SafeState() == VLCState.Playing || SafeState() == VLCState.Buffering || SafeState() == VLCState.Opening);
        if (wasPlaying)
        {
            try { _mediaPlayer?.SetPause(true); } catch { /* ignore */ }
        }

        try
        {
            SettingsRequested?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            if (wasPlaying && !_closing && SafeState() == VLCState.Paused)
            {
                try { _mediaPlayer?.SetPause(false); } catch { /* ignore */ }
            }
            if (!_closing)
            {
                SyncSettingsFromService();
                if (_isMini) ShowMiniControls();
                else ShowControls();
                FocusOverlay();
            }
        }
    }

    // ================================================================ Window modes: fullscreen, mini player

    private void TopBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || _isMini) return;
        CancelPendingClick();

        if (e.ClickCount == 2)
        {
            // Title-bar convention on Windows: double-click maximizes / restores. Fullscreen stays
            // reachable with F11, the fullscreen button, or a double-click while already fullscreen.
            if (_isFullscreen) ExitFullscreen();
            else ToggleMaximize();
            e.Handled = true;
            return;
        }

        if (_isFullscreen) return;

        if (WindowState == WindowState.Maximized)
        {
            // Restore under the cursor, then continue the drag.
            var mouseScreen = PointToScreen(e.GetPosition(this));
            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget != null)
            {
                mouseScreen = source.CompositionTarget.TransformFromDevice.Transform(mouseScreen);
            }
            var work = GetScreenBoundsDip(useWorkingArea: true);
            var ratio = ActualWidth > 0 ? e.GetPosition(this).X / ActualWidth : 0.5;
            var restoreWidth = RestoreBounds.Width > 0 ? RestoreBounds.Width : Width;
            WindowState = WindowState.Normal;
            var left = mouseScreen.X - restoreWidth * ratio;
            left = Math.Min(Math.Max(left, work.Left - restoreWidth + 160), work.Right - 160);
            Left = left;
            Top = Math.Max(work.Top, Math.Min(mouseScreen.Y - 20, work.Bottom - 80));
        }

        try { DragMove(); } catch { /* ignore */ }
        if (_closing) return;
        if (!_isFullscreen && !_isMini && WindowState == WindowState.Normal)
        {
            // Keep the whole player, including its control bar, inside the working area after a drag.
            WindowPlacement.ConstrainToWorkArea(this, _normalMinWidth, _normalMinHeight);
        }
        if (_scaleMode != ScaleModes.Fit) ScheduleScaleReapply();
        ShowControls();
    }

    private void ToggleMaximize()
    {
        if (_closing || _isMini || _isFullscreen) return;
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        if (_closing) return;
        CancelPendingClick();
        // A fullscreen or mini player has no taskbar presence of its own, so return to the normal
        // window first and then minimize it.
        if (_isFullscreen) ExitFullscreen();
        if (_isMini) ExitMiniMode();
        WindowState = WindowState.Minimized;
    }

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        if (_isFullscreen) return;
        ToggleMaximize();
    }

    private void WindowClose_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        // Same path as Esc / Back / Alt+F4: honours Auto PIP on Close while a video is playing.
        Close();
    }

    private Rect GetScreenBoundsDip(bool useWorkingArea)
    {
        // Monitor geometry is read in physical pixels and converted with the monitor's live DPI,
        // which stays correct at 125% / 150% / 175% Windows display scaling.
        try
        {
            return useWorkingArea ? WindowPlacement.GetWorkAreaDip(this) : WindowPlacement.GetMonitorBoundsDip(this);
        }
        catch
        {
            return SystemParameters.WorkArea;
        }
    }

    private Rect ClampBoundsToWorkArea(Rect bounds)
    {
        try
        {
            var work = GetScreenBoundsDip(useWorkingArea: true);
            return WindowPlacement.ClampBounds(bounds, work, Math.Min(_normalMinWidth, 320), Math.Min(_normalMinHeight, 200));
        }
        catch
        {
            return bounds;
        }
    }

    private void PlayerWindow_DpiChanged(object sender, DpiChangedEventArgs e)
    {
        // Let WPF finish applying the new scale factor, then keep the player inside the new working area.
        Dispatcher.BeginInvoke(new Action(HandleDpiChangedAfterScaleChange), DispatcherPriority.Background);
    }

    private void HandleDpiChangedAfterScaleChange()
    {
        if (_closing || _cleanedUp) return;
        try
        {
            if (_isFullscreen)
            {
                var bounds = GetScreenBoundsDip(useWorkingArea: false);
                Left = bounds.Left;
                Top = bounds.Top;
                Width = bounds.Width;
                Height = bounds.Height;
            }
            else if (_isMini)
            {
                var work = GetScreenBoundsDip(useWorkingArea: true);
                if (work.Width <= 0 || work.Height <= 0) return;
                if (Width > work.Width) Width = work.Width;
                if (Height > work.Height) Height = work.Height;
                if (Left < work.Left) Left = work.Left;
                if (Top < work.Top) Top = work.Top;
                if (Left + Width > work.Right) Left = Math.Max(work.Left, work.Right - Width);
                if (Top + Height > work.Bottom) Top = Math.Max(work.Top, work.Bottom - Height);
            }
            else
            {
                var work = GetScreenBoundsDip(useWorkingArea: true);
                if (work.Width <= 0 || work.Height <= 0) return;
                _normalMinWidth = Math.Min(DefaultMinWidth, Math.Max(200, work.Width));
                _normalMinHeight = Math.Min(DefaultMinHeight, Math.Max(120, work.Height));
                if (WindowState == WindowState.Normal)
                {
                    MinWidth = _normalMinWidth;
                    MinHeight = _normalMinHeight;
                    double width = Math.Max(MinWidth, Math.Min(Width, work.Width));
                    double height = Math.Max(MinHeight, Math.Min(Height, work.Height));
                    if (Math.Abs(width - Width) > 0.5) Width = width;
                    if (Math.Abs(height - Height) > 0.5) Height = height;
                    if (work.Width >= width) Left = Math.Min(Math.Max(Left, work.Left), work.Right - width);
                    else Left = work.Left;
                    if (work.Height >= height) Top = Math.Min(Math.Max(Top, work.Top), work.Bottom - height);
                    else Top = work.Top;
                }
            }
            if (_scaleMode != ScaleModes.Fit) ScheduleScaleReapply();
        }
        catch
        {
            // Best effort; the window remains usable even if a monitor reports unusual metrics.
        }
    }

    private void ToggleFullscreen()
    {
        if (_closing) return;
        CancelPendingClick();
        if (_isMini) return;
        if (_isFullscreen) ExitFullscreen();
        else EnterFullscreen();
    }

    private void EnterFullscreen()
    {
        if (_isFullscreen || _isMini || _closing) return;
        if (_menuOpen) MenuPopup.IsOpen = false;
        CancelPendingClick();

        _wasMaximizedBeforeFullscreen = WindowState == WindowState.Maximized;
        _restoreBoundsBeforeFullscreen = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;

        _isFullscreen = true;
        if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
        try { ResizeMode = ResizeMode.NoResize; } catch { /* ignore */ }
        Topmost = true;

        var bounds = GetScreenBoundsDip(useWorkingArea: false);
        Left = bounds.Left;
        Top = bounds.Top;
        Width = bounds.Width;
        Height = bounds.Height;

        UpdateWindowChrome();
        _lastGestureSeekSentMs = -1;

        UpdateFullscreenUi();
        RefreshPlayPauseUi();
        if (_scaleMode != ScaleModes.Fit) ScheduleScaleReapply();
        ShowControls();
        FocusOverlay();
    }

    private void ExitFullscreenCore()
    {
        if (!_isFullscreen) return;
        _isFullscreen = false;
        Topmost = false;
        try { ResizeMode = ResizeMode.CanResize; } catch { /* ignore */ }

        var bounds = ClampBoundsToWorkArea(_restoreBoundsBeforeFullscreen);
        if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
        if (bounds.Width > 100 && bounds.Height > 100)
        {
            Left = bounds.Left;
            Top = bounds.Top;
            Width = bounds.Width;
            Height = bounds.Height;
        }
        if (_wasMaximizedBeforeFullscreen) WindowState = WindowState.Maximized;
        UpdateWindowChrome();
        if (_scaleMode != ScaleModes.Fit) ScheduleScaleReapply();
    }

    private void ExitFullscreen()
    {
        if (!_isFullscreen) return;
        CancelPendingClick();
        ExitFullscreenCore();
        UpdateFullscreenUi();
        RefreshPlayPauseUi();
        ShowControls();
        FocusOverlay();
    }

    private void ToggleMiniMode()
    {
        if (_closing) return;
        CancelPendingClick();
        if (_isMini)
        {
            ExitMiniMode();
            return;
        }
        if (!_settings.Settings.PipEnabled)
        {
            ShowIndicator("Mini player is disabled in Settings", IconGeometry("IconPip"));
            return;
        }
        EnterMiniMode();
    }

    private void EnterMiniMode()
    {
        if (_isMini || _closing) return;
        if (!_settings.Settings.PipEnabled)
        {
            ShowIndicator("Mini player is disabled in Settings", IconGeometry("IconPip"));
            return;
        }

        CancelPendingClick();
        _singleClickTimer.Stop();
        if (_menuOpen) MenuPopup.IsOpen = false;

        var wasFullscreen = _isFullscreen;
        if (_isFullscreen)
        {
            ExitFullscreenCore();
        }

        _preMiniWasFullscreen = wasFullscreen;
        _preMiniMaximized = WindowState == WindowState.Maximized;
        _preMiniBounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;

        _isMini = true;
        if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
        Topmost = true;
        try { ResizeMode = ResizeMode.NoResize; } catch { /* ignore */ }

        var workArea = GetScreenBoundsDip(useWorkingArea: true);
        // The normal player enforces a 640x360 minimum; relax it so the mini window can actually shrink.
        MinWidth = Math.Min(MiniMinWidth, Math.Max(160, workArea.Width));
        MinHeight = Math.Min(MiniMinHeight, Math.Max(90, workArea.Height));

        var width = Math.Min(workArea.Width, Math.Clamp(workArea.Width * 0.24, 336, 440));
        width = Math.Max(MinWidth, width);
        var height = width * 9.0 / 16.0;
        if (height > workArea.Height * 0.5 || height > workArea.Height)
        {
            height = Math.Min(workArea.Height, workArea.Height * 0.5);
            width = Math.Max(MinWidth, Math.Min(workArea.Width, height * 16.0 / 9.0));
            height = Math.Max(MinHeight, width * 9.0 / 16.0);
        }
        height = Math.Max(MinHeight, Math.Min(height, workArea.Height));
        Left = workArea.Right - width - 18;
        if (Left < workArea.Left) Left = workArea.Left;
        Top = workArea.Bottom - height - 18;
        if (Top < workArea.Top) Top = workArea.Top;
        Width = width;
        Height = height;

        _autoHideTimer.Stop();
        _autoNextTimer.Stop();
        _pendingAutoNextIndex = -1;

        ControlsLayer.Visibility = Visibility.Collapsed;
        _controlsVisible = false;
        MiniControlsLayer.Visibility = Visibility.Visible;
        _miniControlsVisible = true;

        WindowOutline.Visibility = Visibility.Visible;
        VideoView.Margin = new Thickness(6);
        OverlayRoot.Cursor = Cursors.Arrow;

        UpdateFullscreenUi();
        RefreshPlayPauseUi();
        if (_scaleMode != ScaleModes.Fit) ScheduleScaleReapply();
        ShowMiniControls();
        FocusOverlay();
    }

    private void ExitMiniMode()
    {
        if (!_isMini) return;
        CancelPendingClick();
        _miniHideTimer.Stop();
        if (_menuOpen) MenuPopup.IsOpen = false;

        var restoreFullscreen = _preMiniWasFullscreen;
        var restoreMaximized = _preMiniMaximized;
        var bounds = _preMiniBounds;
        _preMiniWasFullscreen = false;
        _preMiniMaximized = false;

        _isMini = false;
        _miniControlsVisible = false;
        MiniControlsLayer.Visibility = Visibility.Collapsed;
        ControlsLayer.Visibility = Visibility.Visible;
        _controlsVisible = true;

        Topmost = false;
        try { ResizeMode = ResizeMode.CanResize; } catch { /* ignore */ }
        MinWidth = _normalMinWidth;
        MinHeight = _normalMinHeight;
        bounds = ClampBoundsToWorkArea(bounds);
        if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
        if (bounds.Width > 100 && bounds.Height > 100)
        {
            Left = bounds.Left;
            Top = bounds.Top;
            Width = bounds.Width;
            Height = bounds.Height;
        }
        if (restoreMaximized) WindowState = WindowState.Maximized;

        OverlayRoot.Cursor = Cursors.Arrow;
        UpdateFullscreenUi();
        RefreshPlayPauseUi();

        if (restoreFullscreen)
        {
            EnterFullscreen();
        }
        else
        {
            if (_scaleMode != ScaleModes.Fit) ScheduleScaleReapply();
            ShowControls();
            FocusOverlay();
        }
    }

    private void MiniRestore_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        ExitMiniMode();
    }

    private void MiniClose_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        _allowRealClose = true;
        Close();
    }

    private void MiniChrome_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || !_isMini) return;
        CancelPendingClick();
        if (e.ClickCount == 2)
        {
            ExitMiniMode();
            e.Handled = true;
            return;
        }
        ShowMiniControls(restartTimer: false);
        try { DragMove(); } catch { /* ignore */ }
        if (_closing) return;
        if (_isMini)
        {
            // Keep the mini player parked inside the working area, above the taskbar.
            WindowPlacement.ConstrainToWorkArea(this, Math.Min(MiniMinWidth, Width), Math.Min(MiniMinHeight, Height));
            ShowMiniControls();
        }
    }

    // ================================================================ Overlay auto-hide and visibility

    private void ShowControls(bool restartTimer = true)
    {
        if (_closing || _cleanedUp) return;
        if (_isMini)
        {
            ShowMiniControls(restartTimer);
            return;
        }
        if (!_controlsVisible)
        {
            ControlsLayer.Visibility = Visibility.Visible;
            _controlsVisible = true;
        }
        OverlayRoot.Cursor = Cursors.Arrow;

        if (!restartTimer || !IsActivelyPlaying() || IsScrubbingAny || _menuOpen)
        {
            _autoHideTimer.Stop();
            return;
        }
        ScheduleAutoHide();
    }

    private void ScheduleAutoHide()
    {
        _autoHideTimer.Stop();
        if (_closing || _isMini || _menuOpen || IsScrubbingAny || _gestureMode != GestureMode.None || _pointerDown) return;
        if (!_controlsVisible || !IsActivelyPlaying()) return;
        _autoHideTimer.Start();
    }

    private void AutoHideTimer_Tick(object? sender, EventArgs e)
    {
        _autoHideTimer.Stop();
        if (_closing || _isMini || !_controlsVisible) return;
        if (_menuOpen || IsScrubbingAny || _gestureMode != GestureMode.None || _pointerDown)
        {
            ScheduleAutoHide();
            return;
        }
        if (!IsActivelyPlaying()) return;
        if ((DateTime.UtcNow - _lastMouseMoveUtc).TotalMilliseconds < 450)
        {
            ScheduleAutoHide();
            return;
        }

        ControlsLayer.Visibility = Visibility.Collapsed;
        _controlsVisible = false;
        OverlayRoot.Cursor = Cursors.None;
    }

    private void ShowMiniControls(bool restartTimer = true)
    {
        if (_closing || _cleanedUp || !_isMini) return;
        if (!_miniControlsVisible)
        {
            MiniControlsLayer.Visibility = Visibility.Visible;
            _miniControlsVisible = true;
        }
        OverlayRoot.Cursor = Cursors.Arrow;
        _miniHideTimer.Stop();
        if (restartTimer && !IsScrubbingAny && !_menuOpen)
        {
            _miniHideTimer.Start();
        }
    }

    private void MiniHideTimer_Tick(object? sender, EventArgs e)
    {
        _miniHideTimer.Stop();
        if (_closing || !_isMini || !_miniControlsVisible || _menuOpen || IsScrubbingAny) return;
        if ((DateTime.UtcNow - _lastMouseMoveUtc).TotalMilliseconds < 350)
        {
            _miniHideTimer.Start();
            return;
        }
        MiniControlsLayer.Visibility = Visibility.Collapsed;
        _miniControlsVisible = false;
        OverlayRoot.Cursor = Cursors.None;
    }

    private void ToggleControls()
    {
        if (_closing) return;
        if (_isMini)
        {
            if (_miniControlsVisible)
            {
                MiniControlsLayer.Visibility = Visibility.Collapsed;
                _miniControlsVisible = false;
                OverlayRoot.Cursor = Cursors.None;
                _miniHideTimer.Stop();
            }
            else
            {
                ShowMiniControls();
            }
            return;
        }

        if (_controlsVisible)
        {
            ControlsLayer.Visibility = Visibility.Collapsed;
            _controlsVisible = false;
            OverlayRoot.Cursor = Cursors.None;
            _autoHideTimer.Stop();
        }
        else
        {
            ShowControls();
        }
    }

    private void EnsureControlsVisibleForAction()
    {
        if (_closing) return;
        if (_isMini)
        {
            ShowMiniControls();
            return;
        }
        if (!_controlsVisible)
        {
            ShowControls();
        }
        else if (IsActivelyPlaying())
        {
            ScheduleAutoHide();
        }
    }

    private void CancelPendingClick()
    {
        _singleClickTimer?.Stop();
    }

    private void SingleClickTimer_Tick(object? sender, EventArgs e)
    {
        _singleClickTimer.Stop();
        if (_closing || _pointerDown || _gestureMode != GestureMode.None || _menuOpen) return;
        ToggleControls();
    }

    private void OverlayRoot_MouseEnter(object sender, MouseEventArgs e)
    {
        _lastMouseMoveUtc = DateTime.UtcNow;
        if (_closing || _menuOpen) return;
        if (_isMini)
        {
            ShowMiniControls();
        }
        else if (!_controlsVisible)
        {
            ShowControls();
        }
        else if (IsActivelyPlaying() && !IsScrubbingAny)
        {
            ScheduleAutoHide();
        }
    }

    private void OverlayRoot_MouseMove(object sender, MouseEventArgs e)
    {
        _lastMouseMoveUtc = DateTime.UtcNow;
        if (_closing || _menuOpen) return;

        if (_isMini)
        {
            if (!_miniControlsVisible && !_isScrubbing && _gestureMode == GestureMode.None)
            {
                ShowMiniControls();
            }
            else if (_miniControlsVisible && !IsScrubbingAny && _gestureMode == GestureMode.None && !_pointerDown)
            {
                _miniHideTimer.Stop();
                _miniHideTimer.Start();
            }
            return;
        }

        if (!_controlsVisible && _gestureMode == GestureMode.None && !_pointerDown)
        {
            ShowControls();
        }
        else if (_controlsVisible && IsActivelyPlaying() && !IsScrubbingAny && _gestureMode == GestureMode.None && !_pointerDown)
        {
            ScheduleAutoHide();
        }
    }

    private void OverlayRoot_MouseLeave(object sender, MouseEventArgs e)
    {
        if (_closing || _menuOpen || IsScrubbingAny) return;
        if (_isMini && _pointerDown) return;
        if (_isMini && _miniControlsVisible)
        {
            MiniControlsLayer.Visibility = Visibility.Collapsed;
            _miniControlsVisible = false;
            OverlayRoot.Cursor = Cursors.None;
            _miniHideTimer.Stop();
        }
    }

    private void FocusOverlay()
    {
        if (_closing || _cleanedUp) return;
        try
        {
            if (OverlayRoot == null) return;
            OverlayRoot.Focus();
            Keyboard.Focus(OverlayRoot);
        }
        catch
        {
            // Ignore focus failures while the window is closing or inactive.
        }
    }

    // ================================================================ Keyboard and mouse wheel

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e) => HandlePreviewKey(e);

    private void OverlayRoot_PreviewKeyDown(object sender, KeyEventArgs e) => HandlePreviewKey(e);

    private void HandlePreviewKey(KeyEventArgs e)
    {
        if (_closing || _cleanedUp) return;
        if (e.Handled) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;

        if (_menuOpen)
        {
            if (key == Key.Escape)
            {
                e.Handled = true;
                MenuPopup.IsOpen = false;
            }
            return;
        }

        // Leave Alt+<key> combinations (for example Alt+F4) to the system.
        if ((modifiers & ModifierKeys.Alt) == ModifierKeys.Alt) return;

        switch (key)
        {
            case Key.Space:
            case Key.K:
                if (modifiers == ModifierKeys.None)
                {
                    e.Handled = true;
                    TogglePlayPause();
                }
                break;

            case Key.Left:
                if (modifiers == ModifierKeys.None)
                {
                    e.Handled = true;
                    SeekRelative(-_settings.Settings.SkipSeconds * 1000L);
                }
                break;

            case Key.Right:
                if (modifiers == ModifierKeys.None)
                {
                    e.Handled = true;
                    SeekRelative(_settings.Settings.SkipSeconds * 1000L);
                }
                break;

            case Key.Up:
                if (modifiers == ModifierKeys.None)
                {
                    e.Handled = true;
                    SetVolume(_volume + 5, persist: true, showIndicator: true, unmute: true);
                    EnsureControlsVisibleForAction();
                }
                break;

            case Key.Down:
                if (modifiers == ModifierKeys.None)
                {
                    e.Handled = true;
                    SetVolume(_volume - 5, persist: true, showIndicator: true, unmute: true);
                    EnsureControlsVisibleForAction();
                }
                break;

            case Key.M:
                if (modifiers == ModifierKeys.None)
                {
                    e.Handled = true;
                    ToggleMute();
                }
                break;

            case Key.F:
            case Key.F11:
                if (modifiers == ModifierKeys.None)
                {
                    e.Handled = true;
                    ToggleFullscreen();
                }
                break;

            case Key.P:
                if (modifiers == ModifierKeys.None)
                {
                    e.Handled = true;
                    ToggleMiniMode();
                }
                break;

            case Key.Escape:
                e.Handled = true;
                if (_isFullscreen) ExitFullscreen();
                else if (_isMini) ExitMiniMode();
                else Close(); // Honours Auto PIP on Close.
                break;

            case Key.MediaPlayPause:
                e.Handled = true;
                TogglePlayPause();
                break;

            case Key.MediaNextTrack:
                e.Handled = true;
                PlayRelative(1);
                break;

            case Key.MediaPreviousTrack:
                e.Handled = true;
                PlayRelative(-1);
                break;
        }
    }

    private void OverlayRoot_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_closing) return;
        CancelPendingClick();

        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            var s = _settings.Settings;
            if (s.GestureControl && s.PinchToFit)
            {
                CycleScaleMode(e.Delta > 0 ? 1 : -1);
                e.Handled = true;
            }
            return;
        }

        if (e.Delta == 0) return;
        var step = e.Delta > 0 ? 5 : -5;
        SetVolume(_volume + step, persist: true, showIndicator: true, unmute: true);
        EnsureControlsVisibleForAction();
        e.Handled = true;
    }

    // ================================================================ Pointer gestures

    private void GestureLayer_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_closing || e.ChangedButton != MouseButton.Left) return;
        CancelPendingClick();
        FocusOverlay();
        var pos = e.GetPosition(GestureLayer);

        if (_isMini)
        {
            if (e.ClickCount == 2)
            {
                _pointerDown = false;
                _miniPointerCandidate = false;
                ExitMiniMode();
                e.Handled = true;
                return;
            }

            _pointerDown = true;
            _miniPointerCandidate = true;
            _miniDragged = false;
            _gestureMode = GestureMode.None;
            _gestureMoved = false;
            _gestureStartPoint = pos;
            try { GestureLayer.CaptureMouse(); } catch { /* ignore */ }
            e.Handled = true;
            return;
        }

        if (e.ClickCount == 2)
        {
            _pointerDown = false;
            _gestureMode = GestureMode.None;
            _gestureMoved = false;
            if (GestureLayer.IsMouseCaptured)
            {
                try { GestureLayer.ReleaseMouseCapture(); } catch { /* ignore */ }
            }
            HandleDoubleClickSeek(pos.X);
            e.Handled = true;
            return;
        }

        _pointerDown = true;
        _miniPointerCandidate = false;
        _miniDragged = false;
        _gestureMoved = false;
        _gestureMode = GestureMode.None;
        _gestureStartPoint = pos;
        _gestureStartPositionMs = _currentTimeMs;
        _gestureStartVolume = _volume;
        _gestureStartBrightness = _brightness;
        try { GestureLayer.CaptureMouse(); } catch { /* ignore */ }
        e.Handled = true;
    }

    private void GestureLayer_MouseMove(object sender, MouseEventArgs e)
    {
        if (_closing) return;
        var pos = e.GetPosition(GestureLayer);

        if (_isMini)
        {
            if (!_pointerDown) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                FinishMiniPointer(toggleIfClick: false);
                return;
            }

            if (_miniPointerCandidate && !_miniDragged &&
                (Math.Abs(pos.X - _gestureStartPoint.X) > 4.0 || Math.Abs(pos.Y - _gestureStartPoint.Y) > 4.0))
            {
                // DragMove blocks until the mouse button is released, letting the user park the mini player anywhere.
                _miniPointerCandidate = false;
                _miniDragged = true;
                _pointerDown = false;
                if (GestureLayer.IsMouseCaptured)
                {
                    try { GestureLayer.ReleaseMouseCapture(); } catch { /* ignore */ }
                }
                try { DragMove(); } catch { /* ignore */ }
                _miniDragged = false;
                if (!_closing && _isMini)
                {
                    WindowPlacement.ConstrainToWorkArea(this, Math.Min(MiniMinWidth, Width), Math.Min(MiniMinHeight, Height));
                    ShowMiniControls();
                }
            }
            return;
        }

        if (!_pointerDown) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            EndFullGesture(fromMouseUp: false);
            return;
        }

        var dx = pos.X - _gestureStartPoint.X;
        var dy = pos.Y - _gestureStartPoint.Y;

        if (_gestureMode == GestureMode.None)
        {
            if (Math.Abs(dx) < GestureThreshold && Math.Abs(dy) < GestureThreshold) return;
            _gestureMoved = true;
            var s = _settings.Settings;
            if (!s.GestureControl) return;

            if (Math.Abs(dx) > Math.Abs(dy))
            {
                _gestureMode = GestureMode.Seek;
            }
            else if (_gestureStartPoint.X > GestureLayer.ActualWidth / 2.0 && s.DragVolume)
            {
                _gestureMode = GestureMode.Volume;
            }
            else if (s.DragBrightness)
            {
                _gestureMode = GestureMode.Brightness;
            }

            if (_gestureMode == GestureMode.Seek)
            {
                _gestureStartPositionMs = _currentTimeMs;
                _gestureTargetMs = _currentTimeMs;
                _lastGestureSeekSentMs = -1;
                _lastGestureSeekTick = 0;
                _autoHideTimer.Stop();
                _miniHideTimer.Stop();
            }
            else if (_gestureMode == GestureMode.Volume)
            {
                _gestureStartVolume = _volume;
            }
            else if (_gestureMode == GestureMode.Brightness)
            {
                _gestureStartBrightness = _brightness;
            }
        }

        if (_gestureMode != GestureMode.None)
        {
            ApplyGestureMove(pos, dx, dy);
        }
    }

    private void GestureLayer_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_closing || !_pointerDown) return;
        e.Handled = true;
        if (_isMini)
        {
            FinishMiniPointer(toggleIfClick: true);
            return;
        }
        EndFullGesture(fromMouseUp: true);
    }

    private void GestureLayer_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_closing || !_pointerDown) return;
        if (_isMini)
        {
            _pointerDown = false;
            _miniPointerCandidate = false;
            _miniDragged = false;
            return;
        }

        var mode = _gestureMode;
        _gestureMode = GestureMode.None;
        _pointerDown = false;
        _miniPointerCandidate = false;
        _miniDragged = false;

        if (mode == GestureMode.Seek)
        {
            if (_hasLoadedCurrent && !_ended && !_hasError) TrySeekTo(_gestureTargetMs, updateUi: true);
            _lastGestureSeekSentMs = -1;
        }
        else if (mode == GestureMode.Volume)
        {
            PersistAudioSettings();
        }

        if (mode != GestureMode.None && _controlsVisible) ScheduleAutoHide();
    }

    private void FinishMiniPointer(bool toggleIfClick)
    {
        var wasClick = _miniPointerCandidate && !_miniDragged;
        _pointerDown = false;
        _miniPointerCandidate = false;
        _miniDragged = false;
        if (GestureLayer.IsMouseCaptured)
        {
            try { GestureLayer.ReleaseMouseCapture(); } catch { /* ignore */ }
        }
        if (toggleIfClick && wasClick && _isMini && !_closing)
        {
            ToggleControls();
        }
    }

    private void EndFullGesture(bool fromMouseUp)
    {
        var mode = _gestureMode;
        var moved = _gestureMoved;
        _gestureMode = GestureMode.None;
        _gestureMoved = false;
        _pointerDown = false;
        _miniPointerCandidate = false;
        _miniDragged = false;
        if (GestureLayer.IsMouseCaptured)
        {
            try { GestureLayer.ReleaseMouseCapture(); } catch { /* ignore */ }
        }

        if (mode == GestureMode.Seek)
        {
            if (_hasLoadedCurrent && !_ended && !_hasError) TrySeekTo(_gestureTargetMs, updateUi: true);
            _lastGestureSeekSentMs = -1;
        }
        else if (mode == GestureMode.Volume)
        {
            PersistAudioSettings();
        }

        if (fromMouseUp && mode == GestureMode.None && !moved)
        {
            // Delay the single-click toggle slightly so a double-click can cancel it.
            _singleClickTimer.Stop();
            _singleClickTimer.Start();
        }
        else if (mode != GestureMode.None && _controlsVisible)
        {
            ScheduleAutoHide();
        }
    }

    private void ApplyGestureMove(Point pos, double dx, double dy)
    {
        switch (_gestureMode)
        {
            case GestureMode.Seek:
            {
                if (!_hasLoadedCurrent || _ended || _hasError) return;
                var width = Math.Max(1.0, GestureLayer.ActualWidth);
                var offset = (long)Math.Round(dx / width * HorizontalSeekRangeMs);
                var length = _durationMs > 0 ? _durationMs : SafeLength();
                var target = _gestureStartPositionMs + offset;
                if (target < 0) target = 0;
                if (length > 0 && target > length) target = length;
                _gestureTargetMs = target;

                var direction = offset >= 0 ? "+" : "-";
                ShowIndicator(direction + VideoItem.FormatDuration(Math.Abs(offset)) + "   " + VideoItem.FormatDuration(target),
                    IconGeometry(offset >= 0 ? "IconForward" : "IconReplay"));

                var now = Environment.TickCount64;
                if (_lastGestureSeekSentMs < 0 || now - _lastGestureSeekTick >= 110)
                {
                    _lastGestureSeekTick = now;
                    _lastGestureSeekSentMs = target;
                    TrySeekTo(target, updateUi: true);
                }
                break;
            }

            case GestureMode.Volume:
            {
                var height = Math.Max(1.0, GestureLayer.ActualHeight);
                var target = (int)Math.Round(_gestureStartVolume + ((_gestureStartPoint.Y - pos.Y) / height) * 100.0);
                target = Math.Clamp(target, 0, 100);
                SetVolume(target, persist: false, showIndicator: false, unmute: true);
                ShowIndicator("Volume: " + target + "%", IconGeometry(_muted || target <= 0 ? "IconVolumeOff" : "IconVolume"));
                break;
            }

            case GestureMode.Brightness:
            {
                var height = Math.Max(1.0, GestureLayer.ActualHeight);
                var target = Math.Clamp(_gestureStartBrightness + (_gestureStartPoint.Y - pos.Y) / height, 0.0, 1.0);
                _brightness = target;
                ApplyBrightnessToPlayer();
                ShowIndicator("Brightness: " + (int)Math.Round(target * 100) + "%", IconGeometry("IconBrightness"));
                break;
            }
        }
    }

    private void HandleDoubleClickSeek(double x)
    {
        CancelPendingClick();
        var s = _settings.Settings;
        if (!s.GestureControl || !s.DoubleClickSeek) return;
        if (_closing || !_hasLoadedCurrent || _hasError || _ended) return;

        var state = SafeState();
        if (state != VLCState.Playing && state != VLCState.Paused && state != VLCState.Buffering) return;

        var deltaMs = s.SkipSeconds * 1000L;
        var forward = x > GestureLayer.ActualWidth / 2.0;
        var current = _currentTimeMs;
        var mp = _mediaPlayer;
        if (mp != null)
        {
            try
            {
                var engineTime = mp.Time;
                if (engineTime > 0) current = engineTime;
            }
            catch { /* ignore */ }
        }

        var length = _durationMs > 0 ? _durationMs : SafeLength();
        var target = forward ? current + deltaMs : current - deltaMs;
        if (target < 0) target = 0;
        if (length > 0 && target > length) target = length;

        TrySeekTo(target, updateUi: true);
        ShowIndicator((forward ? "+" : "-") + VideoItem.FormatDuration(deltaMs),
            IconGeometry(forward ? "IconForward" : "IconReplay"));
    }

    // ================================================================ Seek bar and volume bar

    private void SeekBar_ScrubStarted(object sender, EventArgs e)
    {
        if (_closing) return;
        CancelPendingClick();
        _autoHideTimer.Stop();
        _miniHideTimer.Stop();
        if (ReferenceEquals(sender, VolumeBar))
        {
            _isVolumeScrubbing = true;
            return;
        }
        _isScrubbing = true;
    }

    private void SeekBar_ScrubPreview(object sender, double value)
    {
        if (_closing) return;
        value = Math.Clamp(value, 0.0, 1.0);
        if (ReferenceEquals(sender, VolumeBar))
        {
            HandleVolumeScrubPreview(value);
            return;
        }

        if (_durationMs <= 0 || !_hasLoadedCurrent || _ended) return;
        var targetMs = (long)Math.Round(value * _durationMs);
        PositionText.Text = VideoItem.FormatDuration(targetMs);
        if (ReferenceEquals(sender, MiniSeekBar))
        {
            SeekBar.Value = value;
        }
        else if (ReferenceEquals(sender, SeekBar))
        {
            MiniSeekBar.Value = value;
        }
        ShowIndicator(VideoItem.FormatDuration(targetMs), null);
    }

    private void SeekBar_ScrubCompleted(object sender, double value)
    {
        if (_closing) return;
        value = Math.Clamp(value, 0.0, 1.0);
        if (ReferenceEquals(sender, VolumeBar))
        {
            CompleteVolumeScrub(value);
            return;
        }

        _isScrubbing = false;
        if (_durationMs > 0 && _hasLoadedCurrent && !_hasError && !_ended)
        {
            var targetMs = (long)Math.Round(value * _durationMs);
            TrySeekTo(targetMs, updateUi: true);
        }
        else if (_ended)
        {
            UpdateTimeUi(_currentTimeMs, _durationMs, force: true);
        }

        if (_isMini) ShowMiniControls();
        else if (_controlsVisible) ShowControls();
        FocusOverlay();
    }

    private void HandleVolumeScrubPreview(double value)
    {
        var volume = (int)Math.Round(Math.Clamp(value, 0.0, 1.0) * 100.0);
        SetVolume(volume, persist: false, showIndicator: false, unmute: true);
        ShowIndicator("Volume: " + volume + "%", IconGeometry(_muted || volume <= 0 ? "IconVolumeOff" : "IconVolume"));
    }

    private void CompleteVolumeScrub(double value)
    {
        _isVolumeScrubbing = false;
        var volume = (int)Math.Round(Math.Clamp(value, 0.0, 1.0) * 100.0);
        SetVolume(volume, persist: true, showIndicator: true, unmute: true);
        if (_isMini) ShowMiniControls();
        else if (_controlsVisible) ShowControls();
        FocusOverlay();
    }

    // ================================================================ Button handlers

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        Close(); // Auto PIP on Close may keep playback alive in mini mode.
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        TogglePlayPause();
    }

    private void Previous_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        PlayRelative(-1);
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        PlayRelative(1);
    }

    private void Rewind_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        SeekRelative(-_settings.Settings.SkipSeconds * 1000L);
    }

    private void Forward_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        SeekRelative(_settings.Settings.SkipSeconds * 1000L);
    }

    private void PlayRelative(int delta)
    {
        if (_closing) return;
        var next = _currentIndex + delta;
        if (next < 0 || next >= _queue.Count) return;
        PlayIndex(next);
    }

    private void Mute_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        ToggleMute();
    }

    private void Pip_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        ToggleMiniMode();
    }

    private void Fullscreen_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        ToggleFullscreen();
    }

    private void Retry_Click(object sender, RoutedEventArgs e)
    {
        CancelPendingClick();
        if (_currentIndex >= 0 && _currentIndex < _queue.Count)
        {
            PlayIndex(_currentIndex);
        }
    }

    private void ErrorClose_Click(object sender, RoutedEventArgs e)
    {
        _allowRealClose = true;
        Close();
    }

    // ================================================================ Loading, errors, indicator

    private void HideLoading()
    {
        if (LoadingOverlay != null) LoadingOverlay.Visibility = Visibility.Collapsed;
    }

    private void ShowError(string message)
    {
        if (_cleanedUp) return;
        _isOpening = false;
        _hasError = true;
        _ended = false;
        HideLoading();
        if (ErrorText != null)
        {
            ErrorText.Text = message;
            ErrorOverlay.Visibility = Visibility.Visible;
        }
        RefreshPlayPauseUi();
        if (!_isMini && ControlsLayer != null)
        {
            ShowControls(restartTimer: false);
        }
    }

    private void ShowIndicator(string text, Geometry? icon)
    {
        if (_closing || _cleanedUp || IndicatorBadge == null) return;
        _indicatorVersion++;
        IndicatorText.Text = text;
        if (icon != null)
        {
            IndicatorIconPath.Data = icon;
            IndicatorIcon.Visibility = Visibility.Visible;
        }
        else
        {
            IndicatorIcon.Visibility = Visibility.Collapsed;
        }

        IndicatorBadge.BeginAnimation(OpacityProperty, null);
        IndicatorBadge.Opacity = 1;
        IndicatorBadge.Visibility = Visibility.Visible;
        _indicatorTimer.Stop();
        _indicatorTimer.Interval = TimeSpan.FromMilliseconds(1300);
        _indicatorTimer.Start();
    }

    private void IndicatorTimer_Tick(object? sender, EventArgs e)
    {
        _indicatorTimer.Stop();
        var version = _indicatorVersion;
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(220));
        fade.Completed += (_, _) =>
        {
            if (version == _indicatorVersion && IndicatorBadge != null)
            {
                IndicatorBadge.Visibility = Visibility.Collapsed;
            }
        };
        if (IndicatorBadge != null)
        {
            IndicatorBadge.BeginAnimation(OpacityProperty, fade);
        }
    }
}
