using CrispCalc.Core;

namespace CrispCalc.Core.Tests;

public class GraphEngineTests
{
    [Fact]
    public void GraphExpression_Evaluates_X()
    {
        var g = new GraphExpression("2*x+1");
        Assert.True(g.TryEvaluate(3, AngleMode.Degrees, out double y));
        Assert.Equal(7, y, 6);
    }

    [Fact]
    public void GraphExpression_ImplicitMultiplication_And_Functions()
    {
        var g = new GraphExpression("2x + sin(x)");
        Assert.True(g.TryEvaluate(30, AngleMode.Degrees, out double y));
        Assert.Equal(60.5, y, 5);
    }

    [Fact]
    public void GraphExpression_Power_And_Parentheses()
    {
        var g = new GraphExpression("x(x+1)");
        Assert.True(g.TryEvaluate(4, AngleMode.Degrees, out double y));
        Assert.Equal(20, y, 6);
    }

    [Fact]
    public void FunctionAnalyzer_FindsRoot()
    {
        var f = new GraphExpression("x-2");
        var roots = FunctionAnalyzer.FindRoots(f, -10, 10, AngleMode.Degrees);
        Assert.Contains(roots, p => Math.Abs(p.X - 2) < 0.01);
    }

    [Fact]
    public void FunctionAnalyzer_FindsIntersection()
    {
        var f = new GraphExpression("x");
        var g = new GraphExpression("2-x");
        var intersections = FunctionAnalyzer.FindIntersections(f, g, -10, 10, AngleMode.Degrees);
        Assert.Contains(intersections, p => Math.Abs(p.X - 1) < 0.01 && Math.Abs(p.Y - 1) < 0.01);
    }
}
