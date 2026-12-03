using WattWatch.Hid;

namespace WattWatch.Devices;

/// <summary>
/// Słuchawki Razer BlackShark V2 Pro (2023) i pokrewne – protokół "PA" używany przez odbiornik 2.4 GHz.
/// Ramki 64-bajtowe na interfejsie vendor (Usage Page 0xFF00, Report ID 0x02).
/// Format pochodzi z prac społeczności OpenRazer (PR #2862).
/// </summary>
public sealed class RazerHeadsetSource : IDeviceSource
{
    private const ushort VendorId = 0x1532;
    private const byte ReportId = 0x02;
    private const byte TypeRemote = 0x02;
    private const byte TypeQuery = 0x03;
    private const byte CmdRemote = 0xE1;
    internal const byte CmdBattery = 0x21;
    private const byte CmdCharging = 0x2A;

    private static readonly Dictionary<ushort, string> Models = new()
    {
        [0x0555] = "Razer BlackShark V2 Pro",
        [0x0556] = "Razer BlackShark V2 Pro",
        [0x0557] = "Razer BlackShark V2 Pro",
        [0x0583] = "Razer BlackShark V2 Pro",
    };

    public IReadOnlyList<DeviceReport> Poll()
    {
        var reports = new List<DeviceReport>();
        foreach (var info in HidDevice.Enumerate(VendorId)
                     .Where(d => Models.ContainsKey(d.ProductId) && d.UsagePage == 0xFF00 && d.OutputReportLength >= 16)
                     .GroupBy(d => d.ProductId).Select(g => g.First()))
        {
            string name = Models[info.ProductId];
            reports.Add(new DeviceReport($"razer-pa:{info.ProductId:X4}", name, DeviceKind.Headset, Read(info, name)));
        }
        return reports;
    }

    private static BatteryReading Read(HidDeviceInfo info, string name)
    {
        try
        {
            using var dev = HidDevice.Open(info);
            int? battery = Query(dev, CmdBattery);
            if (battery is null)
                return BatteryReading.Offline(name);
            int? charging = Query(dev, CmdCharging);
            SetRemote(dev, false);
            return new BatteryReading(DeviceState.Online, Math.Clamp(battery.Value, 0, 100), charging is > 0, name);
        }
        catch (Exception ex)
        {
            Log.Write($"Razer: {ex.Message}");
            return BatteryReading.Offline(name);
        }
    }

    private static int? Query(HidDevice dev, byte cmd)
    {
        dev.Drain();
        // Po chwili bezczynności łącze radiowe drzemie – pierwsza ramka tylko je budzi.
        SetRemote(dev, true);

        for (int attempt = 0; attempt < 4; attempt++)
        {
            SetRemote(dev, true);
            if (!dev.Write(QueryFrame(cmd)))
                return null;

            var deadline = Environment.TickCount64 + 300;
            while (true)
            {
                int left = (int)(deadline - Environment.TickCount64);
                if (left <= 0)
                    break;
                var r = dev.Read(left);
                if (r is null)
                    break;
                if (ParseReply(r, cmd) is { } v)
                    return v;
            }
        }
        return null;
    }

    /// <summary>Odpowiedź: [12]=echo komendy, [13]=0x01 (ACK), [14]=długość, [15..]=dane.</summary>
    internal static int? ParseReply(byte[] r, byte cmd) =>
        r.Length > 15 && r[0] == ReportId && r[12] == cmd && r[13] == 0x01 ? r[15] : null;

    private static void SetRemote(HidDevice dev, bool on)
    {
        var b = new byte[64];
        b[0] = ReportId; b[1] = 0x80; b[2] = 0x07;
        b[5] = (byte)'P'; b[6] = (byte)'A'; b[7] = 0x0E;
        b[9] = TypeRemote; b[10] = CmdRemote; b[11] = (byte)(on ? 1 : 0);
        dev.Write(b);
        Thread.Sleep(35);
    }

    private static byte[] QueryFrame(byte cmd)
    {
        var b = new byte[64];
        b[0] = ReportId; b[1] = 0x80; b[2] = 0x08;
        b[5] = (byte)'P'; b[6] = (byte)'A'; b[7] = 0x08;
        b[9] = TypeQuery; b[10] = cmd;
        return b;
    }

    public void Dispose() { }
}
