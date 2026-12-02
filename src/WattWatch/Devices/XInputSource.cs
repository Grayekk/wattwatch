using System.Runtime.InteropServices;

namespace WattWatch.Devices;

/// <summary>
/// Pady Xbox (Series X|S, One, Elite) i inne zgodne z XInput – przez Xbox Wireless Adapter, kabel USB
/// lub Bluetooth. XInput podaje tylko 4 poziomy baterii (pusta / niska / średnia / pełna), więc procent
/// jest przybliżony. Pad na kablu raportuje się jako „przewodowy” – wtedy bez poziomu, ale z ładowaniem.
/// </summary>
public sealed class XInputSource : IDeviceSource
{
    private const uint ErrorSuccess = 0;
    private const byte DevTypeGamepad = 0;
    private const byte TypeDisconnected = 0x00, TypeWired = 0x01, TypeUnknown = 0xFF;

    // 0 pusta, 1 niska, 2 średnia, 3 pełna → przybliżony procent (HaloBattery)
    private static readonly int[] Levels = [5, 20, 55, 100];

    private bool _available = true;

    public IReadOnlyList<DeviceReport> Poll()
    {
        var reports = new List<DeviceReport>();
        if (!_available)
            return reports;
        try
        {
            for (uint i = 0; i < 4; i++)
            {
                if (XInputGetState(i, out _) != ErrorSuccess)
                    continue; // brak pada w tym slocie
                if (XInputGetBatteryInformation(i, DevTypeGamepad, out var bat) != ErrorSuccess)
                    continue;

                string name = L.XboxPad + (i > 0 ? $" {i + 1}" : "");
                BatteryReading reading = bat.BatteryType switch
                {
                    TypeDisconnected => BatteryReading.Offline(name),
                    TypeWired => new BatteryReading(DeviceState.Online, null, Charging: true, Name: name),
                    // Bluetooth często zwraca „nieznany” – wtedy baterię poda BluetoothSource (Windows)
                    TypeUnknown => BatteryReading.Offline(name),
                    _ => new BatteryReading(DeviceState.Online, Levels[Math.Min(bat.BatteryLevel, (byte)3)], false, name, Approximate: true),
                };
                if (bat.BatteryType == TypeUnknown)
                    continue;
                reports.Add(new DeviceReport($"xinput:{i}", name, DeviceKind.Gamepad, reading));
            }
            // 8BitDo Ultimate 2 na odbiorniku: EightBitDoSource podał już dokładny procent – nie pokazujemy
            // tego samego pada drugi raz jako „Pad Xbox” (gdy wszystkie pady XInput to takie odbiorniki)
            int covered = EightBitDoSource.XInputPadsCovered;
            if (covered > 0 && reports.Count(r => r.Reading.State == DeviceState.Online) <= covered)
                reports.Clear();
        }
        catch (DllNotFoundException)
        {
            _available = false; // system bez xinput1_4 (bardzo stare Windows) – po prostu bez padów
        }
        catch (EntryPointNotFoundException)
        {
            _available = false;
        }
        return reports;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint PacketNumber;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short ThumbLX, ThumbLY, ThumbRX, ThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputBatteryInformation
    {
        public byte BatteryType;
        public byte BatteryLevel;
    }

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetState(uint userIndex, out XInputState state);

    [DllImport("xinput1_4.dll")]
    private static extern uint XInputGetBatteryInformation(uint userIndex, byte devType, out XInputBatteryInformation info);

    public void Dispose() { }
}
