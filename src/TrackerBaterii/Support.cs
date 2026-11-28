using System.Text.Json;
using Microsoft.Win32;

namespace TrackerBaterii;

public static class AppPaths
{
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrackerBaterii");

    static AppPaths() => Directory.CreateDirectory(DataDir);
}

public static class Log
{
    private static readonly object Gate = new();
    private static readonly string FilePath = Path.Combine(AppPaths.DataDir, "log.txt");

    public static void Write(string message)
    {
        lock (Gate)
        {
            try
            {
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > 256 * 1024)
                    File.Move(FilePath, FilePath + ".old", overwrite: true);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}{Environment.NewLine}");
            }
            catch
            {
                // logowanie nigdy nie może wywrócić aplikacji
            }
        }
    }
}

public enum TrayIconStyle
{
    /// <summary>Sama liczba procent z paskiem.</summary>
    Percent,
    /// <summary>Wycofany (nieczytelny przy 16 px) – przy wczytaniu zamieniany na <see cref="Symbol"/>.</summary>
    PercentWithSymbol,
    /// <summary>Sylwetka urządzenia wypełniona wg poziomu baterii (procent w dymku).</summary>
    Symbol,
}

public enum WidgetStyle
{
    /// <summary>Nazwy, stan słownie i paski.</summary>
    Full,
    /// <summary>Tylko sylwetka urządzenia i procent.</summary>
    Minimal,
}

public sealed class Settings
{
    public static readonly (int Seconds, string Label)[] PollOptions =
    [
        (30, "30 sekund"), (60, "1 minuta"), (120, "2 minuty"), (300, "5 minut"),
        (900, "15 minut"), (1800, "30 minut"), (2700, "45 minut"), (3600, "1 godzina"),
    ];

    public int PollSeconds { get; set; } = 60;
    public TrayIconStyle IconStyle { get; set; } = TrayIconStyle.Percent;
    public bool ShowMouseIcon { get; set; } = true;
    public bool ShowHeadsetIcon { get; set; } = true;
    public bool ShowWidget { get; set; }
    public bool WidgetTopMost { get; set; } = true;
    public WidgetStyle WidgetStyle { get; set; } = WidgetStyle.Full;

    /// <summary>Przezroczystość widgetu w procentach (0 = nieprzezroczysty).</summary>
    public int WidgetTransparency { get; set; }

    public static readonly int[] TransparencyOptions = [0, 10, 20, 30, 40, 50];
    public int? WidgetX { get; set; }
    public int? WidgetY { get; set; }
    public bool LowBatteryNotifications { get; set; } = true;
    public int LowBatteryThreshold { get; set; } = 15;
    public bool FirstRunHintShown { get; set; }

    /// <summary>Ostatnio odczytane poziomy (klucz = rodzaj urządzenia), by po restarcie nie startować od zera.</summary>
    public Dictionary<string, LastKnown> LastKnown { get; set; } = new();

    private static readonly string FilePath = Path.Combine(AppPaths.DataDir, "settings.json");
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Options) ?? new Settings();
                if (s.IconStyle == TrayIconStyle.PercentWithSymbol)
                    s.IconStyle = TrayIconStyle.Symbol;
                s.WidgetTransparency = Math.Clamp(s.WidgetTransparency, 0, 50);
                return s;
            }
        }
        catch (Exception ex)
        {
            Log.Write($"Nie udało się wczytać ustawień: {ex.Message}");
        }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception ex)
        {
            Log.Write($"Nie udało się zapisać ustawień: {ex.Message}");
        }
    }
}

public sealed record LastKnown(int Percent, DateTime Time, string Name);

public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "TrackerBaterii";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string s && s.Equals(Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(ValueName, Command);
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}

public static class Theme
{
    private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>Jasny pasek zadań (tryb systemu Windows).</summary>
    public static bool LightTaskbar => ReadFlag("SystemUsesLightTheme");

    /// <summary>Jasny motyw aplikacji.</summary>
    public static bool LightApps => ReadFlag("AppsUseLightTheme");

    private static bool ReadFlag(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(Personalize);
        return key?.GetValue(name) is int v && v != 0;
    }

    public static Color LevelColor(int percent, bool charging) =>
        charging ? Color.FromArgb(0x3D, 0xD6, 0x8C)
        : percent <= 15 ? Color.FromArgb(0xFF, 0x4D, 0x4F)
        : percent <= 35 ? Color.FromArgb(0xFF, 0xB0, 0x20)
        : Color.FromArgb(0x3D, 0xD6, 0x8C);
}
