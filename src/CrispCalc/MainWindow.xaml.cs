using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using CrispCalc.Infrastructure;
using CrispCalc.ViewModels;

namespace CrispCalc;

public partial class MainWindow : Window
{
    private readonly CalculatorViewModel _vm = new();
    private double _lastNormalWidth = 380;
    private double _lastNormalHeight = 600;
    private bool _historyWasOpen;
    private HwndSource? _hwndSource;
    private const int HotkeyId = 0xC51C;
    private const int WM_HOTKEY = 0x0312;
    private bool _hotkeyRegistered;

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
        _vm.ExportGraphPngAction = ExportGraphPng;

        WindowBackdrop.Apply(this, darkMode: true, backdropType: 2);
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        SourceInitialized += MainWindow_SourceInitialized;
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
            if (_settings.History?.Count > 0)
                _vm.LoadHistory(_settings.History.Select(h => (h.Expression, h.Result)));
            HotkeyEnabledCheckBox.IsChecked = _settings.HotkeyEnabled;
            AccentModeSystemRadio.IsChecked = !string.Equals(_settings.AccentMode, "Custom", StringComparison.OrdinalIgnoreCase);
            AccentModeCustomRadio.IsChecked = string.Equals(_settings.AccentMode, "Custom", StringComparison.OrdinalIgnoreCase);
            AccentColorBox.Text = string.IsNullOrWhiteSpace(_settings.AccentColor) ? "#FF4CC2FF" : _settings.AccentColor;
            AccentColorService.ApplyAccent(_settings.AccentMode, _settings.AccentColor);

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
            UnregisterGlobalHotkey();
            _hwndSource?.RemoveHook(WndProc);
            var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            if (_vm.IsCompactOverlay)
            {
                _settings.CompactWidth = bounds.Width;
                _settings.CompactHeight = bounds.Height;
                _settings.CompactLeft = bounds.Left;
                _settings.CompactTop = bounds.Top;
            }
            else
            {
                _settings.Width = bounds.Width;
                _settings.Height = bounds.Height;
                _settings.Left = bounds.Left;
                _settings.Top = bounds.Top;
                _settings.IsMaximized = WindowState == WindowState.Maximized;
            }
            _settings.Mode = _vm.Mode.ToString();
            _settings.AngleMode = _vm.AngleModeLabel;
            _settings.ConverterCategory = _vm.SelectedCategory?.Key ?? _settings.ConverterCategory;
            _settings.History = _vm.ExportHistoryForSettings().Select(h => new HistoryItemSetting { Expression = h.Expression, Result = h.Result }).ToList();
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
            case "Tape": _vm.SetMode(CalculatorMode.Tape); ApplyModeWindowSize(); break;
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
            _settings.Width = Width;
            _settings.Height = Height;
            _settings.Left = Left;
            _settings.Top = Top;
            MinWidth = 280;
            MinHeight = 320;
            Width = _settings.CompactWidth > 200 ? _settings.CompactWidth : 320;
            Height = _settings.CompactHeight > 200 ? _settings.CompactHeight : 420;
            if (IsPositionOnScreen(_settings.CompactLeft, _settings.CompactTop, Width, Height))
            {
                Left = _settings.CompactLeft;
                Top = _settings.CompactTop;
            }
            Topmost = true;
            _vm.IsAlwaysOnTop = true;
            TopMostButton.Foreground = (System.Windows.Media.Brush)FindResource("AccentBrush");
        }
        else
        {
            _settings.CompactWidth = Width;
            _settings.CompactHeight = Height;
            _settings.CompactLeft = Left;
            _settings.CompactTop = Top;
            Topmost = false;
            _vm.IsAlwaysOnTop = false;
            TopMostButton.Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
            MinWidth = 320;
            MinHeight = 480;
            Width = _lastNormalWidth > 200 ? _lastNormalWidth : (_vm.IsScientificMode ? 760 : 380);
            Height = _lastNormalHeight > 200 ? _lastNormalHeight : (_vm.IsScientificMode ? 620 : 600);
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
    private void ConverterEnergy_Click(object sender, RoutedEventArgs e) => SetConverter("energy");
    private void ConverterPressure_Click(object sender, RoutedEventArgs e) => SetConverter("pressure");
    private void ConverterPower_Click(object sender, RoutedEventArgs e) => SetConverter("power");
    private void ConverterAngle_Click(object sender, RoutedEventArgs e) => SetConverter("angle");
    private void DateCalc_Click(object sender, RoutedEventArgs e)
    {
        _vm.SetMode(CalculatorMode.DateCalculation);
        ModePopup.IsOpen = false;
        ApplyModeWindowSize();
    }

    private void TapeMode_Click(object sender, RoutedEventArgs e)
    {
        _vm.SetMode(CalculatorMode.Tape);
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
        else if (_vm.IsConverterMode || _vm.IsDateCalculationMode || _vm.IsTapeMode)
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

    private void GraphExportPng_Click(object sender, RoutedEventArgs e) => ExportGraphPng();

    private void ExportGraphPng()
    {
        try
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PNG Bild (*.png)|*.png",
                FileName = "crispcalc-graph.png",
                AddExtension = true,
                DefaultExt = ".png"
            };
            if (dlg.ShowDialog(this) != true) return;

            int width = Math.Max(1, (int)Math.Round(GraphPlot.ActualWidth));
            int height = Math.Max(1, (int)Math.Round(GraphPlot.ActualHeight));
            if (width <= 0 || height <= 0) return;

            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            var dv = new System.Windows.Media.DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var vb = new System.Windows.Media.VisualBrush(GraphPlot);
                dc.DrawRectangle(vb, null, new Rect(new Size(width, height)));
            }
            rtb.Render(dv);

            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = System.IO.File.Create(dlg.FileName);
            encoder.Save(fs);
        }
        catch
        {
            // ignore export errors (e.g. path not writable)
        }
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

    private void AccentSettingChanged(object sender, RoutedEventArgs e)
    {
        if (AccentModeSystemRadio == null || AccentModeCustomRadio == null) return;
        _settings.AccentMode = AccentModeCustomRadio.IsChecked == true ? "Custom" : "System";
        _settings.AccentColor = AccentColorBox?.Text?.Trim() ?? "#FF4CC2FF";
        AccentColorService.ApplyAccent(_settings.AccentMode, _settings.AccentColor);
        if (_hwndSource != null) SettingsService.Save(_settings);
    }

    private void AccentApply_Click(object sender, RoutedEventArgs e)
    {
        _settings.AccentMode = AccentModeCustomRadio.IsChecked == true ? "Custom" : "System";
        _settings.AccentColor = AccentColorBox?.Text?.Trim() ?? "#FF4CC2FF";
        AccentColorService.ApplyAccent(_settings.AccentMode, _settings.AccentColor);
        SettingsService.Save(_settings);
    }
    private void HotkeySettingChanged(object sender, RoutedEventArgs e)
    {
        if (HotkeyEnabledCheckBox == null) return;
        _settings.HotkeyEnabled = HotkeyEnabledCheckBox.IsChecked == true;
        _vm.SettingsStatusMessage = "";
        if (_hwndSource != null)
        {
            RegisterGlobalHotkey();
            SettingsService.Save(_settings);
        }
    }
    private void ConvBottom_GotFocus(object sender, RoutedEventArgs e)
    {
        _vm.ActivateConverterBottom();
        ConvBottomBox.FontWeight = FontWeights.SemiBold;
        ConvTopBox.FontWeight = FontWeights.Normal;
    }

    private void MainWindow_SourceInitialized(object? sender, EventArgs e)
    {
        _hwndSource = (HwndSource?)PresentationSource.FromVisual(this);
        _hwndSource?.AddHook(WndProc);
        RegisterGlobalHotkey();
    }

    private void RegisterGlobalHotkey()
    {
        UnregisterGlobalHotkey();
        if (!_settings.HotkeyEnabled) return;
        try
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return;
            uint modifiers = ParseHotkeyModifiers(_settings.HotkeyModifiers);
            uint key = ParseHotkeyKey(_settings.HotkeyKey);
            if (key == 0) { _vm.SettingsStatusMessage = "Globaler Hotkey: ungültige Taste."; return; }
            _hotkeyRegistered = RegisterHotKey(handle, HotkeyId, modifiers, key);
            if (!_hotkeyRegistered)
                _vm.SettingsStatusMessage = "Globaler Hotkey konnte nicht registriert werden (evtl. belegt).";
        }
        catch
        {
            _vm.SettingsStatusMessage = "Globaler Hotkey konnte nicht registriert werden.";
        }
    }

    private void UnregisterGlobalHotkey()
    {
        if (!_hotkeyRegistered) return;
        try
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle != IntPtr.Zero)
                UnregisterHotKey(handle, HotkeyId);
        }
        catch { }
        _hotkeyRegistered = false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            SummonWindow();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void SummonWindow()
    {
        try
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Show();
            Activate();
            Topmost = true;
            Topmost = _vm.IsAlwaysOnTop;
            Focus();
        }
        catch { }
    }

    private static uint ParseHotkeyModifiers(string? text)
    {
        uint mods = 0;
        var t = (text ?? string.Empty).ToUpperInvariant();
        if (t.Contains("ALT")) mods |= 0x0001;
        if (t.Contains("CTRL") || t.Contains("CONTROL")) mods |= 0x0002;
        if (t.Contains("SHIFT")) mods |= 0x0004;
        if (t.Contains("WIN")) mods |= 0x0008;
        return mods == 0 ? 0x0002 | 0x0001 : mods; // default Ctrl+Alt
    }

    private static uint ParseHotkeyKey(string? text)
    {
        var t = (text ?? string.Empty).Trim().ToUpperInvariant();
        if (t.Length == 1)
        {
            char c = t[0];
            if (c >= 'A' && c <= 'Z') return (uint)c;
            if (c >= '0' && c <= '9') return (uint)c;
        }
        return t switch
        {
            "F1" => 0x70, "F2" => 0x71, "F3" => 0x72, "F4" => 0x73,
            "F5" => 0x74, "F6" => 0x75, "F7" => 0x76, "F8" => 0x77,
            "F9" => 0x78, "F10" => 0x79, "F11" => 0x7A, "F12" => 0x7B,
            "SPACE" => 0x20,
            _ => 0
        };
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}