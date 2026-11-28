using Microsoft.Win32;

namespace WattWatch;

/// <summary>
/// Reaguje od razu, gdy coś się zmienia w urządzeniach: wpięcie / odpięcie odbiornika lub kabla,
/// połączenie / rozłączenie Bluetooth (WM_DEVICECHANGE → DBT_DEVNODES_CHANGED) oraz wybudzenie
/// komputera ze snu. Dzięki temu nawet przy odświeżaniu co godzinę włączone urządzenie pojawia się
/// po ~2 s, a nie dopiero przy następnym zaplanowanym odczycie.
/// </summary>
/// <remarks>
/// Komunikaty rozgłoszeniowe trafiają tylko do okien najwyższego poziomu (nie do okien „message-only”),
/// dlatego tworzymy niewidoczne okno. Zdarzenia przychodzą seriami – odczyt jest odraczany (debounce).
/// </remarks>
public sealed class DeviceWatcher : NativeWindow, IDisposable
{
    private const int WM_DEVICECHANGE = 0x0219;
    private const int DBT_DEVNODES_CHANGED = 0x0007;
    private const int DBT_DEVICEARRIVAL = 0x8000;
    private const int DBT_DEVICEREMOVECOMPLETE = 0x8004;

    private readonly System.Windows.Forms.Timer _debounce = new() { Interval = 2000 };
    private readonly Action _onChange;

    public DeviceWatcher(Action onChange)
    {
        _onChange = onChange;
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            _onChange();
        };
        CreateHandle(new CreateParams { Caption = "WattWatch.DeviceWatcher" }); // niewidoczne okno najwyższego poziomu
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    /// <summary>Odczyt za chwilę (kolejne zdarzenia w tym czasie przesuwają termin).</summary>
    public void Trigger(int delayMs = 2000)
    {
        _debounce.Stop();
        _debounce.Interval = delayMs;
        _debounce.Start();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_DEVICECHANGE && (int)m.WParam is DBT_DEVNODES_CHANGED or DBT_DEVICEARRIVAL or DBT_DEVICEREMOVECOMPLETE)
            Trigger();
        base.WndProc(ref m);
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        // Po wybudzeniu odbiorniki i Bluetooth potrzebują chwili na ponowne połączenie.
        if (e.Mode == PowerModes.Resume)
            Trigger(5000);
    }

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        _debounce.Dispose();
        DestroyHandle();
    }
}
