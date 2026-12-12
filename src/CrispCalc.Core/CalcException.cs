namespace CrispCalc.Core;

public sealed class CalcException : Exception
{
    public CalcException(string message) : base(message) { }
}
