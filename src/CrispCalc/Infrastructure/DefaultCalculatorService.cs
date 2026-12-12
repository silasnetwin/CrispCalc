using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace CrispCalc.Infrastructure;

public sealed class DefaultCalculatorStatus
{
    public bool IsDefaultCalc { get; init; }
    public bool IsWindowsCalculatorInstalled { get; init; }
    public string InstalledExePath { get; init; } = string.Empty;
    public string StatusText => IsDefaultCalc ? "Aktiv: CrispCalc ersetzt calc.exe" : "Standard: Windows-Rechner";
}

public sealed class DefaultCalculatorService
{
    private static string CalcAppPathsKeyPath => @"Software\Microsoft\Windows\CurrentVersion\App Paths\calc.exe";
    private static string CrispCalcAppPathsKeyPath => @"Software\Microsoft\Windows\CurrentVersion\App Paths\CrispCalc.exe";
    private static string AppKey18Path => @"Software\Microsoft\Windows\CurrentVersion\Explorer\AppKey\18";

    public DefaultCalculatorStatus GetStatus()
    {
        var isDefault = IsRegisteredAsDefaultCalc();
        var uwpInstalled = IsWindowsCalculatorInstalled();
        return new DefaultCalculatorStatus
        {
            IsDefaultCalc = isDefault,
            IsWindowsCalculatorInstalled = uwpInstalled,
            InstalledExePath = App.InstalledExePath
        };
    }

    public bool IsRegisteredAsDefaultCalc()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(CalcAppPathsKeyPath);
            var value = key?.GetValue(string.Empty)?.ToString();
            if (string.IsNullOrWhiteSpace(value)) return false;

            var normalized = value.Trim().Trim('"');
            var current = App.GetCurrentExePath();
            var installed = App.InstalledExePath;
            return PathsEqual(normalized, current) || PathsEqual(normalized, installed);
        }
        catch
        {
            return false;
        }
    }

    public bool IsWindowsCalculatorInstalled()
    {
        try
        {
            var output = RunPowerShellCapture("(Get-AppxPackage Microsoft.WindowsCalculator | Measure-Object).Count");
            return int.TryParse(output.Trim(), out var count) && count > 0;
        }
        catch
        {
            return false;
        }
    }

    public void SetAsDefaultCalculator(bool removeOriginalApp)
    {
        var exePath = App.InstallSelf();

        using (var key = Registry.CurrentUser.CreateSubKey(CalcAppPathsKeyPath))
        {
            if (key is null) throw new InvalidOperationException("App-Paths-Registry-Schlüssel konnte nicht erstellt werden.");
            key.SetValue(string.Empty, exePath);
            key.SetValue("Path", Path.GetDirectoryName(exePath) ?? App.InstallDir);
        }

        using (var key = Registry.CurrentUser.CreateSubKey(CrispCalcAppPathsKeyPath))
        {
            if (key is null) throw new InvalidOperationException("App-Paths-Registry-Schlüssel konnte nicht erstellt werden.");
            key.SetValue(string.Empty, exePath);
            key.SetValue("Path", Path.GetDirectoryName(exePath) ?? App.InstallDir);
        }

        using (var key = Registry.CurrentUser.CreateSubKey(AppKey18Path))
        {
            if (key is null) throw new InvalidOperationException("AppKey-Registry-Schlüssel konnte nicht erstellt werden.");
            key.SetValue("ShellExecute", exePath);
        }

        if (removeOriginalApp)
        {
            RunPowerShellHidden("Get-AppxPackage *windowscalculator* | Remove-AppxPackage");
        }
    }

    public void RestoreWindowsDefault(bool reinstallOriginalApp)
    {
        try { Registry.CurrentUser.DeleteSubKeyTree(CalcAppPathsKeyPath, throwOnMissingSubKey: false); } catch { }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(CrispCalcAppPathsKeyPath, writable: false);
            var current = key?.GetValue(string.Empty)?.ToString()?.Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(current)
                || PathsEqual(current!, App.InstalledExePath)
                || PathsEqual(current!, App.GetCurrentExePath()))
            {
                Registry.CurrentUser.DeleteSubKeyTree(CrispCalcAppPathsKeyPath, throwOnMissingSubKey: false);
            }
        }
        catch { }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(AppKey18Path, writable: true);
            var current = key?.GetValue("ShellExecute")?.ToString();
            if (!string.IsNullOrWhiteSpace(current))
            {
                var normalized = current.Trim().Trim('"');
                if (PathsEqual(normalized, App.GetCurrentExePath()) || PathsEqual(normalized, App.InstalledExePath))
                    key?.DeleteValue("ShellExecute", throwOnMissingValue: false);
            }
        }
        catch { }

        if (reinstallOriginalApp)
        {
            RunPowerShellHidden("Get-AppxPackage -AllUsers *windowscalculator* | ForEach-Object { Add-AppxPackage -DisableDevelopmentMode -Register \"$($_.InstallLocation)\\AppXManifest.xml\" }");
        }
    }

    private static void RunPowerShellHidden(string command)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -WindowStyle Hidden -Command \"" + command.Replace("\"", "\\\"") + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(45000);
        }
        catch { }
    }

    private static string RunPowerShellCapture(string command)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -WindowStyle Hidden -Command \"" + command.Replace("\"", "\\\"") + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = Process.Start(psi);
            if (p is null) return string.Empty;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit(15000);
            return output;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static bool PathsEqual(string a, string b)
    {
        try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
        catch { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    }
}
