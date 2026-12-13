using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CrispCalc.Core;
using CrispCalc.ViewModels;

namespace CrispCalc.Controls;

public sealed class GraphCanvas : FrameworkElement
{
    public static readonly DependencyProperty FunctionsProperty = DependencyProperty.Register(
        nameof(Functions), typeof(IEnumerable<GraphFunctionItem>), typeof(GraphCanvas),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AngleModeProperty = DependencyProperty.Register(
        nameof(AngleMode), typeof(AngleMode), typeof(GraphCanvas),
        new FrameworkPropertyMetadata(AngleMode.Radians, FrameworkPropertyMetadataOptions.AffectsRender));

    public IEnumerable<GraphFunctionItem>? Functions
    {
        get => (IEnumerable<GraphFunctionItem>?)GetValue(FunctionsProperty);
        set => SetValue(FunctionsProperty, value);
    }

    public AngleMode AngleMode
    {
        get => (AngleMode)GetValue(AngleModeProperty);
        set => SetValue(AngleModeProperty, value);
    }

    public double ViewXMin => _xMin;
    public double ViewXMax => _xMax;
    public double ViewYMin => _yMin;
    public double ViewYMax => _yMax;

    private double _xMin = -10;
    private double _xMax = 10;
    private double _yMin = -10;
    private double _yMax = 10;
    private Point? _lastPanPoint;
    private Point? _hoverPoint;
    private bool _isDefaultView = true;

    public GraphCanvas()
    {
        ClipToBounds = true;
        SnapsToDevicePixels = true;
        Focusable = true;
        SizeChanged += (_, _) =>
        {
            if (_isDefaultView)
            {
                ApplyDefaultView();
                InvalidateVisual();
            }
        };
    }

    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
        => new PointHitTestResult(this, hitTestParameters.HitPoint);

    public void ResetView()
    {
        _isDefaultView = true;
        ApplyDefaultView();
        InvalidateVisual();
    }

    private void ApplyDefaultView()
    {
        _xMin = -10;
        _xMax = 10;
        double w = ActualWidth;
        double h = ActualHeight;
        if (w > 0 && h > 0)
        {
            double yHalf = (_xMax - _xMin) * (h / w) / 2.0;
            _yMin = -yHalf;
            _yMax = yHalf;
        }
        else
        {
            _yMin = -10;
            _yMax = 10;
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var w = ActualWidth;
        var h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A)), null, new Rect(0, 0, w, h));

        double xRange = _xMax - _xMin;
        double yRange = _yMax - _yMin;
        if (xRange <= 0 || yRange <= 0) return;

        Point ToScreen(double x, double y)
        {
            double sx = (x - _xMin) / xRange * w;
            double sy = h - (y - _yMin) / yRange * h;
            return new Point(sx, sy);
        }

        double stepX = NiceStep(xRange / 8);
        double stepY = NiceStep(yRange / 8);

        var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), 1); gridPen.Freeze();
        var axisPen = new Pen(new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)), 1); axisPen.Freeze();
        var labelBrush = new SolidColorBrush(Color.FromArgb(170, 220, 220, 220)); labelBrush.Freeze();

        double startX = Math.Floor(_xMin / stepX) * stepX;
        for (double x = startX; x <= _xMax + stepX * 0.5; x += stepX)
        {
            var p1 = ToScreen(x, _yMin); var p2 = ToScreen(x, _yMax);
            dc.DrawLine(gridPen, p1, p2);
            DrawLabel(dc, FormatTick(x), new Point(p1.X + 2, ToScreen(0, 0).Y + 2), labelBrush, 10);
        }
        double startY = Math.Floor(_yMin / stepY) * stepY;
        for (double y = startY; y <= _yMax + stepY * 0.5; y += stepY)
        {
            var p1 = ToScreen(_xMin, y); var p2 = ToScreen(_xMax, y);
            dc.DrawLine(gridPen, p1, p2);
            DrawLabel(dc, FormatTick(y), new Point(ToScreen(0, 0).X + 2, p1.Y - 14), labelBrush, 10);
        }

        if (_xMin <= 0 && _xMax >= 0) dc.DrawLine(axisPen, ToScreen(0, _yMin), ToScreen(0, _yMax));
        if (_yMin <= 0 && _yMax >= 0) dc.DrawLine(axisPen, ToScreen(_xMin, 0), ToScreen(_xMax, 0));

        if (Functions is not null)
        {
            foreach (var f in Functions)
            {
                if (!f.IsVisible) continue;
                var color = (Color)ColorConverter.ConvertFromString(f.ColorHex);
                var pen = new Pen(new SolidColorBrush(color), 2); pen.Freeze();
                StreamGeometry geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    bool figureOpen = false;
                    int steps = Math.Max(200, (int)w);
                    for (int i = 0; i <= steps; i++)
                    {
                        double x = _xMin + (xRange * i / steps);
                        if (!f.Expression.TryEvaluateFast(x, AngleMode, out double y) || Math.Abs(y) > 1e9) { figureOpen = false; continue; }
                        var pt = ToScreen(x, y);
                        if (pt.Y < -h || pt.Y > 2 * h) { figureOpen = false; continue; }
                        if (!figureOpen) { ctx.BeginFigure(pt, false, false); figureOpen = true; }
                        else { ctx.LineTo(pt, true, false); }
                    }
                }
                geo.Freeze();
                dc.DrawGeometry(null, pen, geo);

                var roots = FunctionAnalyzer.FindRoots(f.Expression, _xMin, _xMax, AngleMode, 300);
                foreach (var r in roots)
                {
                    var pt = ToScreen(r.X, 0);
                    dc.DrawEllipse(new SolidColorBrush(color), null, pt, 4, 4);
                }
            }
        }

        if (_hoverPoint is Point hp && Functions is not null)
        {
            var visible = Functions.FirstOrDefault(fn => fn.IsVisible);
            if (visible is not null)
            {
                double x = _xMin + (hp.X / w) * xRange;
                if (visible.Expression.TryEvaluateFast(x, AngleMode, out double y))
                {
                    var pt = ToScreen(x, y);
                    var crossPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), 1); crossPen.Freeze();
                    dc.DrawLine(crossPen, new Point(pt.X, 0), new Point(pt.X, h));
                    dc.DrawLine(crossPen, new Point(0, pt.Y), new Point(w, pt.Y));
                    dc.DrawEllipse(Brushes.White, null, pt, 4, 4);
                    DrawLabel(dc, $"x = {FormatTick(x)}, y = {FormatTick(y)}", new Point(pt.X + 8, pt.Y - 22), Brushes.White, 12);
                }
            }
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        double factor = e.Delta > 0 ? 0.9 : 1.1;
        var pos = e.GetPosition(this);
        double w = ActualWidth; double h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        _isDefaultView = false;
        double x = _xMin + (pos.X / w) * (_xMax - _xMin);
        double y = _yMax - (pos.Y / h) * (_yMax - _yMin);
        _xMin = x - (x - _xMin) * factor;
        _xMax = x + (_xMax - x) * factor;
        _yMin = y - (y - _yMin) * factor;
        _yMax = y + (_yMax - y) * factor;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _lastPanPoint = e.GetPosition(this);
        CaptureMouse();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _lastPanPoint = null;
        ReleaseMouseCapture();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pos = e.GetPosition(this);
        _hoverPoint = pos;
        if (_lastPanPoint is Point last && e.LeftButton == MouseButtonState.Pressed)
        {
            double dx = (pos.X - last.X) / ActualWidth * (_xMax - _xMin);
            double dy = (pos.Y - last.Y) / ActualHeight * (_yMax - _yMin);
            _xMin -= dx; _xMax -= dx;
            _yMin += dy; _yMax += dy;
            _lastPanPoint = pos;
            _isDefaultView = false;
        }
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverPoint = null;
        InvalidateVisual();
    }

    private static double NiceStep(double raw)
    {
        if (raw <= 0) return 1;
        double exp = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double f = raw / exp;
        double nice = f <= 1 ? 1 : f <= 2 ? 2 : f <= 5 ? 5 : 10;
        return nice * exp;
    }

    private static string FormatTick(double v)
    {
        double av = Math.Abs(v);
        if (av < 1e-10) return "0";
        if (av >= 100000 || av < 0.001) return v.ToString("0.###E+0", CultureInfo.InvariantCulture);
        return v.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static void DrawLabel(DrawingContext dc, string text, Point pos, Brush brush, double size)
    {
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), size, brush, 1.0);
        dc.DrawText(ft, pos);
    }
}
