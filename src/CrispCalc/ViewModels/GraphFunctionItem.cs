using CrispCalc.Core;

namespace CrispCalc.ViewModels;

public sealed class GraphFunctionItem : ObservableObject
{
    private bool _isVisible = true;
    private string _analysis = "";

    public GraphFunctionItem(string expressionText, GraphExpression expression, string colorHex)
    {
        ExpressionText = expressionText;
        Expression = expression;
        ColorHex = colorHex;
    }

    public string ExpressionText { get; }
    public GraphExpression Expression { get; }
    public string ColorHex { get; }
    public string Label => $"f(x) = {ExpressionText}";
    public bool IsVisible { get => _isVisible; set => SetProperty(ref _isVisible, value); }
    public string Analysis { get => _analysis; set => SetProperty(ref _analysis, value); }
}

public sealed record GraphTableRow(string Function, string X, string Y);

public sealed record TapeLine(string Expression, string Result, string Error);
