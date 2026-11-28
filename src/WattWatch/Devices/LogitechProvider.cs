using System.Text;
using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// Myszy Logitech (m.in. G Pro X Superlight 2) przez protokół HID++ 2.0.
/// Działa przez odbiornik LIGHTSPEED (indeksy urządzeń 1..6) oraz po kablu (indeks 0xFF).
/// Używa funkcji UNIFIED_BATTERY (0x1004), a jako zapasowej BATTERY_STATUS (0x1000).
/// </summary>
/// <remarks>
/// Uśpiona Superlight 2 odpowiada dopiero po 0,6–1,2 s (odbiornik musi ją wybudzić), dlatego limit
/// czasu jest długi. Gdy urządzenia nie ma (wyłączone / pusty slot), odbiornik od razu odsyła błąd
/// HID++ 1.0 (0x8F) w krótkim raporcie 0x10 – nasłuchujemy go na drugiej kolekcji, by nie czekać
/// do końca limitu.
/// </remarks>
public sealed class LogitechProvider : IBatteryProvider
{
    private const ushort VendorId = 0x046D;
    private const byte ReportShort = 0x10;
    private const byte ReportLong = 0x11;
    private const int LongLength = 20;
    private const byte SoftwareId = 0x0A;
    private const ushort FeatureDeviceName = 0x0005;
    private const ushort FeatureUnifiedBattery = 0x1004;
    private const ushort FeatureBatteryStatus = 0x1000;
    private const int TimeoutMs = 2500;
    private const int SliceMs = 30;

    private sealed record Target(string Path, byte DeviceIndex, byte FeatureIndex, ushort Feature, string Name);

    private Target? _target;

    public DeviceKind Kind => DeviceKind.Mouse;
    public string DefaultName => "Logitech G Pro X Superlight 2";

    public BatteryReading Read()
    {
        var all = HidDevice.Enumerate(VendorId);
        var candidates = all
            .Where(d => d.UsagePage == 0xFF00 && d.Usage == 0x0002 && d.OutputReportLength >= LongLength)
            .ToList();
        if (candidates.Count == 0)
        {
            _target = null;
            return BatteryReading.NotFound;
        }

        // Kolejność: najpierw mysz podłączona kablem (gdy kabel jest wpięty, mysz przechodzi w tryb
        // przewodowy i odbiornik ją traci), potem odbiorniki. W obrębie grupy – ostatnio działające urządzenie.
        var ordered = candidates
            .OrderBy(c => IsReceiver(c) ? 1 : 0)
            .ThenBy(c => c.Path == _target?.Path ? 0 : 1)
            .ToList();

        string? fallbackName = _target?.Name;
        foreach (var info in ordered)
        {
            try
            {
                using var ch = Channel.Open(info, all);

                // Znane urządzenie: od razu odczyt baterii.
                if (_target is not null && _target.Path == info.Path)
                {
                    var r = ReadBattery(ch, _target);
                    if (r is not null)
                        return r;
                    continue; // nie odpowiada – może jest teraz podłączone inną drogą
                }

                byte[] indices = IsReceiver(info) ? [1, 2, 3, 4, 5, 6] : [0xFF];
                foreach (byte idx in indices)
                {
                    var target = Probe(ch, info.Path, idx);
                    if (target is null)
                        continue;
                    if (_target?.Path != target.Path || _target.DeviceIndex != target.DeviceIndex)
                        Log.Write($"Logitech: znaleziono \"{target.Name}\" (PID {info.ProductId:X4}, " +
                                  $"{(IsReceiver(info) ? $"odbiornik, indeks {idx}" : "kabel")}, funkcja {target.Feature:X4})");
                    _target = target;
                    return ReadBattery(ch, target) ?? BatteryReading.Offline(target.Name);
                }
            }
            catch (Exception ex)
            {
                Log.Write($"Logitech: {ex.Message}");
            }
        }

        // Odbiornik jest, ale mysz nie odpowiada (wyłączona albo poza zasięgiem).
        return BatteryReading.Offline(fallbackName);
    }

    /// <summary>Odbiorniki Logitech (LIGHTSPEED / Unifying / Bolt) mają PID 0xC5xx; mysz na kablu ma własny PID.</summary>
    private static bool IsReceiver(HidDeviceInfo info) => info.ProductId is >= 0xC500 and <= 0xC5FF;

    private static Target? Probe(Channel ch, string path, byte idx)
    {
        ushort feature = FeatureUnifiedBattery;
        byte? featIdx = GetFeatureIndex(ch, idx, FeatureUnifiedBattery, out bool absent);
        if (absent)
            return null; // w tym slocie nie ma urządzenia – nie ma sensu pytać dalej
        if (featIdx is null)
        {
            feature = FeatureBatteryStatus;
            featIdx = GetFeatureIndex(ch, idx, FeatureBatteryStatus, out _);
        }
        if (featIdx is null)
            return null;

        string? raw = GetDeviceName(ch, idx);
        string name = raw switch
        {
            null or "" => "Logitech",
            "PRO X 2" => "Logitech G Pro X Superlight 2", // tak przedstawia się Superlight 2
            "PRO X" => "Logitech G Pro X Superlight",
            _ => "Logitech " + raw,
        };
        return new Target(path, idx, featIdx.Value, feature, name);
    }

    private static BatteryReading? ReadBattery(Channel ch, Target t)
    {
        if (t.Feature == FeatureUnifiedBattery)
        {
            // getStatus: [0]=stan naładowania %, [1]=poziom (bity), [2]=ładowanie, [3]=zasilanie zewnętrzne
            var p = ch.Request(t.DeviceIndex, t.FeatureIndex, 0x01, out _);
            if (p is null)
                return null;
            int percent = p[0];
            if (percent == 0)
            {
                // Urządzenie bez procentów – przybliżenie z poziomu.
                percent = (p[1] & 0x08) != 0 ? 100 : (p[1] & 0x04) != 0 ? 60 : (p[1] & 0x02) != 0 ? 20 : (p[1] & 0x01) != 0 ? 5 : 0;
            }
            bool charging = p[2] is 1 or 2 or 3;
            return new BatteryReading(DeviceState.Online, Math.Clamp(percent, 0, 100), charging, t.Name);
        }
        else
        {
            // getBatteryLevelStatus: [0]=poziom %, [1]=następny poziom, [2]=status
            var p = ch.Request(t.DeviceIndex, t.FeatureIndex, 0x00, out _);
            if (p is null)
                return null;
            bool charging = p[2] is 1 or 2 or 3;
            return new BatteryReading(DeviceState.Online, Math.Clamp((int)p[0], 0, 100), charging, t.Name);
        }
    }

    private static byte? GetFeatureIndex(Channel ch, byte idx, ushort feature, out bool absent)
    {
        var p = ch.Request(idx, 0x00, 0x00, out absent, (byte)(feature >> 8), (byte)feature);
        if (p is null || p[0] == 0)
            return null;
        return p[0];
    }

    private static string? GetDeviceName(Channel ch, byte idx)
    {
        byte? fi = GetFeatureIndex(ch, idx, FeatureDeviceName, out _);
        if (fi is null)
            return null;
        var countReply = ch.Request(idx, fi.Value, 0x00, out _);
        if (countReply is null)
            return null;
        int length = countReply[0];
        var sb = new StringBuilder();
        while (sb.Length < length)
        {
            var chunk = ch.Request(idx, fi.Value, 0x01, out _, (byte)sb.Length);
            if (chunk is null || chunk[0] == 0)
                break;
            foreach (byte b in chunk)
            {
                if (b == 0 || sb.Length >= length) break;
                sb.Append((char)b);
            }
        }
        return sb.ToString().Trim();
    }

    /// <summary>Para uchwytów: długa kolekcja HID++ (żądania/odpowiedzi) i krótka (błędy HID++ 1.0).</summary>
    private sealed class Channel : IDisposable
    {
        private readonly HidDevice _long;
        private readonly HidDevice? _short;

        private Channel(HidDevice longDev, HidDevice? shortDev)
        {
            _long = longDev;
            _short = shortDev;
        }

        public static Channel Open(HidDeviceInfo longInfo, List<HidDeviceInfo> all)
        {
            var longDev = HidDevice.Open(longInfo);
            HidDevice? shortDev = null;
            // Krótka kolekcja tego samego interfejsu ma tę samą ścieżkę poza sufiksem &col0X.
            var shortInfo = all.FirstOrDefault(d => d.ProductId == longInfo.ProductId && d.UsagePage == 0xFF00 && d.Usage == 0x0001
                && SameInterface(d.Path, longInfo.Path));
            if (shortInfo is not null)
            {
                try { shortDev = HidDevice.Open(shortInfo); }
                catch { /* bez szybkiego wykrywania błędów też działa */ }
            }
            return new Channel(longDev, shortDev);
        }

        private static bool SameInterface(string a, string b)
        {
            static string Strip(string p)
            {
                int i = p.IndexOf("&col", StringComparison.OrdinalIgnoreCase);
                return i < 0 ? p : p[..i];
            }
            return Strip(a).Equals(Strip(b), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Wysyła żądanie HID++ 2.0 i zwraca 16 bajtów parametrów odpowiedzi.
        /// <paramref name="absent"/> = odbiornik zgłosił, że pod tym indeksem nie ma (podłączonego) urządzenia.
        /// </summary>
        public byte[]? Request(byte deviceIndex, byte featureIndex, byte function, out bool absent, params byte[] args)
        {
            absent = false;
            byte fnSw = (byte)((function << 4) | SoftwareId);
            var msg = new byte[LongLength];
            msg[0] = ReportLong;
            msg[1] = deviceIndex;
            msg[2] = featureIndex;
            msg[3] = fnSw;
            args.CopyTo(msg, 4);

            _long.Drain();
            _short?.Drain();
            if (!_long.Write(msg))
                return null;

            var deadline = Environment.TickCount64 + TimeoutMs;
            while (Environment.TickCount64 < deadline)
            {
                var r = _long.Read(SliceMs);
                if (r is { Length: >= LongLength } && r[0] == ReportLong && r[1] == deviceIndex)
                {
                    if (r[2] == featureIndex && r[3] == fnSw)
                        return r[4..LongLength];
                    // Błąd HID++ 2.0: [2]=0xFF, [3]=indeks funkcji, [4]=fn/sw
                    if (r[2] == 0xFF && r[3] == featureIndex && r[4] == fnSw)
                        return null;
                }

                // Błąd HID++ 1.0 od odbiornika: 10 <idx> 8F <sub-id> <adres> <kod>
                var s = _short?.Read(1);
                if (s is { Length: >= 6 } && s[0] == ReportShort && s[1] == deviceIndex && s[2] == 0x8F
                    && s[3] == featureIndex && s[4] == fnSw)
                {
                    absent = true;
                    return null;
                }
            }
            return null;
        }

        public void Dispose()
        {
            _long.Dispose();
            _short?.Dispose();
        }
    }

    public void Dispose() { }
}
