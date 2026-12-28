using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace LumoraVideoPlayer.Services;

/// <summary>
/// DPI-aware window placement helpers shared by every Lumora window.
///
/// The app uses borderless WindowChrome windows (WindowStyle=None). Those have a long-standing
/// quirk: when maximized, Windows sizes them to the full monitor plus the invisible resize
/// border, so they slide underneath the taskbar. Hooking WM_GETMINMAXINFO confines the maximized
/// window to the monitor working area on every monitor, at every display scaling and with the
/// taskbar docked on any edge.
/// </summary>
public static class WindowPlacement
{
    private const int WmGetMinMaxInfo = 0x0024;
    private const uint MonitorDefaultToNearest = 0x00000002;
    private const uint MonitorDefaultToPrimary = 0x00000001;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public NativePoint Reserved;
        public NativePoint MaxSize;
        public NativePoint MaxPosition;
        public NativePoint MinTrackSize;
        public NativePoint MaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hwnd);

    /// <summary>Monitor geometry in physical pixels plus the display scale factor (1.0 = 96 DPI).</summary>
    public readonly record struct MonitorMetrics(Rect Monitor, Rect Work, double Scale)
    {
        public Rect MonitorDip => new(Monitor.X / Scale, Monitor.Y / Scale, Monitor.Width / Scale, Monitor.Height / Scale);

        public Rect WorkDip => new(Work.X / Scale, Work.Y / Scale, Work.Width / Scale, Work.Height / Scale);
    }

    // ================================================================ Monitor & work area lookup

    /// <summary>Returns the monitor and working-area rectangles (physical pixels) for the monitor hosting <paramref name="hwnd"/>.</summary>
    public static bool TryGetMonitorMetrics(IntPtr hwnd, out MonitorMetrics metrics)
    {
        metrics = default;
        bool validWindow = hwnd != IntPtr.Zero && IsWindow(hwnd);
        IntPtr monitor = validWindow ? MonitorFromWindow(hwnd, MonitorDefaultToNearest) : IntPtr.Zero;
        if (monitor == IntPtr.Zero)
        {
            // No window yet (or an invalid handle): use the primary monitor.
            monitor = MonitorFromPoint(new NativePoint { X = 0, Y = 0 }, MonitorDefaultToPrimary);
        }
        if (monitor == IntPtr.Zero) return false;

        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(monitor, ref info)) return false;

        uint dpi = 96;
        if (validWindow)
        {
            try
            {
                uint windowDpi = GetDpiForWindow(hwnd);
                if (windowDpi >= 48 && windowDpi <= 960) dpi = windowDpi;
            }
            catch
            {
                dpi = 96;
            }
        }

        double scale = dpi / 96.0;
        if (scale <= 0) scale = 1.0;
        metrics = new MonitorMetrics(ToRect(info.Monitor), ToRect(info.Work), scale);
        return true;
    }

    private static Rect ToRect(NativeRect r)
        => new(r.Left, r.Top, Math.Max(0, r.Right - r.Left), Math.Max(0, r.Bottom - r.Top));

    /// <summary>Working area (screen minus docked taskbars) of the monitor hosting <paramref name="window"/>, in DIPs.</summary>
    public static Rect GetWorkAreaDip(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd != IntPtr.Zero && TryGetMonitorMetrics(hwnd, out var metrics)) return metrics.WorkDip;
        return SystemParameters.WorkArea;
    }

    /// <summary>Working area of the monitor hosting <paramref name="referenceHwnd"/> (e.g. an owner window), in DIPs of that monitor.</summary>
    public static Rect GetWorkAreaDip(IntPtr referenceHwnd, Window? fallbackWindow = null)
    {
        if (referenceHwnd != IntPtr.Zero && TryGetMonitorMetrics(referenceHwnd, out var metrics)) return metrics.WorkDip;
        if (fallbackWindow != null) return GetWorkAreaDip(fallbackWindow);
        return SystemParameters.WorkArea;
    }

    /// <summary>Full monitor bounds (including any docked taskbars) of the monitor hosting <paramref name="window"/>, in DIPs.</summary>
    public static Rect GetMonitorBoundsDip(Window window)
    {
        IntPtr hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd != IntPtr.Zero && TryGetMonitorMetrics(hwnd, out var metrics)) return metrics.MonitorDip;
        return SystemParameters.WorkArea;
    }

    // ================================================================ Maximize inside the working area

    /// <summary>
    /// Hooks the window so a native maximize (maximize button, double-click, Win+Up, Aero Snap)
    /// stops at the monitor's working area instead of covering the taskbar.
    /// </summary>
    public static void EnableWorkAreaMaximize(Window window)
    {
        bool hasHandle = false;
        try { hasHandle = new WindowInteropHelper(window).Handle != IntPtr.Zero; } catch { hasHandle = false; }
        if (hasHandle) AttachMaximizeFix(window);
        else window.SourceInitialized += (_, _) => AttachMaximizeFix(window);
    }

    private static void AttachMaximizeFix(Window window)
    {
        try
        {
            IntPtr hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            HwndSource? source = HwndSource.FromHwnd(hwnd);
            source?.AddHook(MaximizeHook);
        }
        catch
        {
            // Placement still degrades gracefully to the default maximize behaviour.
        }
    }

    // HwndSource invokes hooks last-added-first, so this runs before WPF's own WindowFilterMessage.
    // WPF then only adjusts the min/max tracking sizes and leaves our ptMaxPosition / ptMaxSize in place.
    private static IntPtr MaximizeHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmGetMinMaxInfo && lParam != IntPtr.Zero)
        {
            try
            {
                var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
                if (TryGetMonitorMetrics(hwnd, out var metrics))
                {
                    // ptMaxPosition is relative to the monitor's upper-left corner.
                    info.MaxPosition.X = (int)Math.Round(metrics.Work.Left - metrics.Monitor.Left);
                    info.MaxPosition.Y = (int)Math.Round(metrics.Work.Top - metrics.Monitor.Top);
                    info.MaxSize.X = Math.Max(1, (int)Math.Round(metrics.Work.Width));
                    info.MaxSize.Y = Math.Max(1, (int)Math.Round(metrics.Work.Height));
                    Marshal.StructureToPtr(info, lParam, false);
                }
            }
            catch
            {
                // Leave the system defaults untouched.
            }
        }
        return IntPtr.Zero;
    }

    // ================================================================ Fitting windows to the screen

    /// <summary>
    /// Computes a window size that fits the working area: the preferred (design) size when it fits,
    /// otherwise the largest size that still leaves a small margin around the window.
    /// </summary>
    public static (double Width, double Height, double MinWidth, double MinHeight) FitSize(
        Rect work, double preferredWidth, double preferredHeight,
        double designMinWidth, double designMinHeight,
        double maxWidthFraction = 0.94, double maxHeightFraction = 0.92)
    {
        double minWidth = work.Width > 0 ? Math.Min(designMinWidth, work.Width) : designMinWidth;
        double minHeight = work.Height > 0 ? Math.Min(designMinHeight, work.Height) : designMinHeight;

        double width = Math.Min(preferredWidth, work.Width * maxWidthFraction);
        double height = Math.Min(preferredHeight, work.Height * maxHeightFraction);
        width = Math.Max(minWidth, Math.Min(width, work.Width));
        height = Math.Max(minHeight, Math.Min(height, work.Height));
        return (width, height, minWidth, minHeight);
    }

    /// <summary>
    /// Sizes and centers a not-yet-shown window inside <paramref name="work"/>. Also relaxes the
    /// minimum size when the working area is smaller than the design minimum, so controls such as
    /// the title bar or bottom action buttons can never end up off-screen or behind the taskbar.
    /// </summary>
    public static void PlaceInWorkArea(
        Window window, Rect work, double preferredWidth, double preferredHeight,
        double designMinWidth, double designMinHeight,
        double maxWidthFraction = 0.94, double maxHeightFraction = 0.92)
    {
        if (work.Width <= 0 || work.Height <= 0) return;
        var fit = FitSize(work, preferredWidth, preferredHeight, designMinWidth, designMinHeight,
            maxWidthFraction, maxHeightFraction);
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.MinWidth = fit.MinWidth;
        window.MinHeight = fit.MinHeight;
        window.Width = fit.Width;
        window.Height = fit.Height;
        window.Left = work.Left + Math.Max(0, (work.Width - fit.Width) / 2);
        window.Top = work.Top + Math.Max(0, (work.Height - fit.Height) / 2);
    }

    /// <summary>
    /// Keeps a normal (non-maximized) window inside the working area of its current monitor.
    /// Shrinks the window only when it is larger than the available work area (for example after a
    /// display-scaling change or when it is moved to a smaller monitor). Returns true if anything moved.
    /// </summary>
    public static bool ConstrainToWorkArea(Window window, double designMinWidth, double designMinHeight)
    {
        if (window.WindowState != WindowState.Normal) return false;
        Rect work = GetWorkAreaDip(window);
        if (work.Width <= 0 || work.Height <= 0) return false;

        double minWidth = Math.Min(designMinWidth, work.Width);
        double minHeight = Math.Min(designMinHeight, work.Height);
        if (Math.Abs(window.MinWidth - minWidth) > 0.1) window.MinWidth = minWidth;
        if (Math.Abs(window.MinHeight - minHeight) > 0.1) window.MinHeight = minHeight;

        double currentWidth = window.ActualWidth > 0 ? window.ActualWidth : window.Width;
        double currentHeight = window.ActualHeight > 0 ? window.ActualHeight : window.Height;
        if (double.IsNaN(currentWidth) || currentWidth <= 0) currentWidth = minWidth;
        if (double.IsNaN(currentHeight) || currentHeight <= 0) currentHeight = minHeight;

        double width = Math.Max(minWidth, Math.Min(currentWidth, work.Width));
        double height = Math.Max(minHeight, Math.Min(currentHeight, work.Height));
        bool changed = false;
        if (Math.Abs(width - window.Width) > 0.5)
        {
            window.Width = width;
            changed = true;
        }
        if (Math.Abs(height - window.Height) > 0.5)
        {
            window.Height = height;
            changed = true;
        }

        double left = window.Left;
        double top = window.Top;
        if (double.IsNaN(left) || double.IsNaN(top)) return changed;

        double maxLeft = work.Right - width;
        double maxTop = work.Bottom - height;
        double newLeft = maxLeft >= work.Left ? Math.Min(Math.Max(left, work.Left), maxLeft) : work.Left;
        double newTop = maxTop >= work.Top ? Math.Min(Math.Max(top, work.Top), maxTop) : work.Top;
        if (Math.Abs(newLeft - left) > 0.5)
        {
            window.Left = newLeft;
            changed = true;
        }
        if (Math.Abs(newTop - top) > 0.5)
        {
            window.Top = newTop;
            changed = true;
        }
        return changed;
    }

    /// <summary>Clamps arbitrary window bounds to the given working area (in the same DIP coordinate space).</summary>
    public static Rect ClampBounds(Rect bounds, Rect work, double minimumWidth = 160, double minimumHeight = 120)
    {
        if (work.Width <= 0 || work.Height <= 0) return bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0) return bounds;
        double width = Math.Min(Math.Max(bounds.Width, Math.Min(minimumWidth, work.Width)), work.Width);
        double height = Math.Min(Math.Max(bounds.Height, Math.Min(minimumHeight, work.Height)), work.Height);
        double left = work.Right - width >= work.Left ? Math.Min(Math.Max(bounds.Left, work.Left), work.Right - width) : work.Left;
        double top = work.Bottom - height >= work.Top ? Math.Min(Math.Max(bounds.Top, work.Top), work.Bottom - height) : work.Top;
        return new Rect(left, top, width, height);
    }
}
