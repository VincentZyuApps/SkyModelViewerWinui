using SkyModel.Core.Clients;
using SkyModel.Core.Indexing;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SkyModel.Viewer;

internal enum AppTheme { System, Light, Dark }

internal sealed class ViewerSettings
{
    public AppTheme Theme { get; set; } = AppTheme.System;
    public int ThemeVersion { get; set; }
    public string? SkyInstallPath { get; set; }
    public string? SteamInstallPath { get; set; }
    public string? NeteaseInstallPath { get; set; }
    public string? LastClient { get; set; }
    public int ClientPathVersion { get; set; }
    public int MeshPageSize { get; set; } = 100;
    public bool AutoLoadSavedPath { get; set; } = true;
    public bool AutoRenderOnSelection { get; set; } = true;
    public bool OnlyShowIcons { get; set; }
    public bool DesignFont { get; set; } = true;
    public string Locale { get; set; } = "zh-CN";
    public bool InvertHorizontalOrbit { get; set; }
    public bool InvertVerticalOrbit { get; set; }
    public int AutoRenderVersion { get; set; }
    public int WindowWidth { get; set; } = 1920;
    public int WindowHeight { get; set; } = 1080;
    public int WindowSizeVersion { get; set; }
    public PreviewRenderSettings RenderPreview { get; set; } = PreviewRenderSettings.Default;
    public PreviewRenderSettings? CustomRenderPreview { get; set; }
}

internal static class SavedClients
{
    public static readonly int[] PageSizes = [10, 20, 50, 100, 200];

    public static string Key(SkyClientKind kind)
    {
        return kind == SkyClientKind.Netease ? "netease" : "steam";
    }

    public static SkyClientKind? Parse(string? value)
    {
        return value?.ToLowerInvariant() switch
        {
            "steam" => SkyClientKind.Steam,
            "netease" => SkyClientKind.Netease,
            _ => null,
        };
    }

    public static string? Path(ViewerSettings settings, SkyClientKind kind)
    {
        return kind == SkyClientKind.Netease
            ? settings.NeteaseInstallPath
            : settings.SteamInstallPath;
    }

    public static void SetPath(ViewerSettings settings, SkyClientKind kind, string path)
    {
        if (kind == SkyClientKind.Netease)
        {
            settings.NeteaseInstallPath = path;
        }
        else
        {
            settings.SteamInstallPath = path;
        }

        settings.LastClient = Key(kind);
    }

    public static SkyClientKind? PickAutoLoad(ViewerSettings settings, bool enabled)
    {
        if (!enabled)
        {
            return null;
        }

        var last = Parse(settings.LastClient);
        if (last is not null && IsValid(settings, last.Value))
        {
            return last;
        }

        var valid = new List<SkyClientKind>();
        foreach (var kind in new[] { SkyClientKind.Steam, SkyClientKind.Netease })
        {
            if (IsValid(settings, kind))
            {
                valid.Add(kind);
            }
        }

        return valid.Count == 1 ? valid[0] : null;
    }

    public static bool IsValid(ViewerSettings settings, SkyClientKind kind)
    {
        var path = Path(settings, kind);
        return !string.IsNullOrWhiteSpace(path)
            && SkyInstallScanner.DetectClient(path) == kind;
    }
}

internal static class SettingsStore
{
    private static readonly IDeserializer Reader = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();
    private static readonly ISerializer Writer = new SerializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .Build();
    public static string Path { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, "settings.yaml");

    public static ViewerSettings Load()
    {
        if (!File.Exists(Path))
        {
            var created = new ViewerSettings
            {
                Theme = AppTheme.System,
                ThemeVersion = 1,
                ClientPathVersion = 1,
                AutoRenderVersion = 1,
                WindowSizeVersion = 2,
            };
            Save(created);
            return created;
        }

        try
        {
            var settings = Reader.Deserialize<ViewerSettings>(File.ReadAllText(Path)) ?? new ViewerSettings();
            // Preserve compatibility for settings files created before theme preferences were versioned.
            if (settings.ThemeVersion == 0)
            {
                settings.Theme = AppTheme.System;
                settings.ThemeVersion = 1;
                Save(settings);
            }

            if (settings.AutoRenderVersion == 0)
            {
                settings.AutoRenderOnSelection = true;
                settings.AutoRenderVersion = 1;
                Save(settings);
            }

            if (settings.WindowSizeVersion == 0)
            {
                if (settings.WindowWidth == 666 && settings.WindowHeight == 777)
                {
                    settings.WindowWidth = 1000;
                    settings.WindowHeight = 618;
                }
                settings.WindowSizeVersion = 1;
                Save(settings);
            }

            if (settings.WindowSizeVersion < 2)
            {
                if (settings.WindowWidth == 1000 && settings.WindowHeight == 618)
                {
                    settings.WindowWidth = 1920;
                    settings.WindowHeight = 1080;
                }
                settings.WindowSizeVersion = 2;
                Save(settings);
            }

            if (settings.ClientPathVersion == 0)
            {
                if (!string.IsNullOrWhiteSpace(settings.SkyInstallPath))
                {
                    var kind = SkyInstallScanner.DetectClient(settings.SkyInstallPath);
                    if (kind is not null)
                    {
                        SavedClients.SetPath(settings, kind.Value, settings.SkyInstallPath);
                    }
                }

                settings.SkyInstallPath = null;
                settings.ClientPathVersion = 1;
                Save(settings);
            }

            if (!SavedClients.PageSizes.Contains(settings.MeshPageSize))
            {
                settings.MeshPageSize = 100;
                Save(settings);
            }

            return settings;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Settings load failed: {ex}");
            try { File.Move(Path, Path + ".invalid", true); } catch { }
            var recovered = new ViewerSettings
            {
                ClientPathVersion = 1,
                AutoRenderVersion = 1,
                WindowSizeVersion = 2,
            };
            Save(recovered);
            return recovered;
        }
    }

    public static void Save(ViewerSettings settings)
    {
        var temporary = Path + ".tmp";
        File.WriteAllText(temporary, Writer.Serialize(settings));
        File.Move(temporary, Path, true);
    }
}
