using System.Text;
using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// Urządzenia Logitech przez HID++ 2.0: myszy i klawiatury na odbiorniku (LIGHTSPEED / Unifying / Bolt,
/// sloty 1–6), mysz na kablu (slot 0xFF) i słuchawki G (kolekcja FF43:0202, slot 0xFF).
/// Funkcje baterii (pierwsza, którą urządzenie ma): 0x1004 Unified Battery, 0x1000 Battery Status,
/// 0x1001 Battery Voltage, 0x1F20 ADC (słuchawki). Tylko odczyt – nic nie jest zapisywane w urządzeniu.
/// </summary>
/// <remarks>
/// Uśpiona Superlight 2 odpowiada po 0,6–1,2 s (odbiornik musi ją wybudzić), dlatego limit czasu jest długi.
/// Pusty / wyłączony slot odbiornik zgłasza od razu błędem HID++ 1.0 (0x8F) w krótkim raporcie –
/// nasłuchujemy go na drugiej kolekcji, żeby nie czekać do końca limitu.
/// Formaty: Solaar, HeadsetControl, HaloBattery.
/// </remarks>
public sealed class LogitechSource : IDeviceSource
{
    private const ushort VendorId = 0x046D;
    private const byte ReportShort = 0x10;
    private const byte ReportLong = 0x11;
    private const int LongLength = 20;
    private const byte SoftwareId = 0x0A;
    private const ushort FInfo = 0x0003, FName = 0x0005;
    internal const ushort FUnified = 0x1004, FStatus = 0x1000, FVoltage = 0x1001, FAdc = 0x1F20;
    private static readonly ushort[] BatteryFeatures = [FUnified, FStatus, FVoltage, FAdc];
    private const int TimeoutMs = 2500;
    private const int SliceMs = 30;
    private static readonly TimeSpan EmptySlotRecheck = TimeSpan.FromMinutes(3);

    /// <summary>Słuchawki z baterią przez HID++ (0x1F20) – lista z HeadsetControl. G535 (inny protokół) pominięte.</summary>
    private static readonly Dictionary<ushort, string> Headsets = new()
    {
        [0x0A66] = "Logitech G533", [0x0A5C] = "Logitech G633", [0x0A89] = "Logitech G635",
        [0x0A5B] = "Logitech G933", [0x0A87] = "Logitech G935", [0x0AB5] = "Logitech G733",
        [0x0AFE] = "Logitech G733", [0x0B1F] = "Logitech G733", [0x0AA7] = "Logitech G PRO",
        [0x0AAA] = "Logitech G PRO X", [0x0ABA] = "Logitech G PRO X", [0x0AFB] = "Logitech G PRO X 2",
        [0x0AFC] = "Logitech G PRO X 2",
    };

    // Krzywa rozładowania Li-ion (Solaar): mV -> %
    private static readonly (int Mv, int Pct)[] VoltageCurve =
    [
        (4186, 100), (4067, 90), (3989, 80), (3922, 70), (3859, 60), (3811, 50),
        (3778, 40), (3751, 30), (3717, 20), (3671, 10), (3646, 5), (3579, 2), (3500, 0),
    ];

    private sealed record Target(byte FeatureIndex, ushort Feature, string Id, string Name, DeviceKind Kind);

    private readonly Dictionary<(string Path, byte Slot), Target> _targets = new();
    private readonly Dictionary<(string Path, byte Slot), DateTime> _emptyUntil = new();
    private readonly HashSet<(string Path, byte Slot)> _absent = new();

    /// <summary>
    /// Są urządzenia, o których odbiornik odpowiedział „niepodłączone” (np. wyłączona mysz).
    /// Takie zapytanie odbiornik obsługuje od razu z pamięci, bez łączenia się z myszą – można je
    /// powtarzać często, żeby po włączeniu myszy wykryć ją po kilku sekundach.
    /// </summary>
    public bool HasAbsentDevices => Volatile.Read(ref _absentPending);

    /// <summary>„Niepodłączone” urządzenia, które nie odpowiadają też inną drogą (np. mysz na kablu się nie liczy).</summary>
    private bool _absentPending;

    public IReadOnlyList<DeviceReport> Poll()
    {
        var all = HidDevice.Enumerate(VendorId);
        var collections = all
            .Where(d => (d.UsagePage == 0xFF00 && d.Usage == 0x0002 && d.OutputReportLength >= LongLength)
                        || (Headsets.ContainsKey(d.ProductId) && d.UsagePage == 0xFF43 && d.Usage == 0x0202))
            .ToList();

        // Zapomnij urządzenia, których ścieżki zniknęły (odbiornik / kabel odłączony).
        var present = collections.Select(c => c.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var key in _targets.Keys.Where(k => !present.Contains(k.Path)).ToList())
            _targets.Remove(key);
        lock (_absent)
            _absent.RemoveWhere(k => !present.Contains(k.Path));

        var reports = new List<DeviceReport>();
        foreach (var info in collections)
        {
            try
            {
                using var ch = Channel.Open(info, all);
                byte[] slots = IsReceiver(info) ? [1, 2, 3, 4, 5, 6] : [0xFF];
                foreach (byte slot in slots)
                {
                    var key = (info.Path, slot);
                    if (!_targets.TryGetValue(key, out var t))
                    {
                        if (_emptyUntil.TryGetValue(key, out var until) && DateTime.UtcNow < until)
                            continue;
                        t = Probe(ch, info, slot);
                        if (t is null)
                        {
                            _emptyUntil[key] = DateTime.UtcNow + EmptySlotRecheck;
                            continue;
                        }
                        _targets[key] = t;
                        Log.Write($"Logitech: znaleziono \"{t.Name}\" ({t.Kind}, PID {info.ProductId:X4}, " +
                                  $"{(IsReceiver(info) ? $"odbiornik, slot {slot}" : "kabel / USB")}, funkcja {t.Feature:X4})");
                    }
                    var reading = ReadBattery(ch, slot, t, out bool absent) ?? BatteryReading.Offline(t.Name);
                    lock (_absent)
                    {
                        if (absent) _absent.Add(key);
                        else _absent.Remove(key);
                    }
                    reports.Add(new DeviceReport(t.Id, t.Name, t.Kind, reading));
                }
            }
            catch (Exception ex)
            {
                Log.Write($"Logitech: {ex.Message}");
            }
        }
        var online = reports.Where(r => r.Reading.State == DeviceState.Online).Select(r => r.Id).ToHashSet();
        lock (_absent)
            Volatile.Write(ref _absentPending,
                _absent.Any(k => _targets.TryGetValue(k, out var t) && !online.Contains(t.Id)));
        return reports;
    }

    /// <summary>Odbiorniki Logitech (LIGHTSPEED / Unifying / Bolt / Nano) mają PID 0xC5xx.</summary>
    private static bool IsReceiver(HidDeviceInfo info) => info.ProductId is >= 0xC500 and <= 0xC5FF;

    private static Target? Probe(Channel ch, HidDeviceInfo info, byte slot)
    {
        ushort feature = 0;
        byte? featIdx = null;
        foreach (var f in BatteryFeatures)
        {
            featIdx = GetFeatureIndex(ch, slot, f, out bool absent);
            if (absent)
                return null; // pusty slot / urządzenie wyłączone – spróbujemy później
            if (featIdx is not null)
            {
                feature = f;
                break;
            }
        }
        if (featIdx is null)
            return null;

        bool headset = Headsets.TryGetValue(info.ProductId, out var headsetName);
        string? raw = headset ? null : GetDeviceName(ch, slot);
        string name = headset ? headsetName! : raw switch
        {
            null or "" => "Logitech",
            "PRO X 2" => "Logitech G Pro X Superlight 2", // tak przedstawia się Superlight 2
            "PRO X" => "Logitech G Pro X Superlight",
            _ when raw.StartsWith("Logitech", StringComparison.OrdinalIgnoreCase) => raw,
            _ => "Logitech " + raw,
        };
        var kind = headset ? DeviceKind.Headset : GetDeviceKind(ch, slot);
        string id = GetUnitId(ch, slot) is { } unit ? $"logi:{unit}" : $"logi:{name}";
        return new Target(featIdx.Value, feature, id, name, kind);
    }

    private static BatteryReading? ReadBattery(Channel ch, byte slot, Target t, out bool absent)
    {
        byte fn = t.Feature is FUnified ? (byte)0x01 : (byte)0x00;
        var p = ch.Request(slot, t.FeatureIndex, fn, out absent);
        if (p is null)
            return null;

        return Decode(t.Feature, p, t.Name);
    }

    /// <summary>Parametry odpowiedzi funkcji baterii (16 bajtów) → odczyt; null = brak sensownej wartości.</summary>
    internal static BatteryReading? Decode(ushort feature, byte[] p, string name)
    {
        switch (feature)
        {
            case FUnified:
            {
                // getStatus: [0]=%, [1]=poziom (bity), [2]=ładowanie, [3]=zasilanie zewnętrzne
                bool charging = p[2] is 1 or 2 or 3 or 4;
                if (p[0] is > 0 and <= 100)
                    return new BatteryReading(DeviceState.Online, p[0], charging, name);
                int approx = (p[1] & 0x08) != 0 ? 90 : (p[1] & 0x04) != 0 ? 50 : (p[1] & 0x02) != 0 ? 20 : (p[1] & 0x01) != 0 ? 5 : -1;
                return approx < 0 ? null : new BatteryReading(DeviceState.Online, approx, charging, name, Approximate: true);
            }
            case FStatus:
                return p[0] is > 0 and <= 100
                    ? new BatteryReading(DeviceState.Online, p[0], p[2] is 1 or 2 or 3 or 4, name)
                    : null;
            default: // 0x1001 / 0x1F20: napięcie w mV
            {
                if (feature == FAdc && (p[2] & 0x01) == 0)
                    return null; // słuchawki wyłączone
                int mv = (p[0] << 8) | p[1];
                if (mv is < 2500 or > 5000)
                    return null;
                bool charging = feature == FVoltage ? (p[2] & 0x80) != 0 : (p[2] & 0x02) != 0;
                return new BatteryReading(DeviceState.Online, VoltageToPercent(mv), charging, name);
            }
        }
    }

    internal static int VoltageToPercent(int mv)
    {
        if (mv >= VoltageCurve[0].Mv)
            return 100;
        for (int i = 1; i < VoltageCurve.Length; i++)
        {
            var (hiMv, hiP) = VoltageCurve[i - 1];
            var (loMv, loP) = VoltageCurve[i];
            if (mv >= loMv)
                return loP + (hiP - loP) * (mv - loMv) / (hiMv - loMv);
        }
        return 0;
    }

    private static byte? GetFeatureIndex(Channel ch, byte slot, ushort feature, out bool absent)
    {
        var p = ch.Request(slot, 0x00, 0x00, out absent, (byte)(feature >> 8), (byte)feature);
        return p is null || p[0] == 0 ? null : p[0];
    }

    private static DeviceKind GetDeviceKind(Channel ch, byte slot)
    {
        byte? fi = GetFeatureIndex(ch, slot, FName, out _);
        var p = fi is null ? null : ch.Request(slot, fi.Value, 0x02, out _);
        // 0x0005 getDeviceType: 0 klawiatura, 2 numpad, 3 mysz, 4 touchpad, 5 trackball
        return p?[0] switch
        {
            0 or 2 => DeviceKind.Keyboard,
            _ => DeviceKind.Mouse,
        };
    }

    /// <summary>Numer seryjny jednostki (0x0003) – ten sam przez odbiornik i po kablu.</summary>
    private static string? GetUnitId(Channel ch, byte slot)
    {
        byte? fi = GetFeatureIndex(ch, slot, FInfo, out _);
        var p = fi is null ? null : ch.Request(slot, fi.Value, 0x00, out _);
        if (p is null)
            return null;
        uint unit = (uint)(p[1] << 24 | p[2] << 16 | p[3] << 8 | p[4]);
        return unit == 0 ? null : unit.ToString("X8");
    }

    private static string? GetDeviceName(Channel ch, byte slot)
    {
        byte? fi = GetFeatureIndex(ch, slot, FName, out _);
        if (fi is null)
            return null;
        var countReply = ch.Request(slot, fi.Value, 0x00, out _);
        if (countReply is null)
            return null;
        int length = countReply[0];
        var sb = new StringBuilder();
        while (sb.Length < length)
        {
            var chunk = ch.Request(slot, fi.Value, 0x01, out _, (byte)sb.Length);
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
        /// Żądanie HID++ 2.0; zwraca 16 bajtów parametrów odpowiedzi.
        /// <paramref name="absent"/> = odbiornik zgłosił, że w tym slocie nie ma (włączonego) urządzenia.
        /// </summary>
        public byte[]? Request(byte slot, byte featureIndex, byte function, out bool absent, params byte[] args)
        {
            absent = false;
            byte fnSw = (byte)((function << 4) | SoftwareId);
            var msg = new byte[LongLength];
            msg[0] = ReportLong;
            msg[1] = slot;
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
                if (r is { Length: >= LongLength } && r[0] == ReportLong && r[1] == slot)
                {
                    if (r[2] == featureIndex && r[3] == fnSw)
                        return r[4..LongLength];
                    // Błąd HID++ 2.0: [2]=0xFF, [3]=indeks funkcji, [4]=fn/sw
                    if (r[2] == 0xFF && r[3] == featureIndex && r[4] == fnSw)
                        return null;
                    // Błąd HID++ 1.0 w długim raporcie (słuchawki, kabel)
                    if (r[2] == 0x8F && r[3] == featureIndex && r[4] == fnSw)
                    {
                        absent = true;
                        return null;
                    }
                }

                // Błąd HID++ 1.0 od odbiornika: 10 <slot> 8F <sub-id> <adres> <kod>
                var s = _short?.Read(1);
                if (s is { Length: >= 6 } && s[0] == ReportShort && s[1] == slot && s[2] == 0x8F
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
