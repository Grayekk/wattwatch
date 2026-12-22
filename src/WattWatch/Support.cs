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

/// <summary>Kolor aplikacji (akcent): przełączniki, paski, ikona na pasku, widget, baner.</summary>
public enum AccentColor { Green, Red, Orange, Yellow, Blue, Indigo, Violet, White }

public enum WidgetStyle
{
    /// <summary>Nazwy, stan słownie i paski.</summary>
    Full,
    /// <summary>Tylko sylwetka urządzenia i procent.</summary>
    Minimal,
}

public enum WidgetOrientation
{
    /// <summary>Urządzenia jedno pod drugim.</summary>
    Vertical,
    /// <summary>Urządzenia obok siebie.</summary>
    Horizontal,
}

/// <summary>Grubość ramki widgetu.</summary>
public enum WidgetFrame { None, Thin, Medium, Thick }

/// <summary>Kolor ramki: neutralny, kolor aplikacji, poziom najsłabszej baterii albo stały (nazwy jak w <see cref="AccentColor"/>).</summary>
public enum WidgetFrameColor { Neutral, App, Battery, Green, Red, Orange, Yellow, Blue, Indigo, Violet, White }

public enum WidgetCorners { Round, Small, Square }

/// <summary>Tło widgetu: jak motyw Windows, jasne, ciemne, czarne (OLED), zabarwione kolorem aplikacji,
/// półprzezroczyste („szyba”) albo żadne – same ikony i tekst.</summary>
public enum WidgetBackground { System, Light, Dark, Black, Tint, Glass, None }

public sealed class Settings
{
    public static readonly int[] PollOptions = [30, 60, 120, 300, 900, 1800, 2700, 3600];
    public static readonly int[] TransparencyOptions = [0, 10, 20, 30, 40, 50];

    public AppLanguage Language { get; set; } = AppLanguage.Auto;

    public int PollSeconds { get; set; } = 60;
    public TrayIconStyle IconStyle { get; set; } = TrayIconStyle.Percent;
    /// <summary>Domyślnie samo logo aplikacji – poziomy w dymku, menu i widgecie.</summary>
    public TrayMode TrayMode { get; set; } = TrayMode.LogoOnly;
    public AccentColor Accent { get; set; } = AccentColor.Green;
    /// <summary>Wyłączone / niepodłączone urządzenia znikają z paska i widgetu.</summary>
    public bool HideOffline { get; set; } = true;

    /// <summary>Wszystkie kiedykolwiek wykryte urządzenia (klucz = stały identyfikator).</summary>
    public Dictionary<string, KnownDevice> Devices { get; set; } = new();
    public bool ShowWidget { get; set; }
    public bool WidgetTopMost { get; set; } = true;
    public WidgetStyle WidgetStyle { get; set; } = WidgetStyle.Full;

    /// <summary>Układ zapamiętany osobno dla każdego stylu (pełny domyślnie pionowo, minimalny poziomo).</summary>
    public WidgetOrientation WidgetFullOrientation { get; set; } = WidgetOrientation.Vertical;
    public WidgetOrientation WidgetMinimalOrientation { get; set; } = WidgetOrientation.Horizontal;

    /// <summary>Układ bieżącego stylu widgetu.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public WidgetOrientation WidgetOrientation
    {
        get => WidgetStyle == WidgetStyle.Minimal ? WidgetMinimalOrientation : WidgetFullOrientation;
        set
        {
            if (WidgetStyle == WidgetStyle.Minimal)
                WidgetMinimalOrientation = value;
            else
                WidgetFullOrientation = value;
        }
    }

    public WidgetFrame WidgetFrame { get; set; } = WidgetFrame.Thin;
    public WidgetFrameColor WidgetFrameColor { get; set; } = WidgetFrameColor.Neutral;
    public WidgetCorners WidgetCorners { get; set; } = WidgetCorners.Round;
    public WidgetBackground WidgetBackground { get; set; } = WidgetBackground.System;

    /// <summary>Rozmiar widgetu w procentach.</summary>
    public int WidgetScale { get; set; } = 100;
    public static readonly int[] WidgetScaleOptions = [60, 70, 80, 90, 100, 110, 125, 150, 175, 200];

    /// <summary>Tryb pełny: wiersz ze stanem („Mysz · ok. 3 dni”) i pasek poziomu.</summary>
    public bool WidgetShowStatus { get; set; } = true;
    public bool WidgetShowBars { get; set; } = true;

    /// <summary>Tryb minimalny: procent pod ikoną zamiast obok niej.</summary>
    public bool WidgetPercentBelow { get; set; }

    /// <summary>Cienkie linie między urządzeniami.</summary>
    public bool WidgetSeparators { get; set; }

    /// <summary>Domyślna ramka, rogi, tło, rozmiar i zawartość widgetu (bez stylu, układu, w tym procentu pod ikoną, i położenia).</summary>
    public void ResetWidgetLook()
    {
        var d = new Settings();
        WidgetFrame = d.WidgetFrame;
        WidgetFrameColor = d.WidgetFrameColor;
        WidgetCorners = d.WidgetCorners;
        WidgetBackground = d.WidgetBackground;
        WidgetScale = d.WidgetScale;
        WidgetShowStatus = d.WidgetShowStatus;
        WidgetShowBars = d.WidgetShowBars;
        WidgetSeparators = d.WidgetSeparators;
    }

    /// <summary>Przezroczystość widgetu w procentach (0 = nieprzezroczysty).</summary>
    public int WidgetTransparency { get; set; }

    /// <summary>Ostatnie położenie widgetu ustawione przez użytkownika (współrzędne pulpitu wirtualnego).</summary>
    public int? WidgetX { get; set; }
    public int? WidgetY { get; set; }

    /// <summary>Monitor, do którego należy to położenie (null = ustawienia sprzed wersji 1.12.1).</summary>
    public UI.WidgetMonitor? WidgetMonitor { get; set; }

    /// <summary>Zablokowane położenie – widgetu nie da się przeciągnąć.</summary>
    public bool WidgetLocked { get; set; }

    /// <summary>Widget znika pod kursorem i przepuszcza kliknięcia do okna pod spodem (Ctrl – pokaż).</summary>
    public bool WidgetHideOnHover { get; set; }
    public bool LowBatteryNotifications { get; set; } = true;
    public int LowBatteryThreshold { get; set; } = 15;
    public static readonly int[] LowThresholdOptions = [10, 15, 20, 25, 30];

    /// <summary>Powiadomienie, gdy urządzenie na ładowarce dojdzie do <see cref="ChargedTarget"/>.</summary>
    public bool ChargedNotifications { get; set; } = true;

    /// <summary>Płynne animacje – niezależnie od „Efektów animacji” w Windows.</summary>
    public bool Animations { get; set; } = true;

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
                s.WidgetScale = Math.Clamp(s.WidgetScale, WidgetScaleOptions[0], WidgetScaleOptions[^1]);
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

    /// <summary>Wybrany kolor aplikacji (ustawiany przez TrayApp z ustawień).</summary>
    public static AccentColor Accent { get; set; } = AccentColor.Green;

    /// <summary>(na ciemnym tle, na jasnym tle, tekst na jasnym tle) – odcienie dobrane pod kontrast.</summary>
    private static (Color Dark, Color Light, Color LightText) Shades(AccentColor a) => a switch
    {
        AccentColor.Red => (C(0xFF5F5F), C(0xD13438), C(0xA4262C)),
        AccentColor.Orange => (C(0xFF9F43), C(0xE06C00), C(0xA84D00)),
        AccentColor.Yellow => (C(0xFFD43B), C(0xE5B300), C(0x7A5C00)),
        AccentColor.Blue => (C(0x4CB3FF), C(0x0078D4), C(0x005A9E)),
        AccentColor.Indigo => (C(0x8C8CFF), C(0x5B5FC7), C(0x3F42A8)),
        AccentColor.Violet => (C(0xC77DFF), C(0x8E44D0), C(0x6B2FA0)),
        AccentColor.White => (C(0xF2F2F2), C(0x6E6E6E), C(0x4A4A4A)), // na jasnym motywie – grafit
        _ => (C(0x3DD68C), C(0x12A150), C(0x0E6E37)),
    };

    private static Color C(int rgb) => Color.FromArgb(0xFF, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);

    /// <summary>Kolor akcentu do wypełnień (paski, przełączniki) na ciemnym / jasnym tle.</summary>
    public static Color AccentFor(bool lightBackground, AccentColor? a = null) =>
        lightBackground ? Shades(a ?? Accent).Light : Shades(a ?? Accent).Dark;

    /// <summary>Kolor akcentu do tekstu (czytelny na danym tle).</summary>
    public static Color AccentTextFor(bool lightBackground) =>
        lightBackground ? Shades(Accent).LightText : Shades(Accent).Dark;

    /// <summary>Czytelny kolor tekstu / gałki NA kolorze akcentu (ciemny na jasnych, biały na ciemnych).</summary>
    public static Color InkOn(Color c) =>
        0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B > 150 ? Color.FromArgb(0x14, 0x14, 0x14) : Color.White;

    /// <summary>Kolor poziomu: akcent, a nisko ostrzegawczy pomarańczowy / czerwony (te mają znaczenie, nie zmieniają się).</summary>
    public static Color LevelColor(int percent, bool charging, bool lightBackground = false) =>
        charging ? AccentFor(lightBackground)
        : percent <= 15 ? Color.FromArgb(0xFF, 0x4D, 0x4F)
        : percent <= 35 ? Color.FromArgb(0xFF, 0xB0, 0x20)
        : AccentFor(lightBackground);
}
