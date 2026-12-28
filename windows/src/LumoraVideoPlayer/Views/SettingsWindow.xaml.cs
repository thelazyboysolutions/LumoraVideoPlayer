using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using LumoraVideoPlayer.Services;

namespace LumoraVideoPlayer.Views;

public partial class SettingsWindow : Window
{
    private const double DefaultWidth = 920;
    private const double DefaultHeight = 840;
    private const double DefaultMinWidth = 720;
    private const double DefaultMinHeight = 580;

    private readonly DispatcherTimer _toastTimer;

    public SettingsWindow(SettingsService settings)
    {
        InitializeComponent();
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastBorder.Visibility = Visibility.Collapsed;
        };

        SettingsView.Initialize(settings);
        SettingsView.ToastRequested += (_, message) => ShowToast(message);
        Loaded += (_, _) =>
        {
            UpdateMaximizeIcon();
            Activate();
        };

        // Keep the dialog on-screen at every resolution / display scaling and confine maximize to the work area.
        WindowPlacement.EnableWorkAreaMaximize(this);
        SourceInitialized += (_, _) => ApplyStartupPlacement();
        DpiChanged += SettingsWindow_DpiChanged;
    }

    private void ApplyStartupPlacement()
    {
        // Center on the working area of the monitor that hosts the owner. The owner may be the compact
        // mini player parked in a corner, so centering on the owner window itself could push this
        // dialog partly off-screen.
        IntPtr ownerHwnd = IntPtr.Zero;
        if (Owner != null)
        {
            try { ownerHwnd = new WindowInteropHelper(Owner).Handle; }
            catch { ownerHwnd = IntPtr.Zero; }
        }
        Rect work = WindowPlacement.GetWorkAreaDip(ownerHwnd, this);
        WindowPlacement.PlaceInWorkArea(this, work, DefaultWidth, DefaultHeight, DefaultMinWidth, DefaultMinHeight);
    }

    private void SettingsWindow_DpiChanged(object sender, DpiChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (WindowState == WindowState.Normal)
            {
                WindowPlacement.ConstrainToWorkArea(this, DefaultMinWidth, DefaultMinHeight);
            }
        }), DispatcherPriority.Background);
    }

    private void UpdateMaximizeIcon()
    {
        if (MaximizeButton == null) return;
        MaximizeButton.Icon = WindowState == WindowState.Maximized
            ? TryFindResource("IconRestore") as Geometry
            : TryFindResource("IconMaximize") as Geometry;
    }

    private void Window_StateChanged(object sender, EventArgs e) => UpdateMaximizeIcon();

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.ClickCount == 2)
        {
            Maximize_Click(sender, e);
            e.Handled = true;
            return;
        }

        if (WindowState == WindowState.Maximized)
        {
            try
            {
                var mouseScreen = PointToScreen(e.GetPosition(this));
                var source = PresentationSource.FromVisual(this);
                if (source?.CompositionTarget != null)
                {
                    mouseScreen = source.CompositionTarget.TransformFromDevice.Transform(mouseScreen);
                }
                var work = WindowPlacement.GetWorkAreaDip(this);
                var ratio = ActualWidth > 0 ? e.GetPosition(this).X / ActualWidth : 0.5;
                var restoreWidth = RestoreBounds.Width > 0 ? RestoreBounds.Width : Width;
                WindowState = WindowState.Normal;
                var left = mouseScreen.X - restoreWidth * ratio;
                left = Math.Min(Math.Max(left, work.Left - restoreWidth + 160), work.Right - 160);
                Left = left;
                Top = Math.Max(work.Top, Math.Min(mouseScreen.Y - 20, work.Bottom - 80));
            }
            catch
            {
                WindowState = WindowState.Normal;
            }
        }
        try { DragMove(); } catch { /* ignore */ }
        if (WindowState == WindowState.Normal)
        {
            WindowPlacement.ConstrainToWorkArea(this, DefaultMinWidth, DefaultMinHeight);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void ShowToast(string message)
    {
        ToastText.Text = message;
        ToastBorder.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }
}
