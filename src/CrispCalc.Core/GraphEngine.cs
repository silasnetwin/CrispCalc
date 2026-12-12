namespace CrispCalc.Core;

public sealed class GraphExpression
{
    public string Expression { get; }
    private readonly List<Token> _rpn;

    public GraphExpression(string expression)
    {
        Expression = expression;
        _rpn = ExpressionEvaluator.CompileToRpn(expression);
        try
        {
            var ev = new ExpressionEvaluator(AngleMode.Radians, 1m);
            ev.EvaluateRpnCompiled(_rpn);
        }
        catch (CalcException) { }
    }

    // Fast path for rendering (double). Used by canvas.
    public bool TryEvaluateFast(double x, AngleMode angleMode, out double y)
    {
        try
        {
            y = EvalDouble(_rpn, x, angleMode);
            if (double.IsNaN(y) || double.IsInfinity(y) || Math.Abs(y) > 1e12) return false;
            return true;
        }
        catch
        {
            y = 0;
            return false;
        }
    }

    // Precise path for analysis (decimal).
    public bool TryEvaluate(double x, AngleMode angleMode, out double y)
    {
        try
        {
            decimal xd = (decimal)x;
            var ev = new ExpressionEvaluator(angleMode, xd);
            decimal yd = ev.EvaluateRpnCompiled(_rpn);
            y = (double)yd;
            if (double.IsNaN(y) || double.IsInfinity(y)) return false;
            return Math.Abs(y) < 1e12;
        }
        catch
        {
            y = 0;
            return false;
        }
    }

    private static double EvalDouble(List<Token> rpn, double x, AngleMode angleMode)
    {
        var st = new Stack<double>(rpn.Count);
        foreach (var t in rpn)
        {
            if (t.Kind == TokenKind.Number) { st.Push((double)t.NumberValue); continue; }
            if (t.Kind == TokenKind.Identifier)
            {
                string id = t.Text.ToLowerInvariant();
                if (id == "x") { st.Push(x); continue; }
                // function
                switch (id)
                {
                    case "sin": { var a = st.Pop(); st.Push(Math.Sin(ToRad(a, angleMode))); break; }
                    case "cos": { var a = st.Pop(); st.Push(Math.Cos(ToRad(a, angleMode))); break; }
                    case "tan": { var a = st.Pop(); var r = ToRad(a, angleMode); var c = Math.Cos(r); if (Math.Abs(c) < 1e-15) throw new CalcException("tan undefined"); st.Push(Math.Tan(r)); break; }
                    case "asin": { var a = st.Pop(); if (a < -1 || a > 1) throw new CalcException("asin"); st.Push(FromRad(Math.Asin(a), angleMode)); break; }
                    case "acos": { var a = st.Pop(); if (a < -1 || a > 1) throw new CalcException("acos"); st.Push(FromRad(Math.Acos(a), angleMode)); break; }
                    case "atan": { var a = st.Pop(); st.Push(FromRad(Math.Atan(a), angleMode)); break; }
                    case "sqrt": { var a = st.Pop(); if (a < 0) throw new CalcException("sqrt"); st.Push(Math.Sqrt(a)); break; }
                    case "ln": { var a = st.Pop(); if (a <= 0) throw new CalcException("ln"); st.Push(Math.Log(a)); break; }
                    case "log": case "log10": { var a = st.Pop(); if (a <= 0) throw new CalcException("log"); st.Push(Math.Log10(a)); break; }
                    case "log2": { var a = st.Pop(); if (a <= 0) throw new CalcException("log2"); st.Push(Math.Log2(a)); break; }
                    case "abs": { var a = st.Pop(); st.Push(Math.Abs(a)); break; }
                    case "exp": { var a = st.Pop(); st.Push(Math.Exp(a)); break; }
                    case "fact": { var a = st.Pop(); st.Push(Factorial(a)); break; }
                    case "floor": { var a = st.Pop(); st.Push(Math.Floor(a)); break; }
                    case "ceil": { var a = st.Pop(); st.Push(Math.Ceiling(a)); break; }
                    case "round": { var a = st.Pop(); st.Push(Math.Round(a)); break; }
                    case "root": { var deg = st.Pop(); var rad = st.Pop(); if (deg == 0) throw new CalcException("root"); st.Push(Math.Pow(rad, 1.0 / deg)); break; }
                    case "pow": { var b = st.Pop(); var a = st.Pop(); st.Push(Math.Pow(a, b)); break; }
                    default: throw new CalcException("fn");
                }
                continue;
            }
            if (t.Kind == TokenKind.Operator)
            {
                switch (t.Text)
                {
                    case "u+": { var a = st.Pop(); st.Push(+a); break; }
                    case "u-": { var a = st.Pop(); st.Push(-a); break; }
                    case "+": { var b = st.Pop(); var a = st.Pop(); st.Push(a + b); break; }
                    case "-": { var b = st.Pop(); var a = st.Pop(); st.Push(a - b); break; }
                    case "*": { var b = st.Pop(); var a = st.Pop(); st.Push(a * b); break; }
                    case "/": { var b = st.Pop(); var a = st.Pop(); if (Math.Abs(b) < 1e-300) throw new CalcException("div0"); st.Push(a / b); break; }
                    case "^": { var b = st.Pop(); var a = st.Pop(); st.Push(Math.Pow(a, b)); break; }
                    case "!": { var a = st.Pop(); st.Push(Factorial(a)); break; }
                    case "%": { var a = st.Pop(); st.Push(a / 100.0); break; }
                    default: throw new CalcException("op");
                }
                continue;
            }
            throw new CalcException("token");
        }
        if (st.Count != 1) throw new CalcException("expr");
        return st.Pop();
    }

    private static double ToRad(double v, AngleMode mode) => mode switch
    {
        AngleMode.Degrees => v * Math.PI / 180.0,
        AngleMode.Gradians => v * Math.PI / 200.0,
        _ => v
    };

    private static double FromRad(double v, AngleMode mode) => mode switch
    {
        AngleMode.Degrees => v * 180.0 / Math.PI,
        AngleMode.Gradians => v * 200.0 / Math.PI,
        _ => v
    };

    private static double Factorial(double x)
    {
        if (x < 0 || Math.Abs(x - Math.Round(x)) > 1e-9) throw new CalcException("fact");
        int n = (int)Math.Round(x);
        if (n > 170) throw new CalcException("fact");
        double r = 1;
        for (int i = 2; i <= n; i++) r *= i;
        return r;
    }
}

public sealed record GraphPoint(double X, double Y);
public sealed record GraphAnalysisResult(IReadOnlyList<GraphPoint> Roots, IReadOnlyList<GraphPoint> Extrema, IReadOnlyList<GraphPoint> Intersections);

public static class FunctionAnalyzer
{
    public static IReadOnlyList<GraphPoint> FindRoots(GraphExpression f, double xMin, double xMax, AngleMode angleMode, int samples = 600)
    {
        var roots = new List<GraphPoint>();
        double step = (xMax - xMin) / samples;
        bool hasPrev = f.TryEvaluate(xMin, angleMode, out double prevY);
        double prevX = xMin;
        for (int i = 1; i <= samples; i++)
        {
            double x = xMin + i * step;
            bool hasY = f.TryEvaluate(x, angleMode, out double y);
            if (hasPrev && hasY)
            {
                if (Math.Abs(y) < 1e-7)
                    AddUnique(roots, new GraphPoint(x, 0));
                else if (Math.Sign(prevY) != 0 && Math.Sign(y) != 0 && Math.Sign(prevY) != Math.Sign(y))
                {
                    double rootX = BisectRoot(f, prevX, x, angleMode);
                    if (f.TryEvaluate(rootX, angleMode, out double rootY))
                        AddUnique(roots, new GraphPoint(rootX, Math.Abs(rootY) < 1e-6 ? 0 : rootY));
                }
            }
            prevX = x; prevY = y; hasPrev = hasY;
        }
        return roots;
    }

    public static IReadOnlyList<GraphPoint> FindIntersections(GraphExpression f, GraphExpression g, double xMin, double xMax, AngleMode angleMode, int samples = 600)
    {
        var points = new List<GraphPoint>();
        double step = (xMax - xMin) / samples;
        bool hasPrev = TryDiff(f, g, xMin, angleMode, out double prevD);
        double prevX = xMin;
        for (int i = 1; i <= samples; i++)
        {
            double x = xMin + i * step;
            bool hasD = TryDiff(f, g, x, angleMode, out double d);
            if (hasPrev && hasD)
            {
                if (Math.Abs(d) < 1e-7)
                {
                    if (f.TryEvaluate(x, angleMode, out double y)) AddUnique(points, new GraphPoint(x, y));
                }
                else if (Math.Sign(prevD) != 0 && Math.Sign(d) != 0 && Math.Sign(prevD) != Math.Sign(d))
                {
                    double ix = BisectIntersection(f, g, prevX, x, angleMode);
                    if (f.TryEvaluate(ix, angleMode, out double y)) AddUnique(points, new GraphPoint(ix, y));
                }
            }
            prevX = x; prevD = d; hasPrev = hasD;
        }
        return points;
    }

    private static double BisectRoot(GraphExpression f, double a, double b, AngleMode angleMode)
    {
        double fa = f.TryEvaluate(a, angleMode, out var ya) ? ya : 0;
        double fb = f.TryEvaluate(b, angleMode, out var yb) ? yb : 0;
        for (int i = 0; i < 50; i++)
        {
            double m = (a + b) / 2;
            double fm = f.TryEvaluate(m, angleMode, out var ym) ? ym : 0;
            if (Math.Abs(fm) < 1e-9 || (b - a) < 1e-9) return m;
            if (Math.Sign(fa) == Math.Sign(fm)) { a = m; fa = fm; }
            else { b = m; fb = fm; }
        }
        return (a + b) / 2;
    }

    private static double BisectIntersection(GraphExpression f, GraphExpression g, double a, double b, AngleMode angleMode)
    {
        TryDiff(f, g, a, angleMode, out double da);
        for (int i = 0; i < 50; i++)
        {
            double m = (a + b) / 2;
            TryDiff(f, g, m, angleMode, out double dm);
            if (Math.Abs(dm) < 1e-9 || (b - a) < 1e-9) return m;
            if (Math.Sign(da) == Math.Sign(dm)) { a = m; da = dm; }
            else { b = m; }
        }
        return (a + b) / 2;
    }

    private static bool TryDiff(GraphExpression f, GraphExpression g, double x, AngleMode angleMode, out double d)
    {
        bool ok1 = f.TryEvaluate(x, angleMode, out double y1);
        bool ok2 = g.TryEvaluate(x, angleMode, out double y2);
        d = y1 - y2;
        return ok1 && ok2;
    }

    private static void AddUnique(List<GraphPoint> list, GraphPoint p)
    {
        if (list.Any(existing => Math.Abs(existing.X - p.X) < 1e-4)) return;
        list.Add(p);
    }
}
