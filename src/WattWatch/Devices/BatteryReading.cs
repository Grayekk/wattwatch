namespace WattWatch.Devices;

public enum DeviceKind { Mouse, Keyboard, Headset, Earbuds, Gamepad }

public enum DeviceState
{
    /// <summary>Urządzenia nie widać (odbiornik odłączony, Bluetooth rozłączony).</summary>
    NotFound,
    /// <summary>Odbiornik jest, ale urządzenie nie odpowiada (wyłączone / uśpione / poza zasięgiem).</summary>
    Offline,
    Online,
}

/// <param name="Approximate">Urządzenie podaje tylko przybliżony poziom (np. pad Xbox: 4 stopnie).</param>
/// <param name="Note">Krótka uwaga zamiast poziomu (np. pad PS przez Bluetooth: „poziom przy Steam lub grze”).</param>
public sealed record BatteryReading(
    DeviceState State,
    int? Percent = null,
    bool Charging = false,
    string? Name = null,
    bool Approximate = false,
    string? Note = null)
{
    public static BatteryReading NotFound { get; } = new(DeviceState.NotFound);
    public static BatteryReading Offline(string? name = null) => new(DeviceState.Offline, Name: name);
}

/// <summary>Jedno urządzenie widziane w tej chwili przez źródło.</summary>
/// <param name="Id">Stały identyfikator (ten sam po restarcie i np. po przełączeniu myszy z odbiornika na kabel).</param>
public sealed record DeviceReport(string Id, string Name, DeviceKind Kind, BatteryReading Reading);

/// <summary>Źródło urządzeń jednego producenta / jednej technologii. Wywoływane z wątku w tle.</summary>
public interface IDeviceSource : IDisposable
{
    IReadOnlyList<DeviceReport> Poll();
}

public static class Kinds
{
    /// <summary>Rodzaj urządzenia zgadywany z nazwy – gdy protokół go nie podaje.</summary>
    public static DeviceKind FromName(string name, DeviceKind fallback)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("controller") || n.Contains("gamepad") || n.Contains("xbox") || n.Contains("dualsense") ||
            n.Contains("dualshock") || n.Contains("joy-con") || n.Contains("8bitdo") || n.Contains("pad "))
            return DeviceKind.Gamepad;
        if (n.Contains("mouse") || n.Contains("mysz"))
            return DeviceKind.Mouse;
        if (n.Contains("keyboard") || n.Contains("klawiatura") || n.Contains("keys"))
            return DeviceKind.Keyboard;
        // douszne: „buds” (MeloBuds, Galaxy Buds, Pixel Buds…), AirPods, „TWS”, „in-ear”
        if (n.Contains("buds") || n.Contains("pods") || n.Contains("tws") || n.Contains("in-ear") ||
            n.Contains("earphone") || n.Contains("douszne"))
            return DeviceKind.Earbuds;
        if (n.Contains("headset") || n.Contains("headphone") || n.Contains("słuchawki"))
            return DeviceKind.Headset;
        return fallback;
    }
}
