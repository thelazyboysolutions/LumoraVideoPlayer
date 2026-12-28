using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using LumoraVideoPlayer.Models;

namespace LumoraVideoPlayer.Services;

/// <summary>
/// Loads, normalizes, and persists application settings and playback progress as JSON.
/// </summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly object _gate = new();
    private readonly string _settingsPath;

    public SettingsService()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LumoraVideoPlayer");
        Directory.CreateDirectory(folder);
        _settingsPath = Path.Combine(folder, "settings.json");
        Settings = Load();
        Normalize(Settings);
    }

    public AppSettings Settings { get; }

    public string SettingsPath => _settingsPath;

    /// <summary>Raised when a user-facing preference changes.</summary>
    public event EventHandler? SettingsChanged;

    /// <summary>Raised after a resume position or recent-video entry is saved.</summary>
    public event EventHandler<string>? PositionsChanged;

    public void Update(Action<AppSettings> mutate, bool notify = true)
    {
        ArgumentNullException.ThrowIfNull(mutate);
        lock (_gate)
        {
            mutate(Settings);
            Normalize(Settings);
            SaveLocked();
        }

        if (notify)
        {
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public long GetStoredPosition(string source)
    {
        lock (_gate)
        {
            return Settings.PlaybackPositions.TryGetValue(source, out var value) && value > 0 ? value : 0;
        }
    }

    public long GetResumePosition(string source)
    {
        lock (_gate)
        {
            if (!Settings.RememberPosition) return 0;
            return Settings.PlaybackPositions.TryGetValue(source, out var value) && value >= 1500 ? value : 0;
        }
    }

    /// <summary>Marks a video as the most recent one without changing its stored resume position.</summary>
    public void TouchLastVideo(string source, string title, long positionMs, bool notify = true)
    {
        lock (_gate)
        {
            Settings.LastVideoPath = source ?? string.Empty;
            Settings.LastVideoTitle = title ?? string.Empty;
            Settings.LastVideoPositionMs = Math.Max(0, positionMs);
            SaveLocked();
        }

        if (notify)
        {
            PositionsChanged?.Invoke(this, source ?? string.Empty);
        }
    }

    /// <summary>
    /// Saves progress using the same rules as the Android app: keep a position only when it is at least
    /// 1.5 seconds in and more than 5 seconds from the end (or when the duration is unknown).
    /// </summary>
    public void SavePlaybackProgress(string source, string title, long positionMs, long durationMs, bool forceClear = false, bool notify = true)
    {
        var key = source ?? string.Empty;
        long resume = 0;
        lock (_gate)
        {
            if (Settings.RememberPosition && !forceClear && ShouldKeepResumePosition(positionMs, durationMs))
            {
                resume = positionMs;
            }

            Settings.LastVideoPath = key;
            Settings.LastVideoTitle = title ?? string.Empty;
            Settings.LastVideoPositionMs = resume;

            if (resume > 0)
            {
                Settings.PlaybackPositions[key] = resume;
            }
            else
            {
                Settings.PlaybackPositions.Remove(key);
            }

            SaveLocked();
        }

        if (notify)
        {
            PositionsChanged?.Invoke(this, key);
        }
    }

    /// <summary>Stores only the resume position without altering the recent-video entry.</summary>
    public void SavePlaybackPositionOnly(string source, long positionMs, long durationMs, bool forceClear = false, bool notify = false)
    {
        var key = source ?? string.Empty;
        lock (_gate)
        {
            if (Settings.RememberPosition && !forceClear && ShouldKeepResumePosition(positionMs, durationMs))
            {
                Settings.PlaybackPositions[key] = positionMs;
            }
            else
            {
                Settings.PlaybackPositions.Remove(key);
            }

            SaveLocked();
        }

        if (notify)
        {
            PositionsChanged?.Invoke(this, key);
        }
    }

    public static bool ShouldKeepResumePosition(long positionMs, long durationMs)
    {
        if (positionMs < 1500) return false;
        return durationMs <= 0 || durationMs - positionMs > 5000;
    }

    public static void Normalize(AppSettings s)
    {
        s.PlaybackPositions ??= new System.Collections.Generic.Dictionary<string, long>();
        s.ScanDirectory ??= string.Empty;
        s.LastVideoPath ??= string.Empty;
        s.LastVideoTitle ??= string.Empty;
        s.SkipSeconds = s.SkipSeconds is 5 or 10 or 15 or 30 ? s.SkipSeconds : 10;
        var speedIndex = Array.FindIndex(PlaybackSpeeds.Values, v => Math.Abs(v - s.DefaultPlaybackSpeed) < 0.001);
        if (speedIndex < 0) speedIndex = 2;
        s.DefaultPlaybackSpeed = PlaybackSpeeds.Values[speedIndex];
        s.VideoScaleMode = ScaleModes.Clamp(s.VideoScaleMode);
        s.PlayerVolume = Math.Clamp(s.PlayerVolume, 0, 100);
        if (s.LastVideoPositionMs < 0) s.LastVideoPositionMs = 0;

        foreach (var key in s.PlaybackPositions.Where(kv => kv.Value < 1500).Select(kv => kv.Key).ToArray())
        {
            s.PlaybackPositions.Remove(key);
        }
    }

    private AppSettings Load()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded != null) return loaded;
            }
        }
        catch
        {
            try
            {
                if (File.Exists(_settingsPath))
                {
                    File.Copy(_settingsPath, _settingsPath + ".bak", overwrite: true);
                }
            }
            catch
            {
                // Ignore backup failures; defaults will be used.
            }
        }

        return new AppSettings();
    }

    private void SaveLocked()
    {
        try
        {
            var temp = _settingsPath + ".tmp";
            var json = JsonSerializer.Serialize(Settings, JsonOptions);
            File.WriteAllText(temp, json);
            File.Move(temp, _settingsPath, overwrite: true);
        }
        catch
        {
            // Persistence is best-effort; playback should never crash because the profile folder is read-only.
        }
    }
}
