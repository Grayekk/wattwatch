using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// Pady w trybie Nintendo Switch przez Bluetooth: Pro Controller, Joy-Cony – i pady 8BitDo / inne,
/// które w trybie Switch udają Pro Controllera (057E:2009).
/// <code>
/// raporty 0x21 (odpowiedź na podkomendę), 0x30, 0x31:  [0] id  [1] licznik  [2] bateria i połączenie
/// starsze 4 bity bajtu 2:  bity 3..1 = poziom 0..8 co 2 (8 pełna, 6 średnia, 4 niska, 2 krytyczna), bit 0 = ładowanie
/// </code>
/// Najpierw tylko słuchamy (gdy Steam przełączył pada w tryb pełny, raporty 0x30 niosą baterię).
/// Inaczej wysyłamy jedną podkomendę tylko do odczytu – 0x02 „informacje o urządzeniu” – z neutralną
/// wibracją (00 01 40 40), więc pad nie drga i nie zmienia trybu; nagłówek odpowiedzi 0x21 niesie baterię.
/// USB pomijamy: na kablu pad się ładuje, a protokół USB wymaga zmiany stanu (uzgodnienie 0x80 0x02).
/// Źródła: SDL (SDL_hidapi_switch.c), dekuNukem/Nintendo_Switch_Reverse_Engineering, HaloBattery (nintendo.py).
/// </summary>
public sealed class SwitchSource : IDeviceSource
{
    private const ushort NintendoVid = 0x057E;

    private static readonly Dictionary<ushort, string> Models = new()
    {
        [0x2006] = "Joy-Con (L)",
        [0x2007] = "Joy-Con (R)",
        [0x2009] = "Pro Controller (Switch)",
    };

    private byte _counter;

    public IReadOnlyList<DeviceReport> Poll()
    {
        var reports = new List<DeviceReport>();
        foreach (var pad in HidDevice.Enumerate(NintendoVid)
                     .Where(d => Models.ContainsKey(d.ProductId) && d.IsBluetooth && d.InputReportLength > 0)
                     .GroupBy(d => d.Instance))
        {
            var info = pad.First();
            string name = Models[info.ProductId];
            BatteryReading reading;
            try
            {
                reading = Read(info, name);
            }
            catch (Exception ex)
            {
                Log.Write($"Switch {info.ProductId:X4}: {ex.Message}");
                reading = new BatteryReading(DeviceState.Online, Name: name, Note: L.LevelUnavailable);
            }
            string serial = HidDevice.GetSerialString(info.Path) is { Length: > 0 } s ? s : info.Instance;
            string id = $"switch:{info.ProductId:X4}:{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(serial)))[..12].ToLowerInvariant()}";
            reports.Add(new DeviceReport(id, name, DeviceKind.Gamepad, reading));
        }
        return reports;
    }

    private BatteryReading Read(HidDeviceInfo info, string name)
    {
        using var dev = HidDevice.Open(info);

        // 1) nasłuch – może pad już nadaje pełne raporty
        if (Wait(dev, 150) is { } heard)
            return Reading(heard, name);

        // 2) podkomenda 0x02 (tylko odczyt), ponowiona raz
        for (int attempt = 0; attempt < 2; attempt++)
        {
            byte[] req = [0x01, (byte)(_counter++ & 0x0F), 0x00, 0x01, 0x40, 0x40, 0x00, 0x01, 0x40, 0x40, 0x02];
            if (!dev.Write(req))
                break;
            if (Wait(dev, 350) is { } b)
                return Reading(b, name);
        }
        return new BatteryReading(DeviceState.Online, Name: name, Note: L.LevelUnavailable);
    }

    /// <summary>Bajt 2 pierwszego raportu 0x21 / 0x30 / 0x31 w podanym czasie.</summary>
    private static byte? Wait(HidDevice dev, int ms)
    {
        var deadline = Environment.TickCount64 + ms;
        while (Environment.TickCount64 < deadline)
        {
            if (dev.Read(50) is { Length: > 2 } r && r[0] is 0x21 or 0x30 or 0x31)
                return r[2];
        }
        return null;
    }

    /// <summary>Poziom 0..8 → 0 / 25 / 50 / 75 / 100% (przybliżony, jak w SDL).</summary>
    internal static BatteryReading Reading(byte b, string name)
    {
        int nibble = b >> 4;
        int level = Math.Min(nibble & 0x0E, 8);
        return new BatteryReading(DeviceState.Online, level * 100 / 8, (nibble & 0x01) != 0, name, Approximate: true);
    }

    public void Dispose() { }
}
