using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace SkyModel.Viewer;

public sealed partial class MainWindow
{
    private readonly List<Action> _syncProportionFields = [];
    private readonly List<Button> _previewDirectionButtons = [];
    private PreviewProportions _previewProportions = PreviewView.Default;
    private bool _syncingProportions;

    private void InitializePreviewViewSettings()
    {
        AddProportionField("proportionWidth", value => value.Width, (value, percent) => value with { Width = percent });
        AddProportionField("proportionDepth", value => value.Depth, (value, percent) => value with { Depth = percent });
        DefaultProportionsButton.Click += (_, _) => SelectProportions(PreviewView.Default);
        OriginalProportionsButton.Click += (_, _) => SelectProportions(PreviewView.Original);

        foreach (var direction in PreviewView.Directions)
        {
            var index = _previewDirectionButtons.Count;
            if (index % 2 == 0) PreviewDirections.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var button = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 30, Padding = new Thickness(6, 3, 6, 3), IsEnabled = false };
            ViewerLocale.SetKey(button, "render.view" + char.ToUpperInvariant(direction[0]) + direction[1..]);
            Grid.SetRow(button, index / 2);
            Grid.SetColumn(button, index % 2);
            button.Click += (_, _) => _renderer?.SnapView(direction);
            PreviewDirections.Children.Add(button);
            _previewDirectionButtons.Add(button);
        }
        AutomationProperties.SetLabeledBy(ShowArrowsSwitch, ShowArrowsLabel);
        AutomationProperties.SetLabeledBy(InvertHorizontalOrbitSwitch, InvertHorizontalOrbitLabel);
        AutomationProperties.SetLabeledBy(InvertVerticalOrbitSwitch, InvertVerticalOrbitLabel);
        SyncPreviewProportions();
    }

    private void AddProportionField(string key, Func<PreviewProportions, int> get, Func<PreviewProportions, int, PreviewProportions> set)
    {
        var (_, slider, input) = CreateRenderField(PreviewProportionFields, key, PreviewView.MinPercent, PreviewView.MaxPercent, 1);
        string FormatValue() => get(_previewProportions).ToString(CultureInfo.CurrentCulture);
        _syncProportionFields.Add(() => { slider.Value = get(_previewProportions); input.Text = FormatValue(); });
        void Apply(double value) => SetProportions(set(_previewProportions, PreviewView.ClampPercent(value, get(_previewProportions))));
        slider.ValueChanged += (_, args) =>
        {
            if (_syncingProportions) return;
            Apply(args.NewValue);
            _syncingProportions = true;
            input.Text = FormatValue();
            _syncingProportions = false;
        };
        input.TextChanged += (_, _) =>
        {
            if (_syncingProportions || !double.TryParse(input.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var value)) return;
            Apply(value);
            _syncingProportions = true;
            slider.Value = get(_previewProportions);
            _syncingProportions = false;
        };
        input.LostFocus += (_, _) => SyncPreviewProportions();
    }

    private void SelectProportions(PreviewProportions value)
    {
        SetProportions(value);
        SyncPreviewProportions();
    }

    private void SetProportions(PreviewProportions value)
    {
        if (_previewProportions == value) return;
        _previewProportions = value;
        _renderer?.SetProportions(value);
        SyncProportionButtons();
    }

    private void SyncPreviewProportions()
    {
        _syncingProportions = true;
        foreach (var sync in _syncProportionFields) sync();
        SyncProportionButtons();
        _syncingProportions = false;
    }

    private void SyncProportionButtons()
    {
        DefaultProportionsButton.IsChecked = _previewProportions == PreviewView.Default;
        OriginalProportionsButton.IsChecked = _previewProportions == PreviewView.Original;
    }
}
