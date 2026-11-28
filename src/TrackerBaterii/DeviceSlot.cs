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

    public string KindLabel => Provider.Kind == DeviceKind.Mouse ? L.Mouse : L.Headset;

    public string LastSeenText => LastSeen is DateTime t
        ? (t.Date == DateTime.Today ? t.ToString("HH:mm") : t.ToString("dd.MM HH:mm"))
        : "";

    /// <summary>Pełny opis stanu – do dymka ikony i logu.</summary>
    public string StatusText => Reading.State switch
    {
        DeviceState.Online => $"{Reading.Percent}%" + (Reading.Charging ? $" ({L.Charging})" : ""),
        DeviceState.Offline => L.StatusOffline(LastKnownPercent, LastSeenText),
        _ => L.StatusNotFound(LastKnownPercent, LastSeenText),
    };

    /// <summary>Krótki opis pod nazwą (karta w menu, widget): „Mysz · ładowanie”.</summary>
    public string ShortStatus => Reading.State switch
    {
        DeviceState.Online when Reading.Charging => $"{KindLabel} · {L.Charging}",
        DeviceState.Online when Reading.Percent <= 15 => $"{KindLabel} · {L.LowLevel}",
        DeviceState.Online => KindLabel,
        DeviceState.Offline => LastSeen is null ? $"{KindLabel} · {L.Off}" : $"{KindLabel} · {L.OffLastSeen(LastSeenText)}",
        _ => $"{KindLabel} · {L.NoReceiver}",
    };
}
