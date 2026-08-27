using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace SkyModel.Viewer;

internal enum AppTheme { System, Light, Dark }

internal sealed class ViewerSettings
{
    public AppTheme Theme { get; set; } = AppTheme.System;
    public int ThemeVersion { get; set; }
    public string? SkyInstallPath { get; set; }
    public bool AutoLoadSavedPath { get; set; } = true;
    public bool AutoRenderOnSelection { get; set; } = true;
    public bool InvertHorizontalOrbit { get; set; }
    public bool InvertVerticalOrbit { get; set; }
    public int AutoRenderVersion { get; set; }
    public int WindowWidth { get; set; } = 1920;
    public int WindowHeight { get; set; } = 1080;
    public int WindowSizeVersion { get; set; }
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
            var created = new ViewerSettings { Theme = AppTheme.System, ThemeVersion = 1, AutoRenderVersion = 1, WindowSizeVersion = 2 };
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

            return settings;
        }
        catch (Exception ex)
        {
            AppLog.Write($"Settings load failed: {ex}");
            try { File.Move(Path, Path + ".invalid", true); } catch { }
            var recovered = new ViewerSettings { AutoRenderVersion = 1, WindowSizeVersion = 2 };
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
