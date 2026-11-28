using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using WattWatch.Hid;

namespace WattWatch;

/// <summary>
/// Raport do zgłoszenia nieobsługiwanego urządzenia: lista urządzeń HID (VID:PID, nazwa produktu,
/// kolekcje i długości raportów) – to wystarcza, żeby dodać obsługę nowego modelu.
/// Celowo BEZ numerów seryjnych, ścieżek urządzeń, adresów Bluetooth i nazw komputera / użytkownika.
/// </summary>
public static class DeviceInfoReport
{
    public static string Build(IEnumerable<DeviceSlot> known)
    {
        var sb = new StringBuilder();
        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "?";
        sb.AppendLine("### WattWatch – device report");
        sb.AppendLine($"WattWatch {version}, {RuntimeInformation.OSDescription}");
        sb.AppendLine();
        sb.AppendLine("**Device I'm missing / not working:** _(write the model here)_");
        sb.AppendLine();
        sb.AppendLine("**Detected by WattWatch:**");
        foreach (var slot in known.OrderBy(s => s.Kind))
            sb.AppendLine($"- {slot.DetectedName} ({slot.Kind}) – {(slot.Online ? slot.PercentText : slot.Reading.State.ToString())}");
        if (!known.Any())
            sb.AppendLine("- (none)");
        sb.AppendLine();
        sb.AppendLine("**HID devices** (VID:PID · usage page/usage · in/out/feature report length · product):");
        sb.AppendLine("```");
        foreach (var group in HidDevice.EnumerateAll()
                     .GroupBy(d => (d.VendorId, d.ProductId))
                     .OrderBy(g => g.Key.VendorId).ThenBy(g => g.Key.ProductId))
        {
            string product = group.Select(d => HidDevice.GetProductString(d.Path)).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "";
            sb.AppendLine($"{group.Key.VendorId:X4}:{group.Key.ProductId:X4}  {product}");
            foreach (var d in group.OrderBy(d => d.UsagePage).ThenBy(d => d.Usage))
                sb.AppendLine($"    {d.UsagePage:X4}/{d.Usage:X4}  in {d.InputReportLength,3}  out {d.OutputReportLength,3}  feat {d.FeatureReportLength,3}");
        }
        sb.AppendLine("```");
        return sb.ToString();
    }
}
