using System.Collections.Generic;

namespace LumoraVideoPlayer.Models;

public sealed class PlayerRequest
{
    public PlayerRequest(IReadOnlyList<VideoItem> queue, int startIndex)
    {
        Queue = queue;
        StartIndex = startIndex;
    }

    public IReadOnlyList<VideoItem> Queue { get; }

    public int StartIndex { get; }

    public static PlayerRequest Single(VideoItem item) => new(new[] { item }, 0);
}

public static class ScaleModes
{
    public const int Fit = 0;
    public const int Fill = 1;
    public const int Zoom = 2;

    public static readonly string[] Names = { "Fit Screen", "Fill Screen", "Zoom / Crop" };
    public static readonly string[] ShortNames = { "Fit", "Fill", "Zoom" };

    public static int Clamp(int mode) => mode < 0 ? 0 : mode > 2 ? 2 : mode;
}

public static class PlaybackSpeeds
{
    public static readonly double[] Values = { 0.5, 0.75, 1.0, 1.25, 1.5, 2.0 };
    public static readonly string[] Labels = { "0.5x", "0.75x", "1.0x (Normal)", "1.25x", "1.5x", "2.0x" };
}
