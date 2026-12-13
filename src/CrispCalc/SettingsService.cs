using System.IO;
using System.Text.Json;

namespace CrispCalc;

public sealed class AppSettings
{
    public string Mode { get; set; } = "Standard";
    public string AngleMode { get; set; } = "DEG";
    public string ConverterCategory { get; set; } = "length";
    public double Width { get; set; } = 380;
    public double Height { get; set; } = 600;
    public double Left { get; set; } = 100;
    public double Top { get; set; } = 100;
    public bool IsMaximized { get; set; }
    public List<HistoryItemSetting> History { get; set; } = new();
    public bool HotkeyEnabled { get; set; } = true;
    public string HotkeyModifiers { get; set; } = "Ctrl+Alt";
    public string HotkeyKey { get; set; } = "C";
    public double CompactWidth { get; set; } = 320;
    public double CompactHeight { get; set; } = 460;
    public double CompactLeft { get; set; } = double.NaN;
    public double CompactTop { get; set; } = double.NaN;
    public string AccentMode { get; set; } = "System";
    public string AccentColor { get; set; } = "#FF4CC2FF";
}

public sealed class HistoryItemSetting
{
    public string Expression { get; set; } = "";
    public string Result { get; set; } = "";
}

public static class SettingsService
{
    private static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CrispCalc");
    private static readonly string FilePath = Path.Combine(Dir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FilePath, json);
        }
        catch
        {
            // ignore persistence errors
        }
    }
}
