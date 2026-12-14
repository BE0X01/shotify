using Microsoft.Win32;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.Json.Serialization;

namespace Shotfy;

internal enum CaptureMode { Screen, Window, Region }
internal enum ImageType { Png, Jpg, WebP }

internal readonly record struct Shortcut(uint Modifiers, Keys Key)
{
    public static Shortcut FromKeys(Keys keys)
    {
        uint modifiers = 0;
        if (keys.HasFlag(Keys.Alt)) modifiers |= 1;
        if (keys.HasFlag(Keys.Control)) modifiers |= 2;
        if (keys.HasFlag(Keys.Shift)) modifiers |= 4;
        return new Shortcut(modifiers, keys & Keys.KeyCode);
    }

    public override string ToString() => Key == Keys.None ? "사용 안 함" :
        ((Modifiers & 2) != 0 ? "Ctrl + " : "") +
        ((Modifiers & 1) != 0 ? "Alt + " : "") +
        ((Modifiers & 4) != 0 ? "Shift + " : "") +
        (Key switch
        {
            Keys.PrintScreen => "PrtSc",
            >= Keys.D0 and <= Keys.D9 => ((int)Key - (int)Keys.D0).ToString(),
            _ => Key.ToString()
        });
}

internal sealed record Settings
{
    private static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "shotfy");
    private static readonly string FilePath = Path.Combine(DirectoryPath, "Settings.json");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };
    private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public bool OpenEditorAfterCapture { get; init; }
    public bool AutoSave { get; init; } = true;
    public bool DimRegionBackground { get; init; } = true;
    public bool AutoCopy { get; init; } = true;
    public string SaveFolder { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "shotfy");
    public string? FileNamePattern { get; init; }
    public int FileNamePatternVersion { get; init; }
    public bool PlayScreenSound { get; init; } = true;
    public bool PlayWindowSound { get; init; } = true;
    public bool PlayRegionSound { get; init; }

    public bool PlaysSound(CaptureMode mode) => mode switch
    {
        CaptureMode.Screen => PlayScreenSound,
        CaptureMode.Window => PlayWindowSound,
        CaptureMode.Region => PlayRegionSound,
        _ => false
    };
    public ImageType Format { get; init; } = ImageType.Png;
    public int Quality { get; init; } = 90;
    [JsonPropertyName("WebPLossless")]
    public bool Lossless { get; init; } = true;
    public bool HideToTrayOnClose { get; init; } = true;
    public int Delay { get; init; }
    public bool SolidBackground { get; init; }
    public string Background { get; init; } = "#FFFFFF";
    public bool Shadow { get; init; }
    public bool Notify { get; init; } = true;
    public Shortcut ScreenKey { get; init; } = new(5, Keys.D1);
    public Shortcut WindowKey { get; init; } = new(5, Keys.D2);
    public Shortcut RegionKey { get; init; } = new(5, Keys.D3);

    [JsonIgnore] public bool EffectiveShadow => Shadow && !SolidBackground;
    [JsonIgnore] public Color BackgroundColor => ColorTranslator.FromHtml(Background);
    public Dictionary<CaptureMode, Shortcut> Shortcuts() => new()
    {
        [CaptureMode.Screen] = ScreenKey,
        [CaptureMode.Window] = WindowKey,
        [CaptureMode.Region] = RegionKey
    };

    public static bool Exists => File.Exists(FilePath);

    public static Settings Load()
    {
        if (!Exists) return new Settings();
        var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), JsonOptions) ?? new Settings();
        return settings.FileNamePatternVersion < 2 && settings.FileNamePattern is { } legacy
            ? settings with { FileNamePattern = UpgradeFileNamePattern(legacy, settings.FileNamePatternVersion), FileNamePatternVersion = 2 }
            : settings;
    }

    internal static string UpgradeFileNamePattern(string pattern, int version)
    {
        if (version == 0) pattern = ConvertLegacyNaming(pattern);
        return version < 2 ? pattern.Replace("n%", "ss%").Replace("N%", "u%") : pattern;
    }

    internal static string ConvertLegacyNaming(string pattern) =>
        Regex.Replace(pattern, "YYYY%|MM%|DD%|H%|M%|S%", token => token.Value switch
        {
            "YYYY%" => "Y%",
            "MM%" => "M%",
            "DD%" => "D%",
            "H%" => "h%",
            "M%" => "m%",
            "S%" => "s%",
            _ => token.Value
        });

    public void Save()
    {
        Directory.CreateDirectory(DirectoryPath);
        var temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this with { FileNamePatternVersion = 2 }, JsonOptions));
        File.Move(temporary, FilePath, overwrite: true);
    }

    public static bool StartsWithWindows()
    {
        using var key = Registry.CurrentUser.OpenSubKey(StartupKey);
        return key?.GetValue("shotfy") is string;
    }

    public static void SetStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(StartupKey);
        if (enabled) key.SetValue("shotfy", $"\"{Environment.ProcessPath}\" --tray");
        else key.DeleteValue("shotfy", throwOnMissingValue: false);
    }
}
