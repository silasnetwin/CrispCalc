using System.Diagnostics;
using System.IO.Compression;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CrispCalc.Infrastructure;

public sealed record UpdateCheckResult(bool UpdateAvailable, string CurrentVersion, string LatestVersion, string? DownloadUrl, string? ReleasePageUrl, string? AssetName, string Message);

public static class UpdateService
{
    private const string LatestReleaseApi = "https://api.github.com/repos/silasnetwin/CrispCalc/releases/latest";

    public static async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        var current = GetCurrentVersion();
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("CrispCalc", current));
        http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

        using var response = await http.GetAsync(LatestReleaseApi, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var release = await JsonSerializer.DeserializeAsync<GitHubRelease>(stream, JsonOptions, cancellationToken).ConfigureAwait(false);

        if (release == null || string.IsNullOrWhiteSpace(release.TagName))
            return new UpdateCheckResult(false, current, current, null, null, null, "Keine Release-Informationen gefunden.");

        var latest = NormalizeVersion(release.TagName);
        bool available = CompareVersions(latest, current) > 0;
        var asset = PickAsset(release.Assets);
        string msg = available
            ? $"Update verfügbar: v{latest} (installiert: v{current})"
            : $"CrispCalc ist aktuell (v{current}).";

        return new UpdateCheckResult(available, current, latest, asset?.BrowserDownloadUrl, release.HtmlUrl, asset?.Name, msg);
    }

    public static async Task<string> DownloadUpdateAsync(string downloadUrl, string? assetName, CancellationToken cancellationToken = default)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("CrispCalc", GetCurrentVersion()));

        var bytes = await http.GetByteArrayAsync(downloadUrl, cancellationToken).ConfigureAwait(false);
        var safeName = string.IsNullOrWhiteSpace(assetName) ? "CrispCalc-update.exe" : Path.GetFileName(assetName);
        if (!safeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !safeName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            safeName += ".exe";

        var tempDir = Path.Combine(Path.GetTempPath(), "CrispCalcUpdate");
        Directory.CreateDirectory(tempDir);
        var path = Path.Combine(tempDir, safeName);
        await File.WriteAllBytesAsync(path, bytes, cancellationToken).ConfigureAwait(false);
        return path;
    }

    public static void LaunchInstallerAndExit(string downloadedPath)
    {
        var ext = Path.GetExtension(downloadedPath);
        if (ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            // Extract and look for CrispCalc.exe
            var extractDir = Path.Combine(Path.GetTempPath(), "CrispCalcUpdate", "extract");
            if (Directory.Exists(extractDir)) Directory.Delete(extractDir, true);
            System.IO.Compression.ZipFile.ExtractToDirectory(downloadedPath, extractDir);
            var exe = Directory.GetFiles(extractDir, "CrispCalc.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (exe == null) throw new InvalidOperationException("CrispCalc.exe im ZIP nicht gefunden.");
            downloadedPath = exe;
        }

        var currentExe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
        var installDir = App.InstallDir;
        var targetExe = App.InstalledExePath;
        var scriptPath = Path.Combine(Path.GetTempPath(), "CrispCalcUpdate", "apply-update.cmd");
        Directory.CreateDirectory(Path.GetDirectoryName(scriptPath)!);

        // Wait for current process to exit, copy new exe into install dir, run --install --silent, start app.
        var pid = Environment.ProcessId;
        var script = $"""
@echo off
setlocal
set "PID={pid}"
set "SRC={downloadedPath}"
set "TARGET={targetExe}"
set "INSTALLDIR={installDir}"
:waitloop
tasklist /FI "PID eq %PID%" | findstr /I "%PID%" >nul
if not errorlevel 1 (
  timeout /t 1 /nobreak >nul
  goto waitloop
)
if not exist "%INSTALLDIR%" mkdir "%INSTALLDIR%"
copy /Y "%SRC%" "%TARGET%" >nul
start "" "%TARGET%" --install --silent
timeout /t 1 /nobreak >nul
start "" "%TARGET%"
del "%~f0"
""";
        File.WriteAllText(scriptPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{scriptPath}\"",
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden
        });
    }

    public static string GetCurrentVersion()
    {
        var v = typeof(UpdateService).Assembly.GetName().Version;
        return v is null ? "0.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
    }

    private static string NormalizeVersion(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return "0.0.0";
        var t = tag.Trim();
        if (t.StartsWith("v", StringComparison.OrdinalIgnoreCase)) t = t[1..];
        // strip suffix like -beta
        var dash = t.IndexOf('-');
        if (dash >= 0) t = t[..dash];
        return Version.TryParse(t, out var v) ? $"{Math.Max(0,v.Major)}.{Math.Max(0,v.Minor)}.{Math.Max(0,v.Build)}" : "0.0.0";
    }

    private static int CompareVersions(string a, string b)
    {
        var va = Version.TryParse(NormalizeVersion(a), out var pa) ? pa : new Version(0, 0, 0);
        var vb = Version.TryParse(NormalizeVersion(b), out var pb) ? pb : new Version(0, 0, 0);
        return va.CompareTo(vb);
    }

    private static GitHubAsset? PickAsset(List<GitHubAsset>? assets)
    {
        if (assets == null || assets.Count == 0) return null;
        // Prefer framework-dependent win-x64 single exe/zip, then any exe, then any zip
        return assets.FirstOrDefault(a => a.Name?.Contains("framework-dependent", StringComparison.OrdinalIgnoreCase) == true && a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            ?? assets.FirstOrDefault(a => a.Name?.Contains("win-x64", StringComparison.OrdinalIgnoreCase) == true && a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            ?? assets.FirstOrDefault(a => a.Name?.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) == true)
            ?? assets.FirstOrDefault(a => a.Name?.Contains("framework-dependent", StringComparison.OrdinalIgnoreCase) == true && a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            ?? assets.FirstOrDefault(a => a.Name?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) == true)
            ?? assets.FirstOrDefault();
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed class GitHubRelease
    {
        [JsonPropertyName("tag_name")] public string? TagName { get; set; }
        [JsonPropertyName("html_url")] public string? HtmlUrl { get; set; }
        [JsonPropertyName("assets")] public List<GitHubAsset>? Assets { get; set; }
    }

    private sealed class GitHubAsset
    {
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("browser_download_url")] public string? BrowserDownloadUrl { get; set; }
    }
}
