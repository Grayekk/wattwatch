using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// SteelSeries: słuchawki Arctis (Nova 7 / 5 / 3, 7+, GameBuds, starsze Arctis 1 / 7 / 9 / Pro, Nova Pro
/// Wireless) i myszy Rival 3 Wireless / Aerox 3 / 5 / 9 Wireless – bezpośrednio przez USB, działa obok GG.
/// <code>
/// Nova 7:       00 B0 → B0 &lt;łącze 03&gt; &lt;poziom 0..100 lub 0..4&gt; &lt;stan: 00 wył., 01/02 ładuje, 03 bateria&gt;
/// Nova 5 / 3:   00 B0 → B0 &lt;stan 02 = wył.&gt; ? &lt;poziom 0..100&gt; &lt;01 = ładuje&gt;
/// Arctis 7+:    00 B0 → B0 &lt;stan 01 = wył.&gt; &lt;poziom 0..4&gt; &lt;01 = ładuje&gt;
/// GameBuds:     00 B0 → B0 ? ? &lt;stan L&gt; &lt;stan P&gt; &lt;% L&gt; &lt;% P&gt;   (03 = poza etui)
/// Nova Pro:     06 B0 → [6] poziom 0..8, [15] stan: 01 wył., 02 ładuje, 08 bateria
/// Arctis 1/7P:  06 12 → 06 12 &lt;01 = wył.&gt; &lt;poziom&gt;
/// Arctis 7:     06 14 → łącze (03 = połączone), 06 18 → poziom
/// Arctis 9:     00 20 → AA 01 ? &lt;surowy 0x64..0x9A&gt; &lt;01 = ładuje&gt;
/// Pro Wireless: 41 AA → stan (02 wył., 04 wł.), 40 AA → poziom 0..4
/// Rival 3 W.:   00 AA 01 → AA &lt;poziom&gt; ? &lt;ładowanie&gt;  (albo bez echa: &lt;poziom&gt; ? &lt;ładowanie&gt;)
/// Aerox W.:     00 D2 → D2 &lt;bit 7 ładowanie, 1..21 = (n-1)·5%, powyżej 21 = procent&gt;
/// </code>
/// Źródła: Sapd/HeadsetControl, Linux hid-steelseries-arctis.c, flozz/rivalcfg, yurtemre7/steel-mouse,
/// HaloBattery (providers/steelseries.py). Odpowiedzi bez oczekiwanego nagłówka są odrzucane – inny
/// ruch na tej samej kolekcji nie może udawać poziomu.
/// </summary>
public sealed class SteelSeriesSource : IDeviceSource
{
    private const ushort Vid = 0x1038;
    private const ushort ConfigPage = 0xFFC0;
    private const int Timeout = 1000;

    private delegate (int Level, bool Charging, bool Approx)? Parser(byte[] r);
    private delegate (int Level, bool Charging, bool Approx)? Exchange(Func<byte[], Func<byte[], bool>, byte[]?> ask);

    private static readonly Dictionary<ushort, (string Name, Parser Parse)> Headsets = new()
    {
        [0x22A1] = ("Arctis Nova 7", Nova7),
        [0x2202] = ("Arctis Nova 7", Nova7Steps),
        [0x227E] = ("Arctis Nova 7 Gen 2", Nova7),
        [0x2206] = ("Arctis Nova 7x", Nova7Steps),
        [0x2258] = ("Arctis Nova 7x", Nova7),
        [0x229E] = ("Arctis Nova 7x", Nova7),
        [0x22AD] = ("Arctis Nova 7x", Nova7),
        [0x22A4] = ("Arctis Nova 7X", Nova7Steps),
        [0x22A5] = ("Arctis Nova 7X", Nova7),
        [0x223A] = ("Arctis Nova 7 Diablo IV", Nova7Steps),
        [0x22A9] = ("Arctis Nova 7 Diablo IV", Nova7),
        [0x227A] = ("Arctis Nova 7 WoW Edition", Nova7Steps),
        [0x220A] = ("Arctis Nova 7P", Nova7Steps),
        [0x22A7] = ("Arctis Nova 7P", Nova7),
        [0x2298] = ("Arctis Nova 7P", Nova7),
        [0x2232] = ("Arctis Nova 5", Nova5),
        [0x2253] = ("Arctis Nova 5X", Nova5),
        [0x2269] = ("Arctis Nova 3P Wireless", Nova5),
        [0x226D] = ("Arctis Nova 3X Wireless", Nova5),
        [0x220E] = ("Arctis 7+", Arctis7Plus),
        [0x2212] = ("Arctis 7+ PS5", Arctis7Plus),
        [0x2216] = ("Arctis 7+ Xbox", Arctis7Plus),
        [0x2236] = ("Arctis 7+ Destiny", Arctis7Plus),
        [0x230A] = ("Arctis GameBuds", GameBuds),
        [0x2317] = ("Arctis GameBuds X", GameBuds),
    };

    private static readonly Dictionary<ushort, (string Name, bool Aerox)> Mice = new()
    {
        [0x1830] = ("Rival 3 Wireless", false),
        [0x1872] = ("Rival 3 Wireless Gen 2", false),
        [0x1838] = ("Aerox 3 Wireless", true),
        [0x1878] = ("Aerox 3 Wireless CS2", true),
        [0x1852] = ("Aerox 5 Wireless", true),
        [0x185C] = ("Aerox 5 Wireless Destiny 2", true),
        [0x1860] = ("Aerox 5 Wireless Diablo IV", true),
        [0x1858] = ("Aerox 9 Wireless", true),
        [0x1874] = ("Aerox 9 Wireless WoW", true),
    };

    /// <summary>Starsze Arctis: własne żądania na innych interfejsach (strona vendor ≥ 0xFF00 albo podana).</summary>
    private static readonly Dictionary<ushort, (string Name, int[] Interfaces, ushort Page, Exchange Run)> Classic = new()
    {
        [0x12B3] = ("Arctis 1 Wireless", [3], 0xFF43, Arctis1),
        [0x12B6] = ("Arctis 1 Wireless Xbox", [3], 0xFF43, Arctis1),
        [0x12D7] = ("Arctis 7X", [3], 0xFF43, Arctis1),
        [0x12D5] = ("Arctis 7P", [3], 0xFF43, Arctis1),
        [0x12AD] = ("Arctis 7", [5], 0, Arctis7_2018),
        [0x1260] = ("Arctis 7", [5], 0, Arctis7),
        [0x1252] = ("Arctis Pro Wireless 2019", [5], 0, Arctis7),
        [0x12C2] = ("Arctis 9", [0], 0, Arctis9),
        [0x1290] = ("Arctis Pro Wireless", [0], 0, ProWireless),
        [0x12E0] = ("Arctis Nova Pro Wireless", [3, 4], 0, NovaPro),
        [0x12E5] = ("Arctis Nova Pro Wireless X", [3, 4], 0, NovaPro),
    };

    /// <summary>Kolekcja, która odpowiedziała (starsze Arctis mają ich kilka) – pytamy potem tylko ją.</summary>
    private readonly Dictionary<ushort, string> _answered = new();

    public IReadOnlyList<DeviceReport> Poll()
    {
        var reports = new List<DeviceReport>();
        var all = HidDevice.Enumerate(Vid);
        foreach (var group in all.GroupBy(d => d.ProductId))
        {
            ushort pid = group.Key;
            try
            {
                if (Headsets.TryGetValue(pid, out var hs))
                    Add(reports, pid, hs.Name, ConfigCollection(group), Kinds.FromName(hs.Name, DeviceKind.Headset), dev => hs.Parse(Ask(dev, [0x00, 0xB0], r => r.Length > 0 && r[0] == 0xB0) ?? []));
                else if (Mice.TryGetValue(pid, out var m))
                    Add(reports, pid, m.Name, ConfigCollection(group), DeviceKind.Mouse, dev => ReadMouse(dev, m.Aerox));
                else if (Classic.TryGetValue(pid, out var c))
                    PollClassic(reports, pid, c, group);
            }
            catch (Exception ex)
            {
                Log.Write($"SteelSeries {pid:X4}: {ex.Message}");
            }
        }
        return reports;
    }

    private static HidDeviceInfo? ConfigCollection(IEnumerable<HidDeviceInfo> infos) =>
        infos.Where(d => d.UsagePage == ConfigPage && d.Usage == 0x0001)
             .OrderBy(d => d.InterfaceNumber == 3 ? 0 : 1).FirstOrDefault();

    /// <summary>Wyłączone słuchawki / uśpiona mysz: pozycja „wyłączone” z ostatnim poziomem.</summary>
    private static void Add(List<DeviceReport> reports, ushort pid, string model, HidDeviceInfo? info, DeviceKind kind,
        Func<HidDevice, (int Level, bool Charging, bool Approx)?> read)
    {
        if (info is null)
            return;
        string name = $"SteelSeries {model}";
        (int Level, bool Charging, bool Approx)? v;
        using (var dev = HidDevice.Open(info))
            v = read(dev);
        reports.Add(new DeviceReport($"steelseries:{pid:X4}", name, kind,
            v is { } x ? new BatteryReading(DeviceState.Online, x.Level, x.Charging, name, x.Approx) : BatteryReading.Offline(name)));
    }

    /// <summary>Wysyła żądanie i zwraca pierwszą odpowiedź, którą <paramref name="accept"/> uzna (bez wiodącego zera).</summary>
    private static byte[]? Ask(HidDevice dev, byte[] request, Func<byte[], bool> accept, int timeout = Timeout)
    {
        dev.Drain();
        if (!dev.Write(request))
            return null;
        var deadline = Environment.TickCount64 + timeout;
        while (Environment.TickCount64 < deadline)
        {
            if (dev.Read(100) is { } raw && HidDevice.Unprefixed(raw) is var r && accept(r))
                return r;
        }
        return null;
    }

    private static bool Valid(int v, int max = 100) => v >= 0 && v <= max;

    // ───────────── słuchawki na wymianie B0 ─────────────

    internal static (int, bool, bool)? Nova7(byte[] r) =>
        // bajt łącza musi mówić „połączone” – przy wyłączonych słuchawkach odbiornik powtarza stary poziom
        r.Length < 4 || r[0] != 0xB0 || r[1] != 0x03 || r[3] == 0x00 || !Valid(r[2]) ? null : (r[2], r[3] is 0x01 or 0x02, false);

    internal static (int, bool, bool)? Nova7Steps(byte[] r) =>
        Nova7(r) is var (lvl, ch, _) && Valid(lvl, 4) ? (lvl * 25, ch, true) : null;

    internal static (int, bool, bool)? Nova5(byte[] r) =>
        r.Length < 5 || r[0] != 0xB0 || r[1] == 0x02 || !Valid(r[3]) ? null : (r[3], r[4] == 0x01, false);

    internal static (int, bool, bool)? Arctis7Plus(byte[] r) =>
        r.Length < 4 || r[0] != 0xB0 || r[1] == 0x01 || !Valid(r[2], 4) ? null : (r[2] * 25, r[3] == 0x01, true);

    /// <summary>Niższy poziom z wyjętych z etui słuchawek (w etui każda podaje 0%).</summary>
    internal static (int, bool, bool)? GameBuds(byte[] r)
    {
        if (r.Length < 7 || r[0] != 0xB0)
            return null;
        var levels = new[] { 0, 1 }.Where(i => r[3 + i] == 0x03).Select(i => (int)r[5 + i]).ToList();
        return levels.Count == 0 || !levels.All(l => Valid(l)) ? null : (levels.Min(), false, false);
    }

    // ───────────── myszy ─────────────

    private static (int, bool, bool)? ReadMouse(HidDevice dev, bool aerox)
    {
        byte echo = aerox ? (byte)0xD2 : (byte)0xAA;
        byte[] req = new byte[65];
        req[1] = echo;
        if (!aerox)
            req[2] = 0x01;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var r = Ask(dev, req, x => x.Length > 1 && (x[0] == echo || (!aerox && ParseRival(x) is not null)), 600);
            if (r is not null && (aerox ? ParseAerox(r) : ParseRival(r)) is { } v)
                return v;
        }
        return null; // uśpiona mysz (budzi się przy ruchu) albo wyłączona
    }

    /// <summary>Rival 3 Wireless: AA &lt;poziom&gt; ? &lt;ładowanie&gt; albo (rivalcfg) &lt;poziom&gt; ? &lt;ładowanie 0/1&gt;.</summary>
    internal static (int, bool, bool)? ParseRival(byte[] r)
    {
        if (r.Length >= 4 && r[0] == 0xAA)
            return Valid(r[1]) ? (r[1], r[3] != 0, false) : null;
        return r.Length >= 3 && Valid(r[0]) && r[2] is 0 or 1 ? (r[0], r[2] == 1, false) : null;
    }

    /// <summary>Aerox: D2 &lt;bit 7 = ładowanie, 1..21 = (n-1)·5%, powyżej 21 = procent&gt;; 0 = uśpiona.</summary>
    internal static (int, bool, bool)? ParseAerox(byte[] r)
    {
        if (r.Length < 2 || r[0] != 0xD2)
            return null;
        int v = r[1] & 0x7F;
        if (v is <= 0 or > 100)
            return null;
        return (v > 21 ? v : (v - 1) * 5, (r[1] & 0x80) != 0, false);
    }

    // ───────────── starsze Arctis i Nova Pro Wireless ─────────────

    private void PollClassic(List<DeviceReport> reports, ushort pid, (string Name, int[] Interfaces, ushort Page, Exchange Run) c,
        IEnumerable<HidDeviceInfo> infos)
    {
        var candidates = infos.Where(d => c.Interfaces.Contains(d.InterfaceNumber)
                                          && (c.Page != 0 ? d.UsagePage == c.Page : d.UsagePage >= 0xFF00)).ToList();
        if (candidates.Count == 0)
            return;
        if (_answered.TryGetValue(pid, out var known) && candidates.FirstOrDefault(d => d.Path == known) is { } k)
            candidates = [k];

        string name = $"SteelSeries {c.Name}";
        (int Level, bool Charging, bool Approx)? v = null;
        foreach (var info in candidates)
        {
            bool answered = false;
            using (var dev = HidDevice.Open(info))
            {
                v = c.Run((req, accept) =>
                {
                    var r = Ask(dev, req, accept);
                    answered |= r is not null;
                    return r;
                });
                // Pro Wireless: część egzemplarzy chce raportu z wiodącym zerem (HaloBattery #389)
                if (!answered && pid == 0x1290)
                    v = c.Run((req, accept) =>
                    {
                        var r = Ask(dev, [0x00, .. req], accept);
                        answered |= r is not null;
                        return r;
                    });
            }
            if (answered)
            {
                _answered[pid] = info.Path;
                break;
            }
        }
        reports.Add(new DeviceReport($"steelseries:{pid:X4}", name, DeviceKind.Headset,
            v is { } x ? new BatteryReading(DeviceState.Online, x.Level, x.Charging, name, x.Approx) : BatteryReading.Offline(name)));
    }

    private static Func<byte[], bool> Echo(byte a, byte b) => r => r.Length >= 4 && r[0] == a && r[1] == b;

    internal static (int, bool, bool)? Arctis1(Func<byte[], Func<byte[], bool>, byte[]?> ask) =>
        ask([0x06, 0x12], Echo(0x06, 0x12)) is { } r && r[2] != 0x01 && Valid(r[3]) ? (r[3], false, false) : null;

    internal static (int, bool, bool)? Arctis7_2018(Func<byte[], Func<byte[], bool>, byte[]?> ask)
    {
        if (ask([0x06, 0x14], Echo(0x06, 0x14)) is not { } link || link[2] != 0x03)
            return null;
        return ask([0x06, 0x18], Echo(0x06, 0x18)) is { } r ? (Math.Min((int)r[2], 100), false, false) : null;
    }

    /// <summary>Przy wyłączonych słuchawkach poziom to 0 – więc 0 znaczy „brak odczytu”.</summary>
    internal static (int, bool, bool)? Arctis7(Func<byte[], Func<byte[], bool>, byte[]?> ask) =>
        ask([0x06, 0x18], Echo(0x06, 0x18)) is { } r && r[2] != 0 && Valid(r[2]) ? (r[2], false, false) : null;

    internal static (int, bool, bool)? Arctis9(Func<byte[], Func<byte[], bool>, byte[]?> ask)
    {
        var r = ask([0x00, 0x20], x => x.Length >= 5 && x[0] is 0xAA or 0x55);
        if (r is null || r[0] != 0xAA || r[1] != 0x01)
            return null;
        int raw = Math.Clamp((int)r[3], 0x64, 0x9A);
        return ((raw - 0x64) * 100 / (0x9A - 0x64), r[4] == 0x01, false);
    }

    internal static (int, bool, bool)? ProWireless(Func<byte[], Func<byte[], bool>, byte[]?> ask)
    {
        var pad = new byte[29];
        var state = ask([0x41, 0xAA, .. pad], r => r.Length >= 1 && r[0] is 0x02 or 0x04);
        if (state is null || state[0] == 0x02)
            return null;
        return ask([0x40, 0xAA, .. pad], r => r.Length >= 1 && Valid(r[0], 4)) is { } lvl ? (lvl[0] * 25, false, true) : null;
    }

    /// <summary>Nova Pro Wireless: 06 B0 → [6] poziom 0..8, [15] stan 01 wył. / 02 ładuje / 08 bateria.</summary>
    internal static (int, bool, bool)? NovaPro(Func<byte[], Func<byte[], bool>, byte[]?> ask)
    {
        var r = ask([0x06, 0xB0], x => x.Length >= 16 && x[15] is 0x01 or 0x02 or 0x08);
        if (r is null || r[15] == 0x01 || !Valid(r[6], 8))
            return null;
        return (r[6] * 100 / 8, r[15] == 0x02, true);
    }

    public void Dispose() { }
}
