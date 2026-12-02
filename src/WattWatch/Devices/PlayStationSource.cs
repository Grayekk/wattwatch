using System.Security.Cryptography;
using System.Text;
using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// Pady PlayStation: DualShock 4 (PS4), DualSense i DualSense Edge (PS5) – przez USB i Bluetooth.
/// Windows nie zna ich baterii (to nie XInput), więc poziom jest czytany z raportu wejściowego pada,
/// tak jak robi to sterownik Linuksa (hid-playstation.c), SDL i DS4Windows.
/// <code>
/// USB:        DualShock 4 raport 0x01, bajt 30   DualSense raport 0x01, bajt 53
/// Bluetooth:  DualShock 4 raport 0x11, bajt 32   DualSense raport 0x31, bajt 54
/// DualShock 4: młodsze 4 bity = poziom 0..10 (11 = pełny na kablu), bit 4 = kabel / ładowanie
/// DualSense:   młodsze 4 bity = poziom 0..10, starsze = stan (0 bateria, 1 ładuje, 2 naładowany)
/// </code>
/// Przez Bluetooth pad startuje w trybie podstawowym (krótki raport 0x01, bez baterii). Tryb pełny włącza
/// odczyt raportu feature, ale wtedy gry przez DirectInput przestają widzieć pada aż do jego wyłączenia –
/// dlatego WattWatch nigdy go nie przełącza, tylko słucha: gdy Steam albo gra już to zrobiły, poziom jest;
/// inaczej pad jest widoczny z uwagą „poziom przy Steam lub grze”.
/// Źródła: Linux hid-playstation.c, SDL (SDL_hidapi_ps4.c / ps5.c), HaloBattery (providers/playstation.py).
/// </summary>
public sealed class PlayStationSource : IDeviceSource
{
    private const ushort SonyVid = 0x054C;
    private const int Window = 1500;   // ms na raport z baterią (pady wysyłają je setki razy na sekundę)

    private static readonly Dictionary<ushort, (string Name, bool DualSense)> Models = new()
    {
        [0x05C4] = ("DualShock 4", false),       // 2013
        [0x09CC] = ("DualShock 4", false),       // 2016
        [0x0CE6] = ("DualSense", true),
        [0x0DF2] = ("DualSense Edge", true),
    };

    public IReadOnlyList<DeviceReport> Poll()
    {
        var reports = new List<DeviceReport>();
        var seen = new HashSet<string>();
        foreach (var pad in HidDevice.Enumerate(SonyVid)
                     .Where(d => Models.ContainsKey(d.ProductId) && d.UsagePage == 0x01 && d.Usage is 0x04 or 0x05)
                     .GroupBy(d => (d.ProductId, d.IsBluetooth, d.Instance)))
        {
            var info = pad.First();
            var (name, dualSense) = Models[info.ProductId];
            string id = $"ps:{info.ProductId:X4}:{Identity(info, dualSense)}";
            if (!seen.Add(id))
                continue;
            BatteryReading reading;
            try
            {
                reading = Read(info, dualSense, name);
            }
            catch (Exception ex)
            {
                // np. pad ukryty przez HidHide / DS4Windows – widać go, ale poziomu nie
                Log.Write($"PlayStation {name}: {ex.Message}");
                reading = new BatteryReading(DeviceState.Online, Name: name, Note: L.LevelUnavailable);
            }
            reports.Add(new DeviceReport(id, name, DeviceKind.Gamepad, reading));
        }
        return reports;
    }

    private static BatteryReading Read(HidDeviceInfo info, bool dualSense, string name)
    {
        bool bt = info.IsBluetooth;
        byte rid = (dualSense, bt) switch { (true, true) => 0x31, (false, true) => 0x11, _ => 0x01 };
        int at = (dualSense, bt) switch { (true, true) => 54, (true, false) => 53, (false, true) => 32, _ => 30 };

        using var dev = HidDevice.Open(info);
        var deadline = Environment.TickCount64 + Window;
        int faults = 0;
        while (Environment.TickCount64 < deadline)
        {
            var r = dev.Read(200);
            if (r is null)
                continue;
            if (r[0] != rid || r.Length <= at)
            {
                if (bt && r[0] == 0x01)
                    // tryb podstawowy – nie przełączamy (patrz opis klasy)
                    return new BatteryReading(DeviceState.Online, Name: name, Note: L.LevelWithSteam);
                continue;
            }
            // Przez USB raport 0x01 ma zawsze pełną długość; przez Bluetooth Windows dopełnia zerami
            // krótki raport 0x01 – dlatego tam liczy się tylko 0x11 / 0x31.
            if ((dualSense ? ParseDualSense(r[at]) : ParseDualShock4(r[at])) is { } v)
                return new BatteryReading(DeviceState.Online, v.Level, v.Charging, name);
            if (++faults >= 8)
                break; // pad zgłasza błąd baterii (temperatura / napięcie) – to nie jest poziom
        }
        return new BatteryReading(DeviceState.Online, Name: name, Note: L.LevelUnavailable);
    }

    /// <summary>DualShock 4: 0..10 = poziom co 10%, bit 4 = kabel; 11 z kablem = naładowany. Reszta to błędy.</summary>
    internal static (int Level, bool Charging)? ParseDualShock4(byte b)
    {
        int raw = b & 0x0F;
        bool cable = (b & 0x10) != 0;
        if (raw <= 10)
            return (Math.Min(raw * 10 + (raw < 10 ? 5 : 0), 100), cable);
        return cable && raw == 11 ? (100, true) : null;
    }

    /// <summary>DualSense: stan 0 / 1 z poziomem 0..10, stan 2 = naładowany; 0xA / 0xB / 0xF to błędy.</summary>
    internal static (int Level, bool Charging)? ParseDualSense(byte b)
    {
        int raw = b & 0x0F, state = b >> 4;
        if (state == 2)
            return (100, true);
        if (state > 1 || raw > 10)
            return null;
        return (Math.Min(raw * 10 + (raw < 10 ? 5 : 0), 100), state == 1);
    }

    /// <summary>
    /// Stały identyfikator pada: skrót adresu Bluetooth (przez BT – numer seryjny, przez USB – raport
    /// feature z adresem: DS4 0x12, DualSense 0x09; nieszkodliwy przez USB). Dzięki temu ten sam pad
    /// na kablu i przez Bluetooth to jedna pozycja. Bez adresu – instancja urządzenia (port USB).
    /// Sam adres nigdzie nie jest zapisywany, tylko jego skrót.
    /// </summary>
    private static string Identity(HidDeviceInfo info, bool dualSense)
    {
        string? mac = null;
        try
        {
            if (info.IsBluetooth)
            {
                mac = NormalizeMac(HidDevice.GetSerialString(info.Path));
            }
            else
            {
                using var dev = HidDevice.OpenForFeatures(info);
                var buf = new byte[Math.Max(dualSense ? 20 : 16, info.FeatureReportLength)];
                buf[0] = dualSense ? (byte)0x09 : (byte)0x12;
                if (dev.GetFeature(buf) && buf[0] == (dualSense ? 0x09 : 0x12))
                    mac = NormalizeMac(Convert.ToHexString(buf.AsSpan(1, 6).ToArray().Reverse().ToArray()));
            }
        }
        catch
        {
            // bez adresu – zostaje instancja
        }
        if (mac is null)
            return (info.IsBluetooth ? "bt-" : "usb-") + Hash(info.Instance);
        return Hash(mac);
    }

    private static string? NormalizeMac(string? s)
    {
        if (string.IsNullOrWhiteSpace(s))
            return null;
        string hex = new(s.Where(Uri.IsHexDigit).ToArray());
        return hex.Length == 12 && hex.Any(c => c != '0') && !hex.All(c => c is 'f' or 'F') ? hex.ToLowerInvariant() : null;
    }

    private static string Hash(string s) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..12].ToLowerInvariant();

    public void Dispose() { }
}
