using System.Diagnostics;
using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI.ViewManagement;
using VirtualKey = Windows.System.VirtualKey;

namespace SkyModel.Viewer;

public sealed partial class MainWindow
{
    // Keep the drawer dimensions and motion in step with the WebUI CSS.
    private const double RenderSettingsWidth = 300;
    private const double RenderSettingsDockBreakpoint = 1280;
    private const double RenderSettingsDurationMs = 200;
    private readonly List<Action> _syncRenderFields = [];
    private readonly Dictionary<string, ToggleButton> _renderPresetButtons = [];
    private readonly UISettings _renderSettingsMotion = new();
    private DispatcherQueueTimer? _renderFrameTimer;
    private DispatcherQueueTimer? _renderSaveTimer;
    private bool _syncingRenderSettings;
    private bool _renderSettingsOpen;
    private double _renderSettingsProgress;
    private double _renderSettingsAnimationFrom;
    private long? _renderSettingsAnimationStart;

    private bool RenderSettingsDocked => RootGrid.ActualWidth >= RenderSettingsDockBreakpoint;

    private void InitializeRenderSettings()
    {
        _settings.RenderPreview = (_settings.RenderPreview ?? PreviewRenderSettings.Default).Normalize();
        _settings.CustomRenderPreview = PreviewRenderSettings.RestoreCustom(_settings.RenderPreview, _settings.CustomRenderPreview);
        _renderFrameTimer = DispatcherQueue.CreateTimer();
        _renderFrameTimer.Interval = TimeSpan.FromMilliseconds(16);
        _renderFrameTimer.IsRepeating = false;
        _renderFrameTimer.Tick += (_, _) => _renderer?.SetRenderSettings(_settings.RenderPreview);
        _renderSaveTimer = DispatcherQueue.CreateTimer();
        _renderSaveTimer.Interval = TimeSpan.FromMilliseconds(300);
        _renderSaveTimer.IsRepeating = false;
        _renderSaveTimer.Tick += (_, _) => SettingsStore.Save(_settings);

        foreach (var id in PreviewRenderSettings.Presets.Keys.Append("custom")) AddRenderPreset(id);
        AutomationProperties.SetLabeledBy(RenderPresetsGrid, RenderPresetLabel);
        AutomationProperties.SetLabeledBy(RenderTextureOnly, RenderTextureOnlyLabel);
        AddRenderField(RenderSettingsFields, "ambient", s => s.Ambient, (s, v) => s with { Ambient = v });
        AddRenderField(RenderSettingsFields, "keyLight", s => s.KeyLight, (s, v) => s with { KeyLight = v });
        AddRenderField(RenderSettingsFields, "clothStrength", s => s.ClothStrength, (s, v) => s with { ClothStrength = v });
        AddRenderField(RenderSettingsFields, "transmission", s => s.Transmission, (s, v) => s with { Transmission = v });
        AddRenderField(RenderSettingsFields, "exposure", s => s.Exposure, (s, v) => s with { Exposure = v });
        AddRenderField(RenderSettingsFields, "warmth", s => s.Warmth, (s, v) => s with { Warmth = v });
        AddRenderField(RenderAdvancedFields, "ambientWarmth", s => s.AmbientWarmth, (s, v) => s with { AmbientWarmth = v });
        AddRenderField(RenderAdvancedFields, "keyWarmth", s => s.KeyWarmth, (s, v) => s with { KeyWarmth = v });
        AddRenderField(RenderAdvancedFields, "keyAzimuth", s => s.KeyAzimuth, (s, v) => s with { KeyAzimuth = v });
        AddRenderField(RenderAdvancedFields, "keyElevation", s => s.KeyElevation, (s, v) => s with { KeyElevation = v });
        RenderSettingsButton.Click += (_, _) => SetRenderSettingsOpen(!_renderSettingsOpen);
        RenderSettingsClose.Click += (_, _) => SetRenderSettingsOpen(false);
        RenderSettingsReset.Click += (_, _) => ApplyRenderPreset("default");
        RenderTextureOnly.Toggled += (_, _) =>
        {
            if (_syncingRenderSettings) return;
            SaveRenderSettingChange(_settings.RenderPreview with { TextureOnly = RenderTextureOnly.IsOn });
            SyncRenderSettings();
        };
        PreviewWorkspace.SizeChanged += (_, args) =>
        {
            PreviewWorkspaceClip.Rect = new(0, 0, args.NewSize.Width, args.NewSize.Height);
            LayoutRenderSettings();
        };
        RootGrid.SizeChanged += (_, _) => LayoutRenderSettings();
        var escape = new KeyboardAccelerator { Key = VirtualKey.Escape };
        escape.Invoked += (_, args) =>
        {
            if (!_renderSettingsOpen || IconOverlay.Visibility == Visibility.Visible) return;
            SetRenderSettingsOpen(false);
            args.Handled = true;
        };
        RootGrid.KeyboardAccelerators.Add(escape);
        SyncRenderSettings();
    }

    private void AddRenderPreset(string id)
    {
        var index = _renderPresetButtons.Count;
        var column = index % 2;
        var row = index / 2;
        if (column == 0) RenderPresetsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var button = new ToggleButton { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 30, Padding = new Thickness(6, 3, 6, 3) };
        ViewerLocale.SetKey(button, "render.preset_" + id);
        button.ContentTemplate = (DataTemplate)RootGrid.Resources["RenderPresetContent"];
        Grid.SetRow(button, row);
        Grid.SetColumn(button, column);
        if (id == "custom" && column == 0) Grid.SetColumnSpan(button, 2);
        RenderPresetsGrid.Children.Add(button);
        _renderPresetButtons.Add(id, button);
        button.Click += (_, _) => ApplyRenderPreset(id);
    }

    private void ApplyRenderPreset(string id)
    {
        var preset = id == "custom" ? _settings.CustomRenderPreview : PreviewRenderSettings.Presets[id];
        if (preset is not null) SaveRenderSettingChange(preset.AsLighting());
        SyncRenderSettings();
    }

    private void AddRenderField(Panel parent, string key,
        Func<PreviewRenderSettings, double> get, Func<PreviewRenderSettings, double, PreviewRenderSettings> set)
    {
        var label = new TextBlock();
        ViewerLocale.SetKey(label, "render." + key);
        var range = PreviewRenderSettings.GetControl(key);
        var slider = new Slider { Minimum = range.Min, Maximum = range.Max, StepFrequency = range.Step, SmallChange = range.Step, IsThumbToolTipEnabled = false };
        var input = new TextBox { MinWidth = 0, Width = 74, VerticalAlignment = VerticalAlignment.Center, InputScope = new InputScope { Names = { new InputScopeName(InputScopeNameValue.Number) } } };
        AutomationProperties.SetLabeledBy(slider, label);
        AutomationProperties.SetLabeledBy(input, label);
        if (key == "transmission")
        {
            AutomationProperties.GetDescribedBy(slider).Add(RenderBacklightHint);
            AutomationProperties.GetDescribedBy(input).Add(RenderBacklightHint);
        }
        var controls = new Grid { ColumnSpacing = 8 };
        controls.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(input, 1);
        controls.Children.Add(slider);
        controls.Children.Add(input);
        var row = new StackPanel { Spacing = 2 };
        row.Children.Add(label);
        row.Children.Add(controls);
        parent.Children.Add(row);

        string FormatValue() => get(_settings.RenderPreview).ToString("0.##", CultureInfo.CurrentCulture);
        _syncRenderFields.Add(() =>
        {
            row.Visibility = _settings.RenderPreview.IsFieldVisible(key) ? Visibility.Visible : Visibility.Collapsed;
            slider.Value = get(_settings.RenderPreview);
            input.Text = FormatValue();
            slider.IsEnabled = input.IsEnabled = !_settings.RenderPreview.TextureOnly;
        });
        slider.ValueChanged += (_, args) =>
        {
            if (_syncingRenderSettings) return;
            SaveRenderSettingChange(set(_settings.RenderPreview, args.NewValue), manual: true);
            _syncingRenderSettings = true;
            input.Text = FormatValue();
            _syncingRenderSettings = false;
        };
        input.TextChanged += (_, _) =>
        {
            if (_syncingRenderSettings || !double.TryParse(input.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value) || !double.IsFinite(value)) return;
            SaveRenderSettingChange(set(_settings.RenderPreview, value), manual: true);
            _syncingRenderSettings = true;
            slider.Value = get(_settings.RenderPreview);
            _syncingRenderSettings = false;
        };
        input.LostFocus += (_, _) => { if (!_syncingRenderSettings) SyncRenderSettings(); };
        input.KeyDown += (_, args) =>
        {
            if (args.Key != VirtualKey.Enter) return;
            SyncRenderSettings();
            args.Handled = true;
        };
    }

    private void SyncRenderSettings()
    {
        _syncingRenderSettings = true;
        RenderTextureOnly.IsOn = _settings.RenderPreview.TextureOnly;
        RenderRawHint.Visibility = RenderTextureOnly.IsOn ? Visibility.Visible : Visibility.Collapsed;
        var mode = _settings.RenderPreview.Mode;
        RenderClothHint.Visibility = mode == "cloth" && !RenderTextureOnly.IsOn ? Visibility.Visible : Visibility.Collapsed;
        RenderBacklightHint.Visibility = mode == "backlight" && !RenderTextureOnly.IsOn ? Visibility.Visible : Visibility.Collapsed;
        RenderAdvancedGroup.Visibility = mode == "classic" ? Visibility.Visible : Visibility.Collapsed;
        UpdateRenderSettingsAvailability();
        foreach (var field in _syncRenderFields) field();
        _syncingRenderSettings = false;
        SyncRenderPresets();
    }

    private void SyncRenderPresets()
    {
        var settings = _settings.RenderPreview;
        var active = settings.TextureOnly ? null : settings.FindPreset() ?? "custom";
        foreach (var (id, button) in _renderPresetButtons)
        {
            button.IsChecked = id == active;
            button.IsEnabled = id != "custom" || _settings.CustomRenderPreview is not null;
        }
    }

    private void SaveRenderSettingChange(PreviewRenderSettings settings, bool manual = false)
    {
        var normalized = settings.Normalize();
        if (_settings.RenderPreview == normalized) return;
        _settings.RenderPreview = normalized;
        if (manual) _settings.CustomRenderPreview = normalized.AsLighting();
        SyncRenderPresets();
        if (_renderFrameTimer is { IsRunning: false }) _renderFrameTimer.Start();
        _renderSaveTimer?.Stop();
        _renderSaveTimer?.Start();
    }

    private void SetRenderSettingsOpen(bool open)
    {
        if (_renderSettingsOpen == open) return;
        _renderSettingsOpen = open;
        RenderSettingsButton.IsChecked = open;
        if (!open) RenderSettingsButton.Focus(FocusState.Programmatic);
        RenderSettingsPane.IsHitTestVisible = open;
        RenderSettingsScroll.IsEnabled = open;
        StopRenderSettingsAnimation();

        var target = open ? 1d : 0d;
        if (_renderSettingsMotion.AnimationsEnabled && _renderSettingsProgress != target)
        {
            _renderSettingsAnimationFrom = _renderSettingsProgress;
            _renderSettingsAnimationStart = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += AnimateRenderSettings;
        }
        else
        {
            _renderSettingsProgress = target;
        }
        LayoutRenderSettings();
        if (open) RenderSettingsClose.Focus(FocusState.Programmatic);
    }

    private void AnimateRenderSettings(object? sender, object args)
    {
        if (_renderSettingsAnimationStart is not long start) return;
        var target = _renderSettingsOpen ? 1d : 0d;
        var distance = target - _renderSettingsAnimationFrom;
        // On reversal, continue from the currently displayed position without a jump.
        var duration = RenderSettingsDurationMs * Math.Abs(distance);
        var remaining = 1 - Math.Min(1, Stopwatch.GetElapsedTime(start).TotalMilliseconds / duration);
        _renderSettingsProgress = remaining > 0
            ? _renderSettingsAnimationFrom + distance * (1 - remaining * remaining * remaining)
            : target;
        if (remaining <= 0) StopRenderSettingsAnimation();
        LayoutRenderSettings();
    }

    private void StopRenderSettingsAnimation()
    {
        if (_renderSettingsAnimationStart is null) return;
        CompositionTarget.Rendering -= AnimateRenderSettings;
        _renderSettingsAnimationStart = null;
    }

    private void LayoutRenderSettings()
    {
        var width = PreviewWorkspace.ActualWidth > 0 ? Math.Min(RenderSettingsWidth, PreviewWorkspace.ActualWidth) : RenderSettingsWidth;
        RenderSettingsPane.Width = width;
        RenderSettingsSlide.X = width * (1 - _renderSettingsProgress);
        RenderSettingsPane.Visibility = _renderSettingsOpen || _renderSettingsProgress > 0 ? Visibility.Visible : Visibility.Collapsed;
        RenderSettingsColumn.Width = new GridLength(RenderSettingsDocked ? width * _renderSettingsProgress : 0);
    }

    private void UpdateRenderSettingsAvailability()
    {
        bool applicable = _payload?.Texture is not null && _previewMode is not (PreviewMode.White or PreviewMode.Wire);
        RenderSettingsHint.Visibility = applicable ? Visibility.Collapsed : Visibility.Visible;
        bool hasRegion = _payload?.BacklightMask is not null && (_renderer?.HasBacklightMask ?? true);
        RenderNoClothRegion.Visibility = applicable && !hasRegion && _settings.RenderPreview.Mode == "backlight"
            && !_settings.RenderPreview.TextureOnly ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RenderPreviewEnter_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!_renderSettingsOpen) return;
        var focused = FocusManager.GetFocusedElement(RootGrid.XamlRoot) as DependencyObject;
        for (var element = focused; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element != RenderSettingsPane) continue;
            if (focused is TextBox) SyncRenderSettings();
            // Enter in the settings pane must not invoke the global model reload shortcut.
            args.Handled = true;
            return;
        }
    }
}
