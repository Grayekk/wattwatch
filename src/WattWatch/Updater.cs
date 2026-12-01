using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace WattWatch;

/// <summary>
/// Aktualizacje z GitHuba: sprawdzenie najnowszego wydania (API GitHuba, bez żadnych danych o użytkowniku
/// poza zwykłym zapytaniem HTTP), pobranie pliku, weryfikacja SHA-256 podanej przez GitHuba,
/// podmiana WattWatch.exe i ponowne uruchomienie.
/// </summary>
/// <remarks>
/// Działającego pliku .exe nie da się nadpisać, ale można zmienić jego nazwę – stary plik dostaje
/// rozszerzenie .old (usuwany przy następnym starcie), nowy trafia na jego miejsce. Ścieżka się nie zmienia,
/// więc autostart i przypięcie ikony obok zegara zostają.
/// </remarks>
public static class Updater
{
    private const string Repo = "Grayekk/wattwatch";

    public sealed record Release(Version Version, string Tag, string Url, string AssetName, string? Sha256, long Size);

    public static Version CurrentVersion { get; } =
        Assembly.GetExecutingAssembly().GetName().Version is { } v ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : new Version(0, 0, 0);

    // Tworzony dopiero przy pierwszym użyciu (pole statyczne inicjowane przed CurrentVersion
    // dawało nagłówek „WattWatch/” bez numeru → wyjątek już przy starcie aplikacji).
    private static readonly Lazy<HttpClient> LazyHttp = new(() =>
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        c.DefaultRequestHeaders.UserAgent.Add(new System.Net.Http.Headers.ProductInfoHeaderValue("WattWatch", CurrentVersion.ToString()));
        return c;
    });

    private static HttpClient Http => LazyHttp.Value;

    private static string ExePath => Environment.ProcessPath!;

    /// <summary>
    /// Aplikacja w wersji „lite” (wymaga .NET) ma kilkaset KB – wtedy pobieramy znów wersję lite,
    /// a samodzielna (~110 MB) dostaje paczkę z samodzielnym plikiem.
    /// </summary>
    private static bool IsLite => new FileInfo(ExePath).Length < 5 * 1024 * 1024;

    /// <summary>Najnowsze wydanie, jeśli jest nowsze niż uruchomiona wersja; null = brak aktualizacji / błąd.</summary>
    public static async Task<Release?> CheckAsync(CancellationToken ct = default)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repo}/releases/latest");
            req.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var resp = await Http.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
                return null;
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            string tag = root.GetProperty("tag_name").GetString() ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version) || version <= CurrentVersion)
                return null;

            string wanted = IsLite ? "WattWatch-lite.exe" : "WattWatch.zip";
            foreach (var asset in root.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("name").GetString() != wanted)
                    continue;
                string? digest = asset.TryGetProperty("digest", out var d) ? d.GetString() : null;
                string? sha = digest is not null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? digest[7..] : null;
                return new Release(version, tag, asset.GetProperty("browser_download_url").GetString()!, wanted, sha,
                    asset.GetProperty("size").GetInt64());
            }
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Log.Write($"Aktualizacje: nie udało się sprawdzić ({ex.GetType().Name}: {ex.Message})");
            return null;
        }
    }

    /// <summary>
    /// Pobiera i instaluje wydanie: po powodzeniu uruchamia nową wersję – wywołujący ma zamknąć aplikację.
    /// <paramref name="progress"/>: 0–100 podczas pobierania.
    /// </summary>
    public static async Task InstallAsync(Release release, IProgress<int> progress, CancellationToken ct = default)
    {
        string work = Path.Combine(Path.GetTempPath(), $"WattWatch-update-{release.Tag}");
        Directory.CreateDirectory(work);
        string download = Path.Combine(work, release.AssetName);

        // 1) pobranie
        using (var resp = await Http.GetAsync(release.Url, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? release.Size;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(download);
            var buf = new byte[81920];
            long done = 0;
            int read, last = -1;
            while ((read = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, read), ct);
                done += read;
                int pct = total > 0 ? (int)(done * 100 / total) : 0;
                if (pct != last)
                    progress.Report(last = pct);
            }
        }

        // 2) weryfikacja sumy kontrolnej (GitHub podaje SHA-256 każdego pliku wydania)
        if (release.Sha256 is { } expected)
        {
            await using var f = File.OpenRead(download);
            string actual = Convert.ToHexString(await SHA256.HashDataAsync(f, ct));
            if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Suma kontrolna pobranego pliku się nie zgadza – aktualizacja przerwana.");
        }

        // 3) nowy plik .exe
        string newExe = download;
        if (release.AssetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            string unpacked = Path.Combine(work, "unpacked");
            if (Directory.Exists(unpacked))
                Directory.Delete(unpacked, recursive: true);
            ZipFile.ExtractToDirectory(download, unpacked);
            newExe = Path.Combine(unpacked, "WattWatch.exe");
        }
        if (!File.Exists(newExe))
            throw new FileNotFoundException("W pobranym wydaniu nie ma WattWatch.exe.");

        // 4) podmiana: działający plik → .old, nowy na jego miejsce (wycofanie przy błędzie)
        string exe = ExePath, old = exe + ".old";
        if (File.Exists(old))
            File.Delete(old);
        File.Move(exe, old);
        try
        {
            File.Copy(newExe, exe);
        }
        catch
        {
            File.Move(old, exe); // przywróć poprzednią wersję
            throw;
        }
        Log.Write($"Aktualizacja: {CurrentVersion} → {release.Version} zainstalowana, uruchamianie nowej wersji");

        try { Directory.Delete(work, recursive: true); } catch { /* sprzątanie – nieistotne */ }

        // 5) nowa wersja poczeka, aż ta się zamknie (blokada jednej instancji)
        Process.Start(new ProcessStartInfo(exe, "--updated") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! });
    }

    /// <summary>Po aktualizacji: usuń poprzednią wersję (WattWatch.exe.old).</summary>
    public static void CleanupOldVersion()
    {
        string old = ExePath + ".old";
        for (int i = 0; i < 10 && File.Exists(old); i++)
        {
            try { File.Delete(old); }
            catch { Thread.Sleep(500); } // stary proces może jeszcze kończyć pracę
        }
    }
}
