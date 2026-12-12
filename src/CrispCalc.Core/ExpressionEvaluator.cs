using System.Globalization;

namespace CrispCalc.Core;

public sealed class ExpressionEvaluator
{
    private readonly AngleMode _angleMode;
    private readonly decimal _xValue;
    private readonly bool _hasX;

    public ExpressionEvaluator(AngleMode angleMode = AngleMode.Degrees)
    {
        _angleMode = angleMode;
    }

    public ExpressionEvaluator(AngleMode angleMode, decimal xValue)
    {
        _angleMode = angleMode;
        _xValue = xValue;
        _hasX = true;
    }

    public decimal Evaluate(string expression)
    {
        var tokens = Tokenizer.Tokenize(Normalize(expression));
        var rpn = ToRpn(tokens);
        return EvalRpn(rpn);
    }

    public static List<Token> CompileToRpn(string expression)
    {
        var tokens = Tokenizer.Tokenize(Normalize(expression));
        return ToRpn(tokens);
    }

    public decimal EvaluateRpnCompiled(List<Token> rpn) => EvalRpn(rpn);

    internal static string Normalize(string input)
    {
        return input
            .Replace('×', '*')
            .Replace('÷', '/')
            .Replace('−', '-')
            .Replace("π", "pi")
            .Trim();
    }

    private static int Precedence(string op) => op switch
    {
        "!" or "%" => 6,
        "^" => 4,
        "u+" or "u-" => 4,
        "*" or "/" => 3,
        "+" or "-" => 2,
        _ => 0
    };

    private static bool IsRightAssociative(string op) => op is "^" or "u+" or "u-";

    private static bool IsFunction(string id) => id.ToLowerInvariant() is
        "sin" or "cos" or "tan" or "asin" or "acos" or "atan" or
        "sqrt" or "ln" or "log" or "abs" or "fact" or "root" or "pow" or
        "exp" or "log10" or "log2" or "floor" or "ceil" or "round";

    private static bool IsConstant(string id) => id.ToLowerInvariant() is "pi" or "e";
    private static bool IsVariable(string id) => id.ToLowerInvariant() is "x";

    internal static List<Token> ToRpn(List<Token> tokens)
    {
        var output = new List<Token>();
        var ops = new Stack<Token>();
        Token? prev = null;

        for (int i = 0; i < tokens.Count; i++)
        {
            var t = tokens[i];

            if (t.Kind == TokenKind.Number)
            {
                if (prev is not null && (prev.Kind == TokenKind.RightParen ||
                    (prev.Kind == TokenKind.Identifier && (IsConstant(prev.Text) || IsVariable(prev.Text))) ||
                    (prev.Kind == TokenKind.Operator && (prev.Text == "!" || prev.Text == "%"))))
                {
                    PushOperator(ops, output, new Token(TokenKind.Operator, "*"));
                }
                output.Add(t);
                prev = t;
                continue;
            }

            if (t.Kind == TokenKind.Identifier)
            {
                string lower = t.Text.ToLowerInvariant();
                if (IsConstant(lower))
                {
                    if (prev is not null && (prev.Kind == TokenKind.Number || prev.Kind == TokenKind.RightParen ||
                        (prev.Kind == TokenKind.Identifier && (IsConstant(prev.Text) || IsVariable(prev.Text))) ||
                        (prev.Kind == TokenKind.Operator && (prev.Text == "!" || prev.Text == "%"))))
                    {
                        PushOperator(ops, output, new Token(TokenKind.Operator, "*"));
                    }
                    output.Add(new Token(TokenKind.Number, lower, GetConstant(lower)));
                    prev = t;
                    continue;
                }

                if (IsVariable(lower))
                {
                    if (prev is not null && (prev.Kind == TokenKind.Number || prev.Kind == TokenKind.RightParen ||
                        (prev.Kind == TokenKind.Identifier && (IsConstant(prev.Text) || IsVariable(prev.Text))) ||
                        (prev.Kind == TokenKind.Operator && (prev.Text == "!" || prev.Text == "%"))))
                    {
                        PushOperator(ops, output, new Token(TokenKind.Operator, "*"));
                    }
                    output.Add(new Token(TokenKind.Identifier, "x"));
                    prev = t;
                    continue;
                }

                if (IsFunction(lower))
                {
                    // implicit multiplication: 2sin(...) => 2*sin(...)
                    if (prev is not null && (prev.Kind == TokenKind.Number || prev.Kind == TokenKind.RightParen ||
                        (prev.Kind == TokenKind.Identifier && (IsConstant(prev.Text) || IsVariable(prev.Text))) ||
                        (prev.Kind == TokenKind.Operator && (prev.Text == "!" || prev.Text == "%"))))
                    {
                        PushOperator(ops, output, new Token(TokenKind.Operator, "*"));
                    }
                    ops.Push(new Token(TokenKind.Identifier, lower));
                    prev = t;
                    continue;
                }

                throw new CalcException($"Unbekannter Bezeichner: {t.Text}");
            }

            if (t.Kind == TokenKind.Comma)
            {
                while (ops.Count > 0 && ops.Peek().Kind != TokenKind.LeftParen)
                    output.Add(ops.Pop());
                if (ops.Count == 0)
                    throw new CalcException("Komma außerhalb einer Funktion.");
                prev = t;
                continue;
            }

            if (t.Kind == TokenKind.Operator)
            {
                string op = t.Text;
                if (op is "+" or "-")
                {
                    bool isUnary = prev is null ||
                                   prev.Kind == TokenKind.Operator && prev.Text != "!" && prev.Text != "%" ||
                                   prev.Kind == TokenKind.LeftParen ||
                                   prev.Kind == TokenKind.Comma;
                    if (isUnary)
                    {
                        op = op == "+" ? "u+" : "u-";
                    }
                }

                if (op == "!")
                {
                    // postfix, higher precedence
                    PushOperator(ops, output, new Token(TokenKind.Operator, "!"));
                    prev = t;
                    continue;
                }

                if (op == "%")
                {
                    PushOperator(ops, output, new Token(TokenKind.Operator, "%"));
                    prev = t;
                    continue;
                }

                PushOperator(ops, output, new Token(TokenKind.Operator, op));
                prev = t;
                continue;
            }

            if (t.Kind == TokenKind.LeftParen)
            {
                // implicit multiplication: 2(...) or )(...) or x(...)
                if (prev is not null && (prev.Kind == TokenKind.Number || prev.Kind == TokenKind.RightParen ||
                    (prev.Kind == TokenKind.Identifier && (IsConstant(prev.Text) || IsVariable(prev.Text))) ||
                    (prev.Kind == TokenKind.Operator && (prev.Text == "!" || prev.Text == "%"))))
                {
                    PushOperator(ops, output, new Token(TokenKind.Operator, "*"));
                }
                ops.Push(t);
                prev = t;
                continue;
            }

            if (t.Kind == TokenKind.RightParen)
            {
                while (ops.Count > 0 && ops.Peek().Kind != TokenKind.LeftParen)
                    output.Add(ops.Pop());
                if (ops.Count == 0)
                    throw new CalcException("Klammerfehler: zu viele ')'.");
                ops.Pop(); // pop '('
                if (ops.Count > 0 && ops.Peek().Kind == TokenKind.Identifier && IsFunction(ops.Peek().Text))
                    output.Add(ops.Pop());
                prev = t;
                continue;
            }
        }

        while (ops.Count > 0)
        {
            var top = ops.Pop();
            if (top.Kind == TokenKind.LeftParen || top.Kind == TokenKind.RightParen)
                throw new CalcException("Klammerfehler: fehlende ')'.");
            output.Add(top);
        }

        return output;
    }

    private static void PushOperator(Stack<Token> ops, List<Token> output, Token opToken)
    {
        string o1 = opToken.Text;
        while (ops.Count > 0 && ops.Peek().Kind == TokenKind.Operator)
        {
            string o2 = ops.Peek().Text;
            int p1 = Precedence(o1);
            int p2 = Precedence(o2);
            if (( !IsRightAssociative(o1) && p1 <= p2) || (IsRightAssociative(o1) && p1 < p2))
                output.Add(ops.Pop());
            else
                break;
        }
        ops.Push(opToken);
    }

    private static decimal GetConstant(string name) => name switch
    {
        "pi" => 3.1415926535897932384626433833m,
        "e" => 2.7182818284590452353602874714m,
        _ => throw new CalcException($"Unbekannte Konstante: {name}")
    };

    private decimal EvalRpn(List<Token> rpn)
    {
        if (rpn.Count == 0) throw new CalcException("Ausdruck ist leer.");
        var stack = new Stack<decimal>();

        foreach (var t in rpn)
        {
            if (t.Kind == TokenKind.Number)
            {
                stack.Push(t.NumberValue);
                continue;
            }

            if (t.Kind == TokenKind.Operator)
            {
                switch (t.Text)
                {
                    case "u+":
                        if (stack.Count < 1) throw new CalcException("Ungültiger Ausdruck.");
                        stack.Push(+stack.Pop());
                        break;
                    case "u-":
                        if (stack.Count < 1) throw new CalcException("Ungültiger Ausdruck.");
                        stack.Push(-stack.Pop());
                        break;
                    case "+":
                        Require(stack, 2);
                        { var b = stack.Pop(); var a = stack.Pop(); stack.Push(a + b); }
                        break;
                    case "-":
                        Require(stack, 2);
                        { var b = stack.Pop(); var a = stack.Pop(); stack.Push(a - b); }
                        break;
                    case "*":
                        Require(stack, 2);
                        { var b = stack.Pop(); var a = stack.Pop(); stack.Push(a * b); }
                        break;
                    case "/":
                        Require(stack, 2);
                        { var b = stack.Pop(); var a = stack.Pop(); if (b == 0m) throw new CalcException("Division durch Null."); stack.Push(a / b); }
                        break;
                    case "^":
                        Require(stack, 2);
                        { var b = stack.Pop(); var a = stack.Pop(); stack.Push(PowDecimal(a, b)); }
                        break;
                    case "!":
                        Require(stack, 1);
                        stack.Push(Factorial(stack.Pop()));
                        break;
                    case "%":
                        Require(stack, 1);
                        stack.Push(stack.Pop() / 100m);
                        break;
                    default:
                        throw new CalcException($"Unbekannter Operator: {t.Text}");
                }
                continue;
            }

            if (t.Kind == TokenKind.Identifier)
            {
                string lower = t.Text.ToLowerInvariant();
                if (lower == "x")
                {
                    if (!_hasX) throw new CalcException("Variable x ist nicht definiert.");
                    stack.Push(_xValue);
                    continue;
                }
                // function
                ApplyFunction(stack, lower);
                continue;
            }

            throw new CalcException($"Unerwartetes Token: {t.Text}");
        }

        if (stack.Count != 1)
            throw new CalcException("Ungültiger Ausdruck.");

        return NormalizeZero(stack.Pop());
    }

    private static void Require(Stack<decimal> stack, int n)
    {
        if (stack.Count < n) throw new CalcException("Ungültiger Ausdruck.");
    }

    private void ApplyFunction(Stack<decimal> stack, string name)
    {
        switch (name)
        {
            case "sin":
                Require(stack, 1); stack.Push(TrigSin(stack.Pop())); break;
            case "cos":
                Require(stack, 1); stack.Push(TrigCos(stack.Pop())); break;
            case "tan":
                Require(stack, 1); stack.Push(TrigTan(stack.Pop())); break;
            case "asin":
                Require(stack, 1); stack.Push(InvTrigAsin(stack.Pop())); break;
            case "acos":
                Require(stack, 1); stack.Push(InvTrigAcos(stack.Pop())); break;
            case "atan":
                Require(stack, 1); stack.Push(InvTrigAtan(stack.Pop())); break;
            case "sqrt":
                Require(stack, 1); stack.Push(SqrtDecimal(stack.Pop())); break;
            case "ln":
                Require(stack, 1); stack.Push(Ln(stack.Pop())); break;
            case "log":
            case "log10":
                Require(stack, 1); stack.Push(Log10(stack.Pop())); break;
            case "log2":
                Require(stack, 1); stack.Push(Log2(stack.Pop())); break;
            case "abs":
                Require(stack, 1); stack.Push(Math.Abs(stack.Pop())); break;
            case "exp":
                Require(stack, 1); stack.Push(ExpDecimal(stack.Pop())); break;
            case "fact":
                Require(stack, 1); stack.Push(Factorial(stack.Pop())); break;
            case "floor":
                Require(stack, 1); stack.Push(decimal.Floor(stack.Pop())); break;
            case "ceil":
                Require(stack, 1); stack.Push(decimal.Ceiling(stack.Pop())); break;
            case "round":
                Require(stack, 1); stack.Push(decimal.Round(stack.Pop(), MidpointRounding.AwayFromZero)); break;
            case "root":
                // root(radicand, degree) = radicand^(1/degree)
                Require(stack, 2);
                {
                    var degree = stack.Pop();
                    var radicand = stack.Pop();
                    if (degree == 0m) throw new CalcException("Wurzelgrad darf nicht 0 sein.");
                    stack.Push(PowDecimal(radicand, 1m / degree));
                }
                break;
            case "pow":
                Require(stack, 2);
                { var b = stack.Pop(); var a = stack.Pop(); stack.Push(PowDecimal(a, b)); }
                break;
            default:
                throw new CalcException($"Unbekannte Funktion: {name}");
        }
    }

    // --- Math helpers ---

    private decimal ToRadians(decimal value) => _angleMode switch
    {
        AngleMode.Degrees => value * (decimal)Math.PI / 180m,
        AngleMode.Gradians => value * (decimal)Math.PI / 200m,
        _ => value
    };

    private decimal FromRadians(decimal radians) => _angleMode switch
    {
        AngleMode.Degrees => radians * 180m / (decimal)Math.PI,
        AngleMode.Gradians => radians * 200m / (decimal)Math.PI,
        _ => radians
    };

    private static decimal ClampTrig(double v)
    {
        // clean up tiny floating errors
        if (Math.Abs(v) < 1e-15) return 0m;
        if (Math.Abs(v - Math.Round(v)) < 1e-12) return (decimal)Math.Round(v);
        return (decimal)v;
    }

    private decimal TrigSin(decimal x)
    {
        double r = (double)ToRadians(x);
        // normalize for known points
        return ClampTrig(Math.Sin(r));
    }

    private decimal TrigCos(decimal x)
    {
        double r = (double)ToRadians(x);
        return ClampTrig(Math.Cos(r));
    }

    private decimal TrigTan(decimal x)
    {
        double r = (double)ToRadians(x);
        double cos = Math.Cos(r);
        if (Math.Abs(cos) < 1e-15) throw new CalcException("Tangens ist für diesen Winkel nicht definiert.");
        return ClampTrig(Math.Tan(r));
    }

    private decimal InvTrigAsin(decimal x)
    {
        double d = (double)x;
        if (d < -1.0 || d > 1.0) throw new CalcException("asin ist nur für Werte zwischen -1 und 1 definiert.");
        return FromRadians((decimal)Math.Asin(d));
    }

    private decimal InvTrigAcos(decimal x)
    {
        double d = (double)x;
        if (d < -1.0 || d > 1.0) throw new CalcException("acos ist nur für Werte zwischen -1 und 1 definiert.");
        return FromRadians((decimal)Math.Acos(d));
    }

    private decimal InvTrigAtan(decimal x)
    {
        return FromRadians((decimal)Math.Atan((double)x));
    }

    private static decimal SqrtDecimal(decimal x)
    {
        if (x < 0m) throw new CalcException("Quadratwurzel aus negativer Zahl ist nicht definiert.");
        if (x == 0m) return 0m;
        // Newton's method
        double approx = Math.Sqrt((double)x);
        decimal current = (decimal)approx;
        for (int i = 0; i < 20; i++)
        {
            decimal next = (current + x / current) / 2m;
            if (next == current) break;
            current = next;
        }
        return current;
    }

    private static decimal Ln(decimal x)
    {
        if (x <= 0m) throw new CalcException("Logarithmus ist nur für positive Zahlen definiert.");
        return (decimal)Math.Log((double)x);
    }

    private static decimal Log10(decimal x)
    {
        if (x <= 0m) throw new CalcException("Logarithmus ist nur für positive Zahlen definiert.");
        return (decimal)Math.Log10((double)x);
    }

    private static decimal Log2(decimal x)
    {
        if (x <= 0m) throw new CalcException("Logarithmus ist nur für positive Zahlen definiert.");
        return (decimal)Math.Log2((double)x);
    }

    private static decimal ExpDecimal(decimal x)
    {
        try
        {
            double r = Math.Exp((double)x);
            if (double.IsInfinity(r) || double.IsNaN(r)) throw new CalcException("Ergebnis ist zu groß.");
            return (decimal)r;
        }
        catch (OverflowException)
        {
            throw new CalcException("Ergebnis ist zu groß.");
        }
    }

    private static decimal PowDecimal(decimal baseValue, decimal exponent)
    {
        if (exponent == 0m) return 1m;
        if (baseValue == 0m)
        {
            if (exponent < 0m) throw new CalcException("Division durch Null.");
            return 0m;
        }

        // integer exponent: exact-ish via repeated multiplication
        if (exponent == decimal.Truncate(exponent))
        {
            bool negativeExp = exponent < 0m;
            decimal absExpDec = Math.Abs(exponent);
            if (absExpDec > 10000m) throw new CalcException("Exponent ist zu groß.");
            long absExp = (long)absExpDec;
            decimal result = 1m;
            decimal factor = baseValue;
            try
            {
                checked
                {
                    while (absExp > 0)
                    {
                        if ((absExp & 1) == 1)
                            result *= factor;
                        absExp >>= 1;
                        if (absExp > 0)
                            factor *= factor;
                    }
                }
            }
            catch (OverflowException)
            {
                // fall back to double
                return PowDoubleFallback(baseValue, exponent);
            }

            if (negativeExp)
            {
                if (result == 0m) throw new CalcException("Division durch Null.");
                return 1m / result;
            }
            return result;
        }

        // fractional exponent
        if (baseValue < 0m)
            throw new CalcException("Negative Basis mit nicht-ganzzahligem Exponenten ist nicht definiert.");
        return PowDoubleFallback(baseValue, exponent);
    }

    private static decimal PowDoubleFallback(decimal baseValue, decimal exponent)
    {
        double r = Math.Pow((double)baseValue, (double)exponent);
        if (double.IsNaN(r) || double.IsInfinity(r))
            throw new CalcException("Ergebnis ist nicht definiert oder zu groß.");
        try
        {
            return (decimal)r;
        }
        catch (OverflowException)
        {
            throw new CalcException("Ergebnis ist zu groß.");
        }
    }

    private static decimal Factorial(decimal x)
    {
        if (x < 0m || x != decimal.Truncate(x))
            throw new CalcException("Fakultät ist nur für nicht-negative ganze Zahlen definiert.");
        if (x > 27m) throw new CalcException("Fakultät ist zu groß (max. 27!).");
        long n = (long)x;
        decimal result = 1m;
        for (long i = 2; i <= n; i++)
            result *= i;
        return result;
    }

    private static decimal NormalizeZero(decimal value)
    {
        if (value == 0m) return 0m;
        // strip trailing zeros noise by rounding to a sensible precision
        // but keep meaningful decimals. decimal already preserves representation; normalize by round-trip.
        return value / 1.0000000000000000000000000000m;
    }
}
