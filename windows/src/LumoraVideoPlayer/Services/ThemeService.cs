using System;
using System.Linq;
using System.Windows;

namespace LumoraVideoPlayer.Services;

/// <summary>Swaps the palette dictionary between the dark and light themes at runtime.</summary>
public static class ThemeService
{
    private static readonly Uri DarkUri = new("pack://application:,,,/LumoraVideoPlayer;component/Themes/Dark.xaml", UriKind.Absolute);
    private static readonly Uri LightUri = new("pack://application:,,,/LumoraVideoPlayer;component/Themes/Light.xaml", UriKind.Absolute);

    public static bool IsDark { get; private set; } = true;

    public static void Apply(bool dark)
    {
        var app = Application.Current;
        if (app == null) return;

        var merged = app.Resources.MergedDictionaries;
        var palette = new ResourceDictionary { Source = dark ? DarkUri : LightUri };
        var existingIndex = -1;
        for (var i = 0; i < merged.Count; i++)
        {
            var source = merged[i].Source?.OriginalString ?? string.Empty;
            if (source.EndsWith("Dark.xaml", StringComparison.OrdinalIgnoreCase) ||
                source.EndsWith("Light.xaml", StringComparison.OrdinalIgnoreCase))
            {
                existingIndex = i;
                break;
            }
        }

        if (existingIndex >= 0)
        {
            merged[existingIndex] = palette;
        }
        else
        {
            merged.Insert(0, palette);
        }

        IsDark = dark;
    }
}
