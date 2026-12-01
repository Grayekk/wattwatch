using System.Runtime.InteropServices;

namespace WattWatch.UI;

/// <summary>
/// Drobne, krótkie animacje (pojawianie się menu, przełączniki, paski baterii).
/// Wyłączone, gdy w Windows wyłączono „Efekty animacji” (Ustawienia → Ułatwienia dostępu → Efekty wizualne).
/// </summary>
public static class Anim
{
    private const uint SPI_GETCLIENTAREAANIMATION = 0x1042;

    /// <summary>Windows: „Pokaż animacje w systemie Windows”.</summary>
    public static bool Enabled
    {
        get
        {
            try
            {
                bool on = true;
                return !SystemParametersInfo(SPI_GETCLIENTAREAANIMATION, 0, ref on, 0) || on;
            }
            catch
            {
                return true;
            }
        }
    }

    /// <summary>Wygładzenie „ease-out” – szybki start, miękkie zatrzymanie.</summary>
    public static double EaseOut(double t) => 1 - Math.Pow(1 - Math.Clamp(t, 0, 1), 3);

    /// <summary>
    /// Wywołuje <paramref name="step"/> z postępem 0→1 (po wygładzeniu) przez <paramref name="ms"/> milisekund
    /// na wątku UI. Bez animacji – od razu wartość 1. Zwraca uchwyt do przerwania.
    /// </summary>
    public static IDisposable Run(int ms, Action<double> step, Action? done = null)
    {
        if (!Enabled || ms <= 0)
        {
            step(1);
            done?.Invoke();
            return Stopper.None;
        }
        var start = Environment.TickCount64;
        var timer = new System.Windows.Forms.Timer { Interval = 15 };
        var stopper = new Stopper(timer);
        timer.Tick += (_, _) =>
        {
            double t = (Environment.TickCount64 - start) / (double)ms;
            step(EaseOut(t));
            if (t >= 1)
            {
                stopper.Dispose();
                done?.Invoke();
            }
        };
        step(0);
        timer.Start();
        return stopper;
    }

    private sealed class Stopper(System.Windows.Forms.Timer? timer) : IDisposable
    {
        public static readonly Stopper None = new(null);
        private System.Windows.Forms.Timer? _timer = timer;

        public void Dispose()
        {
            _timer?.Stop();
            _timer?.Dispose();
            _timer = null;
        }
    }

    public static Color Blend(Color a, Color b, double t) => Color.FromArgb(
        (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
        (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);
}
