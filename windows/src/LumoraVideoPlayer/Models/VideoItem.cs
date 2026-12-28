using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;

namespace LumoraVideoPlayer.Models;

/// <summary>
/// A playable video. Local files are scanned from the library; network streams are created on demand.
/// </summary>
public sealed class VideoItem : INotifyPropertyChanged
{
    private TimeSpan _duration;
    private BitmapSource? _thumbnail;
    private long _resumeMs;

    private VideoItem(string source, string? filePath, string title, string folderName,
        long sizeBytes, DateTime modifiedTime, bool isNetwork)
    {
        Source = source;
        FilePath = filePath;
        Title = title;
        FolderName = folderName;
        SizeBytes = sizeBytes;
        ModifiedTime = modifiedTime;
        IsNetwork = isNetwork;
    }

    public string Source { get; }

    /// <summary>Local filesystem path, or null for network streams.</summary>
    public string? FilePath { get; }

    public bool IsNetwork { get; }

    public string Title { get; }

    public string FolderName { get; }

    public long SizeBytes { get; }

    public DateTime ModifiedTime { get; }

    public TimeSpan Duration
    {
        get => _duration;
        set
        {
            if (_duration == value) return;
            _duration = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DurationText));
            OnPropertyChanged(nameof(DurationMs));
            OnPropertyChanged(nameof(ResumeFraction));
        }
    }

    public long DurationMs => (long)_duration.TotalMilliseconds;

    public BitmapSource? Thumbnail
    {
        get => _thumbnail;
        set
        {
            if (ReferenceEquals(_thumbnail, value)) return;
            _thumbnail = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasThumbnail));
        }
    }

    public bool HasThumbnail => _thumbnail != null;

    public long ResumeMs
    {
        get => _resumeMs;
        set
        {
            if (_resumeMs == value) return;
            _resumeMs = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasResume));
            OnPropertyChanged(nameof(ResumeText));
            OnPropertyChanged(nameof(ResumeFraction));
        }
    }

    public bool HasResume => _resumeMs >= 1500;

    public double ResumeFraction => DurationMs > 0 ? Math.Clamp((double)_resumeMs / DurationMs, 0, 1) : 0;

    public string ResumeText => $"Resume {FormatDuration(_resumeMs)}";

    public string DurationText => _duration > TimeSpan.Zero ? FormatDuration(_duration) : "--:--";

    public string SizeText => IsNetwork ? "Network stream" : FormatSize(SizeBytes);

    public string MetaText => IsNetwork ? "Online stream" : $"{FormatSize(SizeBytes)}  \u2022  {FolderName}";

    public string TooltipText => IsNetwork
        ? $"{Source}\nOnline stream"
        : $"{Source}\n{FormatSize(SizeBytes)}  \u2022  Modified {ModifiedTime:g}";

    public string Key => IsNetwork ? "net:" + Source : "file:" + Source;

    public static VideoItem FromFile(string path)
    {
        var fullPath = Path.GetFullPath(path);
        long size = 0;
        var modified = DateTime.MinValue;
        try
        {
            var info = new FileInfo(fullPath);
            if (info.Exists)
            {
                size = info.Length;
                modified = info.LastWriteTime;
            }
        }
        catch
        {
            // Metadata is best-effort; playback will report a meaningful error if the file is unavailable.
        }

        var title = Path.GetFileName(fullPath);
        var folder = Path.GetFileName(Path.GetDirectoryName(fullPath) ?? string.Empty);
        return new VideoItem(fullPath, fullPath, title, folder, size, modified, isNetwork: false);
    }

    public static VideoItem FromNetwork(string url, string? title = null)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            title = "Network stream";
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                var fileName = Path.GetFileName(Uri.UnescapeDataString(uri.AbsolutePath));
                title = !string.IsNullOrWhiteSpace(fileName) ? fileName : uri.Host;
            }
        }

        return new VideoItem(url, null, title, "Online", 0, DateTime.Now, isNetwork: true);
    }

    public static string FormatDuration(long durationMs)
    {
        var totalSeconds = Math.Max(0, durationMs) / 1000;
        var hours = totalSeconds / 3600;
        var minutes = (totalSeconds % 3600) / 60;
        var seconds = totalSeconds % 60;
        return hours > 0
            ? $"{hours}:{minutes:00}:{seconds:00}"
            : $"{minutes}:{seconds:00}";
    }

    public static string FormatDuration(TimeSpan duration) => FormatDuration((long)duration.TotalMilliseconds);

    public static string FormatSize(long bytes)
    {
        if (bytes <= 0) return "0 KB";
        double kb = bytes / 1024d;
        double mb = kb / 1024d;
        double gb = mb / 1024d;
        if (gb >= 1) return $"{gb:0.00} GB";
        if (mb >= 1) return $"{mb:0.0} MB";
        return $"{Math.Max(1, kb):0} KB";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
