using System.Runtime.InteropServices;

namespace WattWatch.Devices;

/// <summary>
/// Urządzenia Bluetooth, których poziom baterii zna sam Windows (to, co widać w Ustawieniach → Bluetooth):
/// słuchawki i douszne (HFP), myszy, klawiatury, pady. Odczyt właściwości urządzeń przez SetupAPI –
/// bez łączenia się z urządzeniem i bez uprawnień administratora.
/// </summary>
/// <remarks>
/// Bateria: właściwość {104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2 na węźle usługi (np. „Hands-Free AG”).
/// Połączenie: {83DA6326-97A6-4088-9453-A1923F573B29} 15 (DEVPKEY_Device_IsConnected) na głównym węźle urządzenia.
/// Po rozłączeniu Windows trzyma ostatnią wartość – dlatego liczy się tylko stan połączenia.
/// </remarks>
public sealed class BluetoothSource : IDeviceSource
{
    private static readonly DevPropKey Battery = new(new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), 2);
    private static readonly DevPropKey IsConnected = new(new Guid("83DA6326-97A6-4088-9453-A1923F573B29"), 15);
    private static readonly DevPropKey Address = new(new Guid("2BD67D8B-8BEB-48D5-87E0-6CDA3428040A"), 1);
    private static readonly DevPropKey ClassOfDevice = new(new Guid("2BD67D8B-8BEB-48D5-87E0-6CDA3428040A"), 10);
    private static readonly DevPropKey FriendlyName = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
    private static readonly DevPropKey DeviceDesc = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 2);

    private sealed class Entry
    {
        public int? Battery;
        public bool Connected;
        public string? Name;
        public uint? Cod;
    }

    public IReadOnlyList<DeviceReport> Poll()
    {
        var byAddress = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        // BTHENUM: klasyczny Bluetooth; BTHLE / BTHLEDEVICE: Bluetooth Low Energy
        foreach (string enumerator in new[] { "BTHENUM", "BTHLE", "BTHLEDEVICE" })
            Collect(enumerator, byAddress);

        var reports = new List<DeviceReport>();
        foreach (var (addr, e) in byAddress)
        {
            if (e.Battery is null)
                continue;
            string name = e.Name ?? $"Bluetooth {addr}";
            // Klasa Bluetooth nie odróżnia słuchawek nausznych od dousznych – rozstrzyga nazwa.
            var kind = KindFromCod(e.Cod) is { } k and not DeviceKind.Headset ? k : Kinds.FromName(name, DeviceKind.Headset);
            var reading = e.Connected
                ? new BatteryReading(DeviceState.Online, Math.Clamp(e.Battery.Value, 0, 100), false, name)
                : BatteryReading.Offline(name);
            reports.Add(new DeviceReport($"bt:{addr}", name, kind, reading));
        }
        return reports;
    }

    /// <summary>Rodzaj z klasy urządzenia Bluetooth (Class of Device).</summary>
    private static DeviceKind? KindFromCod(uint? cod)
    {
        if (cod is not uint c)
            return null;
        uint major = (c >> 8) & 0x1F, minor = (c >> 2) & 0x3F;
        return major switch
        {
            0x04 => DeviceKind.Headset,                          // audio / wideo
            0x05 when (minor & 0x20) != 0 => DeviceKind.Mouse,   // peryferia: wskaźnik
            0x05 when (minor & 0x10) != 0 => DeviceKind.Keyboard,
            0x05 when (minor & 0x0F) is 1 or 2 => DeviceKind.Gamepad,
            _ => null,
        };
    }

    private static void Collect(string enumerator, Dictionary<string, Entry> byAddress)
    {
        IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, enumerator, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
        if (set == new IntPtr(-1))
            return;
        try
        {
            var data = new SP_DEVINFO_DATA { cbSize = Marshal.SizeOf<SP_DEVINFO_DATA>() };
            for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref data); i++)
            {
                string? addr = GetString(set, ref data, Address);
                if (string.IsNullOrEmpty(addr))
                    continue;
                if (!byAddress.TryGetValue(addr, out var e))
                    byAddress[addr] = e = new Entry();

                if (GetByte(set, ref data, Battery) is byte b)
                    e.Battery = b;
                if (GetBool(set, ref data, IsConnected) == true)
                    e.Connected = true;
                e.Cod ??= GetUInt(set, ref data, ClassOfDevice);

                // Nazwa z głównego węzła urządzenia (BTHENUM\DEV_… / BTHLE\DEV_…), a nie z usługi („… Hands-Free AG”).
                string? instance = GetInstanceId(set, ref data);
                if (instance is not null && instance.Contains("\\DEV_", StringComparison.OrdinalIgnoreCase))
                    e.Name = GetString(set, ref data, FriendlyName) ?? GetString(set, ref data, DeviceDesc) ?? e.Name;
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
    }

    // ───────────── SetupAPI ─────────────

    private const int DIGCF_PRESENT = 0x2, DIGCF_ALLCLASSES = 0x4;
    private const uint DEVPROP_TYPE_BYTE = 0x3, DEVPROP_TYPE_UINT32 = 0x7, DEVPROP_TYPE_BOOLEAN = 0x11, DEVPROP_TYPE_STRING = 0x12;

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct DevPropKey(Guid Fmtid, uint Pid);

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public int cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    private static byte[]? GetRaw(IntPtr set, ref SP_DEVINFO_DATA data, DevPropKey key, out uint type)
    {
        var k = key;
        var buf = new byte[512];
        if (!SetupDiGetDevicePropertyW(set, ref data, ref k, out type, buf, buf.Length, out int size, 0))
            return null;
        return buf[..size];
    }

    private static byte? GetByte(IntPtr set, ref SP_DEVINFO_DATA d, DevPropKey k) =>
        GetRaw(set, ref d, k, out uint t) is { Length: >= 1 } b && t == DEVPROP_TYPE_BYTE ? b[0] : null;

    private static uint? GetUInt(IntPtr set, ref SP_DEVINFO_DATA d, DevPropKey k) =>
        GetRaw(set, ref d, k, out uint t) is { Length: >= 4 } b && t == DEVPROP_TYPE_UINT32 ? BitConverter.ToUInt32(b) : null;

    private static bool? GetBool(IntPtr set, ref SP_DEVINFO_DATA d, DevPropKey k) =>
        GetRaw(set, ref d, k, out uint t) is { Length: >= 1 } b && t == DEVPROP_TYPE_BOOLEAN ? b[0] != 0 : null;

    private static string? GetString(IntPtr set, ref SP_DEVINFO_DATA d, DevPropKey k) =>
        GetRaw(set, ref d, k, out uint t) is { Length: >= 2 } b && t == DEVPROP_TYPE_STRING
            ? System.Text.Encoding.Unicode.GetString(b).TrimEnd('\0').Trim()
            : null;

    private static string? GetInstanceId(IntPtr set, ref SP_DEVINFO_DATA d)
    {
        var sb = new char[400];
        return SetupDiGetDeviceInstanceIdW(set, ref d, sb, sb.Length, out int len) ? new string(sb, 0, Math.Max(0, len - 1)) : null;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, string enumerator, IntPtr hwndParent, int flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SP_DEVINFO_DATA data);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref SP_DEVINFO_DATA data, ref DevPropKey key,
        out uint type, byte[] buffer, int bufferSize, out int requiredSize, int flags);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref SP_DEVINFO_DATA data, char[] buffer, int size, out int required);

    [DllImport("setupapi.dll")]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

    public void Dispose() { }
}
