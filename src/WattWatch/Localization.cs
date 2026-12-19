using System.Runtime.InteropServices;

namespace WattWatch;

public enum AppLanguage
{
    /// <summary>Język systemu Windows (polski dla polskiego Windows, w pozostałych przypadkach angielski).</summary>
    Auto,
    Polish,
    English,
}

/// <summary>
/// Teksty interfejsu po polsku i angielsku. Celowo prosto (bez plików .resx): jedna klasa,
/// każdy tekst w obu językach obok siebie, więc trudno zapomnieć o tłumaczeniu.
/// </summary>
public static class L
{
    public static bool En { get; private set; }

    public static void Set(AppLanguage lang) =>
        En = lang switch
        {
            AppLanguage.Polish => false,
            AppLanguage.English => true,
            _ => !SystemIsPolish(),
        };

    /// <summary>
    /// Język interfejsu Windows. Aplikacja działa z InvariantGlobalization (mniej RAM),
    /// więc CultureInfo nie zna języka systemu – pytamy Windows bezpośrednio.
    /// </summary>
    private static bool SystemIsPolish()
    {
        try { return (GetUserDefaultUILanguage() & 0x3FF) == 0x15; } // LANG_POLISH
        catch { return false; }
    }

    [DllImport("kernel32.dll")]
    private static extern ushort GetUserDefaultUILanguage();

    private static string T(string pl, string en) => En ? en : pl;

    // Ogólne
    public static string AppName => T("WattWatch", "WattWatch");
    public static string Mouse => T("Mysz", "Mouse");
    public static string Headset => T("Słuchawki", "Headset");
    public static string Keyboard => T("Klawiatura", "Keyboard");
    public static string Gamepad => T("Pad", "Controller");
    public static string Earbuds => T("Słuchawki douszne", "Earbuds");
    public static string KindName(global::WattWatch.Devices.DeviceKind k) => k switch
    {
        global::WattWatch.Devices.DeviceKind.Mouse => Mouse,
        global::WattWatch.Devices.DeviceKind.Keyboard => Keyboard,
        global::WattWatch.Devices.DeviceKind.Gamepad => Gamepad,
        global::WattWatch.Devices.DeviceKind.Earbuds => Earbuds,
        _ => Headset,
    };
    public static string XboxPad => T("Pad Xbox", "Xbox controller");
    public static string Approx => T("około", "about");
    /// <summary>Pad przez Bluetooth w trybie podstawowym – poziom dopiero, gdy Steam / gra przełączy go w tryb pełny.</summary>
    public static string LevelWithSteam => T("poziom przy Steam lub grze", "level while Steam or a game uses it");
    /// <summary>Urządzenie jest, ale poziomu nie da się odczytać (np. zajęte przez inną aplikację).</summary>
    public static string LevelUnavailable => T("poziom niedostępny", "level unavailable");

    // Stan urządzenia
    public static string Charging => T("ładowanie", "charging");
    public static string LowLevel => T("niski poziom", "low battery");
    public static string Off => T("wyłączone", "off");
    public static string NoReceiver => T("brak odbiornika", "no receiver");
    public static string OffLastSeen(string time) => T($"wyłączone, ostatnio {time}", $"off, last seen {time}");
    public static string StatusOffline(int? pct, string time) => pct is int p
        ? T($"wyłączone – ostatnio {p}% ({time})", $"off – last {p}% ({time})")
        : T("wyłączone lub uśpione", "off or asleep");
    public static string StatusNotFound(int? pct, string time) => pct is int p
        ? T($"odbiornik odłączony – ostatnio {p}% ({time})", $"receiver unplugged – last {p}% ({time})")
        : T("nie podłączono odbiornika", "receiver not connected");

    // Nagłówek i karty
    public static string Refreshing => T("odświeżanie…", "refreshing…");
    public static string ReadAt(DateTime t) => T($"odczyt {t:HH:mm}", $"updated {t:HH:mm}");
    public static string ClickToRefresh => T("Kliknij, aby odświeżyć", "Click to refresh");
    public static string On => T("włączone", "on");
    public static string OffSwitch => T("wyłączone", "off");

    // Menu
    public static string RefreshNow => T("Odśwież teraz", "Refresh now");
    public static string ShowWidget => T("Widget na pulpicie", "Desktop widget");
    public static string WidgetLook => T("Widget – wygląd i położenie", "Widget – look & position");
    public static string WidgetFull => T("Pełny – nazwy, stan i paski", "Full – names, status and bars");
    public static string WidgetMinimal => T("Minimalny – ikona i procent", "Minimal – icon and percent");
    public static string WidgetVertical => T("Pionowo – jedno pod drugim", "Vertical – stacked");
    public static string WidgetHorizontal => T("Poziomo – obok siebie", "Horizontal – side by side");
    public static string WidgetPercentBelow => T("Procent pod ikoną (minimalny)", "Percent below icon (minimal)");
    public static string WidgetSeparators => T("Linie między urządzeniami", "Lines between devices");
    public static string WidgetCustomize => T("Widget – ramka, tło i rozmiar", "Widget – frame, background & size");
    public static string WidgetFrameTitle => T("Ramka", "Frame");
    public static string FrameName(WidgetFrame f) => f switch
    {
        WidgetFrame.None => T("Bez ramki", "None"),
        WidgetFrame.Medium => T("Średnia", "Medium"),
        WidgetFrame.Thick => T("Gruba", "Thick"),
        _ => T("Cienka", "Thin"),
    };
    public static string WidgetFrameColorTitle => T("Kolor ramki", "Frame color");
    public static string FrameColorName(WidgetFrameColor c) => c switch
    {
        WidgetFrameColor.Neutral => T("Neutralny", "Neutral"),
        WidgetFrameColor.App => T("Kolor aplikacji", "App color"),
        WidgetFrameColor.Battery => T("Według najniższej baterii", "By lowest battery"),
        _ => ColorName(Enum.Parse<AccentColor>(c.ToString())),
    };
    public static string WidgetCornersTitle => T("Rogi", "Corners");
    public static string CornersName(WidgetCorners c) => c switch
    {
        WidgetCorners.Small => T("Lekko zaokrąglone", "Slightly rounded"),
        WidgetCorners.Square => T("Proste", "Square"),
        _ => T("Zaokrąglone", "Rounded"),
    };
    public static string WidgetBackgroundTitle => T("Tło", "Background");
    public static string BackgroundName(WidgetBackground b) => b switch
    {
        WidgetBackground.Light => T("Jasne", "Light"),
        WidgetBackground.Dark => T("Ciemne", "Dark"),
        WidgetBackground.Black => T("Czarne", "Black"),
        WidgetBackground.Tint => T("W kolorze aplikacji", "Tinted with app color"),
        WidgetBackground.Glass => T("Przyciemniona szyba", "Smoked glass"),
        WidgetBackground.None => T("Brak – same ikony i tekst", "None – icons and text only"),
        _ => T("Jak w Windows", "Same as Windows"),
    };
    public static string WidgetSizeTitle => T("Rozmiar (Ctrl + kółko myszy)", "Size (Ctrl + mouse wheel)");
    public static string WidgetShowStatus => T("Pokazuj stan pod nazwą", "Show status under the name");
    public static string WidgetShowBars => T("Pokazuj paski poziomu", "Show level bars");
    public static string WidgetResetLook => T("Przywróć domyślny wygląd", "Reset look");
    public static string Transparency(int t) => t == 0
        ? T("Bez przezroczystości", "No transparency")
        : T($"Przezroczystość {t}%", $"Transparency {t}%");
    public static string AlwaysOnTop => T("Zawsze na wierzchu", "Always on top");
    public static string LockPosition => T("Zablokuj położenie", "Lock position");
    public static string HideOnHover => T("Chowaj po najechaniu (Ctrl – pokaż)", "Hide on hover (hold Ctrl to show)");
    public static string ResetPosition => T("Przenieś na główny ekran (domyślne miejsce)", "Move to main screen (default spot)");
    public static string TrayIcons => T("Ikony na pasku zadań", "Taskbar icons");
    public static string AppColor => T("Kolor aplikacji", "App color");
    public static string ColorName(AccentColor c) => c switch
    {
        AccentColor.Red => T("Czerwony", "Red"),
        AccentColor.Orange => T("Pomarańczowy", "Orange"),
        AccentColor.Yellow => T("Żółty", "Yellow"),
        AccentColor.Blue => T("Niebieski", "Blue"),
        AccentColor.Indigo => T("Indygo", "Indigo"),
        AccentColor.Violet => T("Fioletowy", "Violet"),
        AccentColor.White => T("Biały", "White"),
        _ => T("Zielony", "Green"),
    };
    public static string Devices => T("Urządzenia", "Devices");
    public static string HideOffline => T("Ukrywaj wyłączone urządzenia", "Hide devices that are off");
    public static string ForgetOffline => T("Zapomnij niepodłączone urządzenia", "Forget disconnected devices");
    public static string NoDevicesYet => T("Nie wykryto jeszcze żadnego urządzenia", "No devices detected yet");
    public static string NoActiveDevices => T("Brak włączonych urządzeń", "No devices switched on");
    public static string SupportedHint => T("Logitech, Razer, pady Xbox, Bluetooth", "Logitech, Razer, Xbox controllers, Bluetooth");
    public static string StylePercent => T("Procent", "Percentage");
    public static string StyleSymbol => T("Ikona wypełniona jak bateria", "Icon filled like a battery");
    public static string TrayModeSingle => T("Jedna ikona WattWatch (najniższy poziom)", "One WattWatch icon (lowest level)");
    public static string TrayModePerDevice => T("Osobna ikona dla każdego urządzenia", "Separate icon for each device");
    public static string TrayModeLogo => T("Tylko logo aplikacji", "App logo only");
    public static string ShowDevice => T("Pokazuj", "Show");
    public static string IconAuto(string detected) => T($"Ikona automatycznie ({detected})", $"Icon: automatic ({detected})");
    public static string IconOf(string kind) => T($"Ikona: {kind}", $"Icon: {kind}");
    public static string ShowMouseIcon => T("Pokaż ikonę myszy", "Show mouse icon");
    public static string ShowHeadsetIcon => T("Pokaż ikonę słuchawek", "Show headset icon");
    public static string PinIcons => T("Przypnij ikony obok zegara…", "Pin icons next to the clock…");
    public static string RefreshEvery(string interval) => T($"Odświeżaj co: {interval}", $"Refresh every: {interval}");
    public static string LowBatteryNotifications => T("Powiadomienia o niskiej baterii", "Low battery notifications");
    public static string StartWithWindows => T("Uruchamiaj razem z Windows", "Start with Windows");
    public static string Language => T("Język / Language", "Language / Język");
    public static string LanguageAuto => T("Jak w systemie", "Same as Windows");
    public static string OpenDataFolder => T("Folder z ustawieniami i logami", "Settings & logs folder");
    public static string Exit => T("Zamknij WattWatch", "Exit WattWatch");

    public static string Interval(int secs) => secs switch
    {
        < 60 => T($"{secs} sekund", $"{secs} seconds"),
        60 => T("1 minuta", "1 minute"),
        3600 => T("1 godzina", "1 hour"),
        _ when secs % 60 == 0 => En ? $"{secs / 60} minutes" : $"{secs / 60} {PolishMinutes(secs / 60)}",
        _ => $"{secs} s",
    };

    private static string PolishMinutes(int n) =>
        n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14 ? "minuty" : "minut";

    // Powiadomienia
    public static string FirstRunTitle => T("WattWatch działa", "WattWatch is running");
    public static string FirstRunBody => T(
        "Nie widzisz procentów obok zegara? Windows chowa nowe ikony pod strzałką ^. " +
        "Kliknij ikonę → „Ikony na pasku zadań” → „Przypnij ikony obok zegara”.",
        "Can't see the percentages next to the clock? Windows hides new icons under the ^ arrow. " +
        "Click the icon → “Taskbar icons” → “Pin icons next to the clock”.");
    // Szacowany czas pracy
    public static string Remaining(TimeSpan t)
    {
        double h = t.TotalHours;
        if (h < 1) return T("mniej niż godzina", "less than an hour");
        if (h < 36)
        {
            int hh = (int)Math.Round(h);
            return En ? $"about {hh} h left" : $"ok. {hh} godz.";
        }
        int d = (int)Math.Round(h / 24);
        return En ? $"about {d} days left" : $"ok. {d} {(d == 1 ? "dzień" : "dni")}";
    }

    // Aktualizacje
    public static string Animations => T("Płynne animacje", "Smooth animations");
    public static string CheckUpdates => T("Sprawdzaj aktualizacje", "Check for updates");
    public static string UpdateAvailable(string v) => T($"Zaktualizuj do wersji {v}", $"Update to version {v}");
    public static string UpdateDownloading(int p) => T($"Pobieranie aktualizacji… {p}%", $"Downloading update… {p}%");
    public static string UpdateInstalling => T("Instalowanie aktualizacji…", "Installing update…");
    public static string UpdateFailed => T("Nie udało się – kliknij, aby ponowić", "Update failed – click to retry");

    // Powiadomienia
    public static string Notifications => T("Powiadomienia", "Notifications");
    public static string NotifyLow => T("Niski poziom baterii", "Low battery");
    public static string LowAt(int p) => T($"Powiadom przy {p}%", $"Notify at {p}%");
    public static string NotifyCharged => T("Naładowano (na ładowarce)", "Charged (on the charger)");
    public static string ChargedAt(int p) => T($"Powiadom przy {p}%", $"Notify at {p}%");
    public static string ChargedTitle => T("Naładowano", "Charged");
    public static string ChargedBody(string name, int p) => T($"{name}: {p}% – można odłączyć ładowarkę.", $"{name}: {p}% – you can unplug the charger.");

    // Urządzenie – podmenu
    public static string Rename => T("Zmień nazwę…", "Rename…");
    public static string RenameTitle => T("Nazwa urządzenia", "Device name");
    public static string RenameHint(string original) => T($"Puste pole = oryginalna nazwa ({original})", $"Leave empty for the original name ({original})");
    public static string Ok => T("Zapisz", "Save");
    public static string Cancel => T("Anuluj", "Cancel");
    public static string MoveUp => T("Przesuń wyżej", "Move up");
    public static string MoveDown => T("Przesuń niżej", "Move down");
    public static string LowDefault(int p) => T($"Niski poziom: jak ogólnie ({p}%)", $"Low battery: default ({p}%)");
    public static string LowCustom(int p) => T($"Niski poziom: {p}%", $"Low battery: {p}%");

    // Zgłaszanie urządzeń
    public static string ReportDevices => T("Moje urządzenie nie działa – skopiuj informacje…", "My device isn't supported – copy info…");
    public static string ReportCopiedTitle => T("Skopiowano do schowka", "Copied to clipboard");
    public static string ReportCopiedBody => T("Wklej to w zgłoszeniu na GitHubie (strona właśnie się otwiera). Bez numerów seryjnych i adresów.",
        "Paste it into the GitHub issue (the page is opening). No serial numbers or addresses included.");

    public static string LowBatteryTitle => T("Niski poziom baterii", "Low battery");
    public static string LowBatteryBody(string name, int p) => T($"{name}: {p}% – czas podładować.", $"{name}: {p}% – time to charge.");
}
