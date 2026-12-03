using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using YamlDotNet.Serialization;

namespace SkyModel.Viewer;

public static class ViewerLocale
{
    internal const string Default = "zh-CN";
    internal static readonly (string Id, string Label)[] Languages =
        [("zh-CN", "简体中文"), ("zh-TW", "繁體中文"), ("en-US", "English")];
    private static readonly Dictionary<string, Dictionary<string, string>> Bundles = Languages.ToDictionary(
        language => language.Id, language => ReadBundle(language.Id));
    private static readonly Regex Placeholder = new(@"\{(\w+)\}");
    private static readonly List<WeakReference<FrameworkElement>> Elements = [];
    internal static string Current { get; private set; } = Default;

    internal readonly record struct Message(string Text, (string Name, object? Value)[]? Args = null)
    {
        internal string Format() => Args is null ? Text : T(Text, Args);
        public static implicit operator Message(string text) => new(text);
    }

    internal static Message Msg(string key, params (string Name, object? Value)[] values) => new(key, values);

    public static readonly DependencyProperty KeyProperty = DependencyProperty.RegisterAttached(
        "Key", typeof(string), typeof(ViewerLocale), new PropertyMetadata(null, OnKeyChanged));
    public static readonly DependencyProperty TipProperty = DependencyProperty.RegisterAttached(
        "Tip", typeof(string), typeof(ViewerLocale), new PropertyMetadata(null, OnKeyChanged));

    public static string? GetKey(DependencyObject element) => (string?)element.GetValue(KeyProperty);
    public static void SetKey(DependencyObject element, string value) => element.SetValue(KeyProperty, value);
    public static string? GetTip(DependencyObject element) => (string?)element.GetValue(TipProperty);
    public static void SetTip(DependencyObject element, string value) => element.SetValue(TipProperty, value);

    private static Dictionary<string, string> ReadBundle(string id)
    {
        using var stream = typeof(ViewerLocale).Assembly.GetManifestResourceStream($"Locales.{id}.yaml")!;
        using var reader = new StreamReader(stream);
        return new DeserializerBuilder().Build().Deserialize<Dictionary<string, Dictionary<string, string>>>(reader)
            .SelectMany(section => section.Value.Select(entry => KeyValuePair.Create($"{section.Key}.{entry.Key}", entry.Value)))
            .ToDictionary();
    }

    internal static string T(string key, params (string Name, object? Value)[] values)
    {
        var text = Bundles[Current].GetValueOrDefault(key) ?? Bundles[Default].GetValueOrDefault(key) ?? key;
        if (values.Length == 0) return text;
        return Placeholder.Replace(text, match =>
        {
            foreach (var (name, value) in values)
                if (name == match.Groups[1].Value) return value is Message message ? message.Format() : value?.ToString() ?? "";
            return match.Value;
        });
    }

    internal static void Select(string? id)
    {
        Current = id is not null && Bundles.ContainsKey(id) ? id : Default;
        Elements.RemoveAll(reference => !reference.TryGetTarget(out _));
        foreach (var reference in Elements)
            if (reference.TryGetTarget(out var element)) Apply(element);
    }

    private static void OnKeyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not FrameworkElement element) return;
        if (args.OldValue is null && (GetKey(element) is null || GetTip(element) is null))
            Elements.Add(new(element));
        Apply(element);
    }

    private static void Apply(FrameworkElement element)
    {
        if (GetKey(element) is { } key)
        {
            var text = T(key);
            switch (element)
            {
                case TextBlock label: label.Text = text; break;
                case TextBox input: input.PlaceholderText = text; break;
                case InfoBar bar: bar.Title = text; break;
                case ContentControl control: control.Content = text; break;
            }
        }
        if (GetTip(element) is { } tip)
        {
            ToolTipService.SetToolTip(element, T(tip));
            if (element is Button) AutomationProperties.SetName(element, T(tip));
        }
    }
}
