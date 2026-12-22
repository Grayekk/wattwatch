using System.Runtime.InteropServices;

namespace WattWatch.UI;

/// <summary>Monitor, na którym użytkownik postawił widget, i jego obszar z tamtej chwili.</summary>
public sealed class WidgetMonitor
{
    /// <summary>Stały identyfikator monitora od Windows (nie „DISPLAY1” – te numery potrafią się zamienić).</summary>
    public string Id { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public Rectangle Bounds => new(X, Y, Width, Height);

    public static WidgetMonitor From(MonitorArea m) => new()
    {
        Id = m.Id, X = m.Bounds.X, Y = m.Bounds.Y, Width = m.Bounds.Width, Height = m.Bounds.Height,
    };
}

/// <summary>Podłączony monitor: stały identyfikator i obszar na pulpicie wirtualnym.</summary>
public readonly record struct MonitorArea(string Id, Rectangle Bounds);

/// <summary>
/// Położenie widgetu liczone względem jego monitora. Współrzędne pulpitu wirtualnego same nie wystarczą:
/// zmiana rozdzielczości jednego monitora przesuwa pozostałe i ten sam punkt wypada w innym miejscu.
/// </summary>
internal static class WidgetPlacement
{
    /// <summary>Monitor widgetu wśród podłączonych; null – odłączony.</summary>
    public static MonitorArea? FindHome(WidgetMonitor saved, IReadOnlyList<MonitorArea> monitors)
    {
        foreach (var m in monitors)
            if (m.Id.Equals(saved.Id, StringComparison.OrdinalIgnoreCase))
                return m;
        // Ten sam ekran w innym gnieździe ma nowy identyfikator – poznajemy go po niezmienionym obszarze.
        foreach (var m in monitors)
            if (m.Bounds == saved.Bounds)
                return m;
        return null;
    }

    /// <summary>
    /// Miejsce na monitorze: ta sama odległość od jego rogu, a gdy zmieniła się jego własna rozdzielczość –
    /// to samo miejsce proporcjonalnie (widget przy krawędzi zostaje przy krawędzi). Zawsze w całości na ekranie.
    /// </summary>
    public static Point Locate(Point savedLocation, WidgetMonitor saved, Rectangle home, Size widget) => new(
        Axis(savedLocation.X - saved.X, saved.Width, home.Left, home.Width, widget.Width),
        Axis(savedLocation.Y - saved.Y, saved.Height, home.Top, home.Height, widget.Height));

    private static int Axis(int offset, int oldLength, int start, int length, int widget)
    {
        int free = Math.Max(0, length - widget), oldFree = oldLength - widget;
        if (length != oldLength && oldFree > 0)
            offset = (int)Math.Round((double)offset * free / oldFree);
        return start + Math.Clamp(offset, 0, free);
    }

    /// <summary>Monitor, na którym leży największa część prostokąta; null – leży poza wszystkimi.</summary>
    public static MonitorArea? MostlyOn(Rectangle r, IReadOnlyList<MonitorArea> monitors)
    {
        MonitorArea? best = null;
        long bestArea = 0;
        foreach (var m in monitors)
        {
            var i = Rectangle.Intersect(m.Bounds, r);
            long area = (long)i.Width * i.Height;
            if (area > bestArea)
                (best, bestArea) = (m, area);
        }
        return best;
    }

    public static IReadOnlyList<MonitorArea> Connected() =>
        Screen.AllScreens.Select(s => new MonitorArea(StableId(s.DeviceName), s.Bounds)).ToArray();

    private static string StableId(string adapter)
    {
        var d = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        for (int i = 0; EnumDisplayDevices(adapter, i, ref d, 1 /* EDD_GET_DEVICE_INTERFACE_NAME */); i++)
        {
            if ((d.Flags & 1 /* DISPLAY_DEVICE_ACTIVE */) != 0 && !string.IsNullOrEmpty(d.Id))
                return d.Id;
            d.Size = Marshal.SizeOf<DisplayDevice>();
        }
        return adapter;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string adapter, int index, ref DisplayDevice device, int flags);
}
