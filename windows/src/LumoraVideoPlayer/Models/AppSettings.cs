using System.Collections.Generic;

namespace LumoraVideoPlayer.Models;

/// <summary>
/// Persisted application settings. Mirrors the Android app's SharedPreferences,
/// adapted for Windows (mini player instead of Android PiP, mouse gestures instead of touch).
/// </summary>
public sealed class AppSettings
{
    public bool DarkMode { get; set; } = true;

    /// <summary>Empty means the default Videos folder.</summary>
    public string ScanDirectory { get; set; } = string.Empty;

    public int SkipSeconds { get; set; } = 10;

    public double DefaultPlaybackSpeed { get; set; } = 1.0;

    public bool PipEnabled { get; set; } = true;

    public bool AutoPipOnClose { get; set; } = false;

    /// <summary>Windows counterpart of "Default Landscape": start in a 16:9 widescreen window.</summary>
    public bool DefaultWidescreen { get; set; } = true;

    /// <summary>0 = Fit, 1 = Fill, 2 = Zoom / Crop.</summary>
    public int VideoScaleMode { get; set; } = 0;

    public bool AutoPlayNext { get; set; } = false;

    public bool RememberPosition { get; set; } = true;

    public bool GestureControl { get; set; } = true;

    public bool DoubleClickSeek { get; set; } = true;

    public bool DragBrightness { get; set; } = true;

    public bool DragVolume { get; set; } = true;

    public bool PinchToFit { get; set; } = true;

    public int PlayerVolume { get; set; } = 80;

    public bool PlayerMuted { get; set; } = false;

    public string LastVideoPath { get; set; } = string.Empty;

    public string LastVideoTitle { get; set; } = string.Empty;

    public long LastVideoPositionMs { get; set; } = 0;

    /// <summary>Saved resume positions (milliseconds) keyed by a video's Source (path or URL).</summary>
    public Dictionary<string, long> PlaybackPositions { get; set; } = new();
}
