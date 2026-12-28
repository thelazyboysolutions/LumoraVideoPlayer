using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace LumoraVideoPlayer.Services;

public readonly record struct VideoMetadata(TimeSpan Duration, BitmapSource? Thumbnail, long DurationMs);

/// <summary>
/// Produces cached thumbnails and durations for local videos using the Windows Shell.
/// All Shell work is serialized on a dedicated STA worker.
/// </summary>
public sealed class ThumbnailService : IDisposable
{
    private readonly ShellWorker _worker = new();
    private readonly string _cacheDirectory;
    private readonly object _gate = new();
    private readonly Dictionary<string, VideoMetadata> _memory = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public ThumbnailService()
    {
        _cacheDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LumoraVideoPlayer", "thumbnails");
        try { Directory.CreateDirectory(_cacheDirectory); } catch { /* cache is optional */ }
    }

    public async Task<VideoMetadata> GetMetadataAsync(string path, DateTime modifiedTime, long sizeBytes, CancellationToken cancellationToken = default)
    {
        var key = $"{path}|{modifiedTime.Ticks}|{sizeBytes}";
        lock (_gate)
        {
            if (_memory.TryGetValue(key, out var cached)) return cached;
        }

        if (_disposed) return await Task.FromResult(new VideoMetadata(TimeSpan.Zero, null, 0));

        VideoMetadata result;
        try
        {
            result = await _worker.InvokeAsync(() => LoadCore(path, key), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            result = new VideoMetadata(TimeSpan.Zero, null, 0);
        }

        if (result.DurationMs > 0 && result.Duration == TimeSpan.Zero)
        {
            result = result with { Duration = TimeSpan.FromMilliseconds(result.DurationMs) };
        }

        lock (_gate)
        {
            if (_memory.Count > 800)
            {
                _memory.Clear();
            }
            _memory[key] = result;
        }

        return result;
    }

    private VideoMetadata LoadCore(string path, string key)
    {
        BitmapSource? thumbnail = null;
        string? cacheFile = null;
        try
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..24];
            cacheFile = Path.Combine(_cacheDirectory, hash + ".png");
            if (File.Exists(cacheFile))
            {
                thumbnail = TryLoadBitmap(cacheFile);
                if (thumbnail == null)
                {
                    try { File.Delete(cacheFile); } catch { /* ignore */ }
                }
            }

            if (thumbnail == null)
            {
                thumbnail = ShellProperties.GetThumbnail(path);
                if (thumbnail != null && cacheFile != null)
                {
                    TrySaveBitmap(thumbnail, cacheFile);
                }
            }
        }
        catch
        {
            thumbnail = null;
        }

        long durationMs = 0;
        try
        {
            durationMs = ShellProperties.GetDurationMs(path);
        }
        catch
        {
            durationMs = 0;
        }

        var duration = durationMs > 0 ? TimeSpan.FromMilliseconds(durationMs) : TimeSpan.Zero;
        return new VideoMetadata(duration, thumbnail, durationMs);
    }

    private static BitmapSource? TryLoadBitmap(string file)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private static void TrySaveBitmap(BitmapSource bitmap, string file)
    {
        try
        {
            var temp = file + ".tmp";
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(temp))
            {
                encoder.Save(stream);
            }
            File.Move(temp, file, overwrite: true);
        }
        catch
        {
            // A failed cache write must not affect the thumbnail already in memory.
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _worker.Dispose();
    }
}
