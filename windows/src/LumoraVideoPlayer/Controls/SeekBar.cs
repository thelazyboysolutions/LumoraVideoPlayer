using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace LumoraVideoPlayer.Controls;

/// <summary>
/// A compact, custom-drawn media scrubber used for both the seek bar and the player's volume bar.
/// Value is a normalized fraction between 0 and 1.
/// </summary>
public sealed class SeekBar : FrameworkElement
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(SeekBar),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender, null, CoerceValue));

    private static readonly Brush TrackBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x4D, 0xFF, 0xFF, 0xFF)));
    private static readonly Brush HoverTrackBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)));
    private static readonly Brush AccentBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x9C, 0x7A, 0xDB)));
    private static readonly Brush ThumbBrush = Brushes.White;
    private static readonly Brush ThumbHaloBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x59, 0x9C, 0x7A, 0xDB)));

    private bool _isDragging;
    private bool _isHovered;

    public SeekBar()
    {
        Focusable = false;
        Cursor = Cursors.Hand;
        Height = 28;
        MinWidth = 40;
        SnapsToDevicePixels = true;
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public bool IsDragging => _isDragging;

    /// <summary>Raised continuously while dragging with the provisional normalized value.</summary>
    public event EventHandler<double>? ScrubPreview;

    /// <summary>Raised when a drag or click finishes with the final normalized value.</summary>
    public event EventHandler<double>? ScrubCompleted;

    public event EventHandler? ScrubStarted;

    private static object CoerceValue(DependencyObject d, object baseValue)
    {
        var value = (double)baseValue;
        if (double.IsNaN(value) || double.IsInfinity(value)) return 0d;
        return Math.Clamp(value, 0d, 1d);
    }

    private static Brush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        _isHovered = true;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _isHovered = false;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!IsEnabled) return;
        _isDragging = true;
        CaptureMouse();
        ScrubStarted?.Invoke(this, EventArgs.Empty);
        UpdateFromPosition(e.GetPosition(this).X, previewOnly: false);
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!_isDragging) return;
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            EndDrag(e.GetPosition(this).X);
            return;
        }
        UpdateFromPosition(e.GetPosition(this).X, previewOnly: true);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_isDragging) return;
        EndDrag(e.GetPosition(this).X);
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_isDragging)
        {
            _isDragging = false;
            ScrubCompleted?.Invoke(this, Value);
            InvalidateVisual();
        }
    }

    private void EndDrag(double x)
    {
        if (!_isDragging) return;
        var value = FractionFromX(x);
        SetCurrentValue(ValueProperty, value);
        _isDragging = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        InvalidateVisual();
        ScrubPreview?.Invoke(this, value);
        ScrubCompleted?.Invoke(this, value);
    }

    private void UpdateFromPosition(double x, bool previewOnly)
    {
        var value = FractionFromX(x);
        SetCurrentValue(ValueProperty, value);
        if (previewOnly)
        {
            ScrubPreview?.Invoke(this, value);
        }
        else
        {
            // ScrubStarted is raised once by OnMouseLeftButtonDown before this call.
            ScrubPreview?.Invoke(this, value);
        }
    }

    private double FractionFromX(double x)
    {
        const double pad = 7.0;
        var usable = Math.Max(1.0, ActualWidth - pad * 2);
        return Math.Clamp((x - pad) / usable, 0d, 1d);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0) return;

        const double pad = 7.0;
        var usable = Math.Max(1.0, width - pad * 2);
        var centerY = height / 2.0;
        var trackHeight = (_isHovered || _isDragging) ? 5.0 : 4.0;
        var radius = trackHeight / 2.0;

        var trackRect = new Rect(pad, centerY - radius, usable, trackHeight);
        dc.DrawRoundedRectangle((_isHovered || _isDragging) ? HoverTrackBrush : TrackBrush, null, trackRect, radius, radius);

        var value = Math.Clamp(Value, 0d, 1d);
        var thumbX = pad + value * usable;
        var playedWidth = Math.Max(0, thumbX - pad);
        if (playedWidth > 0.5)
        {
            var playedRect = new Rect(pad, centerY - radius, playedWidth, trackHeight);
            dc.DrawRoundedRectangle(AccentBrush, null, playedRect, radius, radius);
        }

        var thumbRadius = (_isDragging || _isHovered) ? 7.0 : 6.0;
        if (_isDragging || _isHovered)
        {
            dc.DrawEllipse(ThumbHaloBrush, null, new Point(thumbX, centerY), thumbRadius + 4.5, thumbRadius + 4.5);
        }

        dc.DrawEllipse(ThumbBrush, null, new Point(thumbX, centerY), thumbRadius, thumbRadius);
    }
}
