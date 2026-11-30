using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using SkyModel.Core.Assets;
using SkyModel.Core.Clients;
using SkyModel.Core.Icons;
using SkyModel.Core.Indexing;
using SkyModel.Core.Models;
using SkyModel.Core.Parsing;
using SkyModel.Core.Resources;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using WinRT.Interop;

namespace SkyModel.Viewer;

public sealed partial class MainWindow : Window
{
    private enum PointerOperation
    {
        None,
        Pan,
        Orbit,
    }

    private enum BusyOperation
    {
        None,
        Index,
        Render,
    }

    private static readonly TimeSpan NotificationAutoDismissDelay = TimeSpan.FromSeconds(5);
    private static readonly JsonSerializerOptions ModelInfoJsonOptions = new() { WriteIndented = true };
    private readonly ViewerSettings _settings = SettingsStore.Load();
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _windowSizeSaveTimer;
    private List<MeshListItem> _meshes = [];
    private List<MeshListItem> _filteredItems = [];
    private IReadOnlyList<MeshListItem> _pageItems = [];
    private MeshListItem? _selectedItem;
    private ModelPayload? _payload;
    private PreviewRenderer? _renderer;
    private uint _pointerId;
    private PointerOperation _pointerOperation;
    private Windows.Foundation.Point _lastPointer;
    private bool _startupScanStarted;
    private int _renderRequest;
    private PreviewMode _previewMode = PreviewMode.CompareHorizontal;
    private BusyOperation _busyOperation;
    private bool _modelTransitionActive;
    private int _notificationVersion;
    private bool _notificationIsPersistent;
    private Storyboard? _notificationStoryboard;
    private ISkyAssetSource? _assets;
    private SkyClientKind? _clientKind;
    private string? _installPath;
    private static readonly FontFamily DesignFontFamily =
        new("ms-appx:///Fonts/LXGWWenKai-Regular.ttf#LXGW WenKai, Segoe UI Emoji, Segoe UI Symbol, Segoe UI");
    private static readonly FontFamily IconFontFamily =
        new("Segoe Fluent Icons, Segoe MDL2 Assets");
    private bool _designFont = true;
    private SkyMaterialResolver? _materialResolver;
    private SkyIconLibrary? _iconLibrary;
    private SkyMeshIconIndex? _meshIcons;
    private HashSet<string>? _meshIconPaths;
    private Task? _iconLoadTask;
    private string? _iconErrorMessage;
    private int _iconRequest;
    private int _iconPanelRequest;
    private int _page = 1;
    private int _pageSize;
    private bool _onlyIcons;
    private bool _suppressSelectionChanged;
    private int _modelIconRequest;
    private int _iconFeedbackVersion;
    private readonly SemaphoreSlim _iconSemaphore = new(4, 4);
    private readonly Dictionary<string, IconBitmap> _iconBitmapCache = new(StringComparer.Ordinal);

    public MainWindow()
    {
        InitializeComponent();
        ApplyWindowIcon();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(
            Math.Clamp(_settings.WindowWidth, 640, 3840),
            Math.Clamp(_settings.WindowHeight, 600, 2160)));

        _previewMode = Math.Clamp(_settings.WindowWidth, 640, 3840) < 1100
            ? PreviewMode.CompareVertical
            : PreviewMode.CompareHorizontal;
        ApplyPreviewModeButtons();

        _windowSizeSaveTimer = DispatcherQueue.CreateTimer();
        _windowSizeSaveTimer.Interval = TimeSpan.FromMilliseconds(300);
        _windowSizeSaveTimer.IsRepeating = false;
        _windowSizeSaveTimer.Tick += (_, _) => SettingsStore.Save(_settings);
        AppWindow.Changed += (_, args) =>
        {
            if (!args.DidSizeChange || !TryCaptureWindowSize()) return;
            _windowSizeSaveTimer.Stop();
            _windowSizeSaveTimer.Start();
        };

        ApplyTheme();
        ApplyFont();
        AutoLoadSwitch.IsOn = _settings.AutoLoadSavedPath;
        AutoRenderSwitch.IsOn = _settings.AutoRenderOnSelection;
        InvertHorizontalOrbitSwitch.IsOn = _settings.InvertHorizontalOrbit;
        InvertVerticalOrbitSwitch.IsOn = _settings.InvertVerticalOrbit;
        _onlyIcons = _settings.OnlyShowIcons;
        OnlyIconsSwitch.IsOn = _onlyIcons;

        _pageSize = SavedClients.PageSizes.Contains(_settings.MeshPageSize)
            ? _settings.MeshPageSize
            : 100;
        PageSizeBox.ItemsSource = SavedClients.PageSizes;
        PageSizeBox.SelectedItem = _pageSize;

        var initialKind = SavedClients.Parse(_settings.LastClient);
        var initialPath = initialKind is not null
            ? SavedClients.Path(_settings, initialKind.Value)
            : _settings.SteamInstallPath ?? _settings.NeteaseInstallPath;
        _installPath = !string.IsNullOrWhiteSpace(initialPath)
            && SkyInstallScanner.DetectClient(initialPath) is not null
                ? initialPath
                : SkyInstallScanner.FindDefaultInstallLocation();

        UpdateRestoreButtons();
        UpdateClientBadge();
        UpdateInstallStatus();
        RefreshInteractionState();

        Closed += (_, _) =>
        {
            _windowSizeSaveTimer.Stop();
            TryCaptureWindowSize();
            SettingsStore.Save(_settings);
            _renderer?.Dispose();
            _renderer = null;
        };
    }

    private void ApplyWindowIcon()
    {
        var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "Brand", "SkyModelViewer.ico");
        if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
    }

    private bool TryCaptureWindowSize()
    {
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter
            && presenter.State != Microsoft.UI.Windowing.OverlappedPresenterState.Restored)
        {
            return false;
        }

        var size = AppWindow.Size;
        if (size.Width <= 0 || size.Height <= 0) return false;
        _settings.WindowWidth = size.Width;
        _settings.WindowHeight = size.Height;
        return true;
    }

    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (_startupScanStarted) return;
        _startupScanStarted = true;
        ApplyFont();
        var kind = SavedClients.PickAutoLoad(_settings, _settings.AutoLoadSavedPath);
        if (kind is not null)
        {
            var path = SavedClients.Path(_settings, kind.Value);
            if (!string.IsNullOrWhiteSpace(path))
            {
                await ScanInstallPathAsync(path, kind.Value);
            }
        }
    }

    private void AutoLoadSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _settings.AutoLoadSavedPath = AutoLoadSwitch.IsOn;
        SettingsStore.Save(_settings);
    }

    private void AutoRenderSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _settings.AutoRenderOnSelection = AutoRenderSwitch.IsOn;
        SettingsStore.Save(_settings);
    }

    private void InvertHorizontalOrbitSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _settings.InvertHorizontalOrbit = InvertHorizontalOrbitSwitch.IsOn;
        SettingsStore.Save(_settings);
    }

    private void InvertVerticalOrbitSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _settings.InvertVerticalOrbit = InvertVerticalOrbitSwitch.IsOn;
        SettingsStore.Save(_settings);
    }

    private void ShowArrowsSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _renderer?.SetArrows(ShowArrowsSwitch.IsOn);
    }

    private void ClientBadge_Tapped(object sender, TappedRoutedEventArgs e)
    {
        ShowClientInfoFlyout(ClientBadge);
        e.Handled = true;
    }

    private void ClientInfoButton_Click(object sender, RoutedEventArgs e)
    {
        ShowClientInfoFlyout(ClientInfoButton);
    }

    private void ShowClientInfoFlyout(FrameworkElement anchor)
    {
        var path = CurrentClientPath();
        var info = string.IsNullOrWhiteSpace(path)
            ? null
            : SkyClientInfoReader.Read(path);

        var flyout = new Flyout();
        var panel = new StackPanel { Spacing = 8, MinWidth = 320 };

        panel.Children.Add(new TextBlock
        {
            Text = ClientLabel(_clientKind ?? SkyClientKind.Steam),
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
        });

        panel.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(path) ? "未选择 Sky 安装目录" : path,
            FontSize = 12,
            IsTextSelectionEnabled = true,
            TextWrapping = TextWrapping.Wrap,
        });

        if (info is not null)
        {
            var rows = new[]
            {
                ("游戏版本", info.Version),
                ("构建号", info.BuildNumber),
                ("分支", info.Branch),
                ("渠道", info.Channel),
                ("环境", info.Environment),
                ("AppId", info.AppId),
            };
            foreach (var (label, value) in rows)
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                var grid = new Grid { ColumnSpacing = 10 };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.Children.Add(new TextBlock { Text = label, FontSize = 11, Opacity = 0.62, VerticalAlignment = VerticalAlignment.Center });
                var valueText = new TextBlock
                {
                    Text = value,
                    FontSize = 11,
                    IsTextSelectionEnabled = true,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };
                Grid.SetColumn(valueText, 1);
                grid.Children.Add(valueText);
                panel.Children.Add(grid);
            }

            if (!string.IsNullOrWhiteSpace(info.CommitHash))
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "Commit " + info.CommitHash[..Math.Min(12, info.CommitHash.Length)],
                    FontSize = 11,
                    Opacity = 0.5,
                    IsTextSelectionEnabled = true,
                });
            }
        }

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var copyButton = new Button { Content = "复制绝对路径", Height = 30, Padding = new Thickness(10, 0, 10, 0) };
        copyButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            var package = new DataPackage();
            package.SetText(path);
            Clipboard.SetContent(package);
            Clipboard.Flush();
            flyout.Hide();
            SetStatus("已复制安装目录绝对路径", InfoBarSeverity.Success);
        };
        var openButton = new Button { Content = "在资源管理器中打开", Height = 30, Padding = new Thickness(10, 0, 10, 0) };
        openButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
            try
            {
                System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\"");
                flyout.Hide();
            }
            catch (Exception ex)
            {
                AppLog.Write($"Open folder failed: {ex}");
            }
        };
        actions.Children.Add(copyButton);
        actions.Children.Add(openButton);
        panel.Children.Add(actions);

        flyout.Content = panel;
        flyout.Placement = FlyoutPlacementMode.Bottom;
        flyout.ShowAt(anchor);
    }

    private string? CurrentClientPath()
    {
        if (_clientKind is not null)
        {
            var path = SavedClients.Path(_settings, _clientKind.Value);
            if (!string.IsNullOrWhiteSpace(path))
            {
                return path;
            }
        }

        return _installPath;
    }

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.Theme = _settings.Theme switch
        {
            AppTheme.System => AppTheme.Light,
            AppTheme.Light => AppTheme.Dark,
            _ => AppTheme.System,
        };
        SettingsStore.Save(_settings);
        ApplyTheme();
    }

    private void FontButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.DesignFont = !_settings.DesignFont;
        SettingsStore.Save(_settings);
        ApplyFont();
    }

    private void ApplyFont()
    {
        _designFont = _settings.DesignFont;
        FontButtonText.Text = _designFont ? "设计字体" : "系统字体";
        var family = _designFont ? DesignFontFamily : FontFamily.XamlAutoFontFamily;
        // Containers that host data templates: set on the list/grid so newly
        // realized rows inherit the font without walking every container.
        MeshList.FontFamily = family;
        IconGrid.FontFamily = family;
        ApplyFontToTree(RootGrid, family);
    }

    private static void ApplyFontToTree(DependencyObject root, FontFamily family)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);

            // Icon elements render their glyph through an internal TextBlock.
            // Pin the icon font and never walk into their template, otherwise the
            // glyph font is replaced and the symbol turns into a tofu box.
            if (child is IconElement icon)
            {
                if (icon is FontIcon fontIcon)
                {
                    fontIcon.FontFamily = IconFontFamily;
                }

                continue;
            }

            if (child is TextBlock text)
            {
                text.FontFamily = family;
            }

            ApplyFontToTree(child, family);
        }
    }

    private void ApplyTheme()
    {
        RootGrid.RequestedTheme = _settings.Theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        ThemeButtonText.Text = _settings.Theme switch
        {
            AppTheme.Light => "浅色模式",
            AppTheme.Dark => "深色模式",
            _ => "跟随系统",
        };
        ThemeButtonIcon.Text = _settings.Theme switch
        {
            AppTheme.Light => "☀️",
            AppTheme.Dark => "🌙",
            _ => "🖥️",
        };
        UpdateClientBadge();
        DispatcherQueue.TryEnqueue(UpdateRendererTheme);
    }

    private void RootGrid_ActualThemeChanged(FrameworkElement sender, object args)
    {
        UpdateClientBadge();
    }

    private async void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var selectedFile = NativeFilePicker.PickSkyExecutable(WindowNative.GetWindowHandle(this));
            if (selectedFile is null) return;

            var installDirectory = System.IO.Path.GetDirectoryName(selectedFile);
            var kind = string.IsNullOrWhiteSpace(installDirectory)
                ? null
                : SkyInstallScanner.DetectClient(installDirectory);
            if (string.IsNullOrWhiteSpace(installDirectory) || kind is null)
            {
                const string message = "所选 Sky.exe 不包含 data/assets 或 pak/initial.pak";
                SetStatus(message, InfoBarSeverity.Error);
                ShowTransientNotification(message, InfoBarSeverity.Error);
                return;
            }

            _installPath = installDirectory;
            SaveClientPath(kind.Value, installDirectory);
            UpdateRestoreButtons();
            UpdateClientBadge();
            UpdateInstallStatus();
            SetStatus("已选择 Sky.exe");
            ShowTransientNotification("已选择 Sky.exe", InfoBarSeverity.Success);
            await ScanInstallPathAsync(installDirectory, kind.Value);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Sky.exe picker failed: {ex}");
            SetStatus($"无法打开文件选择器: {ex.Message}", InfoBarSeverity.Error);
            ShowTransientNotification($"无法打开文件选择器: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e)
    {
        var path = _installPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            SetStatus("请先选择 Sky 安装目录", InfoBarSeverity.Warning);
            return;
        }

        await ScanInstallPathAsync(path);
    }

    private async Task ScanInstallPathAsync(string path, SkyClientKind? knownKind = null)
    {
        var kind = knownKind ?? SkyInstallScanner.DetectClient(path);
        if (kind is null)
        {
            SetStatus("无效的 Sky 安装目录", InfoBarSeverity.Error);
            ShowTransientNotification("无效的 Sky 安装目录", InfoBarSeverity.Error);
            return;
        }

        var notification = BeginProgressNotification("正在索引 Sky 资源...");
        SetBusyOperation(BusyOperation.Index);
        try
        {
            SetStatus("正在索引资源...");
            TitleStatusText.Text = "⏳ 正在加载...";
            await Task.Yield();
            var result = await Task.Run(() => SkyInstallScanner.Scan(path));
            DisposeAssets();
            _assets = result.Source;
            _clientKind = result.ClientKind;
            _materialResolver = new SkyMaterialResolver(_assets);
            _meshes = result.Meshes.Select(entry => new MeshListItem(entry)).ToList();
            _page = 1;
            _onlyIcons = _settings.OnlyShowIcons;
            OnlyIconsSwitch.IsOn = _onlyIcons;
            OnlyIconsSwitch.IsEnabled = false;
            _installPath = result.InstallRoot;
            ClearSelectionAndPreview(false);
            SaveClientPath(result.ClientKind, result.InstallRoot);
            ApplyFilter();
            ShowIndexInfo(result.InstallRoot, result.AssetsRoot, result.Meshes.Count);
            SetStatus($"已索引 {result.Meshes.Count:N0} 个模型");
            CompleteProgressNotification(
                notification,
                $"已索引 {result.Meshes.Count:N0} 个模型",
                InfoBarSeverity.Success);
            UpdateRestoreButtons();
            UpdateClientBadge();
            UpdateInstallStatus();
            _iconLoadTask = LoadIconIndexAsync(result.Source);
        }
        catch (Exception ex)
        {
            AppLog.Write(ex.ToString());
            SetStatus($"索引失败: {ex.Message}", InfoBarSeverity.Error);
            CompleteProgressNotification(notification, $"索引失败: {ex.Message}", InfoBarSeverity.Error);
        }
        finally
        {
            SetBusyOperation(BusyOperation.None);
            UpdateInstallStatus();
        }
    }

    private void SaveClientPath(SkyClientKind kind, string path)
    {
        SavedClients.SetPath(_settings, kind, path);
        _settings.SkyInstallPath = null;
        _settings.ClientPathVersion = 1;
        SettingsStore.Save(_settings);
    }

    private void DisposeAssets()
    {
        _iconRequest++;
        _iconLoadTask = null;
        _materialResolver?.Dispose();
        _materialResolver = null;
        _assets?.Dispose();
        _assets = null;
        _iconLibrary = null;
        _meshIcons = null;
        _meshIconPaths = null;
        _iconErrorMessage = null;
        foreach (var bitmap in _iconBitmapCache.Values)
        {
            bitmap.Bitmap.Dispose();
        }

        _iconBitmapCache.Clear();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void ApplyFilter(bool resetPage = true)
    {
        var query = SearchBox.Text.Trim();
        IEnumerable<MeshListItem> matching = _meshes;
        if (!string.IsNullOrEmpty(query))
        {
            matching = matching.Where(item =>
                item.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || item.RelativePath.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        if (_onlyIcons && _meshIconPaths is not null)
        {
            matching = matching.Where(item => _meshIconPaths.Contains(item.Entry.RelativePath));
        }

        _filteredItems = matching.ToList();
        if (resetPage)
        {
            _page = 1;
        }

        var totalPages = Math.Max(1, (int)Math.Ceiling(_filteredItems.Count / (double)Math.Max(1, _pageSize)));
        _page = Math.Clamp(_page, 1, totalPages);
        var start = (_page - 1) * _pageSize;
        _pageItems = _filteredItems.Skip(start).Take(_pageSize).ToList();
        MeshList.ItemsSource = _pageItems;

        var noun = _onlyIcons ? "个有图标模型" : "个模型";
        MeshCountText.Text = _filteredItems.Count == 0
            ? $"0 {noun}"
            : $"第 {_page} / {totalPages} 页 · 共 {_filteredItems.Count:N0} {noun}";

        BuildPagination(_filteredItems.Count == 0 ? 0 : totalPages);

        if (_selectedItem is not null && _pageItems.Contains(_selectedItem))
        {
            _suppressSelectionChanged = true;
            MeshList.SelectedItem = _selectedItem;
            _suppressSelectionChanged = false;
        }
        else
        {
            _suppressSelectionChanged = true;
            MeshList.SelectedItem = null;
            _suppressSelectionChanged = false;
        }

        _ = RefreshPageIconsAsync();
    }

    private void PaginationScroller_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (sender is not ScrollViewer scroller) return;
        var delta = e.GetCurrentPoint(scroller).Properties.MouseWheelDelta;
        scroller.ChangeView(scroller.HorizontalOffset - delta, null, null);
        e.Handled = true;
    }

    private void BuildPagination(int totalPages)
    {
        foreach (var (scroller, panel) in new[]
        {
            (PaginationTopScroller, PaginationTop),
            (PaginationBottomScroller, PaginationBottom),
        })
        {
            panel.Children.Clear();
            if (totalPages == 0)
            {
                scroller.Visibility = Visibility.Collapsed;
                continue;
            }

            scroller.Visibility = Visibility.Visible;
            scroller.ChangeView(0, null, null);
            panel.Children.Add(PageButton("上一页", _page - 1, _page <= 1));
            foreach (var item in PageSequence(_page, totalPages))
            {
                if (item is null)
                {
                    panel.Children.Add(new TextBlock
                    {
                        Text = "…",
                        Margin = new Thickness(4, 0, 4, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        Opacity = 0.62,
                    });
                }
                else
                {
                    panel.Children.Add(PageButton(item.Value.ToString(), item.Value, false, item.Value == _page));
                }
            }

            panel.Children.Add(PageButton("下一页", _page + 1, _page >= totalPages));
        }
    }

    private Button PageButton(string label, int target, bool disabled, bool active = false)
    {
        var button = new Button
        {
            Content = label,
            FontSize = 12,
            MinWidth = 24,
            Padding = new Thickness(6, 2, 6, 2),
            IsEnabled = !disabled,
            FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
        };
        if (active && Application.Current.Resources.TryGetValue("AccentButtonStyle", out var style)
            && style is Style accent)
        {
            button.Style = accent;
        }

        button.Click += (_, _) =>
        {
            _page = target;
            ApplyFilter(false);
            var first = _pageItems.FirstOrDefault();
            if (first is not null)
            {
                MeshList.ScrollIntoView(first);
            }
        };
        return button;
    }

    private static IEnumerable<int?> PageSequence(int current, int total)
    {
        if (total <= 7)
        {
            for (var index = 1; index <= total; index++)
            {
                yield return index;
            }

            yield break;
        }

        var pages = new SortedSet<int> { 1, total, current - 1, current, current + 1 };
        if (current <= 2)
        {
            pages.Add(2);
            pages.Add(3);
        }

        if (current >= total - 2)
        {
            pages.Add(total - 1);
            pages.Add(total - 2);
            pages.Add(total - 3);
        }

        var previous = 0;
        foreach (var value in pages.Where(value => value >= 1 && value <= total))
        {
            if (previous != 0 && value - previous > 1)
            {
                yield return null;
            }

            yield return value;
            previous = value;
        }
    }

    private void MeshList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionChanged || _busyOperation != BusyOperation.None) return;
        if (MeshList.SelectedItem is not MeshListItem item) return;
        SelectMesh(item, _settings.AutoRenderOnSelection);
    }

    private void SelectMesh(MeshListItem item, bool render)
    {
        _selectedItem = item;
        SelectionTitle.Text = item.Name;
        SelectionMeta.Text = $"{item.Entry.Category} | {item.Entry.RelativePath} | 等待渲染";
        ShowSelectedModelInfo(item);
        RefreshInteractionState();
        _ = UpdateModelIconAsync(item);
        if (render)
        {
            _ = LoadMeshAsync(item);
        }
    }

    private async void RenderButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is not null) await LoadMeshAsync(_selectedItem);
    }

    private void ClearButton_Click(object sender, RoutedEventArgs e) => ClearSelectionAndPreview(true);

    private void ClearSelectionAndPreview(bool announce)
    {
        _renderRequest++;
        EndModelTransition();
        _selectedItem = null;
        _payload = null;
        _suppressSelectionChanged = true;
        MeshList.SelectedItem = null;
        _suppressSelectionChanged = false;
        SelectionTitle.Text = "未选择模型";
        SelectionMeta.Text = string.Empty;
        ShowEmptyModelInfo();
        SetModelIcon(null);
        PreviewHint.Text = "选择一个模型以预览";
        PreviewHint.Visibility = Visibility.Visible;
        _renderer?.SetScene(null);
        RefreshInteractionState();
        if (announce) SetStatus("已清空模型选择与预览");
    }

    private async Task LoadMeshAsync(MeshListItem item)
    {
        var source = _assets;
        if (source is null)
        {
            SetStatus("请先选择 Sky 安装目录", InfoBarSeverity.Warning);
            return;
        }

        var request = ++_renderRequest;
        var notification = BeginProgressNotification($"正在加载 {item.Name}...");
        var completed = false;
        SetBusyOperation(BusyOperation.Render);
        try
        {
            BeginModelTransition("正在读取模型...");
            UpdateProgressNotification(notification, "正在读取模型...");
            SetStatus($"正在加载 {item.Name}...");
            await Task.Yield();

            UpdateModelTransition("正在解析模型...");
            UpdateProgressNotification(notification, "正在解析模型...");
            var resolver = _materialResolver ??= new SkyMaterialResolver(source);
            var loaded = await Task.Run(() =>
            {
                var relativePath = item.Entry.RelativePath;
                var mesh = TgcMeshReader.ReadMesh(
                    source.ReadAllBytes(relativePath),
                    relativePath,
                    item.Name);
                var scale = resolver.ResolveScale(relativePath) ?? 1f;
                var texture = resolver.ResolveTexture(relativePath);
                return (Mesh: mesh, Scale: scale, Texture: texture);
            });
            if (request != _renderRequest) return;

            UpdateModelTransition("正在读取贴图...");
            UpdateProgressNotification(notification, "正在读取贴图...");
            TextureData? textureData = null;
            string? textureError = null;
            string? textureDisplayPath = null;
            if (loaded.Texture.RelativePath is null)
            {
                textureError = loaded.Texture.Error ?? "未找到关联材质或 diffuseTex";
            }
            else
            {
                textureDisplayPath = DisplayAssetPath(loaded.Texture.RelativePath);
                try
                {
                    var textureBytes = await Task.Run(
                        () => source.ReadAllBytes(loaded.Texture.RelativePath));
                    textureData = await TextureData.LoadAsync(
                        textureBytes,
                        System.IO.Path.GetExtension(loaded.Texture.RelativePath));
                }
                catch (Exception ex)
                {
                    textureError = $"贴图加载失败: {ex.Message}";
                    AppLog.Write(
                        $"Texture load failed: path={loaded.Texture.RelativePath}; error={ex}");
                }
            }
            if (request != _renderRequest) return;

            UpdateModelTransition("正在准备渲染数据...");
            UpdateProgressNotification(notification, "正在准备渲染数据...");
            _payload = await Task.Run(() => ModelPayloadFactory.Create(
                loaded.Mesh,
                loaded.Scale,
                loaded.Texture.Material,
                textureDisplayPath,
                textureData,
                textureError));
            if (request != _renderRequest) return;

            SelectionTitle.Text = loaded.Mesh.Name;
            SelectionMeta.Text = $"{item.Entry.Category} | {item.Entry.RelativePath}";
            PreviewHint.Visibility = Visibility.Collapsed;
            _renderer?.SetScene(_payload);
            ShowModelInfo(item, _payload);
            EndModelTransition();

            var textureStatus = textureData is null
                ? $"贴图模式回退白模: {textureError}"
                : $"{textureData.DisplayFormat} {textureData.Width}x{textureData.Height}";
            AppLog.Write(
                $"Model loaded: path={loaded.Mesh.SourcePath}; triangles={_payload.TriangleCount}; "
                + $"texture={textureDisplayPath ?? "<none>"}; textureStatus={textureStatus}");
            SetStatus(
                $"已加载 {loaded.Mesh.Name} · {textureStatus}",
                textureData is null ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
            CompleteProgressNotification(
                notification,
                $"已加载 {loaded.Mesh.Name} · {textureStatus}",
                textureData is null ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
            completed = true;
        }
        catch (Exception ex)
        {
            if (request != _renderRequest) return;
            AppLog.Write(ex.ToString());
            ShowModelLoadFailure(item, ex.Message);
            SetStatus($"加载失败: {ex.Message}", InfoBarSeverity.Error);
            CompleteProgressNotification(notification, $"加载失败: {ex.Message}", InfoBarSeverity.Error);
            completed = true;
        }
        finally
        {
            if (!completed) CancelProgressNotification(notification);
            if (_busyOperation == BusyOperation.Render) SetBusyOperation(BusyOperation.None);
        }
    }

    private string DisplayAssetPath(string relativePath)
    {
        return _assets is not null && _assets.TryGetFile(relativePath, out var file)
            ? file.DisplayPath
            : relativePath;
    }

    private void BeginModelTransition(string stage)
    {
        _modelTransitionActive = true;
        _payload = null;
        _renderer?.SetScene(null);
        PreviewHint.Visibility = Visibility.Collapsed;
        SelectionInfoContent.Visibility = Visibility.Collapsed;
        SelectionLoadingContent.Visibility = Visibility.Visible;
        PreviewLoadingOverlay.Visibility = Visibility.Visible;
        ModelInfoHeaderContent.Visibility = Visibility.Collapsed;
        ModelInfoLoadingHeader.Visibility = Visibility.Visible;
        ModelInfoContent.Visibility = Visibility.Collapsed;
        ModelInfoLoadingContent.Visibility = Visibility.Visible;
        UpdateModelTransition(stage);
    }

    private void UpdateModelTransition(string stage)
    {
        SelectionLoadingStageText.Text = stage;
        PreviewLoadingStageText.Text = stage;
        ModelInfoLoadingStageText.Text = stage;
        InfoSummaryText.Text = stage;
        RefreshInteractionState();
    }

    private void EndModelTransition()
    {
        _modelTransitionActive = false;
        SelectionInfoContent.Visibility = Visibility.Visible;
        SelectionLoadingContent.Visibility = Visibility.Collapsed;
        PreviewLoadingOverlay.Visibility = Visibility.Collapsed;
        ModelInfoHeaderContent.Visibility = Visibility.Visible;
        ModelInfoLoadingHeader.Visibility = Visibility.Collapsed;
        ModelInfoContent.Visibility = Visibility.Visible;
        ModelInfoLoadingContent.Visibility = Visibility.Collapsed;
        RefreshInteractionState();
    }

    private void ShowModelLoadFailure(MeshListItem item, string message)
    {
        _payload = null;
        _renderer?.SetScene(null);
        EndModelTransition();
        SelectionTitle.Text = item.Name;
        SelectionMeta.Text = $"{item.Entry.Category} | {item.Entry.RelativePath} | 加载失败: {message}";
        ShowSelectedModelInfo(item);
        InfoSummaryText.Text = "模型加载失败";
        InfoTextureValue.Text = "未加载";
        SetPathValue(InfoTexturePathValue, "—");
        InfoMaterialValue.Text = "加载失败";
        InfoShaderValue.Text = "—";
        InfoSamplerValue.Text = "—";
        PreviewHint.Text = "模型加载失败";
        PreviewHint.Visibility = Visibility.Visible;
    }

    private void ShowEmptyModelInfo()
    {
        InfoSummaryText.Text = "选择模型后显示详细信息";
        InfoCategoryValue.Text = "—";
        InfoVertexValue.Text = "—";
        InfoTriangleValue.Text = "—";
        InfoTextureValue.Text = "—";
        SetPathValue(InfoRelativePathValue, "—");
        SetPathValue(InfoAbsolutePathValue, "—");
        SetPathValue(InfoTexturePathValue, "—");
        InfoMaterialValue.Text = "—";
        InfoShaderValue.Text = "—";
        InfoSamplerValue.Text = "—";
        InfoGpuValue.Text = RendererDisplayName();
        SetModelIcon(null);
    }

    private void ShowIndexInfo(string installRoot, string assetsRoot, int count)
    {
        ShowEmptyModelInfo();
        InfoSummaryText.Text = _clientKind is null
            ? $"已索引 {count:N0} 个模型"
            : $"已索引 {count:N0} 个模型 · {ClientLabel(_clientKind.Value)}";
        InfoCategoryValue.Text = "资源索引";
        SetPathValue(InfoAbsolutePathValue, installRoot);
        SetPathValue(InfoRelativePathValue, assetsRoot);
    }

    private void ShowSelectedModelInfo(MeshListItem item)
    {
        ShowEmptyModelInfo();
        InfoSummaryText.Text = "已选择，等待渲染";
        InfoCategoryValue.Text = item.Entry.Category;
        SetPathValue(InfoRelativePathValue, item.Entry.RelativePath);
        SetPathValue(InfoAbsolutePathValue, item.Entry.FullPath);
        CopyModelInfoButton.IsEnabled = true;
    }

    private void ShowModelInfo(MeshListItem item, ModelPayload payload)
    {
        var texture = payload.Texture;
        var textureDisplay = texture is null
            ? "白模回退"
            : $"{texture.DisplayFormat} {texture.Width}×{texture.Height}";
        InfoSummaryText.Text = $"{payload.Vertices.Length:N0} 顶点 · {payload.TriangleCount:N0} 三角面 · {textureDisplay}";
        InfoCategoryValue.Text = item.Entry.Category;
        InfoVertexValue.Text = payload.Vertices.Length.ToString("N0");
        InfoTriangleValue.Text = payload.DroppedTriangles == 0
            ? payload.TriangleCount.ToString("N0")
            : $"{payload.TriangleCount:N0}（丢弃 {payload.DroppedTriangles:N0}）";
        InfoTextureValue.Text = textureDisplay;
        SetPathValue(InfoRelativePathValue, item.Entry.RelativePath);
        SetPathValue(InfoAbsolutePathValue, payload.SourcePath);
        SetPathValue(InfoTexturePathValue, payload.TexturePath ?? payload.TextureError ?? "未找到");
        InfoMaterialValue.Text = JoinAvailable(payload.Material?.Source, payload.Material?.Name);
        InfoShaderValue.Text = ValueOrFallback(payload.Material?.Shader);
        InfoSamplerValue.Text = texture is null
            ? "—"
            : $"{(texture.Linear ? "线性" : "点采样")} · {(texture.Repeat ? "重复" : "钳制")} · {(texture.FlipV ? "翻转 V" : "保持 V")}";
        InfoGpuValue.Text = RendererDisplayName();
        CopyModelInfoButton.IsEnabled = true;
    }

    private string RendererDisplayName() => _renderer is null
        ? "等待 D3D11"
        : $"{_renderer.AdapterName} · {_renderer.FeatureLevel}{(_renderer.UsesWarp ? " · WARP" : string.Empty)}";

    private static void SetPathValue(TextBlock target, string value)
    {
        target.Text = value;
        ToolTipService.SetToolTip(target, value == "—" ? null : value);
    }

    private static string JoinAvailable(params string?[] values)
    {
        var available = values.Where(value => !string.IsNullOrWhiteSpace(value));
        var result = string.Join(" · ", available);
        return result.Length == 0 ? "未找到" : result;
    }

    private static string ValueOrFallback(string? value) => string.IsNullOrWhiteSpace(value) ? "未找到" : value;

    private void CopyModelInfoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is null) return;
        try
        {
            var json = JsonSerializer.Serialize(BuildModelInfoExport(_selectedItem, _payload), ModelInfoJsonOptions);
            var package = new DataPackage();
            package.SetText(json);
            Clipboard.SetContent(package);
            Clipboard.Flush();
            SetStatus("模型信息 JSON 已复制", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Copy model info failed: {ex}");
            SetStatus($"复制模型信息失败: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private object BuildModelInfoExport(MeshListItem item, ModelPayload? payload)
    {
        var asset = _assets is not null && _assets.TryGetFile(item.Entry.RelativePath, out var file)
            ? file
            : null;
        return new
        {
            schemaVersion = 1,
            exportedAt = DateTimeOffset.Now,
            application = new { name = "Sky Model Viewer", frontend = "WinUI", renderer = "D3D11" },
            client = _clientKind is null
                ? null
                : new
                {
                    kind = SavedClients.Key(_clientKind.Value),
                    label = ClientLabel(_clientKind.Value),
                    root = _clientKind.Value == SkyClientKind.Netease
                        ? _settings.NeteaseInstallPath
                        : _settings.SteamInstallPath,
                },
            model = new
            {
                name = item.Name,
                category = item.Entry.Category,
                paths = new { relative = item.Entry.RelativePath, absolute = item.Entry.FullPath },
                file = new
                {
                    extension = System.IO.Path.GetExtension(item.Entry.RelativePath),
                    sizeBytes = asset?.Length,
                    lastModified = asset?.LastWriteTime,
                },
                geometry = BuildGeometryExport(payload),
                material = BuildMaterialExport(payload),
                texture = BuildTextureExport(payload),
            },
            renderer = _renderer is null ? null : new
            {
                api = "Direct3D 11",
                adapter = _renderer.AdapterName,
                featureLevel = _renderer.FeatureLevel.ToString(),
                hardwareAccelerated = !_renderer.UsesWarp,
                mode = _previewMode.ToString(),
            },
        };
    }

    private static object? BuildGeometryExport(ModelPayload? payload) => payload is null ? null : new
    {
        version = $"0x{payload.MeshVersion:X}",
        animated = payload.IsAnimated,
        vertices = payload.Vertices.Length,
        triangles = payload.TriangleCount,
        droppedTriangles = payload.DroppedTriangles,
        uvCount = payload.UvCount,
        scale = payload.Scale,
        bounds = new
        {
            center = new { x = payload.Center.X, y = payload.Center.Y, z = payload.Center.Z },
            radius = payload.Radius,
        },
    };

    private static object? BuildMaterialExport(ModelPayload? payload)
    {
        var material = payload?.Material;
        return material is null ? null : new
        {
            material.Name,
            material.Source,
            material.Shader,
            diffuseTexture = material.DiffuseTex,
            secondaryDiffuseTexture = material.Diffuse2Tex,
            normalTexture = material.NormTex,
            maskTexture = material.MaskTex,
            attributeTexture = material.AttribTex,
            material.BaseRgba,
            material.SelfLit,
            material.EmissionScale,
            material.NormalScale,
        };
    }

    private static object? BuildTextureExport(ModelPayload? payload)
    {
        if (payload is null) return null;
        var texture = payload.Texture;
        return new
        {
            reference = payload.Material?.DiffuseTex,
            absolutePath = payload.TexturePath,
            loaded = texture is not null,
            error = payload.TextureError,
            format = texture?.DisplayFormat,
            width = texture?.Width,
            height = texture?.Height,
            mipLevels = texture?.Mips.Count,
            isSrgb = texture?.IsSrgb,
            flipV = texture?.FlipV,
            filtering = texture is null ? null : texture.Linear ? "linear" : "point",
            addressing = texture is null ? null : texture.Repeat ? "repeat" : "clamp",
        };
    }

    private void PreviewModeButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton button
            || !int.TryParse(button.Tag?.ToString(), out var index)
            || !Enum.IsDefined(typeof(PreviewMode), index))
        {
            return;
        }

        _previewMode = (PreviewMode)index;
        var buttons = new[]
        {
            WhiteModeButton,
            ColorModeButton,
            WireModeButton,
            CompareHorizontalModeButton,
            CompareVerticalModeButton,
        };
        for (var buttonIndex = 0; buttonIndex < buttons.Length; buttonIndex++)
        {
            buttons[buttonIndex].IsChecked = buttonIndex == index;
        }

        CompareHorizontalOverlay.Visibility = _previewMode == PreviewMode.CompareHorizontal
            ? Visibility.Visible
            : Visibility.Collapsed;
        CompareVerticalOverlay.Visibility = _previewMode == PreviewMode.CompareVertical
            ? Visibility.Visible
            : Visibility.Collapsed;
        _renderer?.SetMode(_previewMode);
    }

    private void ApplyPreviewModeButtons()
    {
        var index = (int)_previewMode;
        var buttons = new[]
        {
            WhiteModeButton,
            ColorModeButton,
            WireModeButton,
            CompareHorizontalModeButton,
            CompareVerticalModeButton,
        };
        for (var buttonIndex = 0; buttonIndex < buttons.Length; buttonIndex++)
        {
            buttons[buttonIndex].IsChecked = buttonIndex == index;
        }

        CompareHorizontalOverlay.Visibility = _previewMode == PreviewMode.CompareHorizontal
            ? Visibility.Visible
            : Visibility.Collapsed;
        CompareVerticalOverlay.Visibility = _previewMode == PreviewMode.CompareVertical
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void PreviewPanel_Loaded(object sender, RoutedEventArgs e)
    {
        if (_renderer is not null) return;
        try
        {
            _renderer = new PreviewRenderer(PreviewPanel);
            _renderer.SetMode(_previewMode);
            UpdateRendererTheme();
            if (_payload is not null)
            {
                _renderer.SetScene(_payload);
                if (_selectedItem is not null) ShowModelInfo(_selectedItem, _payload);
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"D3D11 renderer initialization failed: {ex}");
            SetStatus($"D3D11 渲染器初始化失败: {ex.Message}", InfoBarSeverity.Error);
        }
    }

    private void PreviewPanel_SizeChanged(object sender, SizeChangedEventArgs e) => _renderer?.Resize();

    private void PreviewPanel_CompositionScaleChanged(SwapChainPanel sender, object args) => _renderer?.Resize();

    private void PreviewSurface_ActualThemeChanged(FrameworkElement sender, object args) => UpdateRendererTheme();

    private void UpdateRendererTheme()
    {
        if (_renderer is null) return;
        var color = (PreviewSurface.Background as SolidColorBrush)?.Color
            ?? Windows.UI.Color.FromArgb(255, 247, 247, 247);
        _renderer.SetTheme(color, RootGrid.ActualTheme == ElementTheme.Dark);
    }

    private void PreviewPanel_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(PreviewPanel);
        _pointerOperation = point.Properties.IsMiddleButtonPressed
            ? PointerOperation.Orbit
            : point.Properties.IsLeftButtonPressed
                ? PointerOperation.Pan
                : PointerOperation.None;
        if (_pointerOperation == PointerOperation.None) return;

        _pointerId = e.Pointer.PointerId;
        _lastPointer = point.Position;
        PreviewPanel.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void PreviewPanel_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (_pointerId != e.Pointer.PointerId || _pointerOperation == PointerOperation.None) return;
        var position = e.GetCurrentPoint(PreviewPanel).Position;
        var deltaX = position.X - _lastPointer.X;
        var deltaY = position.Y - _lastPointer.Y;
        _lastPointer = position;

        if (_pointerOperation == PointerOperation.Pan)
        {
            _renderer?.Pan(deltaX, deltaY);
        }
        else
        {
            var horizontal = _settings.InvertHorizontalOrbit ? -deltaX : deltaX;
            var vertical = _settings.InvertVerticalOrbit ? -deltaY : deltaY;
            _renderer?.Orbit(horizontal, vertical);
        }
        e.Handled = true;
    }

    private void PreviewPanel_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (_pointerId != e.Pointer.PointerId) return;
        PreviewPanel.ReleasePointerCapture(e.Pointer);
        ResetPointer();
        e.Handled = true;
    }

    private void PreviewPanel_PointerCaptureLost(object sender, PointerRoutedEventArgs e) => ResetPointer();

    private void ResetPointer()
    {
        _pointerId = 0;
        _pointerOperation = PointerOperation.None;
    }

    private void PreviewPanel_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        _renderer?.Zoom(e.GetCurrentPoint(PreviewPanel).Properties.MouseWheelDelta);
        e.Handled = true;
    }

    private void SetBusyOperation(BusyOperation operation)
    {
        _busyOperation = operation;
        RefreshInteractionState();
    }

    private void RefreshInteractionState()
    {
        var busy = _busyOperation != BusyOperation.None;
        var hasSelection = _selectedItem is not null;
        BrowseButton.IsEnabled = !busy;
        ScanButton.IsEnabled = !busy;
        SearchBox.IsEnabled = !busy;
        PageSizeBox.IsEnabled = !busy;
        MeshList.IsEnabled = !busy && _meshes.Count > 0;
        RenderButton.IsEnabled = !busy && hasSelection;
        ClearButton.IsEnabled = !busy && hasSelection;
        OnlyIconsSwitch.IsEnabled = !busy && _meshIcons is not null && _iconLibrary is not null;
        IconsButton.IsEnabled = _assets is not null;
        var previewModeEnabled = _busyOperation != BusyOperation.Render;
        WhiteModeButton.IsEnabled = previewModeEnabled;
        ColorModeButton.IsEnabled = previewModeEnabled;
        WireModeButton.IsEnabled = previewModeEnabled;
        CompareHorizontalModeButton.IsEnabled = previewModeEnabled;
        CompareVerticalModeButton.IsEnabled = previewModeEnabled;
        CopyModelInfoButton.IsEnabled = hasSelection && !_modelTransitionActive;
        SetProgressVisual(ScanButtonIcon, ScanProgressRing, _busyOperation == BusyOperation.Index);
        SetProgressVisual(RenderButtonIcon, RenderProgressRing, _busyOperation == BusyOperation.Render);
        UpdateRestoreButtons();
    }

    private static string ClientLabel(SkyClientKind kind)
    {
        return kind == SkyClientKind.Netease ? "网易国服" : "TGC国际服";
    }

    private void UpdateRestoreButtons()
    {
        var busy = _busyOperation != BusyOperation.None;
        var steam = SavedClients.Path(_settings, SkyClientKind.Steam);
        var netease = SavedClients.Path(_settings, SkyClientKind.Netease);
        RestoreSteamButton.IsEnabled = !busy && !string.IsNullOrWhiteSpace(steam);
        RestoreNeteaseButton.IsEnabled = !busy && !string.IsNullOrWhiteSpace(netease);
        ToolTipService.SetToolTip(
            RestoreSteamButton,
            string.IsNullOrWhiteSpace(steam) ? "未记住 TGC 国际服目录" : steam);
        ToolTipService.SetToolTip(
            RestoreNeteaseButton,
            string.IsNullOrWhiteSpace(netease) ? "未记住 网易国服目录" : netease);
    }

    private void UpdateClientBadge()
    {
        var dark = RootGrid.ActualTheme == ElementTheme.Dark;
        var kind = _clientKind;
        if (kind is null)
        {
            var hasSaved = !string.IsNullOrWhiteSpace(_settings.SteamInstallPath)
                || !string.IsNullOrWhiteSpace(_settings.NeteaseInstallPath);
            ClientBadgeText.Text = hasSaved ? "⏳ 未加载" : "❔ 未选择";
            ClientBadge.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0));
            ClientBadge.BorderBrush = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(255, 61, 61, 61)
                : Windows.UI.Color.FromArgb(255, 225, 225, 225));
            ClientBadgeText.Foreground = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(255, 200, 200, 200)
                : Windows.UI.Color.FromArgb(255, 102, 102, 102));
            return;
        }

        if (kind.Value == SkyClientKind.Netease)
        {
            ClientBadgeText.Text = "🏮 网易国服";
            ClientBadge.Background = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(255, 58, 44, 26)
                : Windows.UI.Color.FromArgb(255, 255, 244, 229));
            ClientBadge.BorderBrush = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(255, 122, 90, 43)
                : Windows.UI.Color.FromArgb(255, 232, 188, 116));
            ClientBadgeText.Foreground = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(255, 255, 192, 106)
                : Windows.UI.Color.FromArgb(255, 168, 90, 0));
        }
        else
        {
            ClientBadgeText.Text = "🌍 TGC国际服";
            ClientBadge.Background = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(255, 30, 58, 95)
                : Windows.UI.Color.FromArgb(255, 234, 242, 255));
            ClientBadge.BorderBrush = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(255, 45, 91, 138)
                : Windows.UI.Color.FromArgb(255, 184, 212, 245));
            ClientBadgeText.Foreground = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(255, 140, 196, 255)
                : Windows.UI.Color.FromArgb(255, 27, 95, 168));
        }
    }

    private void UpdateInstallStatus()
    {
        if (_busyOperation == BusyOperation.Index)
        {
            TitleStatusText.Text = "⏳ 正在加载...";
            return;
        }

        if (_clientKind is not null)
        {
            var root = SavedClients.Path(_settings, _clientKind.Value) ?? _installPath ?? string.Empty;
            var name = System.IO.Path.GetFileName(root.TrimEnd('\\', '/'));
            TitleStatusText.Text = $"已选择 {(string.IsNullOrWhiteSpace(name) ? root : name)}";
            return;
        }

        var saved = new List<string>();
        if (!string.IsNullOrWhiteSpace(_settings.SteamInstallPath)) saved.Add("TGC国际服");
        if (!string.IsNullOrWhiteSpace(_settings.NeteaseInstallPath)) saved.Add("网易国服");
        TitleStatusText.Text = saved.Count > 0
            ? $"已记住：{string.Join(" / ", saved)}"
            : "未选择 Sky 安装目录";
    }

    private void SetIconBusy(bool busy)
    {
        IconsProgressRing.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        IconsProgressRing.IsActive = busy;
        IconsButtonIcon.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SetModelIcon(ImageSource? source)
    {
        ModelIconImage.Source = source;
        ModelIconImage.Visibility = source is null ? Visibility.Collapsed : Visibility.Visible;
        ModelIconFallback.Visibility = source is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private Task LoadIconIndexAsync(ISkyAssetSource source)
    {
        var request = ++_iconRequest;
        var task = LoadIconIndexCoreAsync(source, request);
        _iconLoadTask = task;
        return task;
    }

    private async Task LoadIconIndexCoreAsync(ISkyAssetSource source, int request)
    {
        SetIconBusy(true);
        try
        {
            var library = await SkyIconLibrary.LoadAsync(source);
            if (request != _iconRequest || !ReferenceEquals(_assets, source))
            {
                return;
            }

            _iconLibrary = library;
            _iconErrorMessage = null;
            _meshIcons = new SkyMeshIconIndex(library);
            _meshIconPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _meshes)
            {
                var outfit = _meshIcons.Lookup(item.Name);
                if (outfit is not null && library.Supports(outfit.Icon))
                {
                    _meshIconPaths.Add(item.Entry.RelativePath);
                }
            }

            AppLog.Write(
                $"Icon index: kind={source.Kind}; entries={library.Entries.Count}; "
                + $"regions={library.Regions?.Count ?? 0}; message={library.Message}");
            SetStatus(library.Message, InfoBarSeverity.Informational);
            RefreshInteractionState();
            if (_onlyIcons)
            {
                ApplyFilter();
            }
            else
            {
                await RefreshPageIconsAsync();
            }

            if (_selectedItem is not null)
            {
                await UpdateModelIconAsync(_selectedItem);
            }
        }
        catch (Exception ex)
        {
            if (request != _iconRequest)
            {
                return;
            }

            AppLog.Write($"Icon index failed: {ex}");
            _iconLibrary = null;
            _iconErrorMessage = ex.Message;
            _meshIcons = null;
            _meshIconPaths = null;
            OnlyIconsSwitch.IsOn = false;
            _onlyIcons = false;
            SetStatus($"图标索引失败: {ex.Message}", InfoBarSeverity.Warning);
            RefreshInteractionState();
        }
        finally
        {
            if (request == _iconRequest)
            {
                SetIconBusy(false);
            }
        }
    }

    private async Task RefreshPageIconsAsync()
    {
        if (_meshIcons is null || _iconLibrary is null)
        {
            return;
        }

        foreach (var item in _pageItems)
        {
            await EnsureMeshIconAsync(item);
        }
    }

    private async Task EnsureMeshIconAsync(MeshListItem item)
    {
        if (item.HasIcon || _meshIcons is null || _iconLibrary is null)
        {
            return;
        }

        var outfit = _meshIcons.Lookup(item.Name);
        if (outfit is null || !_iconLibrary.Supports(outfit.Icon))
        {
            return;
        }

        var key = outfit.Icon + "@32";
        if (_iconBitmapCache.TryGetValue(key, out var cached))
        {
            ApplyMeshIcon(item, cached);
            return;
        }

        await _iconSemaphore.WaitAsync();
        try
        {
            if (_iconBitmapCache.TryGetValue(key, out cached))
            {
                ApplyMeshIcon(item, cached);
                return;
            }

            var image = await _iconLibrary.RenderAsync(outfit.Icon, 32);
            if (image is null)
            {
                return;
            }

            var bitmap = await IconBitmapFactory.CreateAsync(image);
            _iconBitmapCache[key] = bitmap;
            ApplyMeshIcon(item, bitmap);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Icon render failed: icon={outfit.Icon}; {ex.Message}");
        }
        finally
        {
            _iconSemaphore.Release();
        }
    }

    private static void ApplyMeshIcon(MeshListItem item, IconBitmap bitmap)
    {
        item.IconSource = bitmap.Source;
        item.HasIcon = true;
    }

    private async Task UpdateModelIconAsync(MeshListItem? item)
    {
        var request = ++_modelIconRequest;
        SetModelIcon(null);
        if (item is null || _meshIcons is null || _iconLibrary is null)
        {
            return;
        }

        var outfit = _meshIcons.Lookup(item.Name);
        if (outfit is null || !_iconLibrary.Supports(outfit.Icon))
        {
            return;
        }

        var key = outfit.Icon + "@24";
        if (!_iconBitmapCache.TryGetValue(key, out var bitmap))
        {
            var image = await _iconLibrary.RenderAsync(outfit.Icon, 24);
            if (request != _modelIconRequest || image is null)
            {
                return;
            }

            bitmap = await IconBitmapFactory.CreateAsync(image);
            _iconBitmapCache[key] = bitmap;
        }

        if (request != _modelIconRequest)
        {
            return;
        }

        SetModelIcon(bitmap.Source);
    }

    private void MeshIconImage_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is MeshListItem item)
        {
            _ = EnsureMeshIconAsync(item);
        }
    }

    private void PageSizeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PageSizeBox.SelectedItem is not int size || !SavedClients.PageSizes.Contains(size))
        {
            return;
        }

        _pageSize = size;
        _settings.MeshPageSize = size;
        SettingsStore.Save(_settings);
        ApplyFilter();
    }

    private void OnlyIconsSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _onlyIcons = OnlyIconsSwitch.IsOn;
        _settings.OnlyShowIcons = _onlyIcons;
        SettingsStore.Save(_settings);
        ApplyFilter();
    }

    private async void RestoreSteamButton_Click(object sender, RoutedEventArgs e)
    {
        await RestoreSavedClientAsync(SkyClientKind.Steam);
    }

    private async void RestoreNeteaseButton_Click(object sender, RoutedEventArgs e)
    {
        await RestoreSavedClientAsync(SkyClientKind.Netease);
    }

    private async Task RestoreSavedClientAsync(SkyClientKind kind)
    {
        var path = SavedClients.Path(_settings, kind);
        if (string.IsNullOrWhiteSpace(path))
        {
            ShowTransientNotification($"未记住{ClientLabel(kind)}目录", InfoBarSeverity.Warning);
            return;
        }

        var detected = SkyInstallScanner.DetectClient(path);
        if (detected != kind)
        {
            ShowTransientNotification(
                $"该目录检测为{(detected is null ? "未知客户端" : ClientLabel(detected.Value))}，请使用对应恢复按钮",
                InfoBarSeverity.Error);
            return;
        }

        _installPath = path;
        await ScanInstallPathAsync(path, kind);
    }

    private async void IconsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_assets is null)
        {
            const string message = "请先选择 Sky 安装目录（Steam 或网易国服）。";
            SetStatus(message, InfoBarSeverity.Warning);
            ShowTransientNotification(message, InfoBarSeverity.Warning);
            return;
        }

        IconOverlay.Visibility = Visibility.Visible;
        IconFilterBox.Text = string.Empty;
        IconFeedbackText.Visibility = Visibility.Collapsed;
        await EnsureIconLibraryAsync();
        await RenderIconGridAsync();
        IconFilterBox.Focus(FocusState.Programmatic);
    }

    private async Task EnsureIconLibraryAsync()
    {
        if (_iconLibrary is not null)
        {
            return;
        }

        if (_iconLoadTask is not null)
        {
            try
            {
                await _iconLoadTask;
            }
            catch
            {
                // The loader already reports its failure through the status bar.
            }

            return;
        }

        if (_assets is not null)
        {
            await LoadIconIndexAsync(_assets);
        }
    }

    private async void IconFilterBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        await RenderIconGridAsync();
    }

    private async Task RenderIconGridAsync()
    {
        var request = ++_iconPanelRequest;
        if (_iconLibrary is null)
        {
            IconStatusText.Text = _iconErrorMessage is null
                ? "正在读取客户端图标资源..."
                : $"本地图标解析失败：{_iconErrorMessage}";
            IconGrid.ItemsSource = null;
            return;
        }

        var query = IconFilterBox.Text.Trim().ToLowerInvariant();
        var matching = _iconLibrary.Entries
            .Where(entry => _iconLibrary.Supports(entry.Icon))
            .Where(entry => query.Length == 0
                || $"{entry.Name} {entry.Type} {entry.Season}".ToLowerInvariant().Contains(query))
            .ToList();
        var visible = matching
            .Take(160)
            .Select(entry => new IconCardItem(
                entry,
                _iconLibrary.Regions?.GetValueOrDefault(entry.Icon)))
            .ToList();
        IconStatusText.Text = _iconLibrary.Message
            + (matching.Count > visible.Count
                ? $"｜当前显示前 {visible.Count} 个，可继续筛选"
                : string.Empty);
        IconGrid.ItemsSource = visible;

        foreach (var card in visible)
        {
            if (request != _iconPanelRequest)
            {
                return;
            }

            var key = card.Entry.Icon + "@96";
            if (_iconBitmapCache.TryGetValue(key, out var cached))
            {
                card.SetIcon(cached.Image, cached.Source);
                continue;
            }

            var image = await _iconLibrary.RenderAsync(card.Entry.Icon, 96);
            if (request != _iconPanelRequest)
            {
                return;
            }

            if (image is null)
            {
                continue;
            }

            var bitmap = await IconBitmapFactory.CreateAsync(image);
            _iconBitmapCache[key] = bitmap;
            card.SetIcon(image, bitmap.Source);
        }
    }

    private void IconClose_Click(object sender, RoutedEventArgs e)
    {
        CloseIconOverlay();
    }

    private void IconOverlayBackdrop_Tapped(object sender, TappedRoutedEventArgs e)
    {
        CloseIconOverlay();
    }

    private void IconEscape_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        CloseIconOverlay();
        args.Handled = true;
    }

    private void CloseIconOverlay()
    {
        IconOverlay.Visibility = Visibility.Collapsed;
        _iconPanelRequest++;
        IconFeedbackText.Visibility = Visibility.Collapsed;
    }

    private async void IconGrid_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.OriginalSource is DependencyObject origin && FindAncestor<Button>(origin) is not null)
        {
            return;
        }

        if (e.ClickedItem is not IconCardItem card)
        {
            return;
        }

        CloseIconOverlay();
        await OpenIconModelAsync(card.Entry);
    }

    private async Task OpenIconModelAsync(SkyOutfitEntry entry)
    {
        var mesh = SkyMeshIconIndex.FindMeshEntry(_meshes.Select(item => item.Entry), entry);
        if (mesh is null)
        {
            ShowTransientNotification($"没有找到 {entry.Name} 对应的模型文件", InfoBarSeverity.Error);
            return;
        }

        var item = _meshes.FirstOrDefault(candidate => ReferenceEquals(candidate.Entry, mesh))
            ?? _meshes.FirstOrDefault(candidate => candidate.Entry.RelativePath == mesh.RelativePath);
        if (item is null)
        {
            return;
        }

        if (!_filteredItems.Contains(item))
        {
            SearchBox.Text = string.Empty;
            _onlyIcons = false;
            OnlyIconsSwitch.IsOn = false;
            ApplyFilter();
        }

        var index = _filteredItems.IndexOf(item);
        if (index >= 0)
        {
            var page = index / Math.Max(1, _pageSize) + 1;
            if (page != _page)
            {
                _page = page;
                ApplyFilter(false);
            }

            _suppressSelectionChanged = true;
            MeshList.SelectedItem = item;
            _suppressSelectionChanged = false;
            MeshList.ScrollIntoView(item);
        }

        SelectMesh(item, true);
    }

    private void IconCopyJson_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not IconCardItem card)
        {
            return;
        }

        var payload = new
        {
            name = card.Entry.Name,
            icon = card.Entry.Icon,
            type = card.Entry.Type,
            season = card.Entry.Season,
            mesh = card.Entry.Mesh,
            atlas = card.Region?.Atlas ?? string.Empty,
            uv = card.Region?.Uv,
        };
        try
        {
            var package = new DataPackage();
            package.SetText(JsonSerializer.Serialize(payload, ModelInfoJsonOptions));
            Clipboard.SetContent(package);
            Clipboard.Flush();
            ShowIconFeedback($"已复制 JSON：{card.Entry.Name}", false);
        }
        catch (Exception ex)
        {
            ShowIconFeedback($"复制 JSON 失败：{ex.Message}", true);
        }
    }

    private async void IconCopyImage_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not IconCardItem card || card.Image is null)
        {
            ShowIconFeedback("图标尚未渲染完成", true);
            return;
        }

        try
        {
            var bytes = await IconBitmapFactory.EncodePngBytesAsync(card.Image);
            var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            var package = new DataPackage();
            package.SetBitmap(RandomAccessStreamReference.CreateFromStream(stream));
            Clipboard.SetContent(package);
            Clipboard.Flush();
            ShowIconFeedback($"已复制图片：{card.Entry.Name}", false);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Copy image failed: {ex}");
            ShowIconFeedback($"复制图片失败：{ex.Message}", true);
        }
    }

    private async void IconDownload_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not IconCardItem card || card.Image is null)
        {
            ShowIconFeedback("图标尚未渲染完成", true);
            return;
        }

        try
        {
            var picker = new FileSavePicker
            {
                SuggestedFileName = SafeIconName(card.Entry.Name),
                SuggestedStartLocation = PickerLocationId.Downloads,
            };
            picker.FileTypeChoices.Add("PNG 图片", new List<string> { ".png" });
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
            var file = await picker.PickSaveFileAsync();
            if (file is null)
            {
                return;
            }

            var bytes = await IconBitmapFactory.EncodePngBytesAsync(card.Image);
            File.WriteAllBytes(file.Path, bytes);
            ShowIconFeedback($"已保存图片：{card.Entry.Name}", false);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Save image failed: {ex}");
            ShowIconFeedback($"保存图片失败：{ex.Message}", true);
        }
    }

    private async void ShowIconFeedback(string text, bool bad)
    {
        var version = ++_iconFeedbackVersion;
        IconFeedbackText.Text = text;
        IconFeedbackText.Foreground = new SolidColorBrush(bad
            ? Windows.UI.Color.FromArgb(255, 209, 52, 56)
            : Windows.UI.Color.FromArgb(255, 43, 108, 176));
        IconFeedbackText.Visibility = Visibility.Visible;
        await Task.Delay(2200);
        if (version == _iconFeedbackVersion)
        {
            IconFeedbackText.Visibility = Visibility.Collapsed;
            IconFeedbackText.Text = string.Empty;
        }
    }

    private static string SafeIconName(string value)
    {
        var invalid = System.IO.Path.GetInvalidFileNameChars();
        var name = new string(value
            .Select(character => invalid.Contains(character) ? '_' : character)
            .ToArray()).Trim();
        return string.IsNullOrWhiteSpace(name) ? "icon" : name;
    }

    private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T match)
            {
                return match;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static void SetProgressVisual(UIElement icon, ProgressRing progress, bool active)
    {
        icon.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        progress.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        progress.IsActive = active;
    }

    private int BeginProgressNotification(string message) => ShowOperationNotification(message, InfoBarSeverity.Informational, persistent: true, autoDismiss: false);

    private void UpdateProgressNotification(int token, string message)
    {
        if (token != _notificationVersion || !_notificationIsPersistent) return;
        OperationNotificationBar.Message = message;
    }

    private void CompleteProgressNotification(int token, string message, InfoBarSeverity severity)
    {
        if (token != _notificationVersion || !_notificationIsPersistent) return;
        ShowOperationNotification(message, severity, persistent: false, autoDismiss: true);
    }

    private void CancelProgressNotification(int token)
    {
        if (token != _notificationVersion || !_notificationIsPersistent) return;
        HideOperationNotification();
    }

    private void ShowTransientNotification(string message, InfoBarSeverity severity) =>
        ShowOperationNotification(message, severity, persistent: false, autoDismiss: true);

    private int ShowOperationNotification(string message, InfoBarSeverity severity, bool persistent, bool autoDismiss)
    {
        var wasOpen = OperationNotificationBar.IsOpen;
        var version = ++_notificationVersion;
        StopNotificationAnimation();
        _notificationIsPersistent = persistent;
        OperationNotificationBar.Title = persistent
            ? "正在处理"
            : severity switch
            {
                InfoBarSeverity.Success => "操作完成",
                InfoBarSeverity.Warning => "需要注意",
                InfoBarSeverity.Error => "操作失败",
                _ => "提示",
            };
        OperationNotificationBar.Message = message;
        OperationNotificationBar.Severity = severity;
        OperationNotificationBar.IsClosable = !persistent;
        OperationNotificationBar.IsOpen = true;

        if (wasOpen)
        {
            OperationNotificationBar.Opacity = 1;
            OperationNotificationTransform.TranslateY = 0;
        }
        else
        {
            OperationNotificationBar.Opacity = 0;
            OperationNotificationTransform.TranslateY = -8;
            if (!DispatcherQueue.TryEnqueue(() => StartNotificationEntranceAnimation(version)))
            {
                OperationNotificationBar.Opacity = 1;
                OperationNotificationTransform.TranslateY = 0;
            }
        }

        if (autoDismiss) _ = HideOperationNotificationAfterDelayAsync(version);
        return version;
    }

    private void StartNotificationEntranceAnimation(int version)
    {
        if (version != _notificationVersion || !OperationNotificationBar.IsOpen) return;
        var storyboard = CreateNotificationStoryboard(1, 0, 180, 220, EasingMode.EaseOut);
        storyboard.Completed += (_, _) =>
        {
            if (ReferenceEquals(_notificationStoryboard, storyboard)) _notificationStoryboard = null;
        };
        _notificationStoryboard = storyboard;
        storyboard.Begin();
    }

    private void HideOperationNotification()
    {
        var version = ++_notificationVersion;
        _notificationIsPersistent = false;
        if (!OperationNotificationBar.IsOpen) return;
        StopNotificationAnimation();
        var storyboard = CreateNotificationStoryboard(0, -6, 140, 160, EasingMode.EaseIn);
        storyboard.Completed += (_, _) =>
        {
            if (version == _notificationVersion) OperationNotificationBar.IsOpen = false;
            if (ReferenceEquals(_notificationStoryboard, storyboard)) _notificationStoryboard = null;
        };
        _notificationStoryboard = storyboard;
        storyboard.Begin();
    }

    private async Task HideOperationNotificationAfterDelayAsync(int version)
    {
        await Task.Delay(NotificationAutoDismissDelay);
        if (_notificationVersion == version) HideOperationNotification();
    }

    private Storyboard CreateNotificationStoryboard(
        double opacity,
        double translateY,
        int opacityDurationMilliseconds,
        int translationDurationMilliseconds,
        EasingMode easingMode)
    {
        var fade = new DoubleAnimation
        {
            To = opacity,
            Duration = TimeSpan.FromMilliseconds(opacityDurationMilliseconds),
            EasingFunction = new CubicEase { EasingMode = easingMode },
        };
        Storyboard.SetTarget(fade, OperationNotificationBar);
        Storyboard.SetTargetProperty(fade, "Opacity");

        var slide = new DoubleAnimation
        {
            To = translateY,
            Duration = TimeSpan.FromMilliseconds(translationDurationMilliseconds),
            EasingFunction = new CubicEase { EasingMode = easingMode },
            EnableDependentAnimation = true,
        };
        Storyboard.SetTarget(slide, OperationNotificationTransform);
        Storyboard.SetTargetProperty(slide, "TranslateY");

        var storyboard = new Storyboard();
        storyboard.Children.Add(fade);
        storyboard.Children.Add(slide);
        return storyboard;
    }

    private void StopNotificationAnimation()
    {
        _notificationStoryboard?.Stop();
        _notificationStoryboard = null;
    }

    private void SetStatus(string title, InfoBarSeverity severity = InfoBarSeverity.Informational)
    {
        StatusBar.Title = title;
        StatusBar.Severity = severity;
    }
}

internal static class NativeFilePicker
{
    private const int ErrorCancelled = unchecked((int)0x800704C7);
    private const uint SigDnFileSystemPath = 0x80058000;

    public static string? PickSkyExecutable(nint ownerWindow)
    {
        var dialog = (IFileOpenDialog)new FileOpenDialog();
        try
        {
            dialog.SetTitle("寻找 Sky.exe");
            dialog.SetFileTypes(1, [new ComDlgFilterSpec("Sky.exe", "Sky.exe")]);
            dialog.SetFileName("Sky.exe");
            var result = dialog.Show(ownerWindow);
            if (result == ErrorCancelled) return null;
            Marshal.ThrowExceptionForHR(result);
            dialog.GetResult(out var item);
            try
            {
                item.GetDisplayName(SigDnFileSystemPath, out var fileName);
                return fileName;
            }
            finally
            {
                Marshal.ReleaseComObject(item);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(dialog);
        }
    }
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct ComDlgFilterSpec(string name, string spec)
{
    [MarshalAs(UnmanagedType.LPWStr)] public string Name = name;
    [MarshalAs(UnmanagedType.LPWStr)] public string Spec = spec;
}

[ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
internal class FileOpenDialog
{
}

[ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IFileOpenDialog
{
    [PreserveSig] int Show(nint parent);
    void SetFileTypes(uint count, [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] ComDlgFilterSpec[] filters);
    void SetFileTypeIndex(uint index);
    void GetFileTypeIndex(out uint index);
    void Advise(nint events, out uint cookie);
    void Unadvise(uint cookie);
    void SetOptions(uint options);
    void GetOptions(out uint options);
    void SetDefaultFolder(nint item);
    void SetFolder(nint item);
    void GetFolder(out nint item);
    void GetCurrentSelection(out nint item);
    void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
    void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
    void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
    void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
    void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
    void GetResult(out IShellItem item);
    void AddPlace(nint item, int placement);
    void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);
    void Close(int result);
    void SetClientGuid(ref Guid guid);
    void ClearClientData();
    void SetFilter(nint filter);
}

[ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItem
{
    void BindToHandler(nint bindContext, ref Guid bhid, ref Guid riid, out nint result);
    void GetParent(out IShellItem parent);
    void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    void GetAttributes(uint mask, out uint attributes);
    void Compare(IShellItem other, uint hint, out int order);
}
