namespace TrackerBaterii;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\TrackerBaterii.SingleInstance", out bool first);
        if (!first)
            return; // już działa

        Application.ThreadException += (_, e) => Log.Write($"Nieobsłużony wyjątek UI: {e.Exception}");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write($"Nieobsłużony wyjątek: {e.ExceptionObject}");

        ApplicationConfiguration.Initialize();
        Log.Write("Start aplikacji");
        Application.Run(new TrayApp());
    }
}
