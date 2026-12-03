using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// Bezprzewodowe myszy i klawiatury Razer (HyperSpeed / dongle / kabel) – 90-bajtowy raport feature,
/// ten sam, którego używa Synapse i OpenRazer.
/// <code>
/// [0] status (0x02 OK, 0x01 zajęte, 0x04 urządzenie nie odpowiada, 0x05 nieobsługiwane)
/// [1] transaction id   [5] rozmiar danych   [6] klasa (0x07 zasilanie)   [7] komenda (0x80 bateria, 0x84 ładowanie)
/// [8..87] argumenty (arg[1] = wartość)   [88] CRC = XOR bajtów 2..87
/// </code>
/// Wysyłane tylko do modeli z tabeli (z OpenRazer / HaloBattery) – część przewodowych urządzeń Razer
/// odpowiada na komendę baterii bezsensowną wartością.
/// </summary>
public sealed class RazerSource : IDeviceSource
{
    private const ushort VendorId = 0x1532;
    private const int ReportLength = 91; // Report ID 0 + 90 bajtów
    private static readonly byte[] TransactionIds = [0x1F, 0x3F, 0xFF, 0x9F, 0x08];

    /// <summary>PID → (nazwa, preferowany transaction id). Przewodowy i bezprzewodowy PID jednej myszy mają tę samą nazwę.</summary>
    private static readonly Dictionary<ushort, (string Name, byte Tid)> Known = new()
    {
        [0x00A4] = ("Razer Mouse Dock Pro", 0x1F),
        // klawiatury
        [0x0290] = ("Razer DeathStalker V2 Pro", 0x9F), [0x0292] = ("Razer DeathStalker V2 Pro", 0x1F),
        [0x0296] = ("Razer DeathStalker V2 Pro TKL", 0x9F), [0x0298] = ("Razer DeathStalker V2 Pro TKL", 0x1F),
        [0x0271] = ("Razer BlackWidow V3 Mini HyperSpeed", 0x9F), [0x0258] = ("Razer BlackWidow V3 Mini HyperSpeed", 0x1F),
        [0x02BA] = ("Razer BlackWidow V4 Mini HyperSpeed", 0x9F), [0x02B9] = ("Razer BlackWidow V4 Mini HyperSpeed", 0x1F),
        [0x02D5] = ("Razer BlackWidow V4 Tenkeyless HyperSpeed", 0x9F), [0x02D7] = ("Razer BlackWidow V4 Tenkeyless HyperSpeed", 0x1F),
        [0x025A] = ("Razer BlackWidow V3 Pro", 0x3F), [0x025C] = ("Razer BlackWidow V3 Pro", 0x9F),
        [0x027B] = ("Razer Pro Type Ultra", 0x9F),
        // myszy
        [0x001F] = ("Razer Naga Epic", 0xFF), [0x0024] = ("Razer Mamba (2012)", 0xFF), [0x0025] = ("Razer Mamba (2012)", 0xFF),
        [0x0032] = ("Razer Ouroboros", 0xFF), [0x003E] = ("Razer Naga Epic Chroma", 0xFF), [0x003F] = ("Razer Naga Epic Chroma", 0xFF),
        [0x0044] = ("Razer Mamba", 0xFF), [0x0045] = ("Razer Mamba", 0xFF),
        [0x0059] = ("Razer Lancehead", 0x3F), [0x005A] = ("Razer Lancehead", 0x3F), [0x0062] = ("Razer Atheris", 0x1F),
        [0x006F] = ("Razer Lancehead Wireless", 0x1F), [0x0070] = ("Razer Lancehead Wireless", 0x1F),
        [0x0072] = ("Razer Mamba Wireless", 0x3F), [0x0073] = ("Razer Mamba Wireless", 0x3F),
        [0x0077] = ("Razer Pro Click", 0x1F), [0x0080] = ("Razer Pro Click", 0x1F),
        [0x007A] = ("Razer Viper Ultimate", 0xFF), [0x007B] = ("Razer Viper Ultimate", 0xFF),
        [0x007C] = ("Razer DeathAdder V2 Pro", 0x3F), [0x007D] = ("Razer DeathAdder V2 Pro", 0x3F),
        [0x0083] = ("Razer Basilisk X HyperSpeed", 0xFF), [0x0086] = ("Razer Basilisk Ultimate", 0x1F), [0x0088] = ("Razer Basilisk Ultimate", 0x1F),
        [0x008F] = ("Razer Naga Pro", 0x1F), [0x0090] = ("Razer Naga Pro", 0x1F), [0x0094] = ("Razer Orochi V2", 0x1F),
        [0x009A] = ("Razer Pro Click Mini", 0x1F), [0x009C] = ("Razer DeathAdder V2 X HyperSpeed", 0x1F),
        [0x009E] = ("Razer Viper Mini SE", 0x1F), [0x009F] = ("Razer Viper Mini SE", 0x1F),
        [0x00A5] = ("Razer Viper V2 Pro", 0x1F), [0x00A6] = ("Razer Viper V2 Pro", 0x1F),
        [0x00A7] = ("Razer Naga V2 Pro", 0x1F), [0x00A8] = ("Razer Naga V2 Pro", 0x1F),
        [0x00AA] = ("Razer Basilisk V3 Pro", 0x1F), [0x00AB] = ("Razer Basilisk V3 Pro", 0x1F),
        [0x00AF] = ("Razer Cobra Pro", 0x1F), [0x00B0] = ("Razer Cobra Pro", 0x1F), [0x00B3] = ("Razer HyperPolling Dongle", 0x1F),
        [0x00B4] = ("Razer Naga V2 HyperSpeed", 0x1F), [0x00B6] = ("Razer DeathAdder V3 Pro", 0x1F), [0x00B7] = ("Razer DeathAdder V3 Pro", 0x1F),
        [0x00B8] = ("Razer Viper V3 HyperSpeed", 0x1F), [0x00B9] = ("Razer Basilisk V3 X HyperSpeed", 0x1F),
        [0x00BE] = ("Razer DeathAdder V4 Pro", 0x1F), [0x00BF] = ("Razer DeathAdder V4 Pro", 0x1F),
        [0x00C0] = ("Razer Viper V3 Pro", 0x1F), [0x00C1] = ("Razer Viper V3 Pro", 0x1F),
        [0x00DE] = ("Razer Viper V3 Pro SE", 0x1F), [0x00DF] = ("Razer Viper V3 Pro SE", 0x1F),
        [0x00E5] = ("Razer Viper V4 Pro", 0x1F), [0x00E6] = ("Razer Viper V4 Pro", 0x1F),
        [0x00E2] = ("Razer Basilisk V4 Pro", 0x1F), [0x00E3] = ("Razer Basilisk V4 Pro", 0x1F),
        [0x00C2] = ("Razer DeathAdder V3 Pro", 0x1F), [0x00C3] = ("Razer DeathAdder V3 Pro", 0x1F),
        [0x00C4] = ("Razer DeathAdder V3 HyperSpeed", 0x1F), [0x00C5] = ("Razer DeathAdder V3 HyperSpeed", 0x1F),
        [0x00C7] = ("Razer Pro Click V2 Vertical Edition", 0x1F), [0x00C8] = ("Razer Pro Click V2 Vertical Edition", 0x1F),
        [0x00CC] = ("Razer Basilisk V3 Pro 35K", 0x1F), [0x00CD] = ("Razer Basilisk V3 Pro 35K", 0x1F),
        [0x00D0] = ("Razer Pro Click V2", 0x1F), [0x00D1] = ("Razer Pro Click V2", 0x1F),
        [0x00D3] = ("Razer Basilisk Mobile", 0x1F), [0x00D4] = ("Razer Basilisk Mobile", 0x1F),
        [0x00D6] = ("Razer Basilisk V3 Pro 35K Phantom Green", 0x1F), [0x00D7] = ("Razer Basilisk V3 Pro 35K Phantom Green", 0x1F),
    };

    private const byte StatusBusy = 0x01, StatusOk = 0x02, StatusTimeout = 0x04;

    /// <summary>Działająca kolekcja i transaction id dla danego PID (żeby nie zgadywać za każdym razem).</summary>
    private readonly Dictionary<ushort, (string Path, byte Tid)> _working = new();

    public IReadOnlyList<DeviceReport> Poll()
    {
        var reports = new List<DeviceReport>();
        var byPid = HidDevice.Enumerate(VendorId)
            .Where(d => Known.ContainsKey(d.ProductId) && d.FeatureReportLength >= ReportLength)
            .GroupBy(d => d.ProductId);

        foreach (var group in byPid)
        {
            ushort pid = group.Key;
            var (name, prefTid) = Known[pid];
            var kind = pid is >= 0x0200 and < 0x0300 ? DeviceKind.Keyboard : DeviceKind.Mouse;
            string id = "razer:" + name; // ten sam dla PID-u kabla i odbiornika

            var collections = group.ToList();
            // najpierw ta kolekcja i transaction id, które ostatnio zadziałały
            if (_working.TryGetValue(pid, out var w))
                collections = collections.OrderBy(c => c.Path == w.Path ? 0 : 1).ToList();

            BatteryReading? reading = null;
            bool anyTimeout = false;
            foreach (var col in collections)
            {
                var tids = TransactionIds.Where(t => t != prefTid).Prepend(prefTid);
                if (_working.TryGetValue(pid, out w) && w.Path == col.Path)
                    tids = tids.Where(t => t != w.Tid).Prepend(w.Tid);

                try
                {
                    using var dev = HidDevice.OpenForFeatures(col);
                    foreach (byte tid in tids.Distinct())
                    {
                        var (status, raw) = Query(dev, tid, 0x07, 0x80);
                        if (status == StatusTimeout)
                        {
                            anyTimeout = true; // odbiornik jest, mysz śpi / wyłączona
                            break;
                        }
                        if (status != StatusOk || raw is null)
                            continue;
                        var (cst, craw) = Query(dev, tid, 0x07, 0x84);
                        bool charging = cst == StatusOk && craw is > 0;
                        reading = new BatteryReading(DeviceState.Online, ToPercent(raw.Value), charging, name);
                        if (!_working.TryGetValue(pid, out w) || w.Path != col.Path || w.Tid != tid)
                            Log.Write($"Razer: {name} odpowiada (PID {pid:X4}, transaction id {tid:X2})");
                        _working[pid] = (col.Path, tid);
                        break;
                    }
                }
                catch (Exception ex)
                {
                    Log.Write($"Razer {name}: {ex.Message}");
                }
                if (reading is not null || anyTimeout)
                    break;
            }

            reports.Add(new DeviceReport(id, name, kind, reading ?? BatteryReading.Offline(name)));
        }
        return reports;
    }

    /// <summary>Poziom 0..255 → procent.</summary>
    internal static int ToPercent(int raw) => (int)Math.Round(raw / 255.0 * 100);

    /// <summary>Raport feature z komendą (z bajtem Report ID 0 na początku) i sumą kontrolną XOR bajtów 2..87.</summary>
    internal static byte[] BuildRequest(byte tid, byte cmdClass, byte cmdId)
    {
        var req = new byte[ReportLength];
        req[1 + 1] = tid;        // +1: bajt Report ID na początku
        req[1 + 5] = 0x02;       // rozmiar danych
        req[1 + 6] = cmdClass;
        req[1 + 7] = cmdId;
        byte crc = 0;
        for (int i = 2; i < 88; i++)
            crc ^= req[1 + i];
        req[1 + 88] = crc;
        return req;
    }

    /// <summary>Wysyła komendę i czeka na odpowiedź (do ~1 s, dopóki urządzenie jest „zajęte”). → (status, arg[1])</summary>
    private static (byte? Status, int? Value) Query(HidDevice dev, byte tid, byte cmdClass, byte cmdId)
    {
        var req = BuildRequest(tid, cmdClass, cmdId);
        if (!dev.SetFeature(req))
            return (null, null);

        var deadline = Environment.TickCount64 + 1000;
        Thread.Sleep(60);
        while (true)
        {
            var resp = new byte[ReportLength];
            if (!dev.GetFeature(resp))
                return (null, null);
            byte status = resp[1 + 0];
            bool ours = resp[1 + 6] == cmdClass && resp[1 + 7] == cmdId;
            // „zajęte” albo odpowiedź na cudzą komendę (np. Synapse ustawia podświetlenie) – czytamy dalej
            if (Environment.TickCount64 < deadline && (status == StatusBusy || (status == StatusOk && !ours)))
            {
                Thread.Sleep(80);
                continue;
            }
            return ours ? (status, resp[1 + 9]) : (status, null);
        }
    }

    public void Dispose() { }
}
