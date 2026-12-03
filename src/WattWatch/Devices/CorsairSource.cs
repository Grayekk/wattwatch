using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// Corsair bez iCUE – dwie rodziny protokołów:
/// <list type="bullet">
/// <item><b>Slipstream / „bragi”</b> (Dark Core RGB Pro SE, M65 RGB Ultra Wireless, M75 Wireless,
///   K65 PLUS Wireless, Virtuoso RGB Wireless SE / XT): kolekcja FF42:0001, ramka
///   <c>&lt;rid&gt; &lt;trasa&gt; 02 &lt;właściwość&gt;</c> – trasa 0x08 = odbiornik / kabel, 0x09 = urządzenie za odbiornikiem;
///   właściwość 0x0F = poziom w dziesiątych procenta, 0x10 = ładowanie (1 ładuje, 2 bateria, 3 pełna).
///   Odpowiedź: <c>&lt;trasa-8&gt; 02 00 &lt;wartość LE&gt;</c> (Virtuoso: z raportem 01 na początku).</item>
/// <item><b>Void / HS70</b> (starsze bezprzewodowe): kolekcja FFC5:0001, raport C9 64 → <c>64 00 &lt;poziom|mikrofon&gt; B1 &lt;stan&gt;</c>,
///   stan 0 = brak słuchawek, 1/2 = bateria, 4/5 = ładowanie; bit 7 poziomu to podniesiony mikrofon.</item>
/// </list>
/// Odpowiedź musi pasować w każdym polu, a poziom z bragi jest przyjmowany dopiero po dwóch zgodnych
/// odczytach – iCUE / SignalRGB na tym samym kanale nie mogą podsunąć cudzej wartości.
/// Źródła: ckb-next (bragi_proto.h), OpenLinkHub (slipstream), Sapd/HeadsetControl (corsair_void_rich,
/// corsair_virtuoso_xt), HaloBattery (providers/corsair.py, potwierdzenia na sprzęcie).
/// </summary>
public sealed class CorsairSource : IDeviceSource
{
    private const ushort Vid = 0x1B1C;
    private const byte CmdGet = 0x02, PropBattery = 0x0F, PropCharge = 0x10, PropHeartbeat = 0x12, PropFirmware = 0x13;
    private const byte RouteReceiver = 0x08, RouteDevice = 0x09;

    /// <summary>pid → (nazwa, klucz wspólny dla odbiornika i kabla, rodzaj, kolejność tras).</summary>
    private static readonly Dictionary<ushort, (string Name, string Key, DeviceKind Kind, byte[] Routes)> Bragi = new()
    {
        [0x1B7F] = ("Corsair Dark Core RGB Pro SE", "1b7f", DeviceKind.Mouse, [RouteDevice]),
        [0x1BB5] = ("Corsair M65 RGB Ultra Wireless", "m65", DeviceKind.Mouse, [RouteReceiver]),   // na kablu
        [0x1BA6] = ("Corsair M65 RGB Ultra Wireless", "m65", DeviceKind.Mouse, [RouteDevice]),
        [0x1BDC] = ("Corsair M75 Wireless", "1bdc", DeviceKind.Mouse, [RouteDevice]),
        [0x2B07] = ("Corsair K65 PLUS Wireless", "2b07", DeviceKind.Keyboard, [RouteDevice]),
        [0x0A40] = ("Corsair Virtuoso RGB Wireless SE", "virtuoso-se", DeviceKind.Headset, [RouteDevice]),
        [0x0A3E] = ("Corsair Virtuoso RGB Wireless SE", "virtuoso-se", DeviceKind.Headset, [RouteDevice, RouteReceiver]),
        [0x0A3D] = ("Corsair Virtuoso RGB Wireless SE", "virtuoso-se", DeviceKind.Headset, [RouteReceiver, RouteDevice]),
        [0x0A64] = ("Corsair Virtuoso RGB Wireless XT", "virtuoso-xt", DeviceKind.Headset, [RouteDevice, RouteReceiver]),
        [0x0A62] = ("Corsair Virtuoso RGB Wireless XT", "virtuoso-xt", DeviceKind.Headset, [RouteReceiver, RouteDevice]),
    };

    /// <summary>Odbiorniki Virtuoso przyjmują tylko ramkę z raportem 02 (Windows odrzuca formę z zerem).</summary>
    private static readonly HashSet<ushort> Report2 = [0x0A40, 0x0A3E, 0x0A3D, 0x0A64, 0x0A62];

    /// <summary>Void / HS70 (HeadsetControl: corsair_void_rich). Część to wersje przewodowe – te pomijamy.</summary>
    private static readonly Dictionary<ushort, string> Void = new()
    {
        [0x1B27] = "Corsair Void Wireless", [0x1B2A] = "Corsair Void Pro Wireless", [0x1B23] = "Corsair Void",
        [0x1B29] = "Corsair Void", [0x0A14] = "Corsair Void Pro Wireless", [0x0A16] = "Corsair Void Pro",
        [0x0A17] = "Corsair Void Pro", [0x0A1A] = "Corsair Void Pro Wireless", [0x0A1D] = "Corsair Void Pro",
        [0x0A2B] = "Corsair Void Pro", [0x0A38] = "Corsair HS70 Wireless", [0x0A4F] = "Corsair HS70 Pro Wireless",
        [0x0A51] = "Corsair Void Elite Wireless", [0x0A52] = "Corsair Void Elite", [0x0A55] = "Corsair Void Elite Wireless",
        [0x0A56] = "Corsair Void Elite", [0x0A75] = "Corsair Void Elite Wireless",
    };

    /// <summary>Urządzenia, które choć raz podały poziom – tylko one po wyłączeniu zostają jako „wyłączone”.</summary>
    private readonly HashSet<string> _seenOnline = new();

    public IReadOnlyList<DeviceReport> Poll()
    {
        var reports = new List<DeviceReport>();
        var all = HidDevice.Enumerate(Vid);

        // bragi: kabel przed odbiornikiem (kabel daje też ładowanie); jeden wpis na klucz
        foreach (var group in all.Where(d => Bragi.ContainsKey(d.ProductId) && d.UsagePage == 0xFF42 && d.Usage == 0x0001)
                     .GroupBy(d => d.ProductId)
                     .OrderBy(g => Bragi[g.Key].Routes[0] == RouteReceiver ? 0 : 1))
        {
            var (name, key, kind, routes) = Bragi[group.Key];
            string id = $"corsair:{key}";
            if (reports.Any(r => r.Id == id && r.Reading.State == DeviceState.Online))
                continue;
            BatteryReading reading;
            try
            {
                reading = ReadBragi(group.OrderBy(d => d.InterfaceNumber).First(), group.Key, routes, name);
            }
            catch (Exception ex)
            {
                Log.Write($"Corsair {group.Key:X4}: {ex.Message}");
                reading = BatteryReading.Offline(name);
            }
            reports.RemoveAll(r => r.Id == id);
            reports.Add(new DeviceReport(id, name, kind, reading));
        }

        foreach (var group in all.Where(d => Void.ContainsKey(d.ProductId) && d.UsagePage == 0xFFC5 && d.Usage == 0x0001)
                     .GroupBy(d => d.ProductId))
        {
            string name = Void[group.Key], id = $"corsair:{group.Key:X4}";
            (int, bool)? v = null;
            try
            {
                using var dev = HidDevice.Open(group.First());
                v = Ask(dev, [0xC9, 0x64], ParseVoid);
            }
            catch (Exception ex)
            {
                Log.Write($"Corsair {group.Key:X4}: {ex.Message}");
            }
            if (v is (int lvl, bool ch))
            {
                _seenOnline.Add(id);
                reports.Add(new DeviceReport(id, name, DeviceKind.Headset, new BatteryReading(DeviceState.Online, lvl, ch, name)));
            }
            else if (_seenOnline.Contains(id))
            {
                reports.Add(new DeviceReport(id, name, DeviceKind.Headset, BatteryReading.Offline(name)));
            }
        }
        return reports;
    }

    private BatteryReading ReadBragi(HidDeviceInfo info, ushort pid, byte[] routes, string name)
    {
        using var dev = HidDevice.Open(info);
        bool report2 = Report2.Contains(pid);
        if (pid == 0x0A40)
        {
            // sesja zmierzona na tym odbiorniku: firmware, puls odbiornika, puls słuchawek
            foreach (var (prop, route) in new[] { (PropFirmware, RouteReceiver), (PropHeartbeat, RouteReceiver), (PropHeartbeat, RouteDevice) })
            {
                WriteBragi(dev, report2, route, prop);
                for (int i = 0; i < 4 && dev.Read(150) is not null; i++) { }
            }
        }
        foreach (byte route in routes)
        {
            // dwa zgodne odczyty – inaczej to mogła być odpowiedź na pytanie innej aplikacji
            int? first = AskBragi(dev, report2, route, PropBattery);
            if (first is not int a || a is 0 or > 1000)
                continue;
            int? second = AskBragi(dev, report2, route, PropBattery);
            if (second != a)
                second = AskBragi(dev, report2, route, PropBattery);
            if (second != a)
                continue;
            int? charge = AskBragi(dev, report2, route, PropCharge);
            _seenOnline.Add($"corsair:{pid:X4}");
            return new BatteryReading(DeviceState.Online, Math.Min(a / 10, 100), charge is 1 or 3, name);
        }
        return BatteryReading.Offline(name); // uśpione / wyłączone – odbiornik nie ma czego zapytać
    }

    private static bool WriteBragi(HidDevice dev, bool report2, byte route, byte prop)
    {
        if (report2)
            return dev.Write([0x02, route, CmdGet, prop]);
        // ramka z raportem 0; gdy Windows ją odrzuci – forma bez zera (HaloBattery #56)
        return dev.Write([0x00, route, CmdGet, prop]) || dev.Write([route, CmdGet, prop]);
    }

    private static int? AskBragi(HidDevice dev, bool report2, byte route, byte prop)
    {
        dev.Drain();
        if (!WriteBragi(dev, report2, route, prop))
            return null;
        int child = route - RouteReceiver;
        var deadline = Environment.TickCount64 + 600;
        while (Environment.TickCount64 < deadline)
        {
            if (dev.Read(150) is not { } raw)
                continue;
            if (ParseBragi(HidDevice.Unprefixed(raw), child) is { } v)
                return v;
        }
        return null;
    }

    /// <summary>Odpowiedź bragi: <c>&lt;trasa-8&gt; 02 00 &lt;wartość LE&gt;</c>, Virtuoso z raportem 01 na początku.</summary>
    internal static int? ParseBragi(byte[] r, int child)
    {
        if (r.Length >= 5 && r[0] == child && r[1] == CmdGet && r[2] == 0x00)
            return r[3] | r[4] << 8;
        if (r.Length >= 6 && r[0] == 0x01 && r[1] == child && r[2] == CmdGet && r[3] == 0x00)
            return r[4] | r[5] << 8;
        return null;
    }

    private static T? Ask<T>(HidDevice dev, byte[] request, Func<byte[], T?> parse) where T : struct
    {
        dev.Drain();
        if (!dev.Write(request))
            return null;
        var deadline = Environment.TickCount64 + 1000;
        while (Environment.TickCount64 < deadline)
        {
            if (dev.Read(150) is { } raw && parse(HidDevice.Unprefixed(raw)) is { } v)
                return v;
        }
        return null;
    }

    /// <summary>64 00 &lt;poziom | 0x80 mikrofon&gt; B1 &lt;stan&gt;: 0 brak słuchawek, 1/2 bateria, 4/5 ładowanie.</summary>
    internal static (int, bool)? ParseVoid(byte[] r)
    {
        if (r.Length < 5 || r[0] != 0x64 || r[3] != 0xB1 || r[4] is not (1 or 2 or 4 or 5))
            return null;
        int level = r[2] & 0x7F;
        return level <= 100 ? (level, r[4] is 4 or 5) : null;
    }

    public void Dispose() { }
}
