using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace WattWatch.UI;

/// <summary>
/// Drobne, krótkie animacje (pojawianie się menu, podświetlenia, przełączniki, paski baterii).
/// Aplikacja rysuje je sama, więc działają także przy wyłączonych „Efektach animacji” Windows –
/// decyduje wyłącznie przełącznik „Płynne animacje” w menu.
/// </summary>
/// <remarks>
/// Klatki wyznacza odświeżanie ekranu (DwmFlush), a nie zegar okienkowy, który tyka nierówno co 15–30 ms.
/// Wątek zegara śpi, gdy nic się nie porusza – w spoczynku animacje nie zużywają procesora.
/// </remarks>
public static class Anim
{
    /// <summary>Ustawienie „Płynne animacje”.</summary>
    public static bool Enabled { get; set; } = true;

    /// <summary>Wygładzenie „ease-out” – szybki start, miękkie zatrzymanie.</summary>
    public static double EaseOut(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);

    /// <summary>
    /// Wywołuje <paramref name="step"/> z postępem 0→1 (po wygładzeniu, chyba że <paramref name="linear"/>)
    /// przez <paramref name="ms"/> milisekund na wątku UI. Bez animacji – od razu wartość 1. Zwraca uchwyt do przerwania.
    /// </summary>
    public static IDisposable Run(int ms, Action<double> step, Action? done = null, bool linear = false)
    {
        if (!Enabled || ms <= 0 || SynchronizationContext.Current is not { } ui)
        {
            step(1);
            done?.Invoke();
            return Running.None;
        }
        var run = new Running(Stopwatch.GetTimestamp(), ms, step, done, linear);
        step(0);
        Active.Add(run);
        FrameClock.Start(ui);
        return run;
    }

    /// <summary>Trwające animacje – używane tylko na wątku UI.</summary>
    private static readonly List<Running> Active = [];

    /// <summary>Jedna klatka wszystkich animacji. Zwraca false, gdy nic już się nie porusza.</summary>
    private static bool Frame()
    {
        foreach (var run in Active.ToArray())
        {
            if (run.Stopped)
                continue;
            double t = Math.Min(1, Stopwatch.GetElapsedTime(run.Start).TotalMilliseconds / run.Ms);
            if (t >= 1)
                run.Dispose(); // przed krokiem: błąd w kroku nie może powtarzać się co klatkę
            run.Step(run.Linear ? t : EaseOut(t));
            if (t >= 1)
                run.Done?.Invoke();
        }
        return Active.Count > 0;
    }

    private sealed class Running(long start, int ms, Action<double> step, Action? done, bool linear) : IDisposable
    {
        public static readonly Running None = new(0, 1, _ => { }, null, false) { Stopped = true };

        public long Start => start;
        public int Ms => ms;
        public Action<double> Step => step;
        public Action? Done => done;
        public bool Linear => linear;
        public bool Stopped { get; private set; }

        public void Dispose()
        {
            if (Stopped)
                return;
            Stopped = true;
            Active.Remove(this);
        }
    }

    /// <summary>Wątek w tle wysyłający klatki w rytmie odświeżania ekranu – tylko gdy coś się porusza.</summary>
    private static class FrameClock
    {
        private static readonly ManualResetEventSlim Moving = new(false);
        private static SynchronizationContext? _ui;
        private static Thread? _thread;
        private static int _pending;

        /// <summary>Najkrótszy odstęp klatek – na ekranach 144 Hz i szybszych wystarcza co druga.</summary>
        private const double MinFrameMs = 8;

        public static void Start(SynchronizationContext ui)
        {
            _ui = ui;
            Moving.Set();
            if (_thread is not null)
                return;
            _thread = new Thread(Loop) { IsBackground = true, Name = "Animacje" };
            _thread.Start();
        }

        private static void Loop()
        {
            long last = 0;
            while (true)
            {
                Moving.Wait();
                long before = Stopwatch.GetTimestamp();
                // Wygaszony ekran / blokada sesji: DwmFlush wraca od razu albo z błędem – nie kręcimy się w kółko.
                if (DwmFlush() != 0 || Stopwatch.GetElapsedTime(before).TotalMilliseconds < 0.5)
                    Thread.Sleep(5);
                if (Stopwatch.GetElapsedTime(last).TotalMilliseconds < MinFrameMs)
                    continue;
                // Poprzednia klatka jeszcze się rysuje – pomijamy tę, zamiast zapychać kolejkę okna.
                if (Interlocked.Exchange(ref _pending, 1) == 1)
                    continue;
                last = Stopwatch.GetTimestamp();
                try { _ui!.Post(static _ => Tick(), null); }
                catch (InvalidOperationException) { return; } // aplikacja się zamyka
            }
        }

        private static void Tick()
        {
            try
            {
                if (!Frame())
                    Moving.Reset(); // ten sam wątek co Start(), więc nowa animacja się nie zgubi
            }
            finally
            {
                Volatile.Write(ref _pending, 0);
            }
        }
    }

    public static Color Blend(Color a, Color b, double t) => Color.FromArgb(
        (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
        (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    [DllImport("dwmapi.dll")]
    private static extern int DwmFlush();
}

/// <summary>Płynne podświetlanie pozycji menu pod kursorem (pojawia się szybko, gaśnie odrobinę wolniej).</summary>
public static class Hover
{
    private sealed class State
    {
        public bool On;
        public double Value;
        public IDisposable? Run;
    }

    private static readonly ConditionalWeakTable<ToolStripItem, State> States = new();

    /// <summary>Siła podświetlenia 0…1; wywoływane przy malowaniu – samo zauważa zmianę zaznaczenia.</summary>
    public static double Of(ToolStripItem item)
    {
        bool on = item.Enabled && (item.Selected || item.Pressed);
        var state = States.GetOrCreateValue(item);
        if (state.On == on)
            return state.Value;
        state.On = on;
        state.Run?.Dispose();
        double from = state.Value, to = on ? 1 : 0;
        state.Run = Anim.Run(on ? 80 : 160, t =>
        {
            state.Value = from + (to - from) * t;
            item.Invalidate();
        });
        return state.Value;
    }

    /// <summary>Po zamknięciu menu – żeby przy następnym otwarciu stare podświetlenie nie gasło na oczach.</summary>
    public static void Reset(ToolStrip strip)
    {
        foreach (ToolStripItem item in strip.Items)
            if (States.TryGetValue(item, out var state))
            {
                state.Run?.Dispose();
                States.Remove(item);
            }
    }
}
