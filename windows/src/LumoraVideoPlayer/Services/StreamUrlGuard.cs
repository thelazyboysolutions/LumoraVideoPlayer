using System;
using System.Collections.Generic;

namespace LumoraVideoPlayer.Services;

/// <summary>
/// Detects links to DRM-protected streaming services. Those links are web pages that require a
/// signed-in browser session and Widevine/PlayReady decryption, which LibVLC cannot provide.
/// Rejecting them up front gives the user a clear explanation instead of an endless 0:00 spinner.
/// </summary>
public static class StreamUrlGuard
{
    private static readonly Dictionary<string, string> DrmHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["netflix.com"] = "Netflix",
        ["primevideo.com"] = "Prime Video",
        ["disneyplus.com"] = "Disney+",
        ["hotstar.com"] = "Disney+ Hotstar",
        ["jiohotstar.com"] = "JioHotstar",
        ["hulu.com"] = "Hulu",
        ["max.com"] = "Max",
        ["hbomax.com"] = "Max",
        ["peacocktv.com"] = "Peacock",
        ["paramountplus.com"] = "Paramount+",
        ["crunchyroll.com"] = "Crunchyroll",
        ["sonyliv.com"] = "SonyLIV",
        ["zee5.com"] = "ZEE5",
        ["jiocinema.com"] = "JioCinema",
        ["tv.apple.com"] = "Apple TV+",
    };

    public static bool TryGetDrmService(Uri uri, out string serviceName)
    {
        serviceName = string.Empty;
        if (uri == null || !uri.IsAbsoluteUri) return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var host = uri.Host;
        foreach (var pair in DrmHosts)
        {
            if (IsSameOrSubdomain(host, pair.Key))
            {
                serviceName = pair.Value;
                return true;
            }
        }

        // Prime Video is also served from amazon.* storefronts under /gp/video or /video/detail.
        if (IsAmazonStorefront(host) &&
            (uri.AbsolutePath.StartsWith("/gp/video", StringComparison.OrdinalIgnoreCase) ||
             uri.AbsolutePath.StartsWith("/video/detail", StringComparison.OrdinalIgnoreCase) ||
             uri.AbsolutePath.StartsWith("/prime", StringComparison.OrdinalIgnoreCase)))
        {
            serviceName = "Prime Video";
            return true;
        }

        return false;
    }

    public static string BuildMessage(string serviceName)
    {
        return $"{serviceName} cannot be played in Lumora.\n\n" +
               $"{serviceName} is a DRM-protected streaming service: its links are web pages that need a " +
               "signed-in browser and Widevine/PlayReady decryption, which LibVLC does not support. " +
               $"Open {serviceName} in its official app or browser.\n\n" +
               "To play something in Lumora, paste a direct video or stream URL instead " +
               "(for example an .mp4 or .m3u8 link, or an RTSP/RTMP stream).";
    }

    /// <summary>
    /// YouTube watch, Shorts and live links are web pages that need YouTube's player and
    /// signature handling; they are not direct media streams LibVLC can open.
    /// </summary>
    public static bool IsYouTubeUrl(Uri uri)
    {
        if (uri == null || !uri.IsAbsoluteUri) return false;
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var host = uri.Host;
        return IsSameOrSubdomain(host, "youtube.com") ||
               IsSameOrSubdomain(host, "youtu.be") ||
               IsSameOrSubdomain(host, "youtube-nocookie.com");
    }

    public static string BuildYouTubeMessage()
    {
        return "YouTube links cannot be played in Lumora.\n\n" +
               "YouTube watch, Shorts and live links are web pages, not direct video or stream URLs, " +
               "and Lumora does not extract YouTube's streams. Open YouTube in its app or browser.\n\n" +
               "To play something in Lumora, paste a direct video or stream URL instead " +
               "(for example an .mp4 or .m3u8 link, or an RTSP/RTMP stream).";
    }

    private static bool IsSameOrSubdomain(string host, string domain)
    {
        return host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
               host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAmazonStorefront(string host)
    {
        return host.StartsWith("amazon.", StringComparison.OrdinalIgnoreCase) ||
               host.IndexOf(".amazon.", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
