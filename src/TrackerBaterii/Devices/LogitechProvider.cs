using System.Text;
using TrackerBaterii.Hid;

namespace TrackerBaterii.Devices;

/// <summary>
/// Myszy Logitech (m.in. G Pro X Superlight 2) przez protokół HID++ 2.0.
/// Działa przez odbiornik LIGHTSPEED (indeksy urządzeń 1..6) oraz po kablu (indeks 0xFF).
/// Używa funkcji UNIFIED_BATTERY (0x1004), a jako zapasowej BATTERY_STATUS (0x1000).
/// </summary>
public sealed class LogitechProvider : IBatteryProvider
{
    private const ushort VendorId = 0x046D;
    private const byte ReportLong = 0x11;
    private const int LongLength = 20;
    private const byte SoftwareId = 0x0A;
    private const ushort FeatureDeviceName = 0x0005;
    private const ushort FeatureUnifiedBattery = 0x1004;
    private const ushort FeatureBatteryStatus = 0x1000;
    private const int TimeoutMs = 400;

    private sealed record Target(string Path, byte DeviceIndex, byte FeatureIndex, ushort Feature, string Name);

    private Target? _target;

    public DeviceKind Kind => DeviceKind.Mouse;
    public string DefaultName => "Logitech G Pro X Superlight 2";

    public BatteryReading Read()
    {
        var candidates = HidDevice.Enumerate(VendorId)
            .Where(d => d.UsagePage == 0xFF00 && d.Usage == 0x0002 && d.OutputReportLength >= LongLength)
            .ToList();
        if (candidates.Count == 0)
        {
            _target = null;
            return BatteryReading.NotFound;
        }

        // Szybka ścieżka: znane już urządzenie.
        if (_target is not null && candidates.Any(c => c.Path == _target.Path))
        {
            var info = candidates.First(c => c.Path == _target.Path);
            try
            {
                using var dev = HidDevice.Open(info);
                var r = ReadBattery(dev, _target);
                if (r is not null)
                    return r;
            }
            catch (Exception ex)
            {
                Log.Write($"Logitech: błąd odczytu: {ex.Message}");
            }
            return BatteryReading.Offline(_target.Name);
        }

        // Wyszukiwanie urządzenia z funkcją baterii.
        foreach (var info in candidates)
        {
            try
            {
                using var dev = HidDevice.Open(info);
                bool isReceiver = info.ProductId is >= 0xC500 and <= 0xC5FF;
                byte[] indices = isReceiver ? [1, 2, 3, 4, 5, 6] : [0xFF];
                foreach (byte idx in indices)
                {
                    var target = Probe(dev, info.Path, idx);
                    if (target is null)
                        continue;
                    _target = target;
                    Log.Write($"Logitech: znaleziono \"{target.Name}\" (PID {info.ProductId:X4}, indeks {idx}, funkcja {target.Feature:X4})");
                    return ReadBattery(dev, target) ?? BatteryReading.Offline(target.Name);
                }
            }
            catch (Exception ex)
            {
                Log.Write($"Logitech: {ex.Message}");
            }
        }

        // Odbiornik jest, ale mysz nie odpowiada (najczęściej śpi).
        return BatteryReading.Offline();
    }

    private static Target? Probe(HidDevice dev, string path, byte idx)
    {
        dev.Drain();
        ushort feature = FeatureUnifiedBattery;
        byte? featIdx = GetFeatureIndex(dev, idx, FeatureUnifiedBattery);
        if (featIdx is null)
        {
            feature = FeatureBatteryStatus;
            featIdx = GetFeatureIndex(dev, idx, FeatureBatteryStatus);
        }
        if (featIdx is null)
            return null;

        string? raw = GetDeviceName(dev, idx);
        string name = raw switch
        {
            null or "" => "Logitech",
            "PRO X 2" => "Logitech G Pro X Superlight 2", // tak przedstawia się Superlight 2
            "PRO X" => "Logitech G Pro X Superlight",
            _ => "Logitech " + raw,
        };
        return new Target(path, idx, featIdx.Value, feature, name);
    }

    private static BatteryReading? ReadBattery(HidDevice dev, Target t)
    {
        dev.Drain();
        if (t.Feature == FeatureUnifiedBattery)
        {
            // getStatus: [0]=stan naładowania %, [1]=poziom (bity), [2]=ładowanie, [3]=zasilanie zewnętrzne
            var p = Request(dev, t.DeviceIndex, t.FeatureIndex, 0x01);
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
            var p = Request(dev, t.DeviceIndex, t.FeatureIndex, 0x00);
            if (p is null)
                return null;
            bool charging = p[2] is 1 or 2 or 3;
            return new BatteryReading(DeviceState.Online, Math.Clamp((int)p[0], 0, 100), charging, t.Name);
        }
    }

    private static byte? GetFeatureIndex(HidDevice dev, byte idx, ushort feature)
    {
        var p = Request(dev, idx, 0x00, 0x00, (byte)(feature >> 8), (byte)feature);
        if (p is null || p[0] == 0)
            return null;
        return p[0];
    }

    private static string? GetDeviceName(HidDevice dev, byte idx)
    {
        byte? fi = GetFeatureIndex(dev, idx, FeatureDeviceName);
        if (fi is null)
            return null;
        var countReply = Request(dev, idx, fi.Value, 0x00);
        if (countReply is null)
            return null;
        int length = countReply[0];
        var sb = new StringBuilder();
        while (sb.Length < length)
        {
            var chunk = Request(dev, idx, fi.Value, 0x01, (byte)sb.Length);
            if (chunk is null)
                break;
            foreach (byte b in chunk)
            {
                if (b == 0 || sb.Length >= length) break;
                sb.Append((char)b);
            }
            if (chunk[0] == 0) break;
        }
        return sb.ToString().Trim();
    }

    /// <summary>Wysyła żądanie HID++ 2.0 i zwraca 16 bajtów parametrów odpowiedzi (null = błąd/brak odpowiedzi).</summary>
    private static byte[]? Request(HidDevice dev, byte deviceIndex, byte featureIndex, byte function, params byte[] args)
    {
        byte fnSw = (byte)((function << 4) | SoftwareId);
        var msg = new byte[LongLength];
        msg[0] = ReportLong;
        msg[1] = deviceIndex;
        msg[2] = featureIndex;
        msg[3] = fnSw;
        args.CopyTo(msg, 4);

        if (!dev.Write(msg))
            return null;

        var deadline = Environment.TickCount64 + TimeoutMs;
        while (true)
        {
            int left = (int)(deadline - Environment.TickCount64);
            if (left <= 0)
                return null;
            var r = dev.Read(left);
            if (r is null)
                return null;
            if (r.Length < LongLength || r[0] != ReportLong || r[1] != deviceIndex)
                continue;
            if (r[2] == featureIndex && r[3] == fnSw)
                return r[4..LongLength];
            // Błąd HID++ 2.0: [2]=0xFF, [3]=indeks funkcji, [4]=fn/sw
            if (r[2] == 0xFF && r[3] == featureIndex && r[4] == fnSw)
                return null;
        }
    }

    public void Dispose() { }
}
