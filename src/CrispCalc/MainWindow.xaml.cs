using System.Windows;
using System.Windows.Input;
using CrispCalc.Infrastructure;
using CrispCalc.ViewModels;

namespace CrispCalc;

public partial class MainWindow : Window
{
    private readonly CalculatorViewModel _vm = new();
    private double _lastNormalWidth = 380;
    private double _lastNormalHeight = 600;
    private bool _historyWasOpen;

    private readonly AppSettings _settings;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _vm;
        _settings = SettingsService.Load();

        _vm.CopyToClipboardAction = text =>
        {
            try { Clipboard.SetText(text); } catch { }
        };
        _vm.PasteFromClipboardAction = () =>
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch { return null; }
        };
        _vm.ToggleCompactOverlayAction = ApplyCompactOverlayState;
        _vm.ModeChangedAction = ApplyModeWindowSize;
        _vm.GraphFunctionsChanged = () => GraphPlot.InvalidateVisual();
        _vm.GraphFunctions.CollectionChanged += (_, _) => GraphPlot.InvalidateVisual();

        WindowBackdrop.Apply(this, darkMode: true, backdropType: 2);
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_settings.Width > 200) Width = _settings.Width;
            if (_settings.Height > 200) Height = _settings.Height;

            if (IsPositionOnScreen(_settings.Left, _settings.Top, Width, Height))
            {
                Left = _settings.Left;
                Top = _settings.Top;
            }
            else
            {
                Left = Math.Max(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + (SystemParameters.VirtualScreenWidth - Width) / 2);
                Top = Math.Max(SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + (SystemParameters.VirtualScreenHeight - Height) / 2);
            }

            _vm.SetAngleMode(_settings.AngleMode);
            RestoreMode(_settings.Mode, _settings.ConverterCategory);

            if (_settings.IsMaximized)
                WindowState = WindowState.Maximized;
        }
        catch { }
    }

    private static bool IsPositionOnScreen(double left, double top, double width, double height)
    {
        if (double.IsNaN(left) || double.IsNaN(top) || double.IsInfinity(left) || double.IsInfinity(top))
            return false;

        var rect = new Rect(left, top, Math.Max(100, width), Math.Max(100, height));
        var virtualScreen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        // Require a visible corner area so the window is recoverable.
        var intersection = Rect.Intersect(rect, virtualScreen);
        return !intersection.IsEmpty && intersection.Width >= 100 && intersection.Height >= 80;
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            _settings.Width = bounds.Width;
            _settings.Height = bounds.Height;
            _settings.Left = bounds.Left;
            _settings.Top = bounds.Top;
            _settings.IsMaximized = WindowState == WindowState.Maximized;
            _settings.Mode = _vm.Mode.ToString();
            _settings.AngleMode = _vm.AngleModeLabel;
            _settings.ConverterCategory = _vm.SelectedCategory?.Key ?? _settings.ConverterCategory;
            SettingsService.Save(_settings);
        }
        catch { }
    }

    private void RestoreMode(string mode, string? converterCategory)
    {
        switch (mode)
        {
            case "Scientific": _vm.SetMode(CalculatorMode.Scientific); ApplyModeWindowSize(); break;
            case "Programmer": _vm.SetMode(CalculatorMode.Programmer); ApplyModeWindowSize(); break;
            case "Graph": _vm.SetMode(CalculatorMode.Graph); ApplyModeWindowSize(); break;
            case "Converter":
                _vm.SetConverterCategory(ResolveConverterCategory(converterCategory));
                ApplyModeWindowSize();
                break;
            case "DateCalculation": _vm.SetMode(CalculatorMode.DateCalculation); ApplyModeWindowSize(); break;
            default: _vm.SetMode(CalculatorMode.Standard); ApplyModeWindowSize(); break;
        }
    }

    private static string ResolveConverterCategory(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return "length";
        return CrispCalc.Core.UnitConverterEngine.Categories.Any(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase))
            ? key
            : "length";
    }

    private void Window_TextInput(object sender, TextCompositionEventArgs e)
    {
        foreach (char c in e.Text)
        {
            if (_vm.IsConverterMode)
            {
                if (char.IsDigit(c)) { _vm.ConverterInputDigit(c.ToString()); e.Handled = true; }
                else if (c == '.' || c == ',') { _vm.ConverterInputDot(); e.Handled = true; }
                else if (c == '-') { _vm.ConverterToggleSign(); e.Handled = true; }
                continue;
            }
            if (_vm.IsDateCalculationMode || _vm.IsGraphMode || _vm.IsSettingsMode) continue;

            if (char.IsDigit(c)) { _vm.InputDigit(c.ToString()); e.Handled = true; }
            else if (_vm.IsProgrammerMode && ((c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f')))
            {
                _vm.InputDigit(char.ToUpperInvariant(c).ToString());
                e.Handled = true;
            }
            else if (c == '.' || c == ',') { if (!_vm.IsProgrammerMode) { _vm.InputDot(); e.Handled = true; } }
            else if (c == '+' || c == '-' || c == '*' || c == '/' || c == '^') { _vm.InputOperator(c.ToString()); e.Handled = true; }
            else if (c == '=') { _vm.Evaluate(); e.Handled = true; }
            else if (c == '%') { _vm.ApplyPercent(); e.Handled = true; }
            else if (c == '(' || c == ')') { _vm.InsertParenthesis(c.ToString()); e.Handled = true; }
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (ModePopup.IsOpen) { ModePopup.IsOpen = false; e.Handled = true; return; }
            if (TrigPopup.IsOpen) { TrigPopup.IsOpen = false; e.Handled = true; return; }
            if (FuncPopup.IsOpen) { FuncPopup.IsOpen = false; e.Handled = true; return; }
        }

        if (_vm.IsConverterMode)
        {
            if (e.Key == Key.Back) { _vm.ConverterBackspace(); e.Handled = true; return; }
            if (e.Key == Key.Escape || e.Key == Key.Delete) { _vm.ConverterClear(); e.Handled = true; return; }
            if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control && e.Key == Key.C) { _vm.CopyToClipboard(); e.Handled = true; return; }
            return;
        }
        if (_vm.IsDateCalculationMode || _vm.IsGraphMode || _vm.IsSettingsMode) return;

        if (e.Key == Key.Enter) { _vm.Evaluate(); e.Handled = true; return; }
        if (e.Key == Key.Escape) { _vm.ClearAll(); e.Handled = true; return; }
        if (e.Key == Key.Back) { _vm.Backspace(); e.Handled = true; return; }
        if (e.Key == Key.Delete) { _vm.ClearEntry(); e.Handled = true; return; }

        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            if (e.Key == Key.C) { _vm.CopyToClipboard(); e.Handled = true; return; }
            if (e.Key == Key.V) { _vm.PasteFromClipboard(); e.Handled = true; return; }
        }
    }

    private void TopMost_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsProgrammerMode) return;
        _vm.ToggleCompactOverlay();
        Topmost = _vm.IsCompactOverlay;
        _vm.IsAlwaysOnTop = Topmost;
        TopMostButton.Foreground = Topmost
            ? (System.Windows.Media.Brush)FindResource("AccentBrush")
            : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
    }

    private void ApplyCompactOverlayState()
    {
        if (_vm.IsCompactOverlay)
        {
            _historyWasOpen = HistoryPanel.Visibility == Visibility.Visible;
            HistoryPanel.Visibility = Visibility.Collapsed;
            _lastNormalWidth = Width;
            _lastNormalHeight = Height;
            MinWidth = 280;
            MinHeight = 360;
            Width = 320;
            Height = 460;
            Topmost = true;
            _vm.IsAlwaysOnTop = true;
            TopMostButton.Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush");
        }
        else
        {
            Topmost = false;
            _vm.IsAlwaysOnTop = false;
            TopMostButton.Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
            MinWidth = 320;
            MinHeight = 480;
            Width = _vm.IsScientificMode ? 760 : 380;
            Height = _vm.IsScientificMode ? 620 : 600;
            if (_historyWasOpen)
                HistoryPanel.Visibility = Visibility.Visible;
        }
    }

    private void HistoryToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsCompactOverlay) return;
        HistoryPanel.Visibility = HistoryPanel.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;

        if (HistoryPanel.Visibility == Visibility.Visible && Width < (_vm.IsScientificMode ? 980 : 580))
            Width = _vm.IsScientificMode ? 1000 : 620;
    }

    private void MenuButton_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.IsCompactOverlay)
        {
            // exit compact overlay to allow mode switching
            _vm.ToggleCompactOverlay();
        }
        ModePopup.IsOpen = !ModePopup.IsOpen;
    }

    private void ModeStandard_Click(object sender, RoutedEventArgs e)
    {
        _vm.SetMode(CalculatorMode.Standard);
        ModePopup.IsOpen = false;
        ApplyModeWindowSize();
    }

    private void ModeScientific_Click(object sender, RoutedEventArgs e)
    {
        _vm.SetMode(CalculatorMode.Scientific);
        ModePopup.IsOpen = false;
        ApplyModeWindowSize();
    }

    private void ModeProgrammer_Click(object sender, RoutedEventArgs e)
    {
        _vm.SetMode(CalculatorMode.Programmer);
        ModePopup.IsOpen = false;
        ApplyModeWindowSize();
    }

    private void ModeGraph_Click(object sender, RoutedEventArgs e)
    {
        _vm.SetMode(CalculatorMode.Graph);
        ModePopup.IsOpen = false;
        ApplyModeWindowSize();
    }

    private void SetConverter(string key)
    {
        _vm.SetConverterCategory(key);
        ModePopup.IsOpen = false;
        ApplyModeWindowSize();
    }
    private void ConverterLength_Click(object sender, RoutedEventArgs e) => SetConverter("length");
    private void ConverterWeight_Click(object sender, RoutedEventArgs e) => SetConverter("weight");
    private void ConverterTemperature_Click(object sender, RoutedEventArgs e) => SetConverter("temperature");
    private void ConverterData_Click(object sender, RoutedEventArgs e) => SetConverter("data");
    private void ConverterTime_Click(object sender, RoutedEventArgs e) => SetConverter("time");
    private void ConverterSpeed_Click(object sender, RoutedEventArgs e) => SetConverter("speed");
    private void ConverterArea_Click(object sender, RoutedEventArgs e) => SetConverter("area");
    private void ConverterVolume_Click(object sender, RoutedEventArgs e) => SetConverter("volume");
    private void DateCalc_Click(object sender, RoutedEventArgs e)
    {
        _vm.SetMode(CalculatorMode.DateCalculation);
        ModePopup.IsOpen = false;
        ApplyModeWindowSize();
    }

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        _vm.OpenSettings();
        ModePopup.IsOpen = false;
        ApplyModeWindowSize();
    }

    private void Hyperlink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            e.Handled = true;
        }
        catch { }
    }

    private void ApplyModeWindowSize()
    {
        if (_vm.IsCompactOverlay) return;
        if (_vm.IsScientificMode)
        {
            MinWidth = 700;
            MinHeight = 560;
            if (Width < 760) Width = 760;
            if (Height < 620) Height = 620;
        }
        else if (_vm.IsProgrammerMode)
        {
            MinWidth = 760;
            MinHeight = 620;
            if (Width < 860) Width = 860;
            if (Height < 680) Height = 680;
            Topmost = false;
            TopMostButton.Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        }
        else if (_vm.IsGraphMode)
        {
            MinWidth = 900;
            MinHeight = 620;
            if (Width < 1000) Width = 1000;
            if (Height < 700) Height = 700;
            Topmost = false;
            TopMostButton.Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        }
        else if (_vm.IsConverterMode || _vm.IsDateCalculationMode)
        {
            MinWidth = 760;
            MinHeight = 560;
            if (Width < 860) Width = 860;
            if (Height < 640) Height = 640;
            Topmost = false;
            TopMostButton.Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        }
        else
        {
            MinWidth = 320;
            MinHeight = 480;
            if (Width > 700) Width = 380;
            if (Height > 700) Height = 600;
        }
    }

    private void TrigButton_Click(object sender, RoutedEventArgs e)
    {
        TrigPopup.IsOpen = !TrigPopup.IsOpen;
    }

    private void FuncButton_Click(object sender, RoutedEventArgs e)
    {
        FuncPopup.IsOpen = !FuncPopup.IsOpen;
    }

    private void TrigSin_Click(object sender, RoutedEventArgs e)
    {
        _vm.ApplyUnary(_vm.IsSecondFunction ? "asin" : "sin");
        TrigPopup.IsOpen = false;
    }

    private void TrigCos_Click(object sender, RoutedEventArgs e)
    {
        _vm.ApplyUnary(_vm.IsSecondFunction ? "acos" : "cos");
        TrigPopup.IsOpen = false;
    }

    private void TrigTan_Click(object sender, RoutedEventArgs e)
    {
        _vm.ApplyUnary(_vm.IsSecondFunction ? "atan" : "tan");
        TrigPopup.IsOpen = false;
    }

    private void Square_Click(object sender, RoutedEventArgs e)
    {
        _vm.ApplyUnary(_vm.IsSecondFunction ? "cube" : "square");
    }

    private void Root_Click(object sender, RoutedEventArgs e)
    {
        _vm.ApplyUnary(_vm.IsSecondFunction ? "cuberoot" : "sqrt");
    }

    private void Log_Click(object sender, RoutedEventArgs e)
    {
        _vm.ApplyUnary(_vm.IsSecondFunction ? "twopow" : "log");
    }

    private void Ln_Click(object sender, RoutedEventArgs e)
    {
        _vm.ApplyUnary(_vm.IsSecondFunction ? "exp" : "ln");
    }

    private void Rand_Click(object sender, RoutedEventArgs e)
    {
        _vm.SetDisplayValue((decimal)Random.Shared.NextDouble());
        FuncPopup.IsOpen = false;
    }

    private void ToDeg_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.TryGetDisplayDecimal(out var v))
            _vm.SetDisplayValue(v * 180m / 3.1415926535897932384626433833m);
        FuncPopup.IsOpen = false;
    }

    private void ToRad_Click(object sender, RoutedEventArgs e)
    {
        if (_vm.TryGetDisplayDecimal(out var v))
            _vm.SetDisplayValue(v * 3.1415926535897932384626433833m / 180m);
        FuncPopup.IsOpen = false;
    }

    private void GraphReset_Click(object sender, RoutedEventArgs e)
    {
        GraphPlot.ResetView();
    }

    private void GraphInsert_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button b && b.Content is string s)
        {
            _vm.NewGraphExpression = (_vm.NewGraphExpression ?? "") + s;
        }
    }

    private void GraphAnalyze_Click(object sender, RoutedEventArgs e)
    {
        // Analyze visible functions over the current graph view.
        var visible = _vm.GraphFunctions.Where(f => f.IsVisible).ToList();
        double xMin = GraphPlot.ViewXMin;
        double xMax = GraphPlot.ViewXMax;
        var angleMode = _vm.AngleMode;
        string rangeLabel = $"[{xMin:0.###},{xMax:0.###}]";

        foreach (var f in visible)
        {
            var roots = CrispCalc.Core.FunctionAnalyzer.FindRoots(f.Expression, xMin, xMax, angleMode);
            f.Analysis = roots.Count > 0
                ? "Nullstellen: " + string.Join(", ", roots.Take(6).Select(r => $"x={r.X:0.###}"))
                : $"Keine Nullstellen im Bereich {rangeLabel}";
        }

        if (visible.Count >= 2)
        {
            var intersections = CrispCalc.Core.FunctionAnalyzer.FindIntersections(visible[0].Expression, visible[1].Expression, xMin, xMax, angleMode);
            var msg = intersections.Count > 0
                ? "Schnittpunkte: " + string.Join(", ", intersections.Take(6).Select(p => $"({p.X:0.###}|{p.Y:0.###})"))
                : $"Keine Schnittpunkte im Bereich {rangeLabel}";
            visible[0].Analysis = (visible[0].Analysis + " | " + msg).Trim(' ', '|');
        }
        GraphPlot.InvalidateVisual();
    }

    private void ConvDigit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button b && b.Content is string s)
            _vm.ConverterInputDigit(s);
    }
    private void ConvDot_Click(object sender, RoutedEventArgs e) => _vm.ConverterInputDot();
    private void ConvBack_Click(object sender, RoutedEventArgs e) => _vm.ConverterBackspace();
    private void ConvClear_Click(object sender, RoutedEventArgs e) => _vm.ConverterClear();
    private void ConvSign_Click(object sender, RoutedEventArgs e) => _vm.ConverterToggleSign();
    private void DateAddMode_Checked(object sender, RoutedEventArgs e) => _vm.IsDateDifferenceMode = false;

    private void ConvTop_GotFocus(object sender, RoutedEventArgs e)
    {
        _vm.ActivateConverterTop();
        ConvTopBox.FontWeight = FontWeights.SemiBold;
        ConvBottomBox.FontWeight = FontWeights.Normal;
    }

    private void ConvBottom_GotFocus(object sender, RoutedEventArgs e)
    {
        _vm.ActivateConverterBottom();
        ConvBottomBox.FontWeight = FontWeights.SemiBold;
        ConvTopBox.FontWeight = FontWeights.Normal;
    }
}
