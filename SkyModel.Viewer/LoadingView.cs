using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using SkyModel.Core;
using static SkyModel.Viewer.ViewerLocale;

namespace SkyModel.Viewer;

internal sealed class LoadingState
{
    internal const int ShowDelay = 150;
    internal const int UpdateInterval = 100;
    private int _sequence;
    internal int? Active { get; private set; }
    internal long Started { get; private set; }
    internal LoadingProgress Current { get; private set; }

    internal int Begin(LoadingProgress initial, long now)
    {
        Started = now;
        Current = initial;
        var id = ++_sequence;
        Active = id;
        return id;
    }

    internal bool Report(int id, LoadingProgress value, out bool stageChanged)
    {
        stageChanged = Current.Stage != value.Stage || Current.Item != value.Item;
        if (Active != id) return false;
        Current = value;
        return true;
    }

    internal bool End(int? id)
    {
        if (id is not null && Active != id) return false;
        Active = null;
        return true;
    }

    internal bool ShouldShow(long now) => Active is not null && now - Started >= ShowDelay;

    internal static (int? Count, int? Total, int? Percent) Values(LoadingProgress progress)
    {
        if (progress.Done is not int done) return (null, null, null);
        if (progress.Total is not int total || total <= 0) return (Math.Max(0, done), null, null);
        var count = Math.Clamp(done, 0, total);
        return (count, total, (int)Math.Round(count * 100.0 / total, MidpointRounding.AwayFromZero));
    }
}

internal sealed class LoadingView
{
    private readonly DispatcherQueue _queue;
    private readonly DispatcherQueueTimer _timer;
    private readonly FrameworkElement _root;
    private readonly TextBlock _titleText;
    private readonly TextBlock _stageText;
    private readonly ProgressBar _bar;
    private readonly Action<LoadingProgress>? _onPaint;
    private readonly LoadingState _state = new();
    private string _title = string.Empty;
    private long _lastPaint;
    private static long Now => Environment.TickCount64;

    internal LoadingView(DispatcherQueue queue, FrameworkElement root, TextBlock title, TextBlock stage, ProgressBar bar, Action<LoadingProgress>? onPaint = null)
    {
        _queue = queue;
        _root = root;
        _titleText = title;
        _stageText = stage;
        _bar = bar;
        _onPaint = onPaint;
        _timer = queue.CreateTimer();
        _timer.IsRepeating = false;
        _timer.Tick += (_, _) => Refresh();
    }

    internal int Begin(string title, LoadingProgress progress)
    {
        _title = title;
        _root.Visibility = Visibility.Collapsed;
        Schedule(LoadingState.ShowDelay);
        return _state.Begin(progress, Now);
    }

    internal void Update(int id, LoadingProgress progress)
    {
        if (!_state.Report(id, progress, out var stageChanged) || !_state.ShouldShow(Now)) return;
        var delay = LoadingState.UpdateInterval - (Now - _lastPaint);
        if (stageChanged || delay <= 0 || _root.Visibility != Visibility.Visible) Refresh();
        else Schedule(delay);
    }

    internal Action<LoadingProgress> BackgroundReporter(int id)
    {
        long last = 0;
        LoadingProgress? previous = null;
        return progress =>
        {
            var now = Now;
            if (previous is { } prior && prior.Stage == progress.Stage && prior.Item == progress.Item
                && now - last < LoadingState.UpdateInterval && (progress.Total is null || progress.Done != progress.Total)) return;
            previous = progress;
            last = now;
            _queue.TryEnqueue(() => Update(id, progress));
        };
    }

    internal void Refresh()
    {
        if (_state.Active is null) return;
        if (!_state.ShouldShow(Now))
        {
            Schedule(LoadingState.ShowDelay - (Now - _state.Started));
            return;
        }
        _timer.Stop();
        _lastPaint = Now;
        var value = _state.Current;
        var stage = T("shared.stage" + value.Stage, ("item", value.Item ?? string.Empty));
        var (count, total, percent) = LoadingState.Values(value);
        var culture = System.Globalization.CultureInfo.GetCultureInfo(ViewerLocale.Current);
        _titleText.Text = T(_title);
        _stageText.Text = total is not null
            ? T("shared.progressTotal", ("stage", stage), ("done", count?.ToString("N0", culture)), ("total", total?.ToString("N0", culture)), ("percent", percent))
            : count is not null ? T("shared.progressCount", ("stage", stage), ("done", count?.ToString("N0", culture))) : stage;
        AutomationProperties.SetName(_bar, _stageText.Text);
        _bar.IsIndeterminate = percent is null;
        _bar.Value = percent ?? 0;
        _root.Visibility = Visibility.Visible;
        _onPaint?.Invoke(value);
    }

    internal void End(int? id = null)
    {
        if (!_state.End(id)) return;
        _timer.Stop();
        _root.Visibility = Visibility.Collapsed;
    }

    private void Schedule(long delay)
    {
        _timer.Stop();
        _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, delay));
        _timer.Start();
    }
}
