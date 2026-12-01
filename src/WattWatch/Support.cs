using System.Text.Json;
using Microsoft.Win32;

namespace WattWatch;

public static class AppPaths
{
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WattWatch");

    static AppPaths()
    {
        // Migracja z poprzedniej nazwy aplikacji („TrackerBaterii”) – ustawienia przechodzą bez utraty.
        string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrackerBaterii");
        try
        {
            if (!Directory.Exists(DataDir) && Directory.Exists(old))
                Directory.Move(old, DataDir);
        }
        catch
        {
            // np. stara wersja jeszcze działa i trzyma plik – wtedy po prostu startujemy od zera
        }
        Directory.CreateDirectory(DataDir);
    }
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

public enum TrayMode
{
    /// <summary>Jedna ikona WattWatch – pokazuje najniższy poziom, w dymku wszystkie urządzenia.</summary>
    Single,
    /// <summary>Osobna ikona dla każdego urządzenia.</summary>
    PerDevice,
    /// <summary>Zawsze samo logo WattWatch – poziomy tylko w dymku, menu i widgecie.</summary>
    LogoOnly,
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
    public static readonly int[] PollOptions = [30, 60, 120, 300, 900, 1800, 2700, 3600];
    public static readonly int[] TransparencyOptions = [0, 10, 20, 30, 40, 50];

    public AppLanguage Language { get; set; } = AppLanguage.Auto;

    public int PollSeconds { get; set; } = 60;
    public TrayIconStyle IconStyle { get; set; } = TrayIconStyle.Percent;
    /// <summary>Domyślnie samo logo aplikacji – poziomy w dymku, menu i widgecie.</summary>
    public TrayMode TrayMode { get; set; } = TrayMode.LogoOnly;
    /// <summary>Wyłączone / niepodłączone urządzenia znikają z paska i widgetu.</summary>
    public bool HideOffline { get; set; } = true;

    /// <summary>Wszystkie kiedykolwiek wykryte urządzenia (klucz = stały identyfikator).</summary>
    public Dictionary<string, KnownDevice> Devices { get; set; } = new();
    public bool ShowWidget { get; set; }
    public bool WidgetTopMost { get; set; } = true;
    public WidgetStyle WidgetStyle { get; set; } = WidgetStyle.Full;

    /// <summary>Przezroczystość widgetu w procentach (0 = nieprzezroczysty).</summary>
    public int WidgetTransparency { get; set; }

    /// <summary>Ostatnie położenie widgetu ustawione przez użytkownika (współrzędne pulpitu wirtualnego).</summary>
    public int? WidgetX { get; set; }
    public int? WidgetY { get; set; }

    /// <summary>Zablokowane położenie – widgetu nie da się przeciągnąć.</summary>
    public bool WidgetLocked { get; set; }

    /// <summary>Widget znika pod kursorem i przepuszcza kliknięcia do okna pod spodem (Ctrl – pokaż).</summary>
    public bool WidgetHideOnHover { get; set; }
    public bool LowBatteryNotifications { get; set; } = true;
    public int LowBatteryThreshold { get; set; } = 15;
    public static readonly int[] LowThresholdOptions = [10, 15, 20, 25, 30];

    /// <summary>Powiadomienie, gdy urządzenie na ładowarce dojdzie do <see cref="ChargedTarget"/>.</summary>
    public bool ChargedNotifications { get; set; } = true;

    /// <summary>Sprawdzanie nowych wersji na GitHubie (jedyne połączenie z internetem).</summary>
    public bool CheckUpdates { get; set; } = true;
    public int ChargedTarget { get; set; } = 100;
    public static readonly int[] ChargedTargetOptions = [80, 90, 100];
    public bool FirstRunHintShown { get; set; }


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
            // Uszkodzony plik zostaje jako kopia – nic nie ginie bez śladu.
            try { File.Copy(FilePath, FilePath + ".broken", overwrite: true); } catch { }
        }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            // Zapis atomowy: najpierw plik tymczasowy, potem podmiana – wyłączenie prądu
            // w trakcie zapisu nie zostawi pustego / uciętego settings.json.
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Write($"Nie udało się zapisać ustawień: {ex.Message}");
        }
    }
}

/// <summary>Zapamiętane urządzenie: nazwa, rodzaj, ustawienia użytkownika, ostatni odczyt, historia rozładowania.</summary>
public sealed class KnownDevice
{
    /// <summary>Nazwa podana przez urządzenie.</summary>
    public string Name { get; set; } = "";
    /// <summary>Nazwa nadana przez użytkownika (null = oryginalna).</summary>
    public string? CustomName { get; set; }
    /// <summary>Pozycja na liście (menu, widget, pasek) – ustawiana „Przesuń wyżej / niżej”.</summary>
    public int Order { get; set; }
    /// <summary>Własny próg niskiej baterii (null = ogólny z ustawień).</summary>
    public int? LowThreshold { get; set; }
    /// <summary>
    /// Próbki od ostatniego ładowania: [minuty od 2020-01-01, procent] – zapisywane tylko przy zmianie poziomu.
    /// Służą do szacowania czasu pracy.
    /// </summary>
    public List<int[]> History { get; set; } = new();
    public Devices.DeviceKind Kind { get; set; }
    /// <summary>Ikona wybrana ręcznie (null = wykryta automatycznie).</summary>
    public Devices.DeviceKind? KindOverride { get; set; }
    public bool Hidden { get; set; }
    public int? LastPercent { get; set; }
    public DateTime? LastSeen { get; set; }
}

public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "WattWatch";

    private static string Command => $"\"{Environment.ProcessPath}\"";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string s && s.Equals(Command, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Jeśli autostart był włączony, ale plik .exe przeniesiono, wpis w rejestrze wskazywałby nieistniejący plik.
    /// Wywoływane przy starcie: wtedy (i tylko wtedy) poprawia ścieżkę na aktualną.
    /// </summary>
    public static void RepairPath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            // Migracja wpisu z poprzedniej nazwy aplikacji.
            const string oldName = "TrackerBaterii";
            if (key?.GetValue(oldName) is string)
            {
                key.DeleteValue(oldName, throwOnMissingValue: false);
                key.SetValue(ValueName, Command);
                Log.Write("Autostart: przeniesiono wpis ze starej nazwy");
            }
            // Tylko gdy stary plik już nie istnieje (faktycznie przeniesiony) – uruchomienie innej kopii
            // (np. nowej wersji z „Pobranych” na próbę) nie może przejąć autostartu.
            if (key?.GetValue(ValueName) is string s && !s.Equals(Command, StringComparison.OrdinalIgnoreCase)
                && !File.Exists(s.Trim().Trim('"')))
            {
                key.SetValue(ValueName, Command);
                Log.Write($"Autostart: plik przeniesiono – zaktualizowano ścieżkę ({s} → {Command})");
            }
        }
        catch (Exception ex)
        {
            Log.Write($"Autostart: {ex.Message}");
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
