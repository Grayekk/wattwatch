using TrackerBaterii.Devices;

namespace TrackerBaterii;

/// <summary>Stan jednego śledzonego urządzenia (ostatni odczyt, ostatni znany poziom).</summary>
public sealed class DeviceSlot
{
    public DeviceSlot(IBatteryProvider provider, LastKnown? restored)
    {
        Provider = provider;
        Name = provider.DefaultName;
        if (restored is not null)
        {
            LastKnownPercent = restored.Percent;
            LastSeen = restored.Time;
            Name = restored.Name;
        }
    }

    public IBatteryProvider Provider { get; }
    public BatteryReading Reading { get; private set; } = BatteryReading.NotFound;
    public int? LastKnownPercent { get; private set; }
    public DateTime? LastSeen { get; private set; }
    public string Name { get; private set; }
    public bool LowBatteryNotified { get; set; }

    public string Key => Provider.Kind.ToString();

    public void Update(BatteryReading reading)
    {
        Reading = reading;
        if (reading.Name is { Length: > 0 } n)
            Name = n;
        if (reading.State == DeviceState.Online)
        {
            LastKnownPercent = reading.Percent;
            LastSeen = DateTime.Now;
        }
    }

    public string KindLabel => Provider.Kind == DeviceKind.Mouse ? "Mysz" : "Słuchawki";

    public string LastSeenText => LastSeen is DateTime t
        ? (t.Date == DateTime.Today ? t.ToString("HH:mm") : t.ToString("dd.MM HH:mm"))
        : "";

    public string StatusText => Reading.State switch
    {
        DeviceState.Online => $"{Reading.Percent}%" + (Reading.Charging ? " (ładowanie)" : ""),
        DeviceState.Offline => LastKnownPercent is int p
            ? $"uśpione – ostatnio {p}% ({LastSeenText})"
            : "wyłączone lub uśpione",
        _ => LastKnownPercent is int q
            ? $"odbiornik odłączony – ostatnio {q}% ({LastSeenText})"
            : "nie podłączono odbiornika",
    };
}
