using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// Myszy MCHOSE – cztery rodziny z różnymi protokołami (z oficjalnego sterownika M HUB i pomiarów
/// na sprzęcie; dokumentacja: alexfrih/mchose-linux, HaloBattery):
/// <list type="bullet">
/// <item><b>M7 / L7 / A7 / K7</b> – odbiornik RealTek 0x5253 (i ta sama mysz na kablu): raporty feature
///   0x11 (20 B) / 0x12 (64 B) na kolekcji 0xFF01, każdy bajt danych odwrócony (^0xFF), komenda 0x06.
///   Odpowiedź: [1] = 0x06^0xFF, dalej odwrócone: vid, model, firmware, flagi, poziom, ładowanie.</item>
/// <item><b>A7 V2 Pro / Ultra</b> – 0x3837:100A / 100B (kabel 4018), ta sama komenda 0x06.</item>
/// <item><b>G7</b> – 0xA8A5:2255: raport wyjściowy <c>00 55 30 A5 0B 2E 01 01 01</c>,
///   odpowiedź <c>AA 30 …</c>, bajt 8 = poziom, 9 = ładowanie.</item>
/// <item><b>A5 Pro Max</b> – 0x2023:F013 / F015 / F019: raport feature 0 (64 B) na stronie 0xFFFF,
///   trasa 2 / długość 2 / strona 0 / komenda 0x83; odpowiedź z markerem 0xA1, [6] ładowanie, [7] poziom.</item>
/// </list>
/// Uśpiona mysz: odbiornik odpowiada zerami (albo milczy) – wtedy „wyłączona” z ostatnim poziomem.
/// </summary>
public sealed class MchoseSource : IDeviceSource
{
    private const ushort RealtekVid = 0x5253, NewVid = 0x3837, G7Vid = 0xA8A5, A5Vid = 0x2023;
    private const ushort G7Pid = 0x2255;
    private const ushort ConfigPage = 0xFF01;
    private const byte CmdStatus = 0x06;

    private static readonly HashSet<ushort> NewMousePids = [0x100A, 0x100B, 0x4018];
    private static readonly Dictionary<ushort, string> ModelNames = new()
    {
        [0x0031] = "MCHOSE M7 Ultra",
        [0x4018] = "MCHOSE A7 V2 Pro",
    };
    private static readonly Dictionary<ushort, string> A5Pids = new()
    {
        [0xF013] = "MCHOSE A5 Pro Max", [0xF015] = "MCHOSE A5 Pro Max", [0xF019] = "MCHOSE A5 Pro Max",
    };

    public IReadOnlyList<DeviceReport> Poll()
    {
        var reports = new List<DeviceReport>();
        try { PollStatusFamily(RealtekVid, _ => true, reports); } catch (Exception ex) { Log.Write($"MCHOSE 5253: {ex.Message}"); }
        try { PollStatusFamily(NewVid, pid => NewMousePids.Contains(pid), reports); } catch (Exception ex) { Log.Write($"MCHOSE 3837: {ex.Message}"); }
        try { PollG7(reports); } catch (Exception ex) { Log.Write($"MCHOSE G7: {ex.Message}"); }
        try { PollA5(reports); } catch (Exception ex) { Log.Write($"MCHOSE A5: {ex.Message}"); }
        return reports;
    }

    // ───────────── M7 / L7 / A7 / K7 i A7 V2 (komenda 0x06, bajty odwrócone) ─────────────

    private static void PollStatusFamily(ushort vid, Func<ushort, bool> pidFilter, List<DeviceReport> reports)
    {
        foreach (var group in HidDevice.Enumerate(vid)
                     .Where(d => pidFilter(d.ProductId) && d.UsagePage == ConfigPage && d.FeatureReportLength >= 21)
                     .GroupBy(d => d.ProductId))
        {
            var info = group.First();
            string product = HidDevice.GetProductString(info.Path) is { Length: > 0 } p ? p : "MCHOSE";
            (int Level, bool Charging, ushort Model)? status = null;
            using (var dev = HidDevice.OpenForFeatures(info))
            {
                // krótki raport najpierw (jak w dokumentacji), długi jako zapasowy
                foreach (var (report, len) in new[] { ((byte)0x11, 20), ((byte)0x12, 64) })
                {
                    status = QueryStatus(dev, report, len);
                    if (status is not null)
                        break;
                }
            }

            string name = status is { } st && ModelNames.TryGetValue(st.Model, out var known) ? known
                : ModelNames.TryGetValue(info.ProductId, out var byPid) ? byPid
                : product.StartsWith("MCHOSE", StringComparison.OrdinalIgnoreCase) ? product : $"MCHOSE {product}";
            // jedno urządzenie przez odbiornik i na kablu: identyfikator z modelu, który podaje sama mysz
            string id = status is { } s2 ? $"mchose:{vid:X4}:{s2.Model:X4}" : $"mchose:{vid:X4}:{info.ProductId:X4}";
            var kind = Kinds.FromName(name, DeviceKind.Mouse);
            reports.Add(new DeviceReport(id, name, kind, status is { } s3
                ? new BatteryReading(DeviceState.Online, s3.Level, s3.Charging, name)
                : BatteryReading.Offline(name)));
        }
    }

    /// <summary>
    /// Pytanie trzeba ponawiać przy każdej próbie (samo ponowne czytanie zwraca echo żądania);
    /// zwykle prawdziwa odpowiedź przychodzi przy drugiej wymianie.
    /// </summary>
    private static (int Level, bool Charging, ushort Model)? QueryStatus(HidDevice dev, byte report, int len)
    {
        int size = Math.Max(len + 1, dev.Info.FeatureReportLength);
        var req = new byte[size];
        req[0] = report;
        for (int i = 1; i <= len; i++)
            req[i] = 0xFF;            // dane odwrócone: zera → 0xFF
        req[1] = (byte)(CmdStatus ^ 0xFF);

        for (int attempt = 0; attempt < 4; attempt++)
        {
            if (!dev.SetFeature(req))
                return null;
            Thread.Sleep(30);
            var resp = new byte[size];
            resp[0] = report;
            if (dev.GetFeature(resp) && ParseStatus(resp) is { } st)
                return st;
            Thread.Sleep(120);
        }
        return null;
    }

    internal static (int Level, bool Charging, ushort Model)? ParseStatus(byte[] r)
    {
        if (r.Length < 13 || (r[0] != 0x11 && r[0] != 0x12) || r[1] != (CmdStatus ^ 0xFF))
            return null;
        byte P(int i) => (byte)(r[2 + i] ^ 0xFF);
        ushort vid = (ushort)(P(0) | P(1) << 8);
        if (vid != RealtekVid && vid != NewVid)
            return null; // zera (uśpiona mysz) albo echo żądania
        ushort model = (ushort)(P(2) | P(3) << 8);
        int level = P(9);
        bool charging = P(10) != 0;
        return level > 100 ? null : (level, charging, model);
    }

    // ───────────── G7 (A8A5:2255) ─────────────

    private static void PollG7(List<DeviceReport> reports)
    {
        var all = HidDevice.Enumerate(G7Vid).Where(d => d.ProductId == G7Pid).ToList();
        var target = all.FirstOrDefault(d => d.UsagePage == ConfigPage && d.Usage == 0x10 && d.OutputReportLength >= 10);
        if (target is null)
            return;
        const string name = "MCHOSE G7";
        (int, bool)? result = null;
        using (var dev = HidDevice.Open(target))
        {
            dev.Drain();
            var req = new byte[Math.Max(65, target.OutputReportLength)];
            byte[] head = [0x00, 0x55, 0x30, 0xA5, 0x0B, 0x2E, 0x01, 0x01, 0x01];
            head.CopyTo(req, 0);
            if (dev.Write(req))
            {
                var deadline = Environment.TickCount64 + 600;
                while (result is null && Environment.TickCount64 < deadline)
                {
                    if (dev.Read(50) is { } r)
                        result = ParseG7(r);
                }
            }
        }
        reports.Add(new DeviceReport("mchose:g7", name, DeviceKind.Mouse, result is (int lvl, bool ch)
            ? new BatteryReading(DeviceState.Online, lvl, ch, name)
            : BatteryReading.Offline(name)));
    }

    /// <summary>Odpowiedź G7: nagłówek AA 30 (z bajtem numeru raportu na początku albo bez), [8] poziom, [9] ładowanie.</summary>
    internal static (int, bool)? ParseG7(byte[] r)
    {
        int at = r.Length > 1 && r[0] == 0xAA && r[1] == 0x30 ? 0
            : r.Length > 2 && r[1] == 0xAA && r[2] == 0x30 ? 1 : -1;
        return at >= 0 && r.Length > at + 9 && r[at + 8] <= 100 ? (r[at + 8], r[at + 9] != 0) : null;
    }

    // ───────────── A5 Pro Max (2023:F013 / F015 / F019) ─────────────

    private static void PollA5(List<DeviceReport> reports)
    {
        foreach (var group in HidDevice.Enumerate(A5Vid).Where(d => A5Pids.ContainsKey(d.ProductId) && d.FeatureReportLength >= 8)
                     .GroupBy(d => d.ProductId))
        {
            var info = group.OrderBy(d => d.UsagePage == 0xFFFF ? 0 : 1).First();
            string name = A5Pids[group.Key];
            (int, bool)? result = null;
            using (var dev = HidDevice.OpenForFeatures(info))
            {
                int size = Math.Max(65, info.FeatureReportLength);
                var req = new byte[size];
                // [0] = numer raportu 0, potem trasa 2 (mysz), długość 2, strona 0, komenda 0x83
                req[3] = 0x02; req[4] = 0x02; req[5] = 0x00; req[6] = 0x83;
                if (dev.SetFeature(req))
                {
                    Thread.Sleep(34);
                    for (int i = 0; i < 8 && result is null; i++)
                    {
                        if (i == 3)
                            dev.SetFeature(req); // jedno ponowienie w trakcie, jak w sterowniku
                        var resp = new byte[size];
                        if (dev.GetFeature(resp) && ParseA5(resp) is { } v)
                            result = v;
                        else
                            Thread.Sleep(30);
                    }
                }
            }
            reports.Add(new DeviceReport("mchose:a5promax", name, DeviceKind.Mouse, result is (int lvl, bool ch)
                ? new BatteryReading(DeviceState.Online, lvl, ch, name)
                : BatteryReading.Offline(name)));
        }
    }

    internal static (int, bool)? ParseA5(byte[] r)
    {
        int at = r.Length > 0 && r[0] == 0xA1 ? 0 : r.Length > 1 && r[1] == 0xA1 ? 1 : -1;
        if (at < 0 || r.Length < at + 8 || r[at + 4] != 0x00 || r[at + 5] != 0x83)
            return null;
        int level = r[at + 7];
        return level > 100 ? null : (level, r[at + 6] > 0);
    }

    public void Dispose() { }
}
