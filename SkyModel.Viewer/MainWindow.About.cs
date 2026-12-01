using System.Reflection;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using WinRT.Interop;
using static SkyModel.Viewer.ViewerLocale;

namespace SkyModel.Viewer;

public sealed partial class MainWindow
{
    private const string ProjectUrl = "https://github.com/VincentZyuApps/SkyModelViewerWinuiAndWebui";
    private static readonly string ProductVersion = typeof(MainWindow).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "Unknown";

    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel { Spacing = 10, MaxWidth = 360 };
        var title = AboutText($"Sky Model Viewer · v{ProductVersion}");
        title.FontWeight = FontWeights.SemiBold;
        panel.Children.Add(title);
        panel.Children.Add(AboutText("WinUI · Direct3D 11"));
        panel.Children.Add(AboutText(T("shared.disclaimer")));
        panel.Children.Add(AboutLink("github", T("shared.project"), ProjectUrl));
        panel.Children.Add(AboutLink("book", T("shared.fullNotice"), ProjectUrl + (ViewerLocale.Current == "en-US"
                ? "/blob/main/README.en-us.md#legal-notice"
                : "/blob/main/README.md#legal-notice")));
        var copy = new Button { Content = $"📋 {T("native.copyDisplay")}" };
        var feedback = AboutText("");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetLiveSetting(feedback, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        copy.Click += (_, _) =>
        {
            try
            {
                var package = new DataPackage();
                package.SetText(DisplayDiagnostics.Capture(WindowNative.GetWindowHandle(this), ProductVersion,
                    RootGrid.XamlRoot?.RasterizationScale, (PreviewPanel.ActualWidth, PreviewPanel.ActualHeight),
                    (PreviewPanel.CompositionScaleX, PreviewPanel.CompositionScaleY), _renderer?.BackBufferSize));
                Clipboard.SetContent(package);
                Clipboard.Flush();
                feedback.Text = T("native.displayCopied");
            }
            catch (Exception ex)
            {
                AppLog.Write($"Copy display diagnostics failed: {ex}");
                feedback.Text = T("native.displayCopyFailed");
            }
        };
        panel.Children.Add(copy);
        panel.Children.Add(feedback);
        new Flyout { Content = panel, Placement = FlyoutPlacementMode.Bottom }.ShowAt(AboutButton);
    }

    private static TextBlock AboutText(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };

    private static HyperlinkButton AboutLink(string icon, string label, string url)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(new Image
        {
            Source = new SvgImageSource(new Uri($"ms-appx:///Assets/About/{icon}.svg")),
            Width = 16,
            Height = 16,
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        var link = new HyperlinkButton { Content = row, NavigateUri = new Uri(url), Padding = new Thickness(0) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(link, label);
        return link;
    }

    private void LanguageButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        foreach (var (id, label) in Languages)
        {
            var item = new RadioMenuFlyoutItem { Text = label, GroupName = "ViewerLanguage", IsChecked = id == ViewerLocale.Current };
            item.SetBinding(Control.FontFamilyProperty, new Binding { Source = LanguageButton, Path = new PropertyPath(nameof(Control.FontFamily)) });
            item.Click += (_, _) =>
            {
                Select(id);
                _settings.Locale = ViewerLocale.Current;
                SettingsStore.Save(_settings);
                RootGrid.Language = ViewerLocale.Current;
                UpdateChromeText();
            };
            menu.Items.Add(item);
        }
        menu.ShowAt(LanguageButton);
    }

    private void UpdateChromeText()
    {
        UpdateClientBadge();
        UpdateInstallStatus();
        UpdateThemeLabel();
        UpdateFontLabel();
        RefreshInteractionState();
        RefreshLocalizedState();
    }

    private RectInt32[] _titleBarInput = [];

    private void UpdateTitleBarInput()
    {
        if (RootGrid.XamlRoot is not { } root) return;
        var regions = new FrameworkElement[] { AboutButton, LanguageButton, ClientBadge, TitleActionsScroller }
            .Where(element => element.ActualWidth > 0 && element.ActualHeight > 0 && element.Visibility == Visibility.Visible)
            .Select(element =>
            {
                var bounds = element.TransformToVisual(RootGrid).TransformBounds(
                    new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));
                var scale = root.RasterizationScale;
                var x = (int)Math.Floor(bounds.X * scale);
                var y = (int)Math.Floor(bounds.Y * scale);
                return new RectInt32(x, y, (int)Math.Ceiling(bounds.Right * scale) - x, (int)Math.Ceiling(bounds.Bottom * scale) - y);
            }).ToArray();
        if (_titleBarInput.SequenceEqual(regions)) return;
        InputNonClientPointerSource.GetForWindowId(AppWindow.Id)
            .SetRegionRects(NonClientRegionKind.Passthrough, regions);
        _titleBarInput = regions;
    }

    private void UpdatePaginationText()
    {
        var pages = Math.Max(1, (int)Math.Ceiling(_filteredItems.Count / (double)Math.Max(1, _pageSize)));
        MeshCountText.Text = _assets is null ? T("shared.noIndex") : T(_onlyIcons ? "shared.iconPage" : "shared.page",
            ("page", _page), ("pages", pages), ("count", _filteredItems.Count.ToString("N0")));
        BuildPagination(_filteredItems.Count == 0 ? 0 : pages);
    }

    private void RefreshLocalizedState()
    {
        _indexLoading.Refresh();
        _previewLoading.Refresh();
        _iconLoading.Refresh();
        StatusBar.Title = _statusMessage?.Format() ?? T("native.ready");
        if (OperationNotificationBar.IsOpen)
        {
            OperationNotificationBar.Title = NotificationTitle(_notificationIsPersistent, OperationNotificationBar.Severity);
            if (_notificationMessage is { } message) OperationNotificationBar.Message = message.Format();
        }
        UpdatePaginationText();
        InfoGpuValue.Text = RendererDisplayName();
        if (_modelStage is { } stage)
        {
            UpdateModelTransition(stage);
        }
        else if (_selectedItem is null)
        {
            SelectionTitle.Text = T("shared.noModel");
            PreviewHint.Text = T("shared.chooseModel");
            if (InfoAbsolutePathValue.Text != "—" && _assets is not null) ShowIndexLabels(_meshes.Count);
            else InfoSummaryText.Text = T("shared.detailsHint");
        }
        else if (_modelLoadError is { } error)
        {
            ShowLoadErrorText(_selectedItem, error);
        }
        else if (_payload is { } payload)
        {
            ShowModelInfo(_selectedItem, payload);
        }
        else
        {
            SelectionMeta.Text = $"{_selectedItem.Entry.Category} | {_selectedItem.Entry.RelativePath} | {T("shared.waitRender")}";
            InfoSummaryText.Text = T("shared.selectedWaiting");
        }
        RefreshIconText();
    }
}
