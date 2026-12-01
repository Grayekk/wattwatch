namespace WattWatch;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        bool afterUpdate = args.Contains("--updated");
        using var mutex = new Mutex(false, @"Local\WattWatch.SingleInstance");
        bool owned;
        try
        {
            // Po aktualizacji poprzednia wersja jeszcze się zamyka – czekamy na nią do 15 s.
            owned = mutex.WaitOne(afterUpdate ? TimeSpan.FromSeconds(15) : TimeSpan.Zero);
        }
        catch (AbandonedMutexException)
        {
            owned = true; // poprzednia instancja zakończyła się nagle – blokada jest nasza
        }
        if (!owned)
            return; // już działa

        Application.ThreadException += (_, e) => Log.Write($"Nieobsłużony wyjątek UI: {e.Exception}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write($"Nieobsłużony wyjątek: {e.ExceptionObject}");

        ApplicationConfiguration.Initialize();
        Log.Write($"Start aplikacji (wersja {Updater.CurrentVersion}{(afterUpdate ? ", po aktualizacji" : "")})");
        Task.Run(Updater.CleanupOldVersion);
        try
        {
            Application.Run(new TrayApp(updateNow: args.Contains("--update")));
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }
}
