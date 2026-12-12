using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace CrispCalc.Infrastructure;

public sealed class DefaultCalculatorService
{
    private const string AppName = "CrispCalc";
    private const string AppDescription = "Ultra-lightweight Windows 11 Calculator";

    private static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs", AppName);

    private static string InstalledExePath => Path.Combine(InstallDir, AppName + ".exe");

    private static string StartMenuShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Windows\Start Menu\Programs", AppName + ".lnk");

    private static string UninstallRegistryKeyPath => @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppName;
    private static string CalcAppPathsKeyPath => @"Software\Microsoft\Windows\CurrentVersion\App Paths\calc.exe";
    private static string AppKey18Path => @"Software\Microsoft\Windows\CurrentVersion\Explorer\AppKey\18";

    public static string GetCurrentExePath()
    {
        return Environment.ProcessPath
            ?? Process.GetCurrentProcess().MainModule?.FileName
            ?? throw new InvalidOperationException("Executable-Pfad konnte nicht ermittelt werden.");
    }

    public string GetStableExePath() => File.Exists(InstalledExePath) ? InstalledExePath : GetCurrentExePath();

    public bool IsRegisteredAsDefaultCalc()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(CalcAppPathsKeyPath);
            var value = key?.GetValue(string.Empty)?.ToString();
            if (string.IsNullOrWhiteSpace(value)) return false;

            var normalized = value.Trim().Trim('"');
            var current = GetCurrentExePath();
            var installed = InstalledExePath;
            return PathsEqual(normalized, current) || PathsEqual(normalized, installed);
        }
        catch
        {
            return false;
        }
    }

    public void EnableDefaultCalcReplacement(bool removeWindowsCalculatorApp)
    {
        var exePath = EnsureInstalledExe();

        using (var key = Registry.CurrentUser.CreateSubKey(CalcAppPathsKeyPath))
        {
            if (key is null) throw new InvalidOperationException("App-Paths-Registry-Schlüssel konnte nicht erstellt werden.");
            key.SetValue(string.Empty, exePath);
            key.SetValue("Path", Path.GetDirectoryName(exePath) ?? InstallDir);
        }

        using (var key = Registry.CurrentUser.CreateSubKey(AppKey18Path))
        {
            if (key is null) throw new InvalidOperationException("AppKey-Registry-Schlüssel konnte nicht erstellt werden.");
            key.SetValue("ShellExecute", exePath);
        }

        // Also create/update start menu + uninstall entry for a stable install.
        CreateStartMenuShortcut(exePath);
        RegisterUninstallEntry(exePath);

        if (removeWindowsCalculatorApp)
        {
            TryRunPowerShell("Get-AppxPackage *windowscalculator* | Remove-AppxPackage");
        }
    }

    public void DisableDefaultCalcReplacement(bool restoreWindowsCalculatorApp)
    {
        try { Registry.CurrentUser.DeleteSubKeyTree(CalcAppPathsKeyPath, throwOnMissingSubKey: false); } catch { }

        // Only remove ShellExecute if it points to CrispCalc.
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(AppKey18Path, writable: true);
            var current = key?.GetValue("ShellExecute")?.ToString();
            if (!string.IsNullOrWhiteSpace(current))
            {
                var normalized = current.Trim().Trim('"');
                if (PathsEqual(normalized, GetCurrentExePath()) || PathsEqual(normalized, InstalledExePath))
                    key?.DeleteValue("ShellExecute", throwOnMissingValue: false);
            }
        }
        catch { }

        if (restoreWindowsCalculatorApp)
        {
            TryRunPowerShell("Get-AppxPackage -AllUsers *windowscalculator* | ForEach-Object { Add-AppxPackage -DisableDevelopmentMode -Register \"$($_.InstallLocation)\\AppXManifest.xml\" }");
        }
    }

    private static string EnsureInstalledExe()
    {
        var sourceExe = GetCurrentExePath();
        Directory.CreateDirectory(InstallDir);

        var targetExe = InstalledExePath;
        if (!string.Equals(Path.GetFullPath(sourceExe), Path.GetFullPath(targetExe), StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(sourceExe, targetExe, overwrite: true);
        }

        return targetExe;
    }

    private static void CreateStartMenuShortcut(string targetExe)
    {
        var shortcutDir = Path.GetDirectoryName(StartMenuShortcutPath);
        if (!string.IsNullOrEmpty(shortcutDir))
            Directory.CreateDirectory(shortcutDir);

        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("WScript.Shell ist nicht verfügbar.");
        dynamic shell = Activator.CreateInstance(shellType)
            ?? throw new InvalidOperationException("WScript.Shell konnte nicht erstellt werden.");
        try
        {
            dynamic shortcut = shell.CreateShortcut(StartMenuShortcutPath);
            shortcut.TargetPath = targetExe;
            shortcut.WorkingDirectory = Path.GetDirectoryName(targetExe);
            shortcut.Description = AppDescription;
            shortcut.IconLocation = targetExe + ",0";
            shortcut.Save();
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        }
    }

    private static void RegisterUninstallEntry(string targetExe)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallRegistryKeyPath);
        if (key is null) return;

        var fileInfo = new FileInfo(targetExe);
        var estimatedSizeKb = (int)Math.Max(1, fileInfo.Length / 1024);

        key.SetValue("DisplayName", AppName);
        key.SetValue("DisplayVersion", "1.0.0");
        key.SetValue("Publisher", "Silas");
        key.SetValue("DisplayIcon", targetExe);
        key.SetValue("InstallLocation", InstallDir);
        key.SetValue("UninstallString", "\"" + targetExe + "\" --uninstall");
        key.SetValue("QuietUninstallString", "\"" + targetExe + "\" --uninstall");
        key.SetValue("URLInfoAbout", "https://github.com/silasnetwin/CrispCalc");
        key.SetValue("HelpLink", "https://github.com/silasnetwin/CrispCalc");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("EstimatedSize", estimatedSizeKb, RegistryValueKind.DWord);
        key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
    }

    private static void TryRunPowerShell(string command)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + command.Replace("\"", "\\\"") + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(30000);
        }
        catch
        {
            // best-effort
        }
    }

    private static bool PathsEqual(string a, string b)
    {
        try
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
