using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace LumoraVideoPlayer.Controls;

/// <summary>
/// A lightweight, template-friendly vector icon button used throughout the app.
/// </summary>
public class IconButton : Button
{
    static IconButton()
    {
        // Icon-only buttons have no text content, so screen readers and UI Automation would see an
        // unnamed button. Use the tooltip text as the accessible name unless one is set explicitly.
        ToolTipProperty.OverrideMetadata(typeof(IconButton), new FrameworkPropertyMetadata(null, OnToolTipChanged));
    }

    private static void OnToolTipChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var button = (IconButton)d;
        if (!string.IsNullOrEmpty(AutomationProperties.GetName(button))) return;
        var name = e.NewValue switch
        {
            string s when !string.IsNullOrWhiteSpace(s) => s,
            TextBlock tb when !string.IsNullOrWhiteSpace(tb.Text) => tb.Text,
            _ => null
        };
        if (!string.IsNullOrEmpty(name))
        {
            AutomationProperties.SetName(button, name);
        }
    }

    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(Geometry), typeof(IconButton), new PropertyMetadata(null));

    public static readonly DependencyProperty IconSizeProperty = DependencyProperty.Register(
        nameof(IconSize), typeof(double), typeof(IconButton), new PropertyMetadata(20d));

    public static readonly DependencyProperty IconStretchProperty = DependencyProperty.Register(
        nameof(IconStretch), typeof(Stretch), typeof(IconButton), new PropertyMetadata(Stretch.Uniform));

    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(CornerRadius), typeof(IconButton), new PropertyMetadata(new CornerRadius(8)));

    public static readonly DependencyProperty HoverBackgroundProperty = DependencyProperty.Register(
        nameof(HoverBackground), typeof(Brush), typeof(IconButton), new PropertyMetadata(null));

    public static readonly DependencyProperty PressedBackgroundProperty = DependencyProperty.Register(
        nameof(PressedBackground), typeof(Brush), typeof(IconButton), new PropertyMetadata(null));

    public Geometry? Icon
    {
        get => (Geometry?)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public double IconSize
    {
        get => (double)GetValue(IconSizeProperty);
        set => SetValue(IconSizeProperty, value);
    }

    public Stretch IconStretch
    {
        get => (Stretch)GetValue(IconStretchProperty);
        set => SetValue(IconStretchProperty, value);
    }

    public CornerRadius CornerRadius
    {
        get => (CornerRadius)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public Brush? HoverBackground
    {
        get => (Brush?)GetValue(HoverBackgroundProperty);
        set => SetValue(HoverBackgroundProperty, value);
    }

    public Brush? PressedBackground
    {
        get => (Brush?)GetValue(PressedBackgroundProperty);
        set => SetValue(PressedBackgroundProperty, value);
    }
}
