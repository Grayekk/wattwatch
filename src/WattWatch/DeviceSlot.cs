using WattWatch.Devices;

namespace WattWatch;

/// <summary>Stan jednego urządzenia: zapamiętane dane (nazwa, rodzaj, ostatni poziom) + bieżący odczyt.</summary>
public sealed class DeviceSlot(string id, KnownDevice known)
{
    public string Id { get; } = id;
    public KnownDevice Known { get; } = known;
    public BatteryReading Reading { get; private set; } = BatteryReading.NotFound;
    public bool LowBatteryNotified { get; set; }

    public string Name => Known.Name;
    public DeviceKind Kind => Known.KindOverride ?? Known.Kind;
    public DeviceKind DetectedKind => Known.Kind;
    public int? LastKnownPercent => Known.LastPercent;
    public DateTime? LastSeen => Known.LastSeen;
    public bool Online => Reading.State == DeviceState.Online;

    public void Update(BatteryReading reading, string name, DeviceKind kind)
    {
        Reading = reading;
        Known.Name = name;
        Known.Kind = kind;
        if (reading.State == DeviceState.Online)
        {
            if (reading.Percent is int p)
                Known.LastPercent = p;
            Known.LastSeen = DateTime.Now;
        }
    }

    /// <summary>Urządzenie zniknęło z systemu (odbiornik odłączony, Bluetooth rozłączony).</summary>
    public void MarkNotFound() => Reading = BatteryReading.NotFound;

    public string KindLabel => Kind switch
    {
        DeviceKind.Mouse => L.Mouse,
        DeviceKind.Keyboard => L.Keyboard,
        DeviceKind.Gamepad => L.Gamepad,
        DeviceKind.Earbuds => L.Earbuds,
        _ => L.Headset,
    };

    public string LastSeenText => LastSeen is DateTime t
        ? (t.Date == DateTime.Today ? t.ToString("HH:mm") : t.ToString("dd.MM HH:mm"))
        : "";

    /// <summary>Procent do wyświetlenia (z „~”, gdy urządzenie podaje tylko przybliżenie).</summary>
    public string PercentText
    {
        get
        {
            int? p = Online ? Reading.Percent : LastKnownPercent;
            if (p is null)
                return Online && Reading.Charging ? "USB" : "–";
            return (Online && Reading.Approximate ? "~" : "") + $"{p}%";
        }
    }

    /// <summary>Pełny opis stanu – do dymka ikony i logu.</summary>
    public string StatusText => Reading.State switch
    {
        DeviceState.Online => (Reading.Percent is null ? "" : (Reading.Approximate ? $"{L.Approx} " : "") + $"{Reading.Percent}%")
                              + (Reading.Charging ? (Reading.Percent is null ? L.Charging : $" ({L.Charging})") : ""),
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
        _ => LastSeen is null ? $"{KindLabel} · {L.NoReceiver}" : $"{KindLabel} · {L.OffLastSeen(LastSeenText)}",
    };
}
