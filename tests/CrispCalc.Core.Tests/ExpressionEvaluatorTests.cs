namespace CrispCalc.Core.Tests;

public class ExpressionEvaluatorTests
{
    private static decimal Eval(string expr, AngleMode mode = AngleMode.Degrees)
        => new ExpressionEvaluator(mode).Evaluate(expr);

    [Theory]
    [InlineData("1+2", "3")]
    [InlineData("2-5", "-3")]
    [InlineData("3*4", "12")]
    [InlineData("10/4", "2.5")]
    [InlineData("2+3*4", "14")]
    [InlineData("(2+3)*4", "20")]
    [InlineData("10-2-3", "5")]
    [InlineData("20/4/2", "2.5")]
    public void BasicArithmetic_Works(string expr, string expected)
    {
        Assert.Equal(expected, CalculatorEngine.FormatResult(Eval(expr)));
    }

    [Fact]
    public void DecimalPrecision_NoFloatingPointArtifact()
    {
        var result = Eval("0.1+0.2");
        Assert.Equal(0.3m, result);
        Assert.Equal("0.3", CalculatorEngine.FormatResult(result));
    }

    [Theory]
    [InlineData("2^3", "8")]
    [InlineData("2^0", "1")]
    [InlineData("2^-1", "0.5")]
    [InlineData("4^0.5", "2")]
    [InlineData("-3^2", "-9")]
    [InlineData("(-3)^2", "9")]
    [InlineData("2^3^2", "512")]
    public void Powers_Work(string expr, string expected)
    {
        Assert.Equal(expected, CalculatorEngine.FormatResult(Eval(expr)));
    }

    [Theory]
    [InlineData("sqrt(9)", "3")]
    [InlineData("sqrt(2)*sqrt(2)", "2")]
    [InlineData("root(27,3)", "3")]
    [InlineData("root(16,4)", "2")]
    public void Roots_Work(string expr, string expected)
    {
        var result = Eval(expr);
        Assert.Equal(expected, CalculatorEngine.FormatResult(decimal.Round(result, 10)));
    }

    [Theory]
    [InlineData("5!", "120")]
    [InlineData("0!", "1")]
    [InlineData("1!", "1")]
    [InlineData("3!+2", "8")]
    public void Factorial_Works(string expr, string expected)
    {
        Assert.Equal(expected, CalculatorEngine.FormatResult(Eval(expr)));
    }

    [Theory]
    [InlineData("sin(30)", "0.5")]
    [InlineData("cos(60)", "0.5")]
    [InlineData("tan(45)", "1")]
    [InlineData("sin(0)", "0")]
    [InlineData("cos(0)", "1")]
    public void Trig_Degrees_Works(string expr, string expected)
    {
        var result = Eval(expr, AngleMode.Degrees);
        Assert.Equal(expected, CalculatorEngine.FormatResult(decimal.Round(result, 10)));
    }

    [Fact]
    public void Trig_Radians_Works()
    {
        var result = new ExpressionEvaluator(AngleMode.Radians).Evaluate("sin(pi/2)");
        Assert.Equal("1", CalculatorEngine.FormatResult(decimal.Round(result, 10)));
    }

    [Fact]
    public void Trig_Gradians_Works()
    {
        var result = new ExpressionEvaluator(AngleMode.Gradians).Evaluate("sin(100)");
        Assert.Equal("1", CalculatorEngine.FormatResult(decimal.Round(result, 10)));
    }

    [Theory]
    [InlineData("ln(e)", "1")]
    [InlineData("log(100)", "2")]
    [InlineData("log10(1000)", "3")]
    public void Logarithms_Work(string expr, string expected)
    {
        var result = Eval(expr);
        Assert.Equal(expected, CalculatorEngine.FormatResult(decimal.Round(result, 10)));
    }

    [Theory]
    [InlineData("pi", "3.1415926535897932384626433833")]
    [InlineData("2*pi", "6.2831853071795864769252867666")]
    public void Constants_Work(string expr, string expected)
    {
        Assert.Equal(expected, CalculatorEngine.FormatResult(Eval(expr)));
    }

    [Theory]
    [InlineData("-5+3", "-2")]
    [InlineData("-(2+3)", "-5")]
    [InlineData("3*-2", "-6")]
    [InlineData("3+(-2)", "1")]
    public void UnaryMinus_Works(string expr, string expected)
    {
        Assert.Equal(expected, CalculatorEngine.FormatResult(Eval(expr)));
    }

    [Theory]
    [InlineData("2(3+4)", "14")]
    [InlineData("(2+3)(4+5)", "45")]
    [InlineData("2pi", "6.2831853071795864769252867666")]
    public void ImplicitMultiplication_Works(string expr, string expected)
    {
        Assert.Equal(expected, CalculatorEngine.FormatResult(Eval(expr)));
    }

    [Theory]
    [InlineData("50%", "0.5")]
    [InlineData("200*10%", "20")]
    public void Percent_Works(string expr, string expected)
    {
        Assert.Equal(expected, CalculatorEngine.FormatResult(Eval(expr)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyExpression_Throws(string expr)
    {
        Assert.Throws<CalcException>(() => Eval(expr));
    }

    [Fact]
    public void DivisionByZero_Throws()
    {
        Assert.Throws<CalcException>(() => Eval("1/0"));
    }

    [Fact]
    public void InvalidToken_Throws()
    {
        Assert.Throws<CalcException>(() => Eval("2+foo"));
    }

    [Fact]
    public void MismatchedParentheses_Throws()
    {
        Assert.Throws<CalcException>(() => Eval("(2+3"));
    }
}
