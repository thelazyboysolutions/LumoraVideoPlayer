using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LumoraVideoPlayer.Models;

namespace LumoraVideoPlayer.Services;

/// <summary>Finds local video files in the configured scan directory or the default Videos library.</summary>
public sealed class LibraryService
{
    public static readonly string[] VideoExtensions =
    {
        ".mp4", ".m4v", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".mpg", ".mpeg",
        ".ts", ".m2ts", ".mts", ".3gp", ".3g2", ".ogv", ".ogg", ".rmvb", ".rm", ".vob",
        ".divx", ".f4v", ".asf", ".amv", ".mxf", ".wtv", ".dav"
    };

    private static readonly HashSet<string> ExtensionSet = new(VideoExtensions, StringComparer.OrdinalIgnoreCase);

    public static string FileDialogFilter
    {
        get
        {
            var patterns = string.Join(";", VideoExtensions.Select(e => "*" + e));
            return $"Video files ({patterns})|{patterns}|All files (*.*)|*.*";
        }
    }

    public static IReadOnlyList<string> GetScanRoots(string configuredDirectory)
    {
        var roots = new List<string>();
        if (!string.IsNullOrWhiteSpace(configuredDirectory))
        {
            if (Directory.Exists(configuredDirectory))
            {
                roots.Add(Path.GetFullPath(configuredDirectory));
            }
            return roots;
        }

        var candidates = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonVideos)
        };

        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
            {
                var full = Path.GetFullPath(candidate);
                if (!roots.Contains(full, StringComparer.OrdinalIgnoreCase))
                {
                    roots.Add(full);
                }
            }
        }

        return roots;
    }

    public static string GetLibraryDisplayName(string configuredDirectory)
    {
        if (string.IsNullOrWhiteSpace(configuredDirectory)) return "Videos library";
        var trimmed = configuredDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrWhiteSpace(name) ? configuredDirectory : name;
    }

    public Task<List<VideoItem>> ScanAsync(string configuredDirectory, CancellationToken cancellationToken = default)
    {
        var roots = GetScanRoots(configuredDirectory);
        return Task.Run(() => ScanRoots(roots, cancellationToken), cancellationToken);
    }

    public Task<List<VideoItem>> ScanFolderAsync(string folder, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return Task.FromResult(new List<VideoItem>());
        }

        var root = Path.GetFullPath(folder);
        return Task.Run(() => ScanRoots(new[] { root }, cancellationToken), cancellationToken);
    }

    private static List<VideoItem> ScanRoots(IReadOnlyList<string> roots, CancellationToken cancellationToken)
    {
        var results = new List<VideoItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in roots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IEnumerable<string> files;
            try
            {
                var options = new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
                    ReturnSpecialDirectories = false,
                    MatchCasing = MatchCasing.CaseInsensitive
                };
                files = Directory.EnumerateFiles(root, "*", options);
            }
            catch
            {
                continue;
            }

            try
            {
                foreach (var file in files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (!ExtensionSet.Contains(Path.GetExtension(file))) continue;
                        var fullPath = Path.GetFullPath(file);
                        if (!seen.Add(fullPath)) continue;
                        var item = VideoItem.FromFile(fullPath);
                        if (item.SizeBytes > 0)
                        {
                            results.Add(item);
                        }
                    }
                    catch
                    {
                        // Skip individual inaccessible or malformed entries.
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Ignore errors from enumerating a particular root and continue with the rest.
            }
        }

        results.Sort((a, b) =>
        {
            var byDate = b.ModifiedTime.CompareTo(a.ModifiedTime);
            return byDate != 0 ? byDate : string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase);
        });
        return results;
    }
}
