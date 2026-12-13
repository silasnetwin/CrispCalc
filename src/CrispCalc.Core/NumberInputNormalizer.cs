using System.Globalization;
using System.Text;

namespace CrispCalc.Core;

public static class NumberInputNormalizer
{
    public static string NormalizeDecimalInput(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        string s = text.Trim();

        // remove common currency symbols and spaces (including NBSP/thin spaces)
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (char.IsWhiteSpace(c) || c == '\u00A0' || c == '\u202F' || c == '\'') continue;
            if (c == '€' || c == '$' || c == '£' || c == '¥') continue;
            sb.Append(c);
        }
        s = sb.ToString();
        if (s.Length == 0) return string.Empty;

        // keep leading sign
        string sign = "";
        if (s[0] == '+' || s[0] == '-')
        {
            sign = s[0].ToString();
            s = s[1..];
        }
        else if (s.Length > 0 && (s[^1] == '+' || s[^1] == '-'))
        {
            // trailing sign (some locales)
            if (s[^1] == '-') sign = "-";
            s = s[..^1];
        }

        // remove grouping separators, detect decimal separator
        bool hasDot = s.Contains('.');
        bool hasComma = s.Contains(',');
        char decimalSep = '\0';
        if (hasDot && hasComma)
        {
            // last one is decimal separator
            decimalSep = s.LastIndexOf('.') > s.LastIndexOf(',') ? '.' : ',';
        }
        else if (hasComma)
        {
            // if comma appears once and looks like decimal separator, treat as decimal
            int count = s.Count(c => c == ',');
            decimalSep = count == 1 ? ',' : '\0'; // multiple commas => grouping
        }
        else if (hasDot)
        {
            int count = s.Count(c => c == '.');
            // single dot: decimal. multiple dots: grouping (e.g. 1.234.567)
            decimalSep = count == 1 ? '.' : '\0';
        }

        var digits = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (char.IsDigit(c)) { digits.Append(c); continue; }
            if ((c == '.' || c == ',') && c == decimalSep) { digits.Append('.'); continue; }
            // skip grouping separators
        }

        string result = digits.ToString();
        if (result.Length == 0) return string.Empty;
        if (result.StartsWith('.')) result = "0" + result;
        if (result.EndsWith('.')) result = result[..^1];
        return sign + result;
    }

    public static bool TryParseDecimal(string? text, out decimal value)
    {
        string normalized = NormalizeDecimalInput(text);
        return decimal.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
