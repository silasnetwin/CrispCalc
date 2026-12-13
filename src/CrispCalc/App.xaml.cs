using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

namespace CrispCalc;

public partial class App : Application
{
    private static Mutex? _mutex;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    private const int SW_RESTORE = 9;
    private const string AppName = "CrispCalc";
    private const string AppDisplayName = "CrispCalc";
    private const string AppPublisher = "Silas";
    private const string AppVersion = "1.0.0";
    private const string AppUrl = "https://github.com/silasnetwin/CrispCalc";
    private const string AppDescription = "Ultra-lightweight Windows 11 Calculator";

    protected override void OnStartup(StartupEventArgs e)
    {
        if (HandleInstallCommand(e.Args))
        {
            Shutdown();
            return;
        }

        _mutex = new Mutex(true, "CrispCalc.Singleton.9f4e8c2a", out bool createdNew);
        if (!createdNew)
        {
            ActivateExistingInstance();
            Shutdown();
            return;
        }

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_mutex is not null)
        {
            try { _mutex.ReleaseMutex(); } catch { }
            _mutex.Dispose();
            _mutex = null;
        }
        base.OnExit(e);
    }

    private static bool HandleInstallCommand(string[] args)
    {
        if (args.Length == 0) return false;
        bool silent = args.Any(a => string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase));

        foreach (var arg in args)
        {
            if (string.Equals(arg, "--install", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    InstallSelf();
                    if (!silent)
                        MessageBox.Show("CrispCalc wurde installiert.\n\nDu findest es im Startmenü und unter \"Installierte Apps\".",
                            "CrispCalc", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    if (!silent)
                        MessageBox.Show("Installation fehlgeschlagen:\n" + ex.Message,
                            "CrispCalc", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                return true;
            }

            if (string.Equals(arg, "--uninstall", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    UninstallSelf();
                }
                catch (Exception ex)
                {
                    if (!silent)
                        MessageBox.Show("Deinstallation fehlgeschlagen:\n" + ex.Message,
                            "CrispCalc", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                return true;
            }
        }

        return false;
    }
    internal static string GetCurrentExePath()
    {
        return Environment.ProcessPath
            ?? Process.GetCurrentProcess().MainModule?.FileName
            ?? throw new InvalidOperationException("Executable-Pfad konnte nicht ermittelt werden.");
    }

    internal static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs", AppName);

    internal static string InstalledExePath => Path.Combine(InstallDir, AppName + ".exe");

    private static string StartMenuShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        @"Microsoft\Windows\Start Menu\Programs", AppName + ".lnk");

    private static string UninstallRegistryKeyPath => @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppName;

    internal static string InstallSelf()
    {
        var sourceExe = GetCurrentExePath();
        Directory.CreateDirectory(InstallDir);

        var targetExe = InstalledExePath;
        if (!string.Equals(Path.GetFullPath(sourceExe), Path.GetFullPath(targetExe), StringComparison.OrdinalIgnoreCase))
        {
            File.Copy(sourceExe, targetExe, overwrite: true);
        }

        CreateStartMenuShortcut(targetExe);
        RegisterUninstallEntry(targetExe);
        RegisterAppPaths(targetExe);
        return targetExe;
    }

    internal static void RegisterAppPaths(string targetExe)
    {
        var installDir = Path.GetDirectoryName(targetExe) ?? InstallDir;
        foreach (var name in new[] { "calc.exe", "CrispCalc.exe" })
        {
            using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + name);
            if (key is null) continue;
            key.SetValue(string.Empty, targetExe);
            key.SetValue("Path", installDir);
        }
    }

    internal static void CreateStartMenuShortcut(string targetExe)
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
            Marshal.FinalReleaseComObject(shell);
        }
    }

    internal static void RegisterUninstallEntry(string targetExe)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallRegistryKeyPath);
        if (key is null) throw new InvalidOperationException("Registry-Schlüssel konnte nicht erstellt werden.");

        var fileInfo = new FileInfo(targetExe);
        var estimatedSizeKb = (int)Math.Max(1, fileInfo.Length / 1024);

        key.SetValue("DisplayName", AppDisplayName);
        key.SetValue("DisplayVersion", AppVersion);
        key.SetValue("Publisher", AppPublisher);
        key.SetValue("DisplayIcon", targetExe);
        key.SetValue("InstallLocation", InstallDir);
        key.SetValue("UninstallString", "\"" + targetExe + "\" --uninstall");
        key.SetValue("QuietUninstallString", "\"" + targetExe + "\" --uninstall");
        key.SetValue("URLInfoAbout", AppUrl);
        key.SetValue("HelpLink", AppUrl);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("EstimatedSize", estimatedSizeKb, RegistryValueKind.DWord);
        key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
    }

    private static void UninstallSelf()
    {
        try
        {
            if (File.Exists(StartMenuShortcutPath))
                File.Delete(StartMenuShortcutPath);
        }
        catch { }

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(UninstallRegistryKeyPath, throwOnMissingSubKey: false);
        }
        catch { }

        foreach (var name in new[] { "calc.exe", "CrispCalc.exe" })
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + name, writable: false);
                var current = key?.GetValue(string.Empty)?.ToString()?.Trim().Trim('"');
                var shouldDelete = string.IsNullOrWhiteSpace(current)
                    || string.Equals(current, InstalledExePath, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(current, GetCurrentExePath(), StringComparison.OrdinalIgnoreCase);
                if (shouldDelete)
                    Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + name, throwOnMissingSubKey: false);
            }
            catch { }
        }

        var installDir = InstallDir;
        var currentExe = GetCurrentExePath();
        var isInstalledExe = string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(InstalledExePath), StringComparison.OrdinalIgnoreCase);

        if (isInstalledExe)
        {
            // Delete install directory after this process exits.
            var cmdArgs = "/c timeout /t 1 /nobreak >nul & rmdir /s /q \"" + installDir + "\"";
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = cmdArgs,
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        else
        {
            try
            {
                if (Directory.Exists(installDir))
                    Directory.Delete(installDir, recursive: true);
            }
            catch { }
        }
    }

    private static void ActivateExistingInstance()
    {
        try
        {
            var current = Process.GetCurrentProcess();
            var processes = Process.GetProcessesByName(current.ProcessName);
            foreach (var p in processes)
            {
                if (p.Id == current.Id) continue;
                var hWnd = p.MainWindowHandle;
                if (hWnd == IntPtr.Zero) continue;
                if (IsIconic(hWnd)) ShowWindowAsync(hWnd, SW_RESTORE);
                SetForegroundWindow(hWnd);
                break;
            }
        }
        catch
        {
            // ignore
        }
    }
}

