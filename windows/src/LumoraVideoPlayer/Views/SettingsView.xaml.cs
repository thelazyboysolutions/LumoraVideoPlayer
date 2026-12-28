using System;
using System.Windows;
using System.Windows.Controls;
using LumoraVideoPlayer.Models;
using LumoraVideoPlayer.Services;

namespace LumoraVideoPlayer.Views;

public partial class SettingsView : UserControl
{
    private SettingsService? _settings;
    private bool _loading;

    public SettingsView()
    {
        InitializeComponent();
    }

    public event EventHandler<string>? ToastRequested;

    public void Initialize(SettingsService settings)
    {
        _settings = settings;
        if (IsLoaded) LoadFromSettings();
    }

    private void View_Loaded(object sender, RoutedEventArgs e)
    {
        if (_settings != null)
        {
            _settings.SettingsChanged -= SettingsService_SettingsChanged;
            _settings.SettingsChanged += SettingsService_SettingsChanged;
        }
        LoadFromSettings();
    }

    private void View_Unloaded(object sender, RoutedEventArgs e)
    {
        if (_settings != null)
        {
            _settings.SettingsChanged -= SettingsService_SettingsChanged;
        }
    }

    private void SettingsService_SettingsChanged(object? sender, EventArgs e)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(LoadFromSettings));
            return;
        }
        LoadFromSettings();
    }

    private void LoadFromSettings()
    {
        var service = _settings;
        if (service == null) return;
        var s = service.Settings;
        _loading = true;
        try
        {
            SwitchDarkMode.IsChecked = s.DarkMode;
            SwitchPipMode.IsChecked = s.PipEnabled;
            SwitchAutoPipOnClose.IsChecked = s.AutoPipOnClose;
            SwitchDefaultWidescreen.IsChecked = s.DefaultWidescreen;
            SwitchAutoPlayNext.IsChecked = s.AutoPlayNext;
            SwitchRememberPosition.IsChecked = s.RememberPosition;

            SwitchGestureControl.IsChecked = s.GestureControl;
            SwitchDoubleClickSeek.IsChecked = s.DoubleClickSeek;
            SwitchDragBrightness.IsChecked = s.DragBrightness;
            SwitchDragVolume.IsChecked = s.DragVolume;
            SwitchPinchToFit.IsChecked = s.PinchToFit;

            SkipCombo.ItemsSource = new[] { "5 seconds", "10 seconds", "15 seconds", "30 seconds" };
            SkipCombo.SelectedIndex = s.SkipSeconds switch { 5 => 0, 10 => 1, 15 => 2, 30 => 3, _ => 1 };

            SpeedCombo.ItemsSource = PlaybackSpeeds.Labels;
            var speedIndex = Array.FindIndex(PlaybackSpeeds.Values, v => Math.Abs(v - s.DefaultPlaybackSpeed) < 0.001);
            SpeedCombo.SelectedIndex = speedIndex >= 0 ? speedIndex : 2;

            ScaleCombo.ItemsSource = ScaleModes.Names;
            ScaleCombo.SelectedIndex = ScaleModes.Clamp(s.VideoScaleMode);

            DirectoryText.Text = string.IsNullOrWhiteSpace(s.ScanDirectory)
                ? "All Videos (Default)  —  your Videos folder"
                : s.ScanDirectory;
        }
        finally
        {
            _loading = false;
        }

        UpdateDependentRows();
    }

    private void UpdateDependentRows()
    {
        var pip = SwitchPipMode.IsChecked == true;
        AutoPipRow.IsEnabled = pip;
        AutoPipRow.Opacity = pip ? 1.0 : 0.45;

        var gestures = SwitchGestureControl.IsChecked == true;
        foreach (var row in new[] { DoubleClickRow, DragBrightnessRow, DragVolumeRow, PinchRow })
        {
            row.IsEnabled = gestures;
            row.Opacity = gestures ? 1.0 : 0.45;
        }
    }

    private void Toggle_Click(object sender, RoutedEventArgs e)
    {
        var service = _settings;
        if (service == null) return;
        if (_loading) return;

        UpdateDependentRows();
        service.Update(s =>
        {
            s.DarkMode = SwitchDarkMode.IsChecked == true;
            s.PipEnabled = SwitchPipMode.IsChecked == true;
            s.AutoPipOnClose = SwitchAutoPipOnClose.IsChecked == true;
            s.DefaultWidescreen = SwitchDefaultWidescreen.IsChecked == true;
            s.AutoPlayNext = SwitchAutoPlayNext.IsChecked == true;
            s.RememberPosition = SwitchRememberPosition.IsChecked == true;
            s.GestureControl = SwitchGestureControl.IsChecked == true;
            s.DoubleClickSeek = SwitchDoubleClickSeek.IsChecked == true;
            s.DragBrightness = SwitchDragBrightness.IsChecked == true;
            s.DragVolume = SwitchDragVolume.IsChecked == true;
            s.PinchToFit = SwitchPinchToFit.IsChecked == true;
        });
    }

    private void Combo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var service = _settings;
        if (service == null || _loading) return;

        if (ReferenceEquals(sender, SkipCombo) && SkipCombo.SelectedIndex >= 0)
        {
            var seconds = SkipCombo.SelectedIndex switch { 0 => 5, 2 => 15, 3 => 30, _ => 10 };
            service.Update(s => s.SkipSeconds = seconds);
        }
        else if (ReferenceEquals(sender, SpeedCombo) && SpeedCombo.SelectedIndex >= 0 && SpeedCombo.SelectedIndex < PlaybackSpeeds.Values.Length)
        {
            var speed = PlaybackSpeeds.Values[SpeedCombo.SelectedIndex];
            service.Update(s => s.DefaultPlaybackSpeed = speed);
        }
        else if (ReferenceEquals(sender, ScaleCombo) && ScaleCombo.SelectedIndex >= 0)
        {
            var mode = ScaleModes.Clamp(ScaleCombo.SelectedIndex);
            service.Update(s => s.VideoScaleMode = mode);
        }
    }

    private void ChooseFolder_Click(object sender, RoutedEventArgs e)
    {
        var service = _settings;
        if (service == null) return;

        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Choose the folder Lumora scans for videos",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true
        };

        var current = service.Settings.ScanDirectory;
        if (!string.IsNullOrWhiteSpace(current) && System.IO.Directory.Exists(current))
        {
            dialog.SelectedPath = current;
        }
        else
        {
            var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if (System.IO.Directory.Exists(videos)) dialog.SelectedPath = videos;
        }

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            service.Update(s => s.ScanDirectory = dialog.SelectedPath);
            LoadFromSettings();
            ToastRequested?.Invoke(this, "Scan directory updated");
        }
    }

    private void ResetFolder_Click(object sender, RoutedEventArgs e)
    {
        var service = _settings;
        if (service == null) return;
        service.Update(s => s.ScanDirectory = string.Empty);
        LoadFromSettings();
        ToastRequested?.Invoke(this, "Reset to scan the default Videos library");
    }
}
