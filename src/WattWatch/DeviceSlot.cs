using WattWatch.Devices;

namespace WattWatch;

/// <summary>Stan jednego urządzenia: zapamiętane dane (nazwa, rodzaj, ustawienia, historia) + bieżący odczyt.</summary>
public sealed class DeviceSlot(string id, KnownDevice known)
{
    private static readonly DateTime Epoch = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private const int MaxSamples = 400;

    public string Id { get; } = id;
    public KnownDevice Known { get; } = known;
    public BatteryReading Reading { get; private set; } = BatteryReading.NotFound;
    public bool LowBatteryNotified { get; set; }
    public bool ChargedNotified { get; set; }

    /// <summary>Nazwa wyświetlana: nadana przez użytkownika albo podana przez urządzenie.</summary>
    public string Name => string.IsNullOrWhiteSpace(Known.CustomName) ? Known.Name : Known.CustomName!;
    public string DetectedName => Known.Name;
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
        if (reading.State != DeviceState.Online)
            return;
        if (reading.Percent is int p)
        {
            Known.LastPercent = p;
            RecordSample(p, reading.Charging, reading.Approximate);
        }
        Known.LastSeen = DateTime.Now;
    }

    /// <summary>Urządzenie zniknęło z systemu (odbiornik odłączony, Bluetooth rozłączony).</summary>
    public void MarkNotFound() => Reading = BatteryReading.NotFound;

    // ───────────── Szacowanie czasu pracy ─────────────

    /// <summary>Historia rozładowania od ostatniego ładowania – próbka tylko przy zmianie poziomu.</summary>
    private void RecordSample(int percent, bool charging, bool approximate)
    {
        var h = Known.History;
        // Ładowanie (albo poziom wyższy niż ostatnio – czyli było ładowane) zaczyna historię od nowa.
        if (charging || approximate || (h.Count > 0 && percent > h[^1][1]))
        {
            h.Clear();
            if (charging || approximate)
                return;
        }
        if (h.Count > 0 && h[^1][1] == percent)
            return;
        h.Add([(int)(DateTime.UtcNow - Epoch).TotalMinutes, percent]);
        if (h.Count > MaxSamples)
            h.RemoveRange(0, h.Count - MaxSamples);
    }

    /// <summary>
    /// Szacowany czas do rozładowania (regresja liniowa próbek z ostatnich 72 h od ostatniego ładowania).
    /// Liczony w czasie kalendarzowym – uwzględnia przerwy, w których urządzenie było wyłączone,
    /// więc odpowiada na pytanie „za ile dni trzeba będzie naładować”. null = za mało danych.
    /// </summary>
    public TimeSpan? EstimatedRemaining
    {
        get
        {
            if (!Online || Reading.Charging || Reading.Percent is not int current || current <= 0)
                return null;
            int now = (int)(DateTime.UtcNow - Epoch).TotalMinutes;
            var pts = Known.History.Where(x => now - x[0] <= 72 * 60).ToList();
            if (pts.Count < 3)
                return null;
            int span = pts[^1][0] - pts[0][0];
            int drop = pts[0][1] - pts[^1][1];
            if (span < 60 || drop < 3)
                return null; // za krótko / za mały spadek, żeby coś sensownie powiedzieć

            double mx = pts.Average(x => (double)x[0]), my = pts.Average(x => (double)x[1]);
            double sxy = pts.Sum(x => (x[0] - mx) * (x[1] - my)), sxx = pts.Sum(x => (x[0] - mx) * (x[0] - mx));
            if (sxx <= 0)
                return null;
            double slopePerMinute = sxy / sxx;
            if (slopePerMinute >= -0.0001)
                return null;
            double minutes = current / -slopePerMinute;
            return minutes > 60 * 24 * 60 ? null : TimeSpan.FromMinutes(minutes);
        }
    }

    public string? EstimateText => EstimatedRemaining is TimeSpan t ? L.Remaining(t) : null;

    // ───────────── Teksty ─────────────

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
        DeviceState.Online when Reading.Percent is null && Reading.Note is { } note => note,
        DeviceState.Online => (Reading.Percent is null ? "" : (Reading.Approximate ? $"{L.Approx} " : "") + $"{Reading.Percent}%")
                              + (Reading.Charging ? (Reading.Percent is null ? L.Charging : $" ({L.Charging})") : "")
                              + (EstimateText is { } est ? $", {est}" : ""),
        DeviceState.Offline => L.StatusOffline(LastKnownPercent, LastSeenText),
        _ => L.StatusNotFound(LastKnownPercent, LastSeenText),
    };

    /// <summary>Krótki opis pod nazwą (karta w menu, widget): „Mysz · ładowanie”, „Mysz · ok. 3 dni”.</summary>
    public string ShortStatus => Reading.State switch
    {
        DeviceState.Online when Reading.Charging => $"{KindLabel} · {L.Charging}",
        DeviceState.Online when Reading.Percent is null && Reading.Note is { } note => $"{KindLabel} · {note}",
        DeviceState.Online when EstimateText is { } est => $"{KindLabel} · {est}",
        DeviceState.Online when Reading.Percent <= 15 => $"{KindLabel} · {L.LowLevel}",
        DeviceState.Online => KindLabel,
        DeviceState.Offline => LastSeen is null ? $"{KindLabel} · {L.Off}" : $"{KindLabel} · {L.OffLastSeen(LastSeenText)}",
        _ => LastSeen is null ? $"{KindLabel} · {L.NoReceiver}" : $"{KindLabel} · {L.OffLastSeen(LastSeenText)}",
    };
}
