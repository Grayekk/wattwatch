namespace TrackerBaterii.Devices;

public enum DeviceKind { Mouse, Headset }

public enum DeviceState
{
    /// <summary>Odbiornik / urządzenie nie jest podłączone do komputera.</summary>
    NotFound,
    /// <summary>Odbiornik jest, ale urządzenie nie odpowiada (wyłączone albo uśpione).</summary>
    Offline,
    Online,
}

public sealed record BatteryReading(DeviceState State, int? Percent = null, bool Charging = false, string? Name = null)
{
    public static BatteryReading NotFound { get; } = new(DeviceState.NotFound);
    public static BatteryReading Offline(string? name = null) => new(DeviceState.Offline, Name: name);
}

public interface IBatteryProvider : IDisposable
{
    DeviceKind Kind { get; }

    /// <summary>Domyślna nazwa wyświetlana, zanim urządzenie poda swoją.</summary>
    string DefaultName { get; }

    /// <summary>Odczyt blokujący – wywoływany z wątku w tle.</summary>
    BatteryReading Read();
}
