using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace WattWatch.Hid;

/// <summary>Opis jednej kolekcji HID (Windows tworzy osobną ścieżkę dla każdej kolekcji).</summary>
public sealed record HidDeviceInfo(
    string Path,
    ushort VendorId,
    ushort ProductId,
    ushort UsagePage,
    ushort Usage,
    int InputReportLength,
    int OutputReportLength,
    int FeatureReportLength = 0)
{
    private const string BluetoothHidService = "{00001124-0000-1000-8000-00805f9b34fb}";

    /// <summary>Połączenie przez Bluetooth (ścieżki BT mają „vid&amp;” i GUID usługi HID zamiast „vid_”).</summary>
    public bool IsBluetooth => Path.Contains(BluetoothHidService, StringComparison.OrdinalIgnoreCase)
                               || Path.Contains("vid&", StringComparison.OrdinalIgnoreCase);

    /// <summary>Numer interfejsu USB z „&amp;mi_XX” w ścieżce (urządzenie jednointerfejsowe = 0).</summary>
    public int InterfaceNumber
    {
        get
        {
            int i = Path.IndexOf("&mi_", StringComparison.OrdinalIgnoreCase);
            return i >= 0 && i + 6 <= Path.Length &&
                   int.TryParse(Path.AsSpan(i + 4, 2), System.Globalization.NumberStyles.HexNumber, null, out int n) ? n : 0;
        }
    }

    /// <summary>
    /// Instancja urządzenia bez numeru kolekcji: „…#8&amp;1234abcd&amp;0&amp;0000#…” → „8&amp;1234abcd&amp;0”.
    /// Wspólna dla wszystkich kolekcji jednego urządzenia, stała dopóki siedzi w tym samym porcie.
    /// </summary>
    public string Instance
    {
        get
        {
            var parts = Path.Split('#');
            if (parts.Length < 3)
                return Path.ToLowerInvariant();
            string inst = parts[2].ToLowerInvariant();
            int cut = inst.LastIndexOf('&');
            return cut > 0 ? inst[..cut] : inst;
        }
    }
}

/// <summary>Minimalna obsługa HID przez Win32 (SetupAPI + hid.dll), bez zewnętrznych bibliotek.</summary>
public sealed class HidDevice : IDisposable
{
    private readonly SafeFileHandle _handle;

    public HidDeviceInfo Info { get; }

    private HidDevice(HidDeviceInfo info, SafeFileHandle handle)
    {
        Info = info;
        _handle = handle;
    }

    /// <summary>Wszystkie urządzenia HID w systemie (do raportu o nieobsługiwanym urządzeniu).</summary>
    public static List<HidDeviceInfo> EnumerateAll() => Enumerate(null);

    public static List<HidDeviceInfo> Enumerate(ushort vendorId) => Enumerate((ushort?)vendorId);

    /// <summary>Nazwa produktu zapisana w urządzeniu (np. „USB Receiver”).</summary>
    public static string? GetProductString(string path)
    {
        using var h = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
            IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
        if (h.IsInvalid)
            return null;
        var buf = new byte[256];
        return Native.HidD_GetProductString(h, buf, buf.Length)
            ? System.Text.Encoding.Unicode.GetString(buf).TrimEnd('\0').Trim()
            : null;
    }

    /// <summary>Numer seryjny zapisany w urządzeniu (pady przez Bluetooth: adres MAC).</summary>
    public static string? GetSerialString(string path)
    {
        using var h = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
            IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
        if (h.IsInvalid)
            return null;
        var buf = new byte[256];
        return Native.HidD_GetSerialNumberString(h, buf, buf.Length)
            ? System.Text.Encoding.Unicode.GetString(buf).TrimEnd('\0').Trim()
            : null;
    }

    /// <summary>
    /// Raport wejściowy tak, jak go podaje hidapi: bez wiodącego zera, gdy urządzenie nie numeruje
    /// raportów. Dzięki temu przesunięcia z dokumentacji (HeadsetControl, HaloBattery) pasują 1:1.
    /// </summary>
    public static byte[] Unprefixed(byte[] report) => report.Length > 1 && report[0] == 0 ? report[1..] : report;

    private static List<HidDeviceInfo> Enumerate(ushort? vendorId)
    {
        var result = new List<HidDeviceInfo>();
        string? vidTag = vendorId is ushort v ? $"vid_{v:x4}" : null;

        Native.HidD_GetHidGuid(out Guid hidGuid);
        IntPtr set = Native.SetupDiGetClassDevs(ref hidGuid, null, IntPtr.Zero,
            Native.DIGCF_PRESENT | Native.DIGCF_DEVICEINTERFACE);
        if (set == Native.INVALID_HANDLE_VALUE)
            return result;

        try
        {
            var ifData = new Native.SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf<Native.SP_DEVICE_INTERFACE_DATA>() };
            for (uint i = 0; Native.SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, i, ref ifData); i++)
            {
                string? path = GetInterfacePath(set, ref ifData);
                if (path is null || (vidTag is not null && !path.Contains(vidTag, StringComparison.OrdinalIgnoreCase)))
                    continue;

                var info = QueryInfo(path);
                if (info is not null && (vendorId is null || info.VendorId == vendorId))
                    result.Add(info);
            }
        }
        finally
        {
            Native.SetupDiDestroyDeviceInfoList(set);
        }

        return result;
    }

    private static string? GetInterfacePath(IntPtr set, ref Native.SP_DEVICE_INTERFACE_DATA ifData)
    {
        Native.SetupDiGetDeviceInterfaceDetail(set, ref ifData, IntPtr.Zero, 0, out int required, IntPtr.Zero);
        if (required <= 0)
            return null;

        IntPtr detail = Marshal.AllocHGlobal(required);
        try
        {
            // cbSize struktury SP_DEVICE_INTERFACE_DETAIL_DATA_W: 8 na x64, 6 na x86
            Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
            if (!Native.SetupDiGetDeviceInterfaceDetail(set, ref ifData, detail, required, out _, IntPtr.Zero))
                return null;
            return Marshal.PtrToStringUni(detail + 4);
        }
        finally
        {
            Marshal.FreeHGlobal(detail);
        }
    }

    private static HidDeviceInfo? QueryInfo(string path)
    {
        // Dostęp 0 wystarcza do odczytu atrybutów i działa także dla urządzeń otwartych na wyłączność.
        using var h = Native.CreateFile(path, 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
            IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
        if (h.IsInvalid)
            return null;

        var attrs = new Native.HIDD_ATTRIBUTES { Size = Marshal.SizeOf<Native.HIDD_ATTRIBUTES>() };
        if (!Native.HidD_GetAttributes(h, ref attrs))
            return null;

        if (!Native.HidD_GetPreparsedData(h, out IntPtr preparsed))
            return null;
        try
        {
            if (Native.HidP_GetCaps(preparsed, out Native.HIDP_CAPS caps) != Native.HIDP_STATUS_SUCCESS)
                return null;
            return new HidDeviceInfo(path, attrs.VendorID, attrs.ProductID, caps.UsagePage, caps.Usage,
                caps.InputReportByteLength, caps.OutputReportByteLength, caps.FeatureReportByteLength);
        }
        finally
        {
            Native.HidD_FreePreparsedData(preparsed);
        }
    }

    /// <summary>
    /// Uchwyt tylko do raportów „feature” (HidD_SetFeature / HidD_GetFeature), bez trybu overlapped.
    /// Kolekcje myszy i klawiatury Windows trzyma na wyłączność – wtedy działa jedynie dostęp 0,
    /// który do raportów feature wystarcza.
    /// </summary>
    public static HidDevice OpenForFeatures(HidDeviceInfo info)
    {
        foreach (uint access in new[] { Native.GENERIC_READ | Native.GENERIC_WRITE, 0u })
        {
            var h = Native.CreateFile(info.Path, access, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE,
                IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            if (!h.IsInvalid)
                return new HidDevice(info, h);
            h.Dispose();
        }
        throw new Win32Exception(Marshal.GetLastWin32Error(), $"Nie można otworzyć {info.Path}");
    }

    /// <summary>Wysyła raport feature (pierwszy bajt = Report ID).</summary>
    public bool SetFeature(byte[] report) => Native.HidD_SetFeature(_handle, report, report.Length);

    /// <summary>Odczytuje raport feature do bufora (pierwszy bajt = Report ID, ustawiony przez wywołującego).</summary>
    public bool GetFeature(byte[] buffer) => Native.HidD_GetFeature(_handle, buffer, buffer.Length);

    public static HidDevice Open(HidDeviceInfo info)
    {
        var h = Native.CreateFile(info.Path, Native.GENERIC_READ | Native.GENERIC_WRITE,
            Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING,
            Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
        if (h.IsInvalid)
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"Nie można otworzyć {info.Path}");
        return new HidDevice(info, h);
    }

    /// <summary>Wysyła raport wyjściowy (pierwszy bajt = Report ID). Dopełnia zerami do długości z deskryptora.</summary>
    public bool Write(ReadOnlySpan<byte> report, int timeoutMs = 1000)
    {
        var buf = new byte[Math.Max(Info.OutputReportLength, report.Length)];
        report.CopyTo(buf);
        return Transfer(write: true, buf, timeoutMs) is not null;
    }

    /// <summary>Czyta jeden raport wejściowy. Zwraca null po przekroczeniu czasu.</summary>
    public byte[]? Read(int timeoutMs)
    {
        var buf = new byte[Info.InputReportLength];
        return Transfer(write: false, buf, timeoutMs);
    }

    /// <summary>Wyrzuca raporty zalegające w buforze sterownika.</summary>
    public void Drain()
    {
        for (int i = 0; i < 64 && Read(1) is not null; i++) { }
    }

    private byte[]? Transfer(bool write, byte[] data, int timeoutMs)
    {
        IntPtr buf = Marshal.AllocHGlobal(data.Length);
        IntPtr ovPtr = Marshal.AllocHGlobal(Marshal.SizeOf<NativeOverlapped>());
        using var evt = new ManualResetEvent(false);
        try
        {
            if (write)
                Marshal.Copy(data, 0, buf, data.Length);

            var ov = new NativeOverlapped { EventHandle = evt.SafeWaitHandle.DangerousGetHandle() };
            Marshal.StructureToPtr(ov, ovPtr, false);

            bool ok = write
                ? Native.WriteFile(_handle, buf, data.Length, IntPtr.Zero, ovPtr)
                : Native.ReadFile(_handle, buf, data.Length, IntPtr.Zero, ovPtr);

            if (!ok)
            {
                int err = Marshal.GetLastWin32Error();
                if (err != Native.ERROR_IO_PENDING)
                    return null;

                if (!evt.WaitOne(timeoutMs))
                {
                    Native.CancelIoEx(_handle, ovPtr);
                    Native.GetOverlappedResult(_handle, ovPtr, out _, true); // czekamy aż anulowanie się zakończy
                    return null;
                }
            }

            if (!Native.GetOverlappedResult(_handle, ovPtr, out int transferred, false))
                return null;

            if (write)
                return data;

            var result = new byte[transferred];
            Marshal.Copy(buf, result, 0, transferred);
            return result;
        }
        finally
        {
            Marshal.FreeHGlobal(ovPtr);
            Marshal.FreeHGlobal(buf);
        }
    }

    public void Dispose() => _handle.Dispose();

    private static class Native
    {
        public const int DIGCF_PRESENT = 0x02;
        public const int DIGCF_DEVICEINTERFACE = 0x10;
        public const uint GENERIC_READ = 0x80000000;
        public const uint GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 0x1;
        public const uint FILE_SHARE_WRITE = 0x2;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        public const int ERROR_IO_PENDING = 997;
        public const int HIDP_STATUS_SUCCESS = 0x00110000;
        public static readonly IntPtr INVALID_HANDLE_VALUE = new(-1);

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDD_ATTRIBUTES
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [DllImport("hid.dll")]
        public static extern void HidD_GetHidGuid(out Guid hidGuid);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetAttributes(SafeFileHandle device, ref HIDD_ATTRIBUTES attributes);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr preparsedData);

        [DllImport("hid.dll")]
        public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetProductString(SafeFileHandle device, byte[] buffer, int length);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetSerialNumberString(SafeFileHandle device, byte[] buffer, int length);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_SetFeature(SafeFileHandle device, byte[] buffer, int length);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetFeature(SafeFileHandle device, byte[] buffer, int length);

        [DllImport("hid.dll")]
        public static extern int HidP_GetCaps(IntPtr preparsedData, out HIDP_CAPS capabilities);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, string? enumerator, IntPtr hwndParent, int flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData,
            ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet,
            ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr deviceInterfaceDetailData,
            int deviceInterfaceDetailDataSize, out int requiredSize, IntPtr deviceInfoData);

        [DllImport("setupapi.dll")]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode,
            IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(SafeFileHandle file, IntPtr buffer, int numberOfBytesToRead,
            IntPtr numberOfBytesRead, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(SafeFileHandle file, IntPtr buffer, int numberOfBytesToWrite,
            IntPtr numberOfBytesWritten, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(SafeFileHandle file, IntPtr overlapped,
            out int numberOfBytesTransferred, bool wait);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIoEx(SafeFileHandle file, IntPtr overlapped);
    }
}
