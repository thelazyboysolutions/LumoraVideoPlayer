using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using LumoraVideoPlayer.Controls;
using LumoraVideoPlayer.Services;

namespace LumoraVideoPlayer.Views;

public partial class UrlDialog : Window
{
    private static readonly HashSet<string> AllowedSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "http", "https", "rtsp", "rtsps", "rtmp", "rtmps", "udp", "rtp", "mms", "mmsh", "mmst", "sftp", "ftp"
    };

    public UrlDialog()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => FitToWorkArea();
        Loaded += (_, _) =>
        {
            UrlBox.Focus();
            UrlBox.SelectAll();
        };
    }

    private void FitToWorkArea()
    {
        try
        {
            // Never let the fixed-width dialog extend past the owner's monitor work area on narrow
            // screens or at high display scaling.
            IntPtr ownerHwnd = Owner != null ? new WindowInteropHelper(Owner).Handle : IntPtr.Zero;
            Rect work = WindowPlacement.GetWorkAreaDip(ownerHwnd, this);
            if (work.Width <= 0) return;
            double maxWidth = Math.Max(320, work.Width - 32);
            MaxWidth = maxWidth;
            if (Width > maxWidth) Width = maxWidth;
        }
        catch
        {
            // Keep the design width.
        }
    }

    public string StreamUrl { get; private set; } = string.Empty;

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            try { DragMove(); } catch { /* ignore */ }
        }
    }

    private void UrlBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (ErrorText == null) return;
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        Accept();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
            Close();
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            Accept();
        }
    }

    private void Accept()
    {
        var text = UrlBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            ShowError("Enter a video URL to continue.");
            return;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || !AllowedSchemes.Contains(uri.Scheme))
        {
            ShowError("That does not look like a valid stream URL. Include a scheme such as https:// or rtsp://");
            return;
        }

        if (string.IsNullOrWhiteSpace(uri.Host) && !uri.IsFile)
        {
            ShowError("The URL is missing a host name.");
            return;
        }

        if (StreamUrlGuard.TryGetDrmService(uri, out var drmService))
        {
            ShowError(StreamUrlGuard.BuildMessage(drmService));
            return;
        }

        if (StreamUrlGuard.IsYouTubeUrl(uri))
        {
            ShowError(StreamUrlGuard.BuildYouTubeMessage());
            return;
        }

        StreamUrl = text;
        DialogResult = true;
        Close();
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
        UrlBox.Focus();
    }
}
