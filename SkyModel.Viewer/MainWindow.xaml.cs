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
using SkyModel.Core;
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
using static SkyModel.Viewer.ViewerLocale;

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
    private readonly LoadingView _indexLoading;
    private readonly LoadingView _previewLoading;
    private readonly LoadingView _iconLoading;
    private bool _isClosed;
    private List<MeshListItem> _meshes = [];
    private List<MeshListItem> _filteredItems = [];
    private IReadOnlyList<MeshListItem> _pageItems = [];
    private MeshListItem? _selectedItem;
    private ModelPayload? _payload;
    private MeshListItem? _renderedItem;
    private int? _modelNotificationVersion;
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
    private Message? _notificationMessage;
    private Message? _statusMessage;
    private Message? _modelStage;
    private string? _modelLoadError;
    private ISkyAssetSource? _assets;
    private SkyClientKind? _clientKind;
    private string? _installPath;
    private readonly ResourceDictionary _designTextResources = new()
    {
        ["ContentControlThemeFontFamily"] = new FontFamily("ms-appx:///Fonts/LXGWWenKai-Regular.ttf#LXGW WenKai, Segoe UI Emoji, Segoe UI Symbol, Segoe UI"),
    };
    private SkyMaterialResolver? _materialResolver;
    private SkyIconLibrary? _iconLibrary;
    private SkyMeshIconIndex? _meshIcons;
    private HashSet<string>? _meshIconPaths;
    private Task? _iconLoadTask;
    private CancellationTokenSource? _iconCancellation;
    private string? _iconErrorMessage;
    private int _iconRequest;
    private int _iconPanelRequest;
    private const int IconPageSize = 100;
    private int _iconPage = 1;
    private int _iconPages;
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
        Select(_settings.Locale);
        SetTextFontResource();
        InitializeComponent();
        InitializeRenderSettings();
        _indexLoading = new(DispatcherQueue, IndexLoadingPanel, IndexLoadingTitle, IndexLoadingStage, IndexLoadingBar);
        _previewLoading = new(DispatcherQueue, PreviewLoadingOverlay, PreviewLoadingTitle, PreviewLoadingStageText, PreviewLoadingBar, stage =>
        {
            var localized = Msg("shared.stage" + stage.Stage);
            if (_modelStage != localized) UpdateModelTransition(localized);
        });
        _iconLoading = new(DispatcherQueue, IconLoadingPanel, IconLoadingTitle, IconLoadingStage, IconLoadingBar, _ =>
            IconStatusText.Visibility = Visibility.Collapsed);
        RootGrid.Language = ViewerLocale.Current;
        ApplyWindowIcon();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppTitleBar.LayoutUpdated += (_, _) => UpdateTitleBarInput();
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
        AutoLoadSwitch.IsOn = _settings.AutoLoadSavedPath;
        AutoRenderSwitch.IsOn = _settings.AutoRenderOnSelection;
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

        UpdateChromeText();

        Closed += (_, _) =>
        {
            _isClosed = true;
            _renderRequest++;
            _indexLoading.End();
            _previewLoading.End();
            DisposeAssets();
            _windowSizeSaveTimer.Stop();
            _renderFrameTimer?.Stop();
            StopRenderSettingsAnimation();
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

    private void ShowArrowsSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        _renderer?.SetArrows(ShowArrowsSwitch.IsOn);
    }

    private void ClientBadge_Click(object sender, RoutedEventArgs e)
    {
        ShowClientInfoFlyout(ClientBadge);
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
            Text = string.IsNullOrWhiteSpace(path) ? T("shared.noClient") : path,
            FontSize = 12,
            IsTextSelectionEnabled = true,
            TextWrapping = TextWrapping.Wrap,
        });

        if (info is not null)
        {
            var rows = new[]
            {
                (T("shared.gameVersion"), info.Version),
                (T("shared.build"), info.BuildNumber),
                (T("shared.branch"), info.Branch),
                (T("shared.channel"), info.Channel),
                (T("shared.environment"), info.Environment),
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
        var copyButton = new Button { Content = T("native.copyPath"), Height = 30, Padding = new Thickness(10, 0, 10, 0) };
        copyButton.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            var package = new DataPackage();
            package.SetText(path);
            Clipboard.SetContent(package);
            Clipboard.Flush();
            flyout.Hide();
            SetStatus(T("native.pathCopied"), InfoBarSeverity.Success);
        };
        var openButton = new Button { Content = T("native.openFolder"), Height = 30, Padding = new Thickness(10, 0, 10, 0) };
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
        SetTextFontResource();
        RefreshTextResources(RootGrid);
        // Open tooltips and flyouts have a separate visual root.
        foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(RootGrid.XamlRoot))
            if (popup.Child is FrameworkElement child) RefreshTextResources(child);
        UpdateFontLabel();
    }

    private static void RefreshTextResources(FrameworkElement root)
    {
        // Existing ThemeResource expressions re-resolve on a theme change, not on dictionary writes.
        // Restore the original request in the same UI turn, including "follow system".
        var requested = root.RequestedTheme;
        root.RequestedTheme = root.ActualTheme == ElementTheme.Light ? ElementTheme.Dark : ElementTheme.Light;
        root.RequestedTheme = requested;
    }

    private void SetTextFontResource()
    {
        // Fluent templates (including editors, item containers and popups) use this text token.
        // Leave SymbolThemeFontFamily and explicit glyph fonts alone.
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        if (_settings.DesignFont == dictionaries.Contains(_designTextResources)) return;
        if (_settings.DesignFont) dictionaries.Add(_designTextResources);
        else dictionaries.Remove(_designTextResources); // Fall back to WinUI's locale-aware system font.
    }

    private void UpdateFontLabel() => FontButtonText.Text = T(_settings.DesignFont ? "shared.designFont" : "shared.systemFont");

    private void ApplyTheme()
    {
        RootGrid.RequestedTheme = _settings.Theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        UpdateThemeLabel();
        ThemeButtonIcon.Text = _settings.Theme switch
        {
            AppTheme.Light => "☀️",
            AppTheme.Dark => "🌙",
            _ => "🖥️",
        };
        UpdateClientBadge();
        DispatcherQueue.TryEnqueue(UpdateRendererTheme);
    }

    private void UpdateThemeLabel() => ThemeButtonText.Text = T(_settings.Theme switch
    {
        AppTheme.Light => "shared.lightTheme",
        AppTheme.Dark => "shared.darkTheme",
        _ => "shared.systemTheme",
    });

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
            if (string.IsNullOrWhiteSpace(installDirectory)) return;
            await ScanInstallPathAsync(installDirectory);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Sky.exe picker failed: {ex}");
            var message = Msg("native.pickerFailed", ("error", ex.Message));
            SetStatus(message, InfoBarSeverity.Error);
            ShowTransientNotification(message, InfoBarSeverity.Error);
        }
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e)
    {
        var path = _installPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            SetStatus(Msg("shared.noClient"), InfoBarSeverity.Warning);
            return;
        }

        await ScanInstallPathAsync(path);
    }

    private async Task ScanInstallPathAsync(string path, SkyClientKind? expectedKind = null)
    {
        if (_busyOperation != BusyOperation.None || _isClosed) return;
        var id = _indexLoading.Begin("shared.indexing", new(LoadingStage.DetectClient));
        SetBusyOperation(BusyOperation.Index);
        UpdateInstallStatus();
        try
        {
            var report = _indexLoading.BackgroundReporter(id);
            var result = await Task.Run(() => SkyInstallScanner.Scan(path, report));
            if (_isClosed)
            {
                result.Source.Dispose();
                return;
            }
            if (expectedKind is not null && result.ClientKind != expectedKind)
            {
                result.Source.Dispose();
                var mismatch = Msg("shared.clientMismatch", ("client", ClientLabel(result.ClientKind)));
                SetStatus(mismatch, InfoBarSeverity.Error);
                ShowTransientNotification(mismatch, InfoBarSeverity.Error);
                return;
            }

            CloseIconOverlay();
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
            var message = Msg("shared.indexed", ("count", result.Meshes.Count.ToString("N0")));
            SetStatus(message);
            ShowTransientNotification(message, InfoBarSeverity.Success);
            UpdateRestoreButtons();
            UpdateClientBadge();
            _iconLoadTask = LoadIconIndexAsync(result.Source);
        }
        catch (Exception ex)
        {
            if (_isClosed) return;
            AppLog.Write(ex.ToString());
            var message = Msg("shared.indexFailed", ("error", ex.Message));
            SetStatus(message, InfoBarSeverity.Error);
            ShowTransientNotification(message, InfoBarSeverity.Error);
        }
        finally
        {
            _indexLoading.End(id);
            if (!_isClosed)
            {
                SetBusyOperation(BusyOperation.None);
                UpdateInstallStatus();
            }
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
        _iconPanelRequest++;
        _iconCancellation?.Cancel();
        _iconCancellation = null;
        _iconLoading.End();
        SetIconBusy(false);
        IconStatusText.Visibility = Visibility.Visible;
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

        if (_onlyIcons && _meshIconPaths is { Count: > 0 })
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

        UpdatePaginationText();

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
        BuildPagination(PaginationTopScroller, PaginationTop, _page, totalPages, ChangeMeshPage);
        BuildPagination(PaginationBottomScroller, PaginationBottom, _page, totalPages, ChangeMeshPage);
    }

    private void ChangeMeshPage(int page)
    {
        _page = page;
        ApplyFilter(false);
        if (_pageItems.FirstOrDefault() is { } first) MeshList.ScrollIntoView(first);
    }

    private static void BuildPagination(ScrollViewer scroller, StackPanel panel, int page, int totalPages, Action<int> onPageChange)
    {
        panel.Children.Clear();
        scroller.Visibility = totalPages == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (totalPages == 0) return;

        scroller.ChangeView(0, null, null);
        panel.Children.Add(PageButton(T("shared.previous"), page - 1, page <= 1, onPageChange));
        foreach (var item in PageSequence(page, totalPages))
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
                panel.Children.Add(PageButton(item.Value.ToString(), item.Value, false, onPageChange, item.Value == page));
            }
        }

        panel.Children.Add(PageButton(T("shared.next"), page + 1, page >= totalPages, onPageChange));
    }

    private static Button PageButton(string label, int target, bool disabled, Action<int> onPageChange, bool active = false)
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

        if (!active) button.Click += (_, _) => onPageChange(target);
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
        HideModelNotification();
        _selectedItem = item;
        SelectionTitle.Text = item.Name;
        _modelLoadError = null;
        SelectionMeta.Text = SelectionDescription(item);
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
        HideModelNotification();
        EndModelTransition();
        _selectedItem = null;
        _payload = null;
        _renderedItem = null;
        UpdateRenderSettingsAvailability();
        _suppressSelectionChanged = true;
        MeshList.SelectedItem = null;
        _suppressSelectionChanged = false;
        _modelLoadError = null;
        SelectionTitle.Text = T("shared.noModel");
        SelectionMeta.Text = string.Empty;
        ShowEmptyModelInfo();
        SetModelIcon(null);
        PreviewHint.Text = T("shared.chooseModel");
        PreviewHint.Visibility = Visibility.Visible;
        _renderer?.SetScene(null);
        RefreshInteractionState();
        if (announce) SetStatus(Msg("shared.previewCleared"));
    }

    private async Task LoadMeshAsync(MeshListItem item)
    {
        var source = _assets;
        if (source is null)
        {
            SetStatus(Msg("shared.noClient"), InfoBarSeverity.Warning);
            return;
        }

        var request = ++_renderRequest;
        var id = _previewLoading.Begin("shared.switching", new(LoadingStage.ReadMesh));
        var report = _previewLoading.BackgroundReporter(id);
        SetBusyOperation(BusyOperation.Render);
        try
        {
            _modelLoadError = null;
            HideModelNotification();
            BeginModelTransition(Msg("shared.stageReadMesh"));
            SetStatus(Msg("shared.loadingNamed", ("name", item.Name)));
            await Task.Yield();

            var resolver = _materialResolver ??= new SkyMaterialResolver(source);
            var loaded = await Task.Run(() =>
            {
                var relativePath = item.Entry.RelativePath;
                var bytes = source.ReadAllBytes(relativePath);
                report(new(LoadingStage.ParseMesh));
                var mesh = TgcMeshReader.ReadMesh(bytes, relativePath, item.Name);
                report(new(LoadingStage.FindMaterial));
                var scale = resolver.ResolveScale(relativePath) ?? 1f;
                var texture = resolver.ResolveTexture(relativePath, report);
                return (Mesh: mesh, Scale: scale, Texture: texture);
            });
            if (request != _renderRequest) return;

            TextureData? textureData = null;
            Message? textureError = null;
            string? textureDisplayPath = null;
            if (loaded.Texture.RelativePath is null)
            {
                var diffuse = loaded.Texture.Material?.DiffuseTex;
                textureError = string.IsNullOrWhiteSpace(diffuse) ? Msg("shared.textureNoMaterial")
                    : Msg("shared.textureFileMissing", ("error", $"{diffuse} → {loaded.Texture.ImageSource}"));
            }
            else
            {
                textureDisplayPath = DisplayAssetPath(loaded.Texture.RelativePath);
                var decoding = false;
                try
                {
                    report(new(LoadingStage.ReadTexture));
                    var textureBytes = await Task.Run(
                        () => source.ReadAllBytes(loaded.Texture.RelativePath));
                    decoding = true;
                    report(new(LoadingStage.ProcessTexture));
                    textureData = await TextureData.LoadAsync(
                        textureBytes,
                        System.IO.Path.GetExtension(loaded.Texture.RelativePath), defaultFlip: loaded.Texture.DefaultDiffuseFlip(source.Kind));
                }
                catch (Exception ex)
                {
                    textureError = Msg(decoding ? "shared.textureDecodeFailed" : "shared.textureReadFailed", ("error", ex.Message));
                    AppLog.Write(
                        $"Texture load failed: path={loaded.Texture.RelativePath}; error={ex}");
                }
            }
            if (request != _renderRequest) return;

            report(new(LoadingStage.PreparePreview));
            var payload = await Task.Run(async () =>
            {
                var mask = textureData is null ? null : await BacklightMask.TryLoadAsync(source, resolver, item.Entry.RelativePath, loaded.Texture.Material);
                return ModelPayloadFactory.Create(loaded.Mesh, loaded.Scale, loaded.Texture.Material, textureDisplayPath, textureData, textureError)
                    with { BacklightMask = mask };
            });
            if (request != _renderRequest) return;

            _payload = payload;
            _renderedItem = item;
            SelectionTitle.Text = loaded.Mesh.Name;
            SelectionMeta.Text = SelectionDescription(item);
            PreviewHint.Visibility = Visibility.Collapsed;
            _renderer?.SetScene(_payload);
            UpdateRenderSettingsAvailability();
            ShowModelInfo(item, _payload);
            EndModelTransition();

            var textureStatus = textureData is null
                ? T("shared.textureFallbackReason", ("reason", textureError))
                : TextureDescription(textureData);
            AppLog.Write(
                $"Model loaded: path={loaded.Mesh.SourcePath}; triangles={_payload.TriangleCount}; "
                + $"texture={textureDisplayPath ?? "<none>"}; textureStatus={textureStatus}");
            ShowModelLoadFeedback(_payload);
        }
        catch (OperationCanceledException)
        {
            // Cancelled previews do not generate an error or a fallback notification.
        }
        catch (Exception ex)
        {
            if (request != _renderRequest) return;
            AppLog.Write(ex.ToString());
            ShowModelLoadFailure(item, ex.Message);
            SetStatus(Msg("shared.loadFailed", ("error", ex.Message)), InfoBarSeverity.Error);
            ShowModelNotification(Msg("shared.loadFailed", ("error", ex.Message)), InfoBarSeverity.Error);
        }
        finally
        {
            _previewLoading.End(id);
            if (request == _renderRequest && !_isClosed) SetBusyOperation(BusyOperation.None);
        }
    }

    private string DisplayAssetPath(string relativePath)
    {
        return _assets is not null && _assets.TryGetFile(relativePath, out var file)
            ? file.DisplayPath
            : relativePath;
    }

    private void BeginModelTransition(Message stage)
    {
        _modelTransitionActive = true;
        _payload = null;
        _renderedItem = null;
        UpdateRenderSettingsAvailability();
        _renderer?.SetScene(null);
        PreviewHint.Visibility = Visibility.Collapsed;
        SelectionInfoContent.Visibility = Visibility.Collapsed;
        SelectionLoadingContent.Visibility = Visibility.Visible;
        ModelInfoHeaderContent.Visibility = Visibility.Collapsed;
        ModelInfoLoadingHeader.Visibility = Visibility.Visible;
        ModelInfoContent.Visibility = Visibility.Collapsed;
        ModelInfoLoadingContent.Visibility = Visibility.Visible;
        UpdateModelTransition(stage);
    }

    private void UpdateModelTransition(Message stage)
    {
        _modelStage = stage;
        SelectionLoadingStageText.Text = ModelInfoLoadingStageText.Text = InfoSummaryText.Text = stage.Format();
        RefreshInteractionState();
    }

    private void EndModelTransition()
    {
        _modelTransitionActive = false;
        _modelStage = null;
        SelectionInfoContent.Visibility = Visibility.Visible;
        SelectionLoadingContent.Visibility = Visibility.Collapsed;
        _previewLoading.End();
        ModelInfoHeaderContent.Visibility = Visibility.Visible;
        ModelInfoLoadingHeader.Visibility = Visibility.Collapsed;
        ModelInfoContent.Visibility = Visibility.Visible;
        ModelInfoLoadingContent.Visibility = Visibility.Collapsed;
        RefreshInteractionState();
    }

    private void ShowModelLoadFailure(MeshListItem item, string message)
    {
        _payload = null;
        _renderedItem = null;
        UpdateRenderSettingsAvailability();
        _renderer?.SetScene(null);
        EndModelTransition();
        SelectionTitle.Text = item.Name;
        ShowSelectedModelInfo(item);
        _modelLoadError = message;
        ShowLoadErrorText(item, message);
        SetPathValue(InfoTexturePathValue, "—");
        InfoShaderValue.Text = "—";
        InfoSamplerValue.Text = "—";
        PreviewHint.Visibility = Visibility.Visible;
    }

    private void ShowLoadErrorText(MeshListItem item, string error)
    {
        SelectionMeta.Text = SelectionDescription(item);
        InfoSummaryText.Text = PreviewHint.Text = T("native.modelFailed");
        InfoMaterialValue.Text = T("shared.loadFailed", ("error", error));
        InfoTextureValue.Text = T("shared.notLoaded");
        ToolTipService.SetToolTip(InfoTextureValue, null);
    }

    private void ShowEmptyModelInfo()
    {
        InfoSummaryText.Text = T("shared.detailsHint");
        InfoCategoryValue.Text = "—";
        InfoVertexValue.Text = "—";
        InfoTriangleValue.Text = "—";
        InfoTextureValue.Text = "—";
        ToolTipService.SetToolTip(InfoTextureValue, null);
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
        ShowIndexLabels(count);
        SetPathValue(InfoAbsolutePathValue, installRoot);
        SetPathValue(InfoRelativePathValue, assetsRoot);
    }

    private void ShowIndexLabels(int count)
    {
        var indexed = T("shared.indexed", ("count", count.ToString("N0")));
        InfoSummaryText.Text = _clientKind is { } kind ? $"{indexed} · {ClientLabel(kind)}" : indexed;
        InfoCategoryValue.Text = T("shared.index");
    }

    private void ShowSelectedModelInfo(MeshListItem item)
    {
        ShowEmptyModelInfo();
        InfoSummaryText.Text = T("shared.selectedWaiting");
        InfoCategoryValue.Text = item.Entry.Category;
        SetPathValue(InfoRelativePathValue, item.Entry.RelativePath);
        SetPathValue(InfoAbsolutePathValue, item.Entry.FullPath);
        CopyModelInfoButton.IsEnabled = true;
    }

    private static string SelectionDescription(MeshListItem item) => item.Entry.Category == "Other"
        ? item.Entry.RelativePath : $"{item.Entry.Category} · {item.Entry.RelativePath}";

    private static bool UsesTexture(PreviewMode mode) => mode is not (PreviewMode.White or PreviewMode.Wire);

    private static string TextureDescription(TextureData texture) => $"{texture.DisplayFormat} {texture.Width}×{texture.Height}";

    private void ShowModelLoadFeedback(ModelPayload payload)
    {
        var textured = UsesTexture(_previewMode);
        var severity = textured && payload.Texture is null ? InfoBarSeverity.Warning : InfoBarSeverity.Success;
        var message = !textured ? Msg("shared.loaded", ("name", payload.Name)) : Msg("shared.loadedModelDetail", ("name", payload.Name),
            ("detail", payload.Texture is { } texture ? (object)TextureDescription(texture)
                : Msg("shared.textureFallbackReason", ("reason", payload.TextureError ?? Msg("shared.textureNoMaterial")))));
        SetStatus(message, severity);
        ShowModelNotification(message, severity);
    }

    private void ShowModelNotification(Message message, InfoBarSeverity severity) =>
        _modelNotificationVersion = ShowOperationNotification(message, severity, persistent: false, autoDismiss: true);

    private void HideModelNotification()
    {
        if (_notificationVersion == _modelNotificationVersion) HideOperationNotification();
        _modelNotificationVersion = null;
    }

    private void ShowModelInfo(MeshListItem item, ModelPayload payload)
    {
        var texture = payload.Texture;
        var textureDisplay = !UsesTexture(_previewMode) ? T("shared.textureNotRequested")
            : texture is null ? T("shared.textureFallback") : TextureDescription(texture);
        InfoSummaryText.Text = T("shared.modelGeometrySummary", ("vertices", payload.Vertices.Length.ToString("N0")),
            ("faces", payload.TriangleCount.ToString("N0")), ("uvs", payload.UvCount.ToString("N0")), ("detail", textureDisplay));
        InfoCategoryValue.Text = item.Entry.Category;
        InfoVertexValue.Text = payload.Vertices.Length.ToString("N0");
        InfoTriangleValue.Text = payload.DroppedTriangles == 0
            ? payload.TriangleCount.ToString("N0")
            : T("native.dropped", ("count", payload.TriangleCount.ToString("N0")), ("dropped", payload.DroppedTriangles.ToString("N0")));
        InfoTextureValue.Text = UsesTexture(_previewMode) && payload.TextureError is { } reason
            ? T("shared.textureFallbackReason", ("reason", reason)) : textureDisplay;
        ToolTipService.SetToolTip(InfoTextureValue, InfoTextureValue.Text);
        SetPathValue(InfoRelativePathValue, item.Entry.RelativePath);
        SetPathValue(InfoAbsolutePathValue, payload.SourcePath);
        SetPathValue(InfoTexturePathValue, payload.TexturePath ?? T("native.notFound"));
        InfoMaterialValue.Text = JoinAvailable(payload.Material?.Source, payload.Material?.Name);
        InfoShaderValue.Text = ValueOrFallback(payload.Material?.Shader);
        InfoSamplerValue.Text = texture is null
            ? "—"
            : $"{T(texture.Linear ? "native.linear" : "native.point")} · {T(texture.Repeat ? "native.repeat" : "native.clamp")} · {T(texture.FlipV ? "native.flip" : "native.keepV")}";
        InfoGpuValue.Text = RendererDisplayName();
        CopyModelInfoButton.IsEnabled = true;
    }

    private string RendererDisplayName() => _renderer is null
        ? T("native.waitD3D")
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
        return result.Length == 0 ? T("native.notFound") : result;
    }

    private static string ValueOrFallback(string? value) => string.IsNullOrWhiteSpace(value) ? T("native.notFound") : value;

    private void CopyModelInfoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedItem is null) return;
        try
        {
            var json = JsonSerializer.Serialize(BuildModelInfoExport(_selectedItem, _renderedItem == _selectedItem ? _payload : null), ModelInfoJsonOptions);
            var package = new DataPackage();
            package.SetText(json);
            Clipboard.SetContent(package);
            Clipboard.Flush();
            SetStatus(Msg("shared.modelInfoCopied"), InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Copy model info failed: {ex}");
            var message = Msg("shared.copyModelInfoFailed", ("error", ex.Message));
            SetStatus(message, InfoBarSeverity.Error);
            ShowModelNotification(message, InfoBarSeverity.Error);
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
            error = payload.TextureError?.Format(),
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

    private void PreviewCommands_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var wrap = e.NewSize.Width < 640;
        Grid.SetColumnSpan(PreviewModeGroup, wrap ? 2 : 1);
        Grid.SetRow(RenderGroup, wrap ? 1 : 0);
        Grid.SetColumn(RenderGroup, wrap ? 0 : 1);
        Grid.SetColumnSpan(RenderGroup, wrap ? 2 : 1);
    }

    private void PreviewModeButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton button
            || !int.TryParse(button.Tag?.ToString(), out var index)
            || !Enum.IsDefined(typeof(PreviewMode), index))
        {
            return;
        }

        var hadTexture = UsesTexture(_previewMode);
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
        UpdateRenderSettingsAvailability();
        if (_selectedItem is { } item && _modelLoadError is null && _payload is { } payload && _renderedItem == item)
        {
            ShowModelInfo(item, payload);
            if (!hadTexture && UsesTexture(_previewMode)) ShowModelLoadFeedback(payload);
            else if (hadTexture && !UsesTexture(_previewMode) && _notificationVersion == _modelNotificationVersion
                && OperationNotificationBar.Severity == InfoBarSeverity.Warning)
            {
                HideModelNotification();
                SetStatus(Msg("shared.loaded", ("name", payload.Name)), InfoBarSeverity.Success);
            }
        }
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
            _renderer.SetRenderSettings(_renderSession.Settings);
            _renderer.SetProportions(_previewProportions);
            _renderer.SetArrows(ShowArrowsSwitch.IsOn);
            _renderer.SetMode(_previewMode);
            UpdateRendererTheme();
            if (_payload is not null)
            {
                _renderer.SetScene(_payload);
                UpdateRenderSettingsAvailability();
                if (_selectedItem is not null && _selectedItem == _renderedItem) ShowModelInfo(_selectedItem, _payload);
            }
        }
        catch (Exception ex)
        {
            AppLog.Write($"D3D11 renderer initialization failed: {ex}");
            SetStatus(Msg("native.rendererFailed", ("error", ex.Message)), InfoBarSeverity.Error);
        }
    }

    private void PreviewPanel_SizeChanged(object sender, SizeChangedEventArgs e) => _renderer?.Resize(e.NewSize);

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
            var horizontal = InvertHorizontalOrbitSwitch.IsOn ? -deltaX : deltaX;
            var vertical = InvertVerticalOrbitSwitch.IsOn ? -deltaY : deltaY;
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
        ScanButton.IsEnabled = !busy && !string.IsNullOrWhiteSpace(_installPath);
        SearchBox.IsEnabled = !busy;
        PageSizeBox.IsEnabled = !busy;
        MeshList.IsEnabled = !busy && _meshes.Count > 0;
        RenderButton.IsEnabled = !busy && hasSelection;
        ClearButton.IsEnabled = !busy && hasSelection;
        OnlyIconsSwitch.IsEnabled = !busy && _meshIconPaths is { Count: > 0 };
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
        RenderButtonText.Text = T(_busyOperation == BusyOperation.Render ? "shared.rendering" : "shared.render");
        UpdateRestoreButtons();
    }

    private static string ClientLabel(SkyClientKind kind)
    {
        return T(kind == SkyClientKind.Netease ? "shared.netease" : "shared.steam");
    }

    private void UpdateRestoreButtons()
    {
        var busy = _busyOperation != BusyOperation.None;
        var steam = SavedClients.Path(_settings, SkyClientKind.Steam);
        var netease = SavedClients.Path(_settings, SkyClientKind.Netease);
        RestoreSteamButton.IsEnabled = !busy && !string.IsNullOrWhiteSpace(steam);
        RestoreNeteaseButton.IsEnabled = !busy && !string.IsNullOrWhiteSpace(netease);
        RestoreSteamButton.Content = "↩️ " + T("shared.restore", ("client", ClientLabel(SkyClientKind.Steam))) + " 🌍";
        RestoreNeteaseButton.Content = "↩️ " + T("shared.restore", ("client", ClientLabel(SkyClientKind.Netease))) + " 🏮";
        ToolTipService.SetToolTip(
            RestoreSteamButton,
            string.IsNullOrWhiteSpace(steam) ? T("shared.noSaved", ("client", ClientLabel(SkyClientKind.Steam))) : steam);
        ToolTipService.SetToolTip(
            RestoreNeteaseButton,
            string.IsNullOrWhiteSpace(netease) ? T("shared.noSaved", ("client", ClientLabel(SkyClientKind.Netease))) : netease);
    }

    private void UpdateClientBadge()
    {
        var dark = RootGrid.ActualTheme == ElementTheme.Dark;
        var kind = _clientKind;
        if (kind is null)
        {
            var hasSaved = !string.IsNullOrWhiteSpace(_settings.SteamInstallPath)
                || !string.IsNullOrWhiteSpace(_settings.NeteaseInstallPath);
            ClientBadgeText.Text = hasSaved ? "⏳ " + T("shared.notLoaded") : "❔ " + T("shared.notSelected");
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
            ClientBadgeText.Text = "🏮 " + ClientLabel(kind.Value);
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
            ClientBadgeText.Text = "🌍 " + ClientLabel(kind.Value);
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
            TitleStatusText.Text = "⏳ " + T("shared.loading");
            return;
        }

        if (_clientKind is not null)
        {
            var root = SavedClients.Path(_settings, _clientKind.Value) ?? _installPath ?? string.Empty;
            var name = System.IO.Path.GetFileName(root.TrimEnd('\\', '/'));
            TitleStatusText.Text = $"{T("shared.selected")} {(string.IsNullOrWhiteSpace(name) ? root : name)}";
            return;
        }

        var saved = new List<string>();
        if (!string.IsNullOrWhiteSpace(_settings.SteamInstallPath)) saved.Add(ClientLabel(SkyClientKind.Steam));
        if (!string.IsNullOrWhiteSpace(_settings.NeteaseInstallPath)) saved.Add(ClientLabel(SkyClientKind.Netease));
        TitleStatusText.Text = saved.Count > 0
            ? T("shared.remembered", ("names", string.Join(" / ", saved)))
            : T("shared.noClient");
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
        _iconCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _iconCancellation = cancellation;
        var task = LoadIconIndexCoreAsync(source, request, cancellation);
        _iconLoadTask = task;
        return task;
    }

    private async Task LoadIconIndexCoreAsync(ISkyAssetSource source, int request, CancellationTokenSource cancellation)
    {
        var id = _iconLoading.Begin("shared.iconsLoading", new(LoadingStage.ReadOutfits));
        var report = _iconLoading.BackgroundReporter(id);
        var token = cancellation.Token;
        var models = _meshes;
        SetIconBusy(true);
        SetIconStatus(Msg("shared.iconsLoading"));
        try
        {
            var library = await SkyIconLibrary.LoadAsync(source, token, report);
            if (request != _iconRequest || !ReferenceEquals(_assets, source)) return;
            var (index, paths) = await Task.Run(() =>
            {
                var index = new SkyMeshIconIndex(library);
                var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                report(new(LoadingStage.MatchIcons, 0, models.Count));
                for (var offset = 0; offset < models.Count; offset++)
                {
                    token.ThrowIfCancellationRequested();
                    var item = models[offset];
                    var outfit = index.Lookup(item.Name);
                    if (outfit is not null && library.Supports(outfit.Icon)) paths.Add(item.Entry.RelativePath);
                    report(new(LoadingStage.MatchIcons, offset + 1, models.Count));
                }
                return (index, paths);
            }, token);
            if (request != _iconRequest || !ReferenceEquals(_assets, source)) return;

            _iconLibrary = library;
            _iconErrorMessage = null;
            _meshIcons = index;
            _meshIconPaths = paths;
            AppLog.Write($"Icon index: kind={source.Kind}; entries={library.Entries.Count}; regions={library.Regions?.Count ?? 0}; message={library.Message}");
            SetIconStatus(library.Regions is null ? Msg("shared.noIconMapping")
                : Msg("shared.iconCount", ("count", library.Entries.Count(entry => library.Supports(entry.Icon)))));
            RefreshInteractionState();
            if (_onlyIcons) ApplyFilter();
            else _ = RefreshPageIconsAsync();
            if (_selectedItem is not null) _ = UpdateModelIconAsync(_selectedItem);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (request != _iconRequest) return;
            AppLog.Write($"Icon index failed: {ex}");
            _iconLibrary = null;
            _iconErrorMessage = ex.Message;
            _meshIcons = null;
            _meshIconPaths = null;
            SetIconStatus(Msg("shared.iconsFailed", ("error", ex.Message)));
            if (_onlyIcons) ApplyFilter();
            RefreshInteractionState();
        }
        finally
        {
            if (ReferenceEquals(_iconCancellation, cancellation)) _iconCancellation = null;
            cancellation.Dispose();
            _iconLoading.End(id);
            if (request == _iconRequest)
            {
                IconStatusText.Visibility = Visibility.Visible;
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
            ShowTransientNotification(Msg("shared.noSaved", ("client", ClientLabel(kind))), InfoBarSeverity.Warning);
            return;
        }

        await ScanInstallPathAsync(path, kind);
    }

    private async void IconsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_assets is null)
        {
            var message = Msg("shared.noClient");
            SetStatus(message, InfoBarSeverity.Warning);
            ShowTransientNotification(message, InfoBarSeverity.Warning);
            return;
        }

        _iconPage = 1;
        IconFilterBox.Text = string.Empty;
        IconOverlay.Visibility = Visibility.Visible;
        IconFeedbackText.Visibility = Visibility.Collapsed;
        var source = _assets;
        var request = ++_iconPanelRequest;
        IconFilterBox.Focus(FocusState.Programmatic);
        await EnsureIconLibraryAsync();
        if (request == _iconPanelRequest && ReferenceEquals(source, _assets)) await RenderIconGridAsync();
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
        if (IconOverlay.Visibility != Visibility.Visible || _iconLibrary is null) return;
        _iconPage = 1;
        await RenderIconGridAsync();
    }

    private async void ChangeIconPage(int page)
    {
        _iconPage = page;
        await RenderIconGridAsync();
    }

    private void UpdateIconPagination()
    {
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(IconPaginationScroller, T("shared.iconPagination"));
        BuildPagination(IconPaginationScroller, IconPagination, _iconPage, _iconPages, ChangeIconPage);
    }

    private async Task RenderIconGridAsync()
    {
        var request = ++_iconPanelRequest;
        var library = _iconLibrary;
        if (library is null)
        {
            SetIconStatus(_iconErrorMessage is null
                ? Msg("shared.iconsLoading")
                : Msg("shared.iconsFailed", ("error", _iconErrorMessage)));
            IconGrid.ItemsSource = null;
            _iconPages = 0;
            UpdateIconPagination();
            return;
        }

        var query = IconFilterBox.Text.Trim();
        var matching = library.Entries
            .Where(entry => library.Supports(entry.Icon))
            .Where(entry => query.Length == 0
                || $"{entry.Name} {entry.Type} {entry.Season}".Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
        _iconPages = (int)Math.Ceiling(matching.Count / (double)IconPageSize);
        _iconPage = Math.Clamp(_iconPage, 1, Math.Max(1, _iconPages));
        var visible = matching
            .Skip((_iconPage - 1) * IconPageSize)
            .Take(IconPageSize)
            .Select(entry => new IconCardItem(entry, library.Regions?.GetValueOrDefault(entry.Icon)))
            .ToList();
        var status = library.Regions is null ? Msg("shared.noIconMapping") : _iconPages == 0
            ? Msg("shared.iconCount", ("count", 0))
            : Msg("shared.iconIndexPage", ("page", _iconPage), ("pages", _iconPages),
                ("shown", visible.Count), ("count", matching.Count.ToString("N0")));
        SetIconStatus(status);
        IconGrid.ItemsSource = visible;
        if (visible.Count > 0) IconGrid.ScrollIntoView(visible[0], ScrollIntoViewAlignment.Leading);
        UpdateIconPagination();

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

            var image = await library.RenderAsync(card.Entry.Icon, 96);
            if (request != _iconPanelRequest)
            {
                return;
            }

            if (image is null)
            {
                continue;
            }

            var bitmap = await IconBitmapFactory.CreateAsync(image);
            if (request != _iconPanelRequest)
            {
                bitmap.Bitmap.Dispose();
                return;
            }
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
        IconGrid.ItemsSource = null;
        _iconPages = 0;
        UpdateIconPagination();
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
            ShowTransientNotification(Msg("shared.iconMissingModel", ("name", entry.Name)), InfoBarSeverity.Error);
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
            ShowIconFeedback(Msg("shared.jsonCopied", ("name", card.Entry.Name)), false);
        }
        catch (Exception ex)
        {
            ShowIconFeedback(Msg("shared.jsonFailed", ("error", ex.Message)), true);
        }
    }

    private async void IconCopyImage_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not IconCardItem card || card.Image is null)
        {
            ShowIconFeedback(Msg("shared.noIconImage"), true);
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
            ShowIconFeedback(Msg("shared.imageCopied", ("name", card.Entry.Name)), false);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Copy image failed: {ex}");
            ShowIconFeedback(Msg("shared.copyImageFailed", ("error", ex.Message)), true);
        }
    }

    private async void IconDownload_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not IconCardItem card || card.Image is null)
        {
            ShowIconFeedback(Msg("shared.noIconImage"), true);
            return;
        }

        try
        {
            var picker = new FileSavePicker
            {
                SuggestedFileName = SafeIconName(card.Entry.Name),
                SuggestedStartLocation = PickerLocationId.Downloads,
            };
            picker.FileTypeChoices.Add("PNG", new List<string> { ".png" });
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(this));
            var file = await picker.PickSaveFileAsync();
            if (file is null)
            {
                return;
            }

            var bytes = await IconBitmapFactory.EncodePngBytesAsync(card.Image);
            File.WriteAllBytes(file.Path, bytes);
            ShowIconFeedback(Msg("shared.imageSaved", ("name", card.Entry.Name)), false);
        }
        catch (Exception ex)
        {
            AppLog.Write($"Save image failed: {ex}");
            ShowIconFeedback(Msg("shared.saveImageFailed", ("error", ex.Message)), true);
        }
    }

    private Message? _iconFeedbackMessage;
    private Message? _iconStatusMessage;

    private void SetIconStatus(Message message)
    {
        _iconStatusMessage = message;
        IconStatusText.Text = message.Format();
    }

    private void RefreshIconText()
    {
        IconStatusText.Text = _iconStatusMessage?.Format() ?? T("shared.noClient");
        UpdateIconPagination();
        if (IconFeedbackText.Visibility == Visibility.Visible && _iconFeedbackMessage is { } feedback)
            IconFeedbackText.Text = feedback.Format();
    }

    private async void ShowIconFeedback(Message text, bool bad)
    {
        var version = ++_iconFeedbackVersion;
        _iconFeedbackMessage = text;
        IconFeedbackText.Text = text.Format();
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

    private void ShowTransientNotification(Message message, InfoBarSeverity severity) =>
        ShowOperationNotification(message, severity, persistent: false, autoDismiss: true);

    private static string NotificationTitle(bool persistent, InfoBarSeverity severity) => T(persistent ? "native.pending" : severity switch
    {
        InfoBarSeverity.Success => "native.success",
        InfoBarSeverity.Warning => "native.warning",
        InfoBarSeverity.Error => "native.error",
        _ => "native.info",
    });

    private int ShowOperationNotification(Message message, InfoBarSeverity severity, bool persistent, bool autoDismiss)
    {
        var wasOpen = OperationNotificationBar.IsOpen;
        var version = ++_notificationVersion;
        StopNotificationAnimation();
        _notificationIsPersistent = persistent;
        _notificationMessage = message;
        OperationNotificationBar.Title = NotificationTitle(persistent, severity);
        OperationNotificationBar.Message = message.Format();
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

    private void SetStatus(Message title, InfoBarSeverity severity = InfoBarSeverity.Informational)
    {
        _statusMessage = title;
        StatusBar.Title = title.Format();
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
            dialog.SetTitle(T("native.pickerTitle"));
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
