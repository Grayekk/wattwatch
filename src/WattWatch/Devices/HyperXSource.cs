using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// HyperX Cloud III S Wireless przez odbiornik USB (bez NGENUITY).
/// <code>
/// żądanie:  raport wyjściowy 0x0C (64 B) na interfejsie 3:  0C 02 03 01 00 &lt;cmd&gt; 00 …
///           cmd 0x06 = bateria, 0x48 = ładowanie (bajt 3 = 01 – tylko odczyt, nic nie ustawiamy)
/// odpowiedź: raport wejściowy 0x0C:  [5] = cmd, [6] = wartość (0xFF = brak wartości)
///           ładowanie: 0 nie, 1 ładuje, 2 naładowane
/// powiadomienie: raport 0x0D: [4] = 1 → bateria w [5], [4] = 10 → ładowanie w [5]
/// </code>
/// Windows dzieli interfejs na kilka kolekcji: żądanie idzie do pierwszej, która przyjmie raport 0x0C
/// (strony vendor najpierw), a odpowiedź może przyjść na inną – czytamy wszystkie.
/// Źródła: HyperHeadset (LennardKittner) + nagrania USB z NGENUITY (HyperHeadset #36 / PR #42), HaloBattery.
/// </summary>
public sealed class HyperXSource : IDeviceSource
{
    private const ushort VendorId = 0x03F0; // HP (właściciel marki HyperX)
    private const byte ReportId = 0x0C, NotificationId = 0x0D;
    internal const byte CmdBattery = 0x06, CmdCharging = 0x48;
    private const string Name = "HyperX Cloud III S Wireless";

    private static readonly HashSet<ushort> Pids = [0x02CC, 0x06BE];

    /// <summary>Kolekcja, która przyjęła żądanie (zapamiętana per PID).</summary>
    private readonly Dictionary<ushort, string> _writePath = new();

    public IReadOnlyList<DeviceReport> Poll()
    {
        var reports = new List<DeviceReport>();
        foreach (var group in HidDevice.Enumerate(VendorId).Where(d => Pids.Contains(d.ProductId)).GroupBy(d => d.ProductId))
        {
            var all = group.ToList();
            // interfejs 3 (gdy odbiornik jest urządzeniem złożonym); inaczej wszystkie kolekcje
            var mi3 = all.Where(d => d.Path.Contains("&mi_03", StringComparison.OrdinalIgnoreCase)).ToList();
            var cols = (mi3.Count > 0 ? mi3 : all)
                .OrderBy(d => d.UsagePage >= 0xFF00 ? 0 : 1).ThenBy(d => d.UsagePage).ToList();
            reports.Add(new DeviceReport($"hyperx:{group.Key:X4}", Name, DeviceKind.Headset, Read(group.Key, cols)));
        }
        return reports;
    }

    private BatteryReading Read(ushort pid, List<HidDeviceInfo> cols)
    {
        var open = new List<HidDevice>();
        try
        {
            foreach (var c in cols)
            {
                try { open.Add(HidDevice.Open(c)); }
                catch { /* kolekcji trzymanej na wyłączność nie otworzymy – pomijamy */ }
            }
            if (open.Count == 0)
                return BatteryReading.Offline(Name);
            foreach (var d in open)
                d.Drain();

            int? battery = Query(pid, open, CmdBattery);
            if (battery is not int b || b > 100)
                return BatteryReading.Offline(Name); // odbiornik jest, słuchawki wyłączone (albo brak odpowiedzi)
            int? charging = Query(pid, open, CmdCharging);
            return new BatteryReading(DeviceState.Online, b, charging is 1 or 2, Name);
        }
        catch (Exception ex)
        {
            Log.Write($"HyperX: {ex.Message}");
            return BatteryReading.Offline(Name);
        }
        finally
        {
            foreach (var d in open)
                d.Dispose();
        }
    }

    /// <summary>Wysyła żądanie do kolekcji, która je przyjmie, i czeka (do 1 s) na odpowiedź na którejkolwiek.</summary>
    private int? Query(ushort pid, List<HidDevice> open, byte cmd)
    {
        var req = new byte[64];
        req[0] = ReportId; req[1] = 0x02; req[2] = 0x03; req[3] = 0x01; req[4] = 0x00; req[5] = cmd;

        var order = _writePath.TryGetValue(pid, out var known)
            ? open.OrderBy(d => d.Info.Path == known ? 0 : 1)
            : open.AsEnumerable();
        bool sent = false;
        foreach (var d in order.Where(d => d.Info.OutputReportLength >= 7))
        {
            if (d.Write(req, 300))
            {
                _writePath[pid] = d.Info.Path;
                sent = true;
                break;
            }
        }
        if (!sent)
            return null;

        var deadline = Environment.TickCount64 + 1000;
        while (Environment.TickCount64 < deadline)
        {
            foreach (var d in open)
            {
                if (d.Read(15) is { } r && ParseReply(r, cmd) is var (matched, value) && matched)
                    return value;
            }
        }
        return null;
    }

    /// <summary>
    /// Czy raport jest odpowiedzią na <paramref name="cmd"/> (albo powiadomieniem o tym samym) i jaka wartość
    /// (null = słuchawki nie podały wartości).
    /// </summary>
    internal static (bool Matched, int? Value) ParseReply(byte[] r, byte cmd)
    {
        if (r.Length < 7)
            return (false, null);
        if (r[0] == ReportId && r[5] == cmd)
            return (true, r[6] == 0xFF ? null : r[6]);
        // powiadomienie wysłane przez słuchawki w tym samym czasie
        if (r[0] == NotificationId && cmd == CmdBattery && r[4] == 1 && r[5] <= 100)
            return (true, r[5]);
        if (r[0] == NotificationId && cmd == CmdCharging && r[4] == 10)
            return (true, r[5]);
        return (false, null);
    }

    public void Dispose() { }
}
