namespace CrispCalc.Core;

public sealed record CalcHistoryEntry(string Expression, string Result, DateTime Timestamp);

public sealed class CalculatorEngine
{
    private readonly List<CalcHistoryEntry> _history = new();

    public AngleMode AngleMode { get; set; } = AngleMode.Degrees;
    public decimal Memory { get; private set; }
    public bool HasMemory => Memory != 0m;
    public IReadOnlyList<CalcHistoryEntry> History => _history;

    public string Evaluate(string expression)
    {
        var evaluator = new ExpressionEvaluator(AngleMode);
        decimal result = evaluator.Evaluate(expression);
        string formatted = FormatResult(result);
        _history.Insert(0, new CalcHistoryEntry(expression, formatted, DateTime.Now));
        return formatted;
    }

    public decimal EvaluateRaw(string expression)
    {
        var evaluator = new ExpressionEvaluator(AngleMode);
        return evaluator.Evaluate(expression);
    }

    public void MemoryClear() => Memory = 0m;
    public void MemoryRecall() { /* UI reads Memory */ }
    public void MemoryAdd(decimal value) => Memory += value;
    public void MemorySubtract(decimal value) => Memory -= value;
    public void MemoryStore(decimal value) => Memory = value;

    public void ClearHistory() => _history.Clear();

    public void RemoveHistoryEntry(CalcHistoryEntry entry) => _history.Remove(entry);

    public void LoadHistory(IEnumerable<CalcHistoryEntry> entries)
    {
        _history.Clear();
        _history.AddRange(entries.Take(100));
    }

    public static string FormatResult(decimal value)
    {
        if (value == 0m) return "0";

        // Remove trailing zeros but keep meaningful decimals
        string s = value.ToString("G29", System.Globalization.CultureInfo.InvariantCulture);

        // Avoid scientific notation for reasonable ranges; G29 handles most cases.
        // If it came out as scientific notation, make it more readable.
        if (s.Contains('E') || s.Contains('e'))
        {
            // Try plain decimal format
            try
            {
                s = value.ToString("0.#############################", System.Globalization.CultureInfo.InvariantCulture);
                if (string.IsNullOrEmpty(s)) s = "0";
            }
            catch
            {
                // keep G29
            }
        }

        return s;
    }

    public static decimal ParseDisplayNumber(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new CalcException("Ungültige Zahl.");
        var normalized = text.Trim().Replace(',', '.');
        if (!decimal.TryParse(normalized, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value))
            throw new CalcException("Ungültige Zahl.");
        return value;
    }
}
