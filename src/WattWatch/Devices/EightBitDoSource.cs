using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// Pady 8BitDo. W trybie X (XInput) czyta je <see cref="XInputSource"/>, w trybie Switch –
/// <see cref="SwitchSource"/>. Tutaj:
/// <list type="bullet">
/// <item><b>Tryb D (DirectInput)</b> – Pro 2 / Pro 3 / SN30 Pro / SF30 Pro / Ultimate 2 (VID 2DC8): poziom jest tylko
///   w „rozszerzonym” raporcie (Bluetooth 0x01, USB 0x04; Pro 3 zawsze 0x04, Ultimate 2 zawsze 0x01),
///   bajt 14: bity 0–6 = procent, bit 7 = ładowanie. Przełączenie w ten tryb (feature 0x06) psuje gry
///   na DirectInput, więc WattWatch tylko słucha – poziom jest, gdy Steam / gra już go włączyły.</item>
/// <item><b>Ultimate 2 na odbiorniku 2,4 GHz w trybie X</b> (2DC8:310B): kolekcja FF7A:0001, zapytanie
///   <c>81 04 21 01 00 00 06</c> → odpowiedź <c>02 04 04 00 21 01 …</c>, bajt 18 = procent. Dokładniej niż
///   4 stopnie XInput, więc ten pad nie jest pokazywany drugi raz jako „Pad Xbox”.</item>
/// </list>
/// Źródła: SDL (SDL_hidapi_8bitdo.c), MiguelSanzBr/8bitdo-ultimate2-linux, HaloBattery (eightbitdo*.py).
/// </summary>
public sealed class EightBitDoSource : IDeviceSource
{
    private const ushort Vid = 0x2DC8;
    private const ushort Ultimate2Dongle = 0x310B;
    private const int BatteryByte = 14;

    private static readonly Dictionary<ushort, string> DInput = new()
    {
        [0x6000] = "8BitDo SF30 Pro", [0x6100] = "8BitDo SF30 Pro",
        [0x6001] = "8BitDo SN30 Pro", [0x6101] = "8BitDo SN30 Pro",
        [0x6003] = "8BitDo Pro 2", [0x6006] = "8BitDo Pro 2",
        [0x6009] = "8BitDo Pro 3",
        [0x6012] = "8BitDo Ultimate 2",
    };

    /// <summary>Ile odbiorników Ultimate 2 (tryb X) odpowiedziało – XInputSource pomija wtedy tyle samo padów.</summary>
    public static volatile int XInputPadsCovered;

    public IReadOnlyList<DeviceReport> Poll()
    {
        var reports = new List<DeviceReport>();
        var all = HidDevice.Enumerate(Vid);
        int covered = 0;

        int index = 0;
        foreach (var dongle in all.Where(d => d.ProductId == Ultimate2Dongle && d.UsagePage == 0xFF7A && d.Usage == 0x0001)
                     .GroupBy(d => d.Instance).OrderBy(g => g.Key))
        {
            string suffix = index++ == 0 ? "" : $":{index}";
            const string name = "8BitDo Ultimate 2";
            int? level = null;
            try
            {
                level = ReadDongle(dongle.First());
            }
            catch (Exception ex)
            {
                Log.Write($"8BitDo 310B: {ex.Message}");
            }
            if (level is not null)
                covered++;
            reports.Add(new DeviceReport($"8bitdo:310b{suffix}", name, DeviceKind.Gamepad,
                level is int l ? new BatteryReading(DeviceState.Online, l, false, name) : BatteryReading.Offline(name)));
        }
        XInputPadsCovered = covered;

        foreach (var pad in all.Where(d => DInput.ContainsKey(d.ProductId) && d.UsagePage == 0x01 && d.Usage is 0x04 or 0x05)
                     .GroupBy(d => (d.ProductId, d.Instance)))
        {
            var info = pad.First();
            string name = DInput[info.ProductId];
            BatteryReading reading;
            try
            {
                reading = Listen(info, name);
            }
            catch (Exception ex)
            {
                Log.Write($"8BitDo {info.ProductId:X4}: {ex.Message}");
                reading = new BatteryReading(DeviceState.Online, Name: name, Note: L.LevelUnavailable);
            }
            reports.Add(new DeviceReport($"8bitdo:{info.ProductId:X4}:{(info.IsBluetooth ? "bt" : "usb")}", name, DeviceKind.Gamepad, reading));
        }
        return reports;
    }

    private static int? ReadDongle(HidDeviceInfo info)
    {
        using var dev = HidDevice.Open(info);
        dev.Drain();
        if (!dev.Write([0x81, 0x04, 0x21, 0x01, 0x00, 0x00, 0x06]))
            return null;
        var deadline = Environment.TickCount64 + 800;
        while (Environment.TickCount64 < deadline)
        {
            if (dev.Read(150) is not { } r)
                continue;
            if (IsDongleReply(r))
                return ParseDongle(r);
        }
        return null; // pad wyłączony – odbiornik nie odpowiada
    }

    /// <summary>Odpowiedź odbiornika Ultimate 2: <c>02 04 04 00 21 01 …</c>, bajt 18 = procent.</summary>
    internal static bool IsDongleReply(byte[] r) =>
        r.Length > 18 && r[0] == 0x02 && r[1] == 0x04 && r[2] == 0x04 && r[3] == 0x00 && r[4] == 0x21 && r[5] == 0x01;

    internal static int? ParseDongle(byte[] r) => IsDongleReply(r) && r[18] <= 100 ? r[18] : null;

    /// <summary>Bajt 14 rozszerzonego raportu: bity 0–6 = procent, bit 7 = ładowanie; 0 = dopełnienie, nie 0%.</summary>
    internal static (int Level, bool Charging)? ParseExtended(byte b)
    {
        int level = b & 0x7F;
        return level is >= 1 and <= 100 ? (level, (b & 0x80) != 0) : null;
    }

    /// <summary>Tylko nasłuch rozszerzonego raportu; zero w bajcie 14 to dopełnienie zwykłego raportu, nie 0%.</summary>
    private static BatteryReading Listen(HidDeviceInfo info, string name)
    {
        byte rid = info.ProductId switch
        {
            0x6009 => 0x04,
            0x6012 => 0x01,
            _ => info.IsBluetooth ? (byte)0x01 : (byte)0x04,
        };
        using var dev = HidDevice.Open(info);
        var deadline = Environment.TickCount64 + 1000;
        while (Environment.TickCount64 < deadline)
        {
            if (dev.Read(200) is not { } r || r.Length <= BatteryByte || r[0] != rid)
                continue;
            if (ParseExtended(r[BatteryByte]) is var (level, charging))
                return new BatteryReading(DeviceState.Online, level, charging, name);
        }
        return new BatteryReading(DeviceState.Online, Name: name, Note: L.LevelWithSteam);
    }

    public void Dispose() { }
}
