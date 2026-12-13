using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;

namespace CrispCalc.Infrastructure;

public static class AccentColorService
{
    public static Color GetSystemAccentOrFallback()
    {
        try
        {
            // Try DWM colorization color (ABGR DWORD)
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
            var value = key?.GetValue("ColorizationColor");
            if (value is int intVal)
            {
                uint argb = unchecked((uint)intVal);
                byte a = (byte)((argb >> 24) & 0xFF);
                byte r = (byte)((argb >> 16) & 0xFF);
                byte g = (byte)((argb >> 8) & 0xFF);
                byte b = (byte)(argb & 0xFF);
                if (a == 0) a = 0xFF;
                return Color.FromArgb(0xFF, r, g, b);
            }
        }
        catch { }

        return (Color)ColorConverter.ConvertFromString("#FF4CC2FF");
    }

    public static void ApplyAccent(string mode, string? customHex)
    {
        Color accent;
        if (string.Equals(mode, "Custom", StringComparison.OrdinalIgnoreCase) && TryParseColor(customHex, out var c))
            accent = c;
        else
            accent = GetSystemAccentOrFallback();

        Color hover = Lighten(accent, 0.08);
        Color press = Darken(accent, 0.08);

        SetBrush("AccentBrush", accent);
        SetBrush("AccentHoverBrush", hover);
        SetBrush("AccentPressBrush", press);

        // also update the Color resources if present
        SetColor("AccentColor", accent);
        SetColor("AccentHoverColor", hover);
        SetColor("AccentPressColor", press);
    }

    private static void SetBrush(string key, Color color)
    {
        if (Application.Current?.Resources[key] is SolidColorBrush brush)
        {
            if (brush.IsFrozen)
            {
                var nb = new SolidColorBrush(color);
                Application.Current.Resources[key] = nb;
            }
            else
            {
                brush.Color = color;
            }
        }
        else
        {
            Application.Current?.Resources.Add(key, new SolidColorBrush(color));
        }
    }

    private static void SetColor(string key, Color color)
    {
        if (Application.Current?.Resources.Contains(key) == true)
            Application.Current.Resources[key] = color;
    }

    public static bool TryParseColor(string? text, out Color color)
    {
        color = Colors.Transparent;
        if (string.IsNullOrWhiteSpace(text)) return false;
        try
        {
            var obj = ColorConverter.ConvertFromString(text.Trim());
            if (obj is Color c) { color = c; return true; }
        }
        catch { }
        return false;
    }

    private static Color Lighten(Color c, double amount)
    {
        byte L(byte v) => (byte)Math.Clamp(v + (255 - v) * amount, 0, 255);
        return Color.FromArgb(255, L(c.R), L(c.G), L(c.B));
    }

    private static Color Darken(Color c, double amount)
    {
        byte D(byte v) => (byte)Math.Clamp(v * (1 - amount), 0, 255);
        return Color.FromArgb(255, D(c.R), D(c.G), D(c.B));
    }
}
