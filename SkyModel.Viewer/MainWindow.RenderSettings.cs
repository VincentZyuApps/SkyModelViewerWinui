using System.Globalization;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VirtualKey = Windows.System.VirtualKey;

namespace SkyModel.Viewer;

public sealed partial class MainWindow
{
    private readonly List<Action> _syncRenderFields = [];
    private DispatcherQueueTimer? _renderFrameTimer;
    private DispatcherQueueTimer? _renderSaveTimer;
    private bool _syncingRenderSettings;
    private bool _renderSettingsOpen;

    private void InitializeRenderSettings()
    {
        _settings.RenderPreview = (_settings.RenderPreview ?? PreviewRenderSettings.Default).Normalize();
        _renderFrameTimer = DispatcherQueue.CreateTimer();
        _renderFrameTimer.Interval = TimeSpan.FromMilliseconds(16);
        _renderFrameTimer.IsRepeating = false;
        _renderFrameTimer.Tick += (_, _) => _renderer?.SetRenderSettings(_settings.RenderPreview);
        _renderSaveTimer = DispatcherQueue.CreateTimer();
        _renderSaveTimer.Interval = TimeSpan.FromMilliseconds(300);
        _renderSaveTimer.IsRepeating = false;
        _renderSaveTimer.Tick += (_, _) => SettingsStore.Save(_settings);

        AddRenderField("ambient", 0, 1, 0.01, s => s.Ambient, (s, v) => s with { Ambient = v });
        AddRenderField("keyLight", 0, 1, 0.01, s => s.KeyLight, (s, v) => s with { KeyLight = v });
        AddRenderField("exposure", -2, 2, 0.01, s => s.Exposure, (s, v) => s with { Exposure = v });
        AddRenderField("warmth", -100, 100, 1, s => s.Warmth, (s, v) => s with { Warmth = v });
        RenderSettingsButton.Click += (_, _) => SetRenderSettingsOpen(!_renderSettingsOpen);
        RenderSettingsClose.Click += (_, _) => SetRenderSettingsOpen(false);
        RenderSettingsReset.Click += (_, _) => { SaveRenderSettingChange(PreviewRenderSettings.Default); SyncRenderSettings(); };
        RenderTextureOnly.Toggled += (_, _) =>
        {
            if (_syncingRenderSettings) return;
            SaveRenderSettingChange(_settings.RenderPreview with { TextureOnly = RenderTextureOnly.IsOn });
            SyncRenderSettings();
        };
        PreviewWorkspace.SizeChanged += (_, _) => LayoutRenderSettings();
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

    private void AddRenderField(string key, double min, double max, double step,
        Func<PreviewRenderSettings, double> get, Func<PreviewRenderSettings, double, PreviewRenderSettings> set)
    {
        var label = new TextBlock();
        ViewerLocale.SetKey(label, "render." + key);
        var slider = new Slider { Minimum = min, Maximum = max, StepFrequency = step, SmallChange = step, IsThumbToolTipEnabled = false };
        var input = new TextBox { MinWidth = 0, Width = 74, VerticalAlignment = VerticalAlignment.Center, InputScope = new InputScope { Names = { new InputScopeName(InputScopeNameValue.Number) } } };
        AutomationProperties.SetLabeledBy(slider, label);
        AutomationProperties.SetLabeledBy(input, label);
        var controls = new Grid { ColumnSpacing = 8 };
        controls.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        controls.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(input, 1);
        controls.Children.Add(slider);
        controls.Children.Add(input);
        var row = new StackPanel { Spacing = 2 };
        row.Children.Add(label);
        row.Children.Add(controls);
        RenderSettingsFields.Children.Add(row);

        string FormatValue() => get(_settings.RenderPreview).ToString("0.##", CultureInfo.CurrentCulture);
        _syncRenderFields.Add(() =>
        {
            slider.Value = get(_settings.RenderPreview);
            input.Text = FormatValue();
            slider.IsEnabled = input.IsEnabled = !_settings.RenderPreview.TextureOnly;
        });
        slider.ValueChanged += (_, args) =>
        {
            if (_syncingRenderSettings) return;
            SaveRenderSettingChange(set(_settings.RenderPreview, args.NewValue));
            _syncingRenderSettings = true;
            input.Text = FormatValue();
            _syncingRenderSettings = false;
        };
        input.TextChanged += (_, _) =>
        {
            if (_syncingRenderSettings || !double.TryParse(input.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value) || !double.IsFinite(value)) return;
            SaveRenderSettingChange(set(_settings.RenderPreview, value));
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
        foreach (var field in _syncRenderFields) field();
        _syncingRenderSettings = false;
    }

    private void SaveRenderSettingChange(PreviewRenderSettings settings)
    {
        var normalized = settings.Normalize();
        if (_settings.RenderPreview == normalized) return;
        _settings.RenderPreview = normalized;
        if (_renderFrameTimer is { IsRunning: false }) _renderFrameTimer.Start();
        _renderSaveTimer?.Stop();
        _renderSaveTimer?.Start();
    }

    private void SetRenderSettingsOpen(bool open)
    {
        _renderSettingsOpen = open;
        RenderSettingsButton.IsChecked = open;
        LayoutRenderSettings();
        (open ? (Control)RenderSettingsClose : RenderSettingsButton).Focus(FocusState.Programmatic);
    }

    private void LayoutRenderSettings()
    {
        var docked = RootGrid.ActualWidth >= 1280;
        RenderSettingsPane.Visibility = _renderSettingsOpen ? Visibility.Visible : Visibility.Collapsed;
        Grid.SetColumn(RenderSettingsPane, docked ? 1 : 0);
        RenderSettingsPane.Width = docked || PreviewWorkspace.ActualWidth <= 0 ? 300 : Math.Min(300, PreviewWorkspace.ActualWidth);
        RenderSettingsColumn.Width = new GridLength(_renderSettingsOpen && docked ? 300 : 0);
    }

    private void UpdateRenderSettingsAvailability()
    {
        RenderSettingsHint.Visibility = _payload?.Texture is not null && _previewMode is not (PreviewMode.White or PreviewMode.Wire)
            ? Visibility.Collapsed : Visibility.Visible;
    }

    private void RenderPreviewEnter_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (!_renderSettingsOpen) return;
        var focused = FocusManager.GetFocusedElement(RootGrid.XamlRoot) as DependencyObject;
        if (focused is not (TextBox or Slider)) return;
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
