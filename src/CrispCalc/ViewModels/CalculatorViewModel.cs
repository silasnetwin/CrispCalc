using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CrispCalc.Core;
using CrispCalc.Infrastructure;

namespace CrispCalc.ViewModels;

public enum CalculatorMode
{
    Standard,
    Scientific,
    Programmer,
    Graph,
    Converter,
    DateCalculation,
    Tape,
    Settings
}

public sealed class CalculatorViewModel : ObservableObject
{
    private readonly CalculatorEngine _engine = new();
    private readonly ProgrammerEngine _prog = new();
    private readonly DefaultCalculatorService _defaultCalc = new();
    private string _display = "0";
    private string _expression = "";
    private string _errorMessage = "";
    private bool _isError;
    private string _angleModeLabel = "DEG";
    private bool _isAlwaysOnTop;
    private CalculatorMode _mode = CalculatorMode.Standard;
    private bool _isSecondFunction;
    private bool _isCompactOverlay;
    private bool _isBitKeypad;
    private string _hexDisplay = "0";
    private string _decDisplay = "0";
    private string _octDisplay = "0";
    private string _binDisplay = "0";
    private string _unsignedDecDisplay = "0";
    private long _progValue;
    private bool _isDefaultCalcReplacementEnabled;
    private bool _removeWindowsCalculatorApp;
    private bool _isWindowsCalculatorInstalled;
    private bool _isSettingsBusy;
    private string _settingsStatusMessage = "";
    private string _defaultCalcStatusBadge = "Standard: Windows-Rechner";

    public CalculatorViewModel()
    {
        History = new ObservableCollection<CalcHistoryEntry>();

        DigitCommand = new RelayCommand(p => InputDigit(p?.ToString() ?? ""));
        OperatorCommand = new RelayCommand(p => InputOperator(p?.ToString() ?? ""));
        DotCommand = new RelayCommand(InputDot);
        EqualsCommand = new RelayCommand(Evaluate);
        ClearCommand = new RelayCommand(ClearAll);
        ClearEntryCommand = new RelayCommand(ClearEntry);
        BackspaceCommand = new RelayCommand(Backspace);
        ToggleSignCommand = new RelayCommand(ToggleSign);
        UnaryCommand = new RelayCommand(p => ApplyUnary(p?.ToString() ?? ""));
        PercentCommand = new RelayCommand(ApplyPercent);
        MemoryClearCommand = new RelayCommand(() => { _engine.MemoryClear(); Raise(nameof(HasMemory)); Raise(nameof(MemoryValue)); });
        MemoryRecallCommand = new RelayCommand(MemoryRecall);
        MemoryAddCommand = new RelayCommand(() => MemoryDelta(+1));
        MemorySubtractCommand = new RelayCommand(() => MemoryDelta(-1));
        MemoryStoreCommand = new RelayCommand(MemoryStore);
        ClearHistoryCommand = new RelayCommand(() => { _engine.ClearHistory(); History.Clear(); });
        UseHistoryEntryCommand = new RelayCommand(p => UseHistoryEntry(p as CalcHistoryEntry));
        DeleteHistoryEntryCommand = new RelayCommand(p => DeleteHistoryEntry(p as CalcHistoryEntry));
        CopyHistoryExpressionCommand = new RelayCommand(p => { if (p is CalcHistoryEntry h) CopyToClipboardAction?.Invoke(h.Expression); });
        CopyHistoryResultCommand = new RelayCommand(p => { if (p is CalcHistoryEntry h) CopyToClipboardAction?.Invoke(h.Result); });
        CycleAngleModeCommand = new RelayCommand(CycleAngleMode);
        CopyCommand = new RelayCommand(CopyToClipboard);
        CopyExpressionCommand = new RelayCommand(CopyExpressionToClipboard);
        PasteCommand = new RelayCommand(PasteFromClipboard);
        SetModeCommand = new RelayCommand(p => SetMode(ParseMode(p?.ToString())));
        ToggleSecondFunctionCommand = new RelayCommand(() => IsSecondFunction = !IsSecondFunction);
        OpenSettingsCommand = new RelayCommand(OpenSettings);
        BackFromSettingsCommand = new RelayCommand(LeaveSettings);
        EnableDefaultCalcReplacementCommand = new RelayCommand(EnableDefaultCalcReplacement);
        DisableDefaultCalcReplacementCommand = new RelayCommand(DisableDefaultCalcReplacement);
        RefreshDefaultCalcStatusCommand = new RelayCommand(RefreshDefaultCalcStatus);
        RefreshDefaultCalcStatus();
        CheckForUpdatesCommand = new RelayCommand(() => _ = CheckForUpdatesAsync());
        DownloadAndInstallUpdateCommand = new RelayCommand(() => _ = DownloadAndInstallUpdateAsync());
        OpenReleasePageCommand = new RelayCommand(OpenReleasePage);
        ToggleCompactOverlayCommand = new RelayCommand(ToggleCompactOverlay);
        InsertConstantCommand = new RelayCommand(p => InsertConstant(p?.ToString() ?? ""));
        ParenthesisCommand = new RelayCommand(p => InsertParenthesis(p?.ToString() ?? ""));
        SetBaseCommand = new RelayCommand(p => SetBase(ParseBase(p?.ToString())));
        CycleWordSizeCommand = new RelayCommand(CycleWordSize);
        ToggleBitKeypadCommand = new RelayCommand(() => IsBitKeypad = !IsBitKeypad);
        ToggleBitCommand = new RelayCommand(p => ToggleBit(p?.ToString()));
        BitwiseOperatorCommand = new RelayCommand(p => InputOperator(p?.ToString() ?? ""));
        AddGraphFunctionCommand = new RelayCommand(AddGraphFunction);
        RemoveGraphFunctionCommand = new RelayCommand(p => RemoveGraphFunction(p as GraphFunctionItem));
        ToggleGraphFunctionCommand = new RelayCommand(p => { if (p is GraphFunctionItem g) { g.IsVisible = !g.IsVisible; Raise(nameof(GraphFunctions)); GraphFunctionsChanged?.Invoke(); } });
        GenerateGraphTableCommand = new RelayCommand(GenerateGraphTable);
        ExportGraphPngCommand = new RelayCommand(() => ExportGraphPngAction?.Invoke());
        CopyGraphTableCommand = new RelayCommand(CopyGraphTableToClipboard);
        NewGraphExpression = "sin(x)";
        TapeLines = new ObservableCollection<TapeLine>();
        RecalculateTapeCommand = new RelayCommand(RecalculateTape);
        ClearTapeCommand = new RelayCommand(() => { TapeInput = string.Empty; TapeLines.Clear(); TapeTotal = "0"; TapeError = ""; });
        CopyTapeCommand = new RelayCommand(CopyTapeToClipboard);
        GraphFunctions = new ObservableCollection<GraphFunctionItem>();
        _selectedCategory = UnitConverterEngine.Categories.First();
        _fromUnit = _selectedCategory.Units.First();
        _toUnit = _selectedCategory.Units.Skip(1).FirstOrDefault() ?? _fromUnit;
        UpdateConverter();
        CalculateDate();
    }

    public string Display { get => _display; private set => SetProperty(ref _display, value); }
    public string Expression { get => _expression; private set => SetProperty(ref _expression, value); }
    public string ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }
    public bool IsError { get => _isError; private set => SetProperty(ref _isError, value); }
    public string AngleModeLabel { get => _angleModeLabel; private set => SetProperty(ref _angleModeLabel, value); }
    public bool IsAlwaysOnTop { get => _isAlwaysOnTop; set => SetProperty(ref _isAlwaysOnTop, value); }

    public bool IsDefaultCalcReplacementEnabled
    {
        get => _isDefaultCalcReplacementEnabled;
        private set => SetProperty(ref _isDefaultCalcReplacementEnabled, value);
    }

    public bool RemoveWindowsCalculatorApp
    {
        get => _removeWindowsCalculatorApp;
        set => SetProperty(ref _removeWindowsCalculatorApp, value);
    }

    public bool IsWindowsCalculatorInstalled
    {
        get => _isWindowsCalculatorInstalled;
        private set => SetProperty(ref _isWindowsCalculatorInstalled, value);
    }

    public bool IsSettingsBusy
    {
        get => _isSettingsBusy;
        private set => SetProperty(ref _isSettingsBusy, value);
    }

    public string SettingsStatusMessage
    {
        get => _settingsStatusMessage;
        set => SetProperty(ref _settingsStatusMessage, value);
    }

    public string DefaultCalcStatusBadge
    {
        get => _defaultCalcStatusBadge;
        private set => SetProperty(ref _defaultCalcStatusBadge, value);
    }

    public string AppVersion => "v" + (System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.2.0");
    private bool _isUpdateBusy;
    private bool _isUpdateAvailable;
    private string _updateStatusMessage = "Noch nicht geprüft.";
    private string _updateAvailableVersion = "";
    private UpdateCheckResult? _lastUpdateCheck;
    public bool IsUpdateBusy { get => _isUpdateBusy; private set => SetProperty(ref _isUpdateBusy, value); }
    public bool IsUpdateAvailable { get => _isUpdateAvailable; private set => SetProperty(ref _isUpdateAvailable, value); }
    public string UpdateStatusMessage { get => _updateStatusMessage; private set => SetProperty(ref _updateStatusMessage, value); }
    public string UpdateAvailableVersion { get => _updateAvailableVersion; private set => SetProperty(ref _updateAvailableVersion, value); }
    public string InstallPath => Environment.ExpandEnvironmentVariables(@"%LocalAppData%\Programs\CrispCalc\CrispCalc.exe");
    public string GitHubUrl => "https://github.com/silasnetwin/CrispCalc";
    public string WebsiteUrl => "https://silasnet.win";

    public CalculatorMode Mode
    {
        get => _mode;
        private set
        {
            if (SetProperty(ref _mode, value))
            {
                Raise(nameof(IsStandardMode));
                Raise(nameof(IsScientificMode));
                Raise(nameof(IsProgrammerMode));
                Raise(nameof(IsGraphMode));
                Raise(nameof(IsConverterMode));
                Raise(nameof(IsDateCalculationMode));
                Raise(nameof(IsTapeMode));
                Raise(nameof(IsSettingsMode));
                Raise(nameof(ModeTitle));
                Raise(nameof(IsBitKeypadVisible));
                Raise(nameof(IsProgrammerKeypadVisible));
            }
        }
    }

    public bool IsStandardMode => Mode == CalculatorMode.Standard;
    public bool IsScientificMode => Mode == CalculatorMode.Scientific;
    public bool IsProgrammerMode => Mode == CalculatorMode.Programmer;
    public bool IsGraphMode => Mode == CalculatorMode.Graph;
    public bool IsConverterMode => Mode == CalculatorMode.Converter;
    public bool IsDateCalculationMode => Mode == CalculatorMode.DateCalculation;
    public bool IsTapeMode => Mode == CalculatorMode.Tape;
    public bool IsSettingsMode => Mode == CalculatorMode.Settings;
    public string ModeTitle => Mode switch
    {
        CalculatorMode.Scientific => "Wissenschaftlich",
        CalculatorMode.Programmer => "Programmierer",
        CalculatorMode.Graph => "Grafik",
        CalculatorMode.Converter => SelectedCategory?.Name ?? "Umrechner",
        CalculatorMode.DateCalculation => "Datumsberechnung",
        CalculatorMode.Tape => "Rechenstreifen",
        CalculatorMode.Settings => "Einstellungen",
        _ => "Standard"
    };

    public bool IsSecondFunction
    {
        get => _isSecondFunction;
        set
        {
            if (SetProperty(ref _isSecondFunction, value))
            {
                Raise(nameof(SinLabel));
                Raise(nameof(CosLabel));
                Raise(nameof(TanLabel));
                Raise(nameof(SquareLabel));
                Raise(nameof(SqrtLabel));
                Raise(nameof(LogLabel));
                Raise(nameof(LnLabel));
            }
        }
    }

    public bool IsCompactOverlay
    {
        get => _isCompactOverlay;
        private set
        {
            if (SetProperty(ref _isCompactOverlay, value))
                Raise(nameof(IsNotCompactOverlay));
        }
    }

    public bool IsNotCompactOverlay => !IsCompactOverlay;

    public bool IsBitKeypad
    {
        get => _isBitKeypad;
        set
        {
            if (SetProperty(ref _isBitKeypad, value))
            {
                Raise(nameof(IsBitKeypadVisible));
                Raise(nameof(IsProgrammerKeypadVisible));
            }
        }
    }

    public bool IsBitKeypadVisible => IsProgrammerMode && IsBitKeypad && !IsCompactOverlay;
    public bool IsProgrammerKeypadVisible => IsProgrammerMode && !IsBitKeypad && !IsCompactOverlay;

    public string HexDisplay { get => _hexDisplay; private set => SetProperty(ref _hexDisplay, value); }
    public string DecDisplay { get => _decDisplay; private set => SetProperty(ref _decDisplay, value); }
    public string OctDisplay { get => _octDisplay; private set => SetProperty(ref _octDisplay, value); }
    public string BinDisplay { get => _binDisplay; private set => SetProperty(ref _binDisplay, value); }
    public string UnsignedDecDisplay { get => _unsignedDecDisplay; private set => SetProperty(ref _unsignedDecDisplay, value); }
    public string WordSizeLabel => _prog.WordSize.ToString().ToUpperInvariant();
    public string ActiveBaseLabel => _prog.ActiveBase switch { NumberBase.Hexadecimal => "HEX", NumberBase.Decimal => "DEC", NumberBase.Octal => "OCT", NumberBase.Binary => "BIN", _ => "DEC" };
    public bool IsHexBase => _prog.ActiveBase == NumberBase.Hexadecimal;
    public bool IsDecBase => _prog.ActiveBase == NumberBase.Decimal;
    public bool IsOctBase => _prog.ActiveBase == NumberBase.Octal;
    public bool IsBinBase => _prog.ActiveBase == NumberBase.Binary;
    public long CurrentProgrammerValue => _progValue;
    public string SinLabel => IsSecondFunction ? "sin⁻¹" : "sin";
    public string CosLabel => IsSecondFunction ? "cos⁻¹" : "cos";
    public string TanLabel => IsSecondFunction ? "tan⁻¹" : "tan";
    public string SquareLabel => IsSecondFunction ? "x³" : "x²";
    public string SqrtLabel => IsSecondFunction ? "∛x" : "²√x";
    public string LogLabel => IsSecondFunction ? "2ˣ" : "log";
    public string LnLabel => IsSecondFunction ? "eˣ" : "ln";

    public bool HasMemory => _engine.HasMemory;
    public string MemoryValue => CalculatorEngine.FormatResult(_engine.Memory);
    public AngleMode AngleMode => _engine.AngleMode;
    public ObservableCollection<CalcHistoryEntry> History { get; }

    public RelayCommand DigitCommand { get; }
    public RelayCommand OperatorCommand { get; }
    public RelayCommand DotCommand { get; }
    public RelayCommand EqualsCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand ClearEntryCommand { get; }
    public RelayCommand BackspaceCommand { get; }
    public RelayCommand ToggleSignCommand { get; }
    public RelayCommand UnaryCommand { get; }
    public RelayCommand PercentCommand { get; }
    public RelayCommand MemoryClearCommand { get; }
    public RelayCommand MemoryRecallCommand { get; }
    public RelayCommand MemoryAddCommand { get; }
    public RelayCommand MemorySubtractCommand { get; }
    public RelayCommand MemoryStoreCommand { get; }
    public RelayCommand ClearHistoryCommand { get; }
    public RelayCommand UseHistoryEntryCommand { get; }
    public RelayCommand DeleteHistoryEntryCommand { get; }
    public RelayCommand CopyHistoryExpressionCommand { get; }
    public RelayCommand CopyHistoryResultCommand { get; }
    public RelayCommand CycleAngleModeCommand { get; }
    public RelayCommand CopyCommand { get; }
    public RelayCommand CopyExpressionCommand { get; }
    public RelayCommand PasteCommand { get; }
    public RelayCommand SetModeCommand { get; }
    public RelayCommand ToggleSecondFunctionCommand { get; }
    public RelayCommand OpenSettingsCommand { get; }
    public RelayCommand BackFromSettingsCommand { get; }
    public RelayCommand EnableDefaultCalcReplacementCommand { get; }
    public RelayCommand DisableDefaultCalcReplacementCommand { get; }
    public RelayCommand RefreshDefaultCalcStatusCommand { get; }
    public RelayCommand CheckForUpdatesCommand { get; }
    public RelayCommand DownloadAndInstallUpdateCommand { get; }
    public RelayCommand OpenReleasePageCommand { get; }
    public RelayCommand ToggleCompactOverlayCommand { get; }
    public RelayCommand InsertConstantCommand { get; }
    public RelayCommand ParenthesisCommand { get; }
    public RelayCommand SetBaseCommand { get; }
    public RelayCommand CycleWordSizeCommand { get; }
    public RelayCommand ToggleBitKeypadCommand { get; }
    public RelayCommand ToggleBitCommand { get; }
    public RelayCommand BitwiseOperatorCommand { get; }
    public RelayCommand AddGraphFunctionCommand { get; }
    public RelayCommand RemoveGraphFunctionCommand { get; }
    public RelayCommand ToggleGraphFunctionCommand { get; }
    public RelayCommand GenerateGraphTableCommand { get; }
    public RelayCommand ExportGraphPngCommand { get; }
    public RelayCommand CopyGraphTableCommand { get; }
    public RelayCommand RecalculateTapeCommand { get; }
    public RelayCommand ClearTapeCommand { get; }
    public RelayCommand CopyTapeCommand { get; }

    public ObservableCollection<GraphFunctionItem> GraphFunctions { get; private set; } = new();
    public ObservableCollection<GraphTableRow> GraphTableRows { get; } = new();
    private string _graphTableXMin = "-10";
    private string _graphTableXMax = "10";
    private string _graphTableStep = "1";
    public string GraphTableXMin { get => _graphTableXMin; set => SetProperty(ref _graphTableXMin, value); }
    public string GraphTableXMax { get => _graphTableXMax; set => SetProperty(ref _graphTableXMax, value); }
    public string GraphTableStep { get => _graphTableStep; set => SetProperty(ref _graphTableStep, value); }
    public Action? ExportGraphPngAction { get; set; }
    public Func<string?>? SaveGraphPngPathAction { get; set; }

    public ObservableCollection<TapeLine> TapeLines { get; private set; } = new();
    private string _tapeInput = "12.50\n3.20\n-1.00";
    private string _tapeTotal = "0";
    private string _tapeError = "";
    public string TapeInput { get => _tapeInput; set => SetProperty(ref _tapeInput, value); }
    public string TapeTotal { get => _tapeTotal; private set => SetProperty(ref _tapeTotal, value); }
    public string TapeError { get => _tapeError; private set => SetProperty(ref _tapeError, value); }
    private string _newGraphExpression = "sin(x)";
    private CalculatorMode _modeBeforeSettings = CalculatorMode.Standard;
    public string NewGraphExpression { get => _newGraphExpression; set => SetProperty(ref _newGraphExpression, value); }
    public Action? GraphFunctionsChanged { get; set; }

    public void AddGraphFunction()
    {
        if (string.IsNullOrWhiteSpace(NewGraphExpression)) return;
        try
        {
            var expr = new GraphExpression(NewGraphExpression.Trim());
            var colors = new[] { "#4CC2FF", "#FFB86B", "#7CFF8A", "#FF7C9C", "#C9A7FF" };
            string color = colors[GraphFunctions.Count % colors.Length];
            GraphFunctions.Add(new GraphFunctionItem(NewGraphExpression.Trim(), expr, color));
            GraphFunctionsChanged?.Invoke();
        }
        catch (CalcException)
        {
            // ignore invalid expression for now
        }
    }

    public void RemoveGraphFunction(GraphFunctionItem? item)
    {
        if (item is null) return;
        GraphFunctions.Remove(item);
        GraphFunctionsChanged?.Invoke();
    }

    public void GenerateGraphTable()
    {
        GraphTableRows.Clear();
        var visible = GraphFunctions.Where(f => f.IsVisible).ToList();
        if (visible.Count == 0) return;
        if (!double.TryParse((GraphTableXMin ?? string.Empty).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double xMin)) xMin = -10;
        if (!double.TryParse((GraphTableXMax ?? string.Empty).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double xMax)) xMax = 10;
        if (!double.TryParse((GraphTableStep ?? string.Empty).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double step)) step = 1;
        if (step <= 0) step = 1;
        if (xMax < xMin) (xMin, xMax) = (xMax, xMin);
        int maxRows = 500;
        int count = 0;
        for (double x = xMin; x <= xMax + step / 2 && count < maxRows; x += step, count++)
        {
            double xr = Math.Round(x, 10);
            foreach (var f in visible)
            {
                if (f.Expression.TryEvaluate(xr, AngleMode, out double y))
                    GraphTableRows.Add(new GraphTableRow(f.ExpressionText, xr.ToString("0.####", CultureInfo.InvariantCulture), y.ToString("0.#######", CultureInfo.InvariantCulture)));
                else
                    GraphTableRows.Add(new GraphTableRow(f.ExpressionText, xr.ToString("0.####", CultureInfo.InvariantCulture), "—"));
            }
        }
    }

    public void CopyGraphTableToClipboard()
    {
        if (GraphTableRows.Count == 0) return;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Funktion\tx\ty");
        foreach (var row in GraphTableRows)
            sb.AppendLine($"{row.Function}\t{row.X}\t{row.Y}");
        CopyToClipboardAction?.Invoke(sb.ToString());
    }
    public void RecalculateTape()
    {
        TapeLines.Clear();
        decimal total = 0m;
        TapeError = "";
        var lines = (TapeInput ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                // Allow lines like "+ 2" by treating leading +/- as continuation from 0
                string expr = line;
                decimal value = new ExpressionEvaluator(AngleMode).Evaluate(expr);
                total += value;
                TapeLines.Add(new TapeLine(line, CalculatorEngine.FormatResult(value), ""));
            }
            catch (Exception ex)
            {
                TapeLines.Add(new TapeLine(line, "?", ex.Message));
                TapeError = "Einige Zeilen konnten nicht berechnet werden.";
            }
        }
        TapeTotal = CalculatorEngine.FormatResult(total);
    }

    public void CopyTapeToClipboard()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var line in TapeLines)
            sb.AppendLine($"{line.Expression} = {line.Result}");
        sb.AppendLine($"Summe = {TapeTotal}");
        CopyToClipboardAction?.Invoke(sb.ToString());
    }

    public async Task CheckForUpdatesAsync()
    {
        if (IsUpdateBusy) return;
        IsUpdateBusy = true;
        UpdateStatusMessage = "Suche nach Updates...";
        try
        {
            var result = await UpdateService.CheckForUpdatesAsync();
            _lastUpdateCheck = result;
            IsUpdateAvailable = result.UpdateAvailable;
            UpdateAvailableVersion = result.LatestVersion;
            UpdateStatusMessage = result.Message;
        }
        catch (Exception ex)
        {
            IsUpdateAvailable = false;
            UpdateStatusMessage = "Update-Prüfung fehlgeschlagen: " + ex.Message;
        }
        finally
        {
            IsUpdateBusy = false;
        }
    }

    public async Task DownloadAndInstallUpdateAsync()
    {
        if (IsUpdateBusy || _lastUpdateCheck == null || !_lastUpdateCheck.UpdateAvailable) return;
        if (string.IsNullOrWhiteSpace(_lastUpdateCheck.DownloadUrl))
        {
            OpenReleasePage();
            return;
        }

        IsUpdateBusy = true;
        UpdateStatusMessage = "Update wird heruntergeladen...";
        try
        {
            var path = await UpdateService.DownloadUpdateAsync(_lastUpdateCheck.DownloadUrl!, _lastUpdateCheck.AssetName);
            UpdateStatusMessage = "Update heruntergeladen. Installation wird gestartet...";
            UpdateService.LaunchInstallerAndExit(path);
            System.Windows.Application.Current?.Dispatcher.Invoke(() => System.Windows.Application.Current.Shutdown());
        }
        catch (Exception ex)
        {
            UpdateStatusMessage = "Update fehlgeschlagen: " + ex.Message;
            IsUpdateBusy = false;
        }
    }

    private void OpenReleasePage()
    {
        var url = _lastUpdateCheck?.ReleasePageUrl;
        if (string.IsNullOrWhiteSpace(url)) url = "https://github.com/silasnetwin/CrispCalc/releases/latest";
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    // -------- Converter --------
    public IReadOnlyList<UnitCategory> ConverterCategories => UnitConverterEngine.Categories;
    private UnitCategory? _selectedCategory;
    private UnitDef? _fromUnit;
    private UnitDef? _toUnit;
    private string _converterInput = "1";
    private string _converterResult = "0";
    private bool _isConverterTopActive = true;

    public UnitCategory? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value))
            {
                FromUnit = value?.Units.FirstOrDefault();
                ToUnit = value?.Units.Skip(1).FirstOrDefault() ?? value?.Units.FirstOrDefault();
                Raise(nameof(ModeTitle));
                UpdateConverter();
            }
        }
    }
    public UnitDef? FromUnit { get => _fromUnit; set { if (SetProperty(ref _fromUnit, value)) UpdateConverter(); } }
    public UnitDef? ToUnit { get => _toUnit; set { if (SetProperty(ref _toUnit, value)) UpdateConverter(); } }
    public string ConverterInput
    {
        get => _converterInput;
        set { if (SetProperty(ref _converterInput, value)) { if (IsConverterTopActive) UpdateConverter(); } }
    }
    public string ConverterResult
    {
        get => _converterResult;
        set { if (SetProperty(ref _converterResult, value)) { if (!IsConverterTopActive) UpdateConverterReverse(); } }
    }
    public bool IsConverterTopActive
    {
        get => _isConverterTopActive;
        set
        {
            if (SetProperty(ref _isConverterTopActive, value))
            {
                Raise(nameof(IsConverterBottomActive));
            }
        }
    }
    public bool IsConverterBottomActive => !IsConverterTopActive;

    public void SetConverterCategory(string key)
    {
        SelectedCategory = UnitConverterEngine.GetCategory(key);
        SetMode(CalculatorMode.Converter);
    }

    public void ActivateConverterTop() => IsConverterTopActive = true;
    public void ActivateConverterBottom() => IsConverterTopActive = false;

    private string ActiveConverterValue
    {
        get => IsConverterTopActive ? ConverterInput : ConverterResult;
        set { if (IsConverterTopActive) ConverterInput = value; else ConverterResult = value; }
    }

    public void ConverterInputDigit(string digit)
    {
        if (string.IsNullOrEmpty(digit)) return;
        var cur = ActiveConverterValue;
        ActiveConverterValue = cur == "0" ? digit : cur + digit;
    }
    public void ConverterInputDot()
    {
        var cur = ActiveConverterValue;
        if (!cur.Contains('.')) ActiveConverterValue = cur + ".";
    }
    public void ConverterBackspace()
    {
        var cur = ActiveConverterValue;
        ActiveConverterValue = cur.Length <= 1 ? "0" : cur[..^1];
    }
    public void ConverterClear()
    {
        ActiveConverterValue = "0";
    }
    public void ConverterToggleSign()
    {
        var cur = ActiveConverterValue;
        if (cur.StartsWith("-")) ActiveConverterValue = cur[1..];
        else if (cur != "0") ActiveConverterValue = "-" + cur;
    }

    private void UpdateConverter()
    {
        if (SelectedCategory is null || FromUnit is null || ToUnit is null) { _converterResult = "0"; Raise(nameof(ConverterResult)); return; }
        if (!decimal.TryParse(ConverterInput.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v))
        { _converterResult = "0"; Raise(nameof(ConverterResult)); return; }
        try
        {
            var r = UnitConverterEngine.Convert(SelectedCategory.Key, FromUnit.Key, ToUnit.Key, v);
            _converterResult = CalculatorEngine.FormatResult(r);
            Raise(nameof(ConverterResult));
        }
        catch { _converterResult = "Fehler"; Raise(nameof(ConverterResult)); }
    }

    private void UpdateConverterReverse()
    {
        if (SelectedCategory is null || FromUnit is null || ToUnit is null) { _converterInput = "0"; Raise(nameof(ConverterInput)); return; }
        if (!decimal.TryParse(ConverterResult.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v))
        { _converterInput = "0"; Raise(nameof(ConverterInput)); return; }
        try
        {
            var r = UnitConverterEngine.Convert(SelectedCategory.Key, ToUnit.Key, FromUnit.Key, v);
            _converterInput = CalculatorEngine.FormatResult(r);
            Raise(nameof(ConverterInput));
        }
        catch { _converterInput = "Fehler"; Raise(nameof(ConverterInput)); }
    }

    // -------- Date calculation --------
    private bool _isDateDifferenceMode = true;
    private DateTime _startDate = DateTime.Today;
    private DateTime _endDate = DateTime.Today;
    private int _addYears;
    private int _addMonths;
    private int _addDays;
    private bool _subtractDaysMode;
    private string _dateResultText = "";

    public bool IsDateDifferenceMode { get => _isDateDifferenceMode; set { if (SetProperty(ref _isDateDifferenceMode, value)) { Raise(nameof(IsDateAddMode)); CalculateDate(); } } }
    public bool IsDateAddMode => !IsDateDifferenceMode;
    public DateTime StartDate { get => _startDate; set { if (SetProperty(ref _startDate, value)) CalculateDate(); } }
    public DateTime EndDate { get => _endDate; set { if (SetProperty(ref _endDate, value)) CalculateDate(); } }
    public int AddYears { get => _addYears; set { if (SetProperty(ref _addYears, value)) CalculateDate(); } }
    public int AddMonths { get => _addMonths; set { if (SetProperty(ref _addMonths, value)) CalculateDate(); } }
    public int AddDays { get => _addDays; set { if (SetProperty(ref _addDays, value)) CalculateDate(); } }
    public bool SubtractDaysMode { get => _subtractDaysMode; set { if (SetProperty(ref _subtractDaysMode, value)) CalculateDate(); } }
    public string DateResultText { get => _dateResultText; private set => SetProperty(ref _dateResultText, value); }

    public void CalculateDate()
    {
        if (IsDateDifferenceMode)
        {
            var r = DateCalculatorEngine.Difference(StartDate, EndDate);
            DateResultText = $"{r.Years} Jahre, {r.Months} Monate, {r.Weeks} Wochen, {r.Days} Tage (gesamt: {r.TotalDays} Tage)";
        }
        else
        {
            var r = DateCalculatorEngine.Add(StartDate, AddYears, AddMonths, AddDays, SubtractDaysMode);
            DateResultText = $"Ergebnis: {r.Date:dd.MM.yyyy}";
        }
    }

    public Action<string>? CopyToClipboardAction { get; set; }
    public Func<string?>? PasteFromClipboardAction { get; set; }
    public Action? ToggleCompactOverlayAction { get; set; }
    public Action? ModeChangedAction { get; set; }

    private string _pendingExpression = "";
    private string _lastOperator = "";
    private bool _freshInput = true;
    private int _openParenCount;

    public void InputDigit(string digit)
    {
        if (string.IsNullOrEmpty(digit)) return;
        if (IsProgrammerMode)
        {
            InputProgrammerDigit(digit);
            return;
        }
        if (!char.IsDigit(digit[0])) return;
        ClearErrorIfNeeded();
        if (_freshInput || Display == "0") { Display = digit; _freshInput = false; }
        else { if (Display.Replace("-", "").Replace(".", "").Length >= 16) return; Display += digit; }
    }

    public void InputDot()
    {
        ClearErrorIfNeeded();
        if (_freshInput) { Display = "0."; _freshInput = false; return; }
        if (!Display.Contains('.')) Display += ".";
    }

    public void InputOperator(string op)
    {
        ClearErrorIfNeeded();
        if (IsProgrammerMode)
        {
            InputProgrammerOperator(op);
            return;
        }
        string mapped = op switch { "×" or "x" or "*" => "*", "÷" or "/" => "/", "−" => "-", "^" => "^", _ => op };
        if (mapped is not ("+" or "-" or "*" or "/" or "^")) return;

        if (!_freshInput || string.IsNullOrEmpty(_pendingExpression))
        {
            _pendingExpression = string.IsNullOrEmpty(_pendingExpression)
                ? Display
                : _pendingExpression + " " + _lastOperator + " " + Display;
        }
        _lastOperator = mapped;
        Expression = FormatExpressionForDisplay(_pendingExpression) + " " + SymbolForOperator(mapped);
        _freshInput = true;
    }

    public void Evaluate()
    {
        ClearErrorIfNeeded();
        if (IsProgrammerMode)
        {
            EvaluateProgrammer();
            return;
        }
        string exprToEval;
        if (string.IsNullOrEmpty(_pendingExpression))
            exprToEval = NormalizeExpression(Display);
        else
        {
            string op = string.IsNullOrEmpty(_lastOperator) ? "+" : _lastOperator;
            exprToEval = _pendingExpression + " " + op + " " + Display;
        }

        int open = CountChar(exprToEval, '(') - CountChar(exprToEval, ')');
        if (open > 0) exprToEval += new string(')', open);

        try
        {
            string result = _engine.Evaluate(exprToEval);
            Expression = FormatExpressionForDisplay(exprToEval) + " =";
            Display = result;
            _pendingExpression = "";
            _lastOperator = "";
            _openParenCount = 0;
            _freshInput = true;
            SyncHistory();
        }
        catch (CalcException ex) { ShowError(ex.Message); }
        catch (OverflowException) { ShowError("Ueberlauf."); }
    }

    public void ClearAll()
    {
        Display = "0"; Expression = ""; _pendingExpression = ""; _lastOperator = ""; _openParenCount = 0;
        _freshInput = true; IsError = false; ErrorMessage = "";
        if (IsProgrammerMode) { _progValue = 0; RefreshProgrammerDisplays(); }
    }

    public void ClearEntry()
    {
        if (IsError) { ClearAll(); return; }
        Display = "0"; _freshInput = true;
        if (IsProgrammerMode) { _progValue = 0; RefreshProgrammerDisplays(); }
    }

    public void Backspace()
    {
        if (IsError) { ClearAll(); return; }
        if (_freshInput) return;
        if (Display.Length <= 1 || (Display.Length == 2 && Display.StartsWith('-')))
        {
            Display = "0";
            _freshInput = true;
            if (IsProgrammerMode) { _progValue = 0; RefreshProgrammerDisplays(); }
            return;
        }
        Display = Display[..^1];
        if (IsProgrammerMode)
        {
            try { _progValue = _prog.Parse(Display.Replace(" ", ""), _prog.ActiveBase); RefreshProgrammerDisplays(); } catch { }
        }
    }

    public void ToggleSign()
    {
        if (IsError) { ClearAll(); return; }
        if (IsProgrammerMode)
        {
            ApplyProgrammerUnary("NEG");
            return;
        }
        if (Display == "0") return;
        Display = Display.StartsWith('-') ? Display[1..] : "-" + Display;
    }

    public void ApplyUnary(string op)
    {
        if (IsError) { ClearAll(); return; }
        if (IsProgrammerMode)
        {
            if (op.Equals("NOT", StringComparison.OrdinalIgnoreCase))
            {
                ApplyProgrammerUnary("NOT");
                return;
            }
            if (op.Equals("BSWAP", StringComparison.OrdinalIgnoreCase))
            {
                ApplyProgrammerUnary("BSWAP");
                return;
            }
            // ignore non-programmer unary ops
        }
        try
        {
            decimal value = CalculatorEngine.ParseDisplayNumber(Display);
            decimal result;
            string label;
            switch (op)
            {
                case "square": result = value * value; label = $"sqr({Display})"; break;
                case "cube": result = value * value * value; label = $"cube({Display})"; break;
                case "sqrt": result = Sqrt(value); label = $"sqrt({Display})"; break;
                case "cuberoot": result = Cbrt(value); label = $"cbrt({Display})"; break;
                case "reciprocal":
                    if (value == 0m) throw new CalcException("Division durch Null.");
                    result = 1m / value; label = $"1/({Display})"; break;
                case "abs": result = Math.Abs(value); label = $"abs({Display})"; break;
                case "floor": result = decimal.Floor(value); label = $"floor({Display})"; break;
                case "ceil": result = decimal.Ceiling(value); label = $"ceil({Display})"; break;
                case "factorial": result = Factorial(value); label = $"fact({Display})"; break;
                case "exp": result = Exp(value); label = $"e^({Display})"; break;
                case "tenpow": result = Pow10(value); label = $"10^({Display})"; break;
                case "twopow": result = Pow2(value); label = $"2^({Display})"; break;
                case "ln": result = Ln(value); label = $"ln({Display})"; break;
                case "log": result = Log10(value); label = $"log({Display})"; break;
                case "sin": result = Sin(value); label = $"sin({Display})"; break;
                case "cos": result = Cos(value); label = $"cos({Display})"; break;
                case "tan": result = Tan(value); label = $"tan({Display})"; break;
                case "asin": result = Asin(value); label = $"sin^-1({Display})"; break;
                case "acos": result = Acos(value); label = $"cos^-1({Display})"; break;
                case "atan": result = Atan(value); label = $"tan^-1({Display})"; break;
                default: throw new CalcException($"Unbekannte Operation: {op}");
            }

            Expression = string.IsNullOrEmpty(_pendingExpression)
                ? label
                : FormatExpressionForDisplay(_pendingExpression) + " " + SymbolForOperator(_lastOperator) + " " + label;
            Display = CalculatorEngine.FormatResult(result);
            _freshInput = true;
        }
        catch (CalcException ex) { ShowError(ex.Message); }
        catch (OverflowException) { ShowError("Ueberlauf."); }
    }

    public void ApplyPercent()
    {
        if (IsError) { ClearAll(); return; }
        if (IsProgrammerMode)
        {
            InputOperator("%");
            return;
        }
        try
        {
            decimal value = CalculatorEngine.ParseDisplayNumber(Display);
            decimal result;
            if (!string.IsNullOrEmpty(_pendingExpression) && !string.IsNullOrEmpty(_lastOperator))
            {
                decimal baseValue = new ExpressionEvaluator(_engine.AngleMode).Evaluate(_pendingExpression);
                result = baseValue * value / 100m;
            }
            else result = value / 100m;
            Display = CalculatorEngine.FormatResult(result);
            _freshInput = true;
        }
        catch (CalcException ex) { ShowError(ex.Message); }
    }

    public void MemoryRecall()
    {
        if (IsError) { ClearAll(); return; }
        if (IsProgrammerMode)
        {
            _progValue = _prog.Normalize((long)Math.Clamp(_engine.Memory, long.MinValue, long.MaxValue));
            Display = _prog.Format(_progValue, _prog.ActiveBase);
            _freshInput = true;
            RefreshProgrammerDisplays();
            return;
        }

        Display = CalculatorEngine.FormatResult(_engine.Memory);
        _freshInput = true;
    }

    public void MemoryStore()
    {
        if (IsError) return;
        if (TryGetCurrentDecimal(out var v))
        {
            _engine.MemoryStore(v);
            Raise(nameof(HasMemory));
            Raise(nameof(MemoryValue));
        }
    }

    private void MemoryDelta(int sign)
    {
        if (IsError) return;
        if (TryGetCurrentDecimal(out var v))
        {
            if (sign > 0) _engine.MemoryAdd(v); else _engine.MemorySubtract(v);
            Raise(nameof(HasMemory));
            Raise(nameof(MemoryValue));
        }
    }

    private bool TryGetCurrentDecimal(out decimal value)
    {
        if (IsProgrammerMode)
        {
            try
            {
                SyncProgrammerFromDisplay();
                value = _progValue;
                return true;
            }
            catch
            {
                value = 0m;
                return false;
            }
        }

        return TryParseDisplay(out value);
    }

    public void CycleAngleMode()
    {
        _engine.AngleMode = _engine.AngleMode switch { AngleMode.Degrees => AngleMode.Radians, AngleMode.Radians => AngleMode.Gradians, AngleMode.Gradians => AngleMode.Degrees, _ => AngleMode.Degrees };
        AngleModeLabel = _engine.AngleMode switch { AngleMode.Degrees => "DEG", AngleMode.Radians => "RAD", AngleMode.Gradians => "GRAD", _ => "DEG" };
    }

    public void SetAngleMode(string label)
    {
        _engine.AngleMode = label.ToUpperInvariant() switch { "RAD" => AngleMode.Radians, "GRAD" => AngleMode.Gradians, _ => AngleMode.Degrees };
        AngleModeLabel = _engine.AngleMode switch { AngleMode.Degrees => "DEG", AngleMode.Radians => "RAD", AngleMode.Gradians => "GRAD", _ => "DEG" };
    }

    public void SetMode(CalculatorMode mode)
    {
        Mode = mode;
        if (mode == CalculatorMode.Standard)
        {
            IsSecondFunction = false;
        }
        if (mode != CalculatorMode.Programmer)
        {
            IsBitKeypad = false;
        }
        if (mode == CalculatorMode.Programmer || mode == CalculatorMode.Graph || mode == CalculatorMode.Converter || mode == CalculatorMode.DateCalculation || mode == CalculatorMode.Tape)
        {
            if (IsCompactOverlay)
            {
                IsCompactOverlay = false;
                ToggleCompactOverlayAction?.Invoke();
            }
        }
        if (mode == CalculatorMode.Programmer)
        {
            SyncProgrammerFromDisplay();
            RefreshProgrammerDisplays();
        }
        ClearAll();
        if (mode == CalculatorMode.Programmer)
        {
            _progValue = 0;
            RefreshProgrammerDisplays();
        }
    }

    public void ToggleCompactOverlay()
    {
        IsCompactOverlay = !IsCompactOverlay;
        if (IsCompactOverlay && Mode != CalculatorMode.Standard)
            Mode = CalculatorMode.Standard;
        ToggleCompactOverlayAction?.Invoke();
    }

    public void InsertConstant(string name)
    {
        if (IsError) { ClearAll(); }
        decimal value = name.ToLowerInvariant() switch { "pi" => 3.1415926535897932384626433833m, "e" => 2.7182818284590452353602874714m, _ => 0m };
        Display = CalculatorEngine.FormatResult(value);
        _freshInput = true;
    }

    public void InsertParenthesis(string paren)
    {
        if (IsError) { ClearAll(); }
        if (paren == "(")
        {
            if (string.IsNullOrEmpty(_pendingExpression) && _freshInput)
            {
                _pendingExpression = "(";
                Expression = "(";
            }
            else if (!string.IsNullOrEmpty(_lastOperator) && _freshInput)
            {
                _pendingExpression = _pendingExpression + " " + _lastOperator + " (";
                Expression = FormatExpressionForDisplay(_pendingExpression);
                _lastOperator = "";
            }
            else
            {
                _pendingExpression = string.IsNullOrEmpty(_pendingExpression)
                    ? Display + " * ("
                    : _pendingExpression + " " + _lastOperator + " " + Display + " * (";
                Expression = FormatExpressionForDisplay(_pendingExpression);
                _lastOperator = "";
            }
            _openParenCount++;
            _freshInput = true;
            Display = "0";
            return;
        }

        if (paren == ")")
        {
            if (_openParenCount <= 0) return;
            if (string.IsNullOrEmpty(_pendingExpression)) return;
            if (!string.IsNullOrEmpty(_lastOperator))
                _pendingExpression = _pendingExpression + " " + _lastOperator + " " + Display + ")";
            else
                _pendingExpression = _pendingExpression + " " + Display + ")";
            _openParenCount--;
            _lastOperator = "";
            _freshInput = true;
            Expression = FormatExpressionForDisplay(_pendingExpression);
            try { Display = CalculatorEngine.FormatResult(new ExpressionEvaluator(_engine.AngleMode).Evaluate(_pendingExpression)); } catch { }
        }
    }

    public void CopyToClipboard()
    {
        string text = IsConverterMode ? (IsConverterTopActive ? ConverterInput : ConverterResult) : Display;
        text = NormalizeCopyText(text);
        CopyToClipboardAction?.Invoke(text);
    }

    public void CopyExpressionToClipboard()
    {
        string result = IsConverterMode ? (IsConverterTopActive ? ConverterInput : ConverterResult) : Display;
        result = NormalizeCopyText(result);
        string expr = (Expression ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(expr))
        {
            CopyToClipboardAction?.Invoke(result);
            return;
        }
        string text = expr.EndsWith("=") ? expr + " " + result : expr + " = " + result;
        CopyToClipboardAction?.Invoke(text);
    }

    private static string NormalizeCopyText(string text)
        => (text ?? string.Empty).Replace(" ", "").Replace("\u00A0", "").Replace("\u202F", "");
    public void SetDisplayValue(decimal value)
    {
        if (IsError) { ClearAll(); }
        Display = CalculatorEngine.FormatResult(value);
        _freshInput = true;
    }

    public bool TryGetDisplayDecimal(out decimal value) => TryParseDisplay(out value);

    public void PasteFromClipboard()
    {
        var text = PasteFromClipboardAction?.Invoke();
        if (string.IsNullOrWhiteSpace(text)) return;
        text = text.Trim();

        if (IsProgrammerMode)
        {
            try
            {
                var clean = text.Replace(" ", "");
                _progValue = _prog.Parse(clean, _prog.ActiveBase);
                Display = _prog.Format(_progValue, _prog.ActiveBase);
                _freshInput = true;
                IsError = false;
                ErrorMessage = "";
                RefreshProgrammerDisplays();
                return;
            }
            catch
            {
                try
                {
                    long result = _prog.Evaluate(text);
                    _progValue = result;
                    Display = _prog.Format(result, _prog.ActiveBase);
                    _freshInput = true;
                    IsError = false;
                    ErrorMessage = "";
                    RefreshProgrammerDisplays();
                }
                catch { }
            }
            return;
        }

        if (NumberInputNormalizer.TryParseDecimal(text, out var v))
        { Display = CalculatorEngine.FormatResult(v); _freshInput = false; IsError = false; ErrorMessage = ""; return; }
        try { var result = _engine.Evaluate(text); Display = result; _freshInput = true; SyncHistory(); } catch { }
    }

    private bool TryParseDisplay(out decimal value) => decimal.TryParse(Display.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    
    public void OpenSettings()
    {
        if (Mode != CalculatorMode.Settings)
            _modeBeforeSettings = Mode;
        RefreshDefaultCalcStatus();
        Mode = CalculatorMode.Settings;
    }

    private void LeaveSettings()
    {
        var target = _modeBeforeSettings == CalculatorMode.Settings ? CalculatorMode.Standard : _modeBeforeSettings;
        Mode = target;
        if (target == CalculatorMode.Programmer)
        {
            SyncProgrammerFromDisplay();
            RefreshProgrammerDisplays();
        }
        ModeChangedAction?.Invoke();
    }

    public async void RefreshDefaultCalcStatus()
    {
        try
        {
            IsSettingsBusy = true;
            SettingsStatusMessage = "Status wird geprüft...";
            var status = await System.Threading.Tasks.Task.Run(() => _defaultCalc.GetStatus());
            IsDefaultCalcReplacementEnabled = status.IsDefaultCalc;
            IsWindowsCalculatorInstalled = status.IsWindowsCalculatorInstalled;
            DefaultCalcStatusBadge = status.StatusText;
            SettingsStatusMessage = status.IsDefaultCalc
                ? "CrispCalc ist für Win+R (calc) und die Rechner-Taste registriert."
                : "Aktuell ist der Windows-Standardrechner aktiv.";
        }
        catch (Exception ex)
        {
            SettingsStatusMessage = "Status konnte nicht gelesen werden: " + ex.Message;
        }
        finally
        {
            IsSettingsBusy = false;
        }
    }

    public async void EnableDefaultCalcReplacement()
    {
        try
        {
            IsSettingsBusy = true;
            SettingsStatusMessage = "CrispCalc wird als Standard-Rechner eingerichtet...";
            bool remove = RemoveWindowsCalculatorApp;
            await System.Threading.Tasks.Task.Run(() => _defaultCalc.SetAsDefaultCalculator(remove));
            var status = await System.Threading.Tasks.Task.Run(() => _defaultCalc.GetStatus());
            IsDefaultCalcReplacementEnabled = status.IsDefaultCalc;
            IsWindowsCalculatorInstalled = status.IsWindowsCalculatorInstalled;
            DefaultCalcStatusBadge = status.StatusText;
            SettingsStatusMessage = "Fertig: CrispCalc ist als Standard-Rechner registriert.";
        }
        catch (Exception ex)
        {
            SettingsStatusMessage = "Aktivierung fehlgeschlagen: " + ex.Message;
        }
        finally
        {
            IsSettingsBusy = false;
        }
    }

    public async void DisableDefaultCalcReplacement()
    {
        try
        {
            IsSettingsBusy = true;
            SettingsStatusMessage = "Windows-Standard wird wiederhergestellt...";
            bool restore = RemoveWindowsCalculatorApp;
            await System.Threading.Tasks.Task.Run(() => _defaultCalc.RestoreWindowsDefault(restore));
            var status = await System.Threading.Tasks.Task.Run(() => _defaultCalc.GetStatus());
            IsDefaultCalcReplacementEnabled = status.IsDefaultCalc;
            IsWindowsCalculatorInstalled = status.IsWindowsCalculatorInstalled;
            DefaultCalcStatusBadge = status.StatusText;
            SettingsStatusMessage = "Fertig: Windows-Standard wurde wiederhergestellt.";
        }
        catch (Exception ex)
        {
            SettingsStatusMessage = "Wiederherstellung fehlgeschlagen: " + ex.Message;
        }
        finally
        {
            IsSettingsBusy = false;
        }
    }

    private static CalculatorMode ParseMode(string? value) => value?.ToLowerInvariant() switch
    {
        "scientific" or "wissenschaftlich" => CalculatorMode.Scientific,
        "programmer" or "programmierer" => CalculatorMode.Programmer,
        "graph" or "grafik" => CalculatorMode.Graph,
        "converter" or "umrechner" => CalculatorMode.Converter,
        "date" or "datecalculation" or "datumsberechnung" => CalculatorMode.DateCalculation,
        "settings" or "einstellungen" => CalculatorMode.Settings,
        _ => CalculatorMode.Standard
    };
    private static string SymbolForOperator(string op) => op switch { "*" => "×", "/" => "÷", "-" => "−", "+" => "+", "^" => "^", _ => op };
    private static string FormatExpressionForDisplay(string expr) => expr.Replace("*", " × ").Replace("/", " ÷ ").Replace("  ", " ").Trim();
    private static string NormalizeExpression(string expr) => expr.Trim();
    private static int CountChar(string s, char c) { int count = 0; foreach (var ch in s) if (ch == c) count++; return count; }

    private static decimal Sqrt(decimal x) { if (x < 0m) throw new CalcException("Ungueltige Eingabe."); double approx = Math.Sqrt((double)x); decimal current = (decimal)approx; for (int i = 0; i < 20; i++) { decimal next = (current + x / current) / 2m; if (next == current) break; current = next; } return current; }
    private static decimal Cbrt(decimal x) { bool neg = x < 0m; double r = Math.Cbrt((double)Math.Abs(x)); decimal result = (decimal)r; return neg ? -result : result; }
    private static decimal Ln(decimal x) { if (x <= 0m) throw new CalcException("Logarithmus ist nur fuer positive Zahlen definiert."); return (decimal)Math.Log((double)x); }
    private static decimal Log10(decimal x) { if (x <= 0m) throw new CalcException("Logarithmus ist nur fuer positive Zahlen definiert."); return (decimal)Math.Log10((double)x); }
    private static decimal Exp(decimal x) { double r = Math.Exp((double)x); if (double.IsNaN(r) || double.IsInfinity(r)) throw new CalcException("Ergebnis ist zu gross."); return (decimal)r; }
    private static decimal Pow10(decimal x) { double r = Math.Pow(10.0, (double)x); if (double.IsNaN(r) || double.IsInfinity(r)) throw new CalcException("Ergebnis ist zu gross."); return (decimal)r; }
    private static decimal Pow2(decimal x) { double r = Math.Pow(2.0, (double)x); if (double.IsNaN(r) || double.IsInfinity(r)) throw new CalcException("Ergebnis ist zu gross."); return (decimal)r; }
    private static decimal Factorial(decimal x) { if (x < 0m || x != decimal.Truncate(x)) throw new CalcException("Fakultaet ist nur fuer nicht-negative ganze Zahlen definiert."); if (x > 27m) throw new CalcException("Fakultaet ist zu gross (max. 27!)."); long n = (long)x; decimal result = 1m; for (long i = 2; i <= n; i++) result *= i; return result; }

    private decimal ToRadians(decimal value) => _engine.AngleMode switch { AngleMode.Degrees => value * (decimal)Math.PI / 180m, AngleMode.Gradians => value * (decimal)Math.PI / 200m, _ => value };
    private decimal FromRadians(decimal radians) => _engine.AngleMode switch { AngleMode.Degrees => radians * 180m / (decimal)Math.PI, AngleMode.Gradians => radians * 200m / (decimal)Math.PI, _ => radians };
    private static decimal NormalizeTrig(double v) { if (Math.Abs(v) < 1e-15) return 0m; if (Math.Abs(v - Math.Round(v)) < 1e-12) return (decimal)Math.Round(v); return (decimal)v; }
    private decimal Sin(decimal x) => NormalizeTrig(Math.Sin((double)ToRadians(x)));
    private decimal Cos(decimal x) => NormalizeTrig(Math.Cos((double)ToRadians(x)));
    private decimal Tan(decimal x) { double r = (double)ToRadians(x); double cos = Math.Cos(r); if (Math.Abs(cos) < 1e-15) throw new CalcException("Tangens ist fuer diesen Winkel nicht definiert."); return NormalizeTrig(Math.Tan(r)); }
    private decimal Asin(decimal x) { double d = (double)x; if (d < -1.0 || d > 1.0) throw new CalcException("asin ist nur fuer Werte zwischen -1 und 1 definiert."); return NormalizeAngleResult(FromRadians((decimal)Math.Asin(d))); }
    private decimal Acos(decimal x) { double d = (double)x; if (d < -1.0 || d > 1.0) throw new CalcException("acos ist nur fuer Werte zwischen -1 und 1 definiert."); return NormalizeAngleResult(FromRadians((decimal)Math.Acos(d))); }
    private decimal Atan(decimal x) => NormalizeAngleResult(FromRadians((decimal)Math.Atan((double)x)));
    private static decimal NormalizeAngleResult(decimal v) { decimal rounded = Math.Round(v, 12); return Math.Abs(v - rounded) < 0.000000000001m ? rounded : v; }

    private void ShowError(string message) { Display = message; ErrorMessage = message; IsError = true; _freshInput = true; _pendingExpression = ""; _lastOperator = ""; _openParenCount = 0; Expression = ""; }
    private void ClearErrorIfNeeded() { if (IsError) ClearAll(); }
    private void SyncHistory() { History.Clear(); foreach (var item in _engine.History.Take(50)) History.Add(item); }

    public void UseHistoryEntry(CalcHistoryEntry? entry)
    {
        if (entry is null) return;
        if (IsConverterMode || IsDateCalculationMode || IsGraphMode || IsSettingsMode) return;
        if (IsError) ClearAll();
        if (IsProgrammerMode)
        {
            try
            {
                _progValue = _prog.Parse(entry.Result.Replace(" ", ""), _prog.ActiveBase);
                Display = _prog.Format(_progValue, _prog.ActiveBase);
                _freshInput = true;
                RefreshProgrammerDisplays();
            }
            catch { }
            return;
        }
        Display = entry.Result;
        _freshInput = true;
        IsError = false;
        ErrorMessage = "";
    }

    public void DeleteHistoryEntry(CalcHistoryEntry? entry)
    {
        if (entry is null) return;
        _engine.RemoveHistoryEntry(entry);
        History.Remove(entry);
    }

    public void LoadHistory(IEnumerable<(string Expression, string Result)> entries)
    {
        var items = entries.Select(e => new CalcHistoryEntry(e.Expression, e.Result, DateTime.Now)).ToList();
        _engine.LoadHistory(items);
        SyncHistory();
    }

    public IReadOnlyList<(string Expression, string Result)> ExportHistoryForSettings()
        => History.Select(h => (h.Expression, h.Result)).Take(100).ToList();

    // ---------------- Programmer mode ----------------

    private static NumberBase ParseBase(string? value) => value?.ToUpperInvariant() switch
    {
        "HEX" or "HEXADECIMAL" or "16" => NumberBase.Hexadecimal,
        "DEC" or "DECIMAL" or "10" => NumberBase.Decimal,
        "OCT" or "OCTAL" or "8" => NumberBase.Octal,
        "BIN" or "BINARY" or "2" => NumberBase.Binary,
        _ => NumberBase.Decimal
    };

    public void SetBase(NumberBase numberBase)
    {
        if (!IsProgrammerMode) return;
        // convert current displayed value into new base representation
        long value = _progValue;
        _prog.ActiveBase = numberBase;
        Raise(nameof(ActiveBaseLabel));
        Raise(nameof(IsHexBase));
        Raise(nameof(IsDecBase));
        Raise(nameof(IsOctBase));
        Raise(nameof(IsBinBase));
        Display = _prog.Format(value, _prog.ActiveBase);
        _freshInput = true;
        RefreshProgrammerDisplays();
    }

    public void CycleWordSize()
    {
        if (!IsProgrammerMode) return;
        _prog.WordSize = _prog.WordSize switch
        {
            WordSize.QWord => WordSize.DWord,
            WordSize.DWord => WordSize.Word,
            WordSize.Word => WordSize.Byte,
            WordSize.Byte => WordSize.QWord,
            _ => WordSize.QWord
        };
        _progValue = _prog.Normalize(_progValue);
        Display = _prog.Format(_progValue, _prog.ActiveBase);
        Raise(nameof(WordSizeLabel));
        RefreshProgrammerDisplays();
    }

    public void ToggleBit(string? bitIndexText)
    {
        if (!IsProgrammerMode) return;
        if (!int.TryParse(bitIndexText, out int bitIndex)) return;
        if (bitIndex < 0 || bitIndex >= (int)_prog.WordSize) return;
        _progValue = _prog.ToggleBit(_progValue, bitIndex);
        Display = _prog.Format(_progValue, _prog.ActiveBase);
        _freshInput = true;
        RefreshProgrammerDisplays();
    }

    public bool IsDigitAllowedForActiveBase(char c)
    {
        if (c >= '0' && c <= '9') return (c - '0') < (int)_prog.ActiveBase;
        if (c >= 'A' && c <= 'F') return _prog.ActiveBase == NumberBase.Hexadecimal;
        if (c >= 'a' && c <= 'f') return _prog.ActiveBase == NumberBase.Hexadecimal;
        return false;
    }

    private void SyncProgrammerFromDisplay()
    {
        try
        {
            string clean = Display.Replace(" ", "");
            if (string.IsNullOrWhiteSpace(clean)) { _progValue = 0; return; }
            _progValue = _prog.Parse(clean, _prog.ActiveBase);
        }
        catch
        {
            _progValue = 0;
        }
    }

    private void RefreshProgrammerDisplays()
    {
        long v = _prog.Normalize(_progValue);
        _progValue = v;
        HexDisplay = _prog.Format(v, NumberBase.Hexadecimal);
        DecDisplay = _prog.Format(v, NumberBase.Decimal);
        OctDisplay = _prog.Format(v, NumberBase.Octal);
        BinDisplay = _prog.Format(v, NumberBase.Binary);
        UnsignedDecDisplay = _prog.FormatUnsignedDecimal(v);
        Raise(nameof(CurrentProgrammerValue));
    }

    private void InputProgrammerDigit(string digit)
    {
        if (string.IsNullOrEmpty(digit)) return;
        char c = digit[0];
        if (!IsDigitAllowedForActiveBase(c)) return;
        ClearErrorIfNeeded();

        if (_freshInput || Display == "0")
        {
            Display = digit.ToUpperInvariant();
            _freshInput = false;
        }
        else
        {
            Display += digit.ToUpperInvariant();
        }

        try
        {
            _progValue = _prog.Parse(Display.Replace(" ", ""), _prog.ActiveBase);
            RefreshProgrammerDisplays();
        }
        catch
        {
            // keep typing; will validate on evaluate
        }
    }

    private void InputProgrammerOperator(string op)
    {
        ClearErrorIfNeeded();
        string mapped = op.ToUpperInvariant() switch
        {
            "AND" or "OR" or "XOR" or "NAND" or "NOR" or "LSH" or "RSH" or "ROL" or "ROR" or "MOD" => op.ToUpperInvariant(),
            "<<" => "LSH",
            ">>" => "RSH",
            "+" or "-" or "*" or "/" or "%" => op.ToUpperInvariant(),
            "×" => "*",
            "÷" => "/",
            "−" => "-",
            _ => op.ToUpperInvariant()
        };

        if (!_freshInput || string.IsNullOrEmpty(_pendingExpression))
        {
            string current = Display.Replace(" ", "");
            _pendingExpression = string.IsNullOrEmpty(_pendingExpression)
                ? current
                : _pendingExpression + " " + _lastOperator + " " + current;
        }
        _lastOperator = mapped;
        Expression = _pendingExpression + " " + mapped;
        _freshInput = true;
    }

    private void EvaluateProgrammer()
    {
        ClearErrorIfNeeded();
        string exprToEval;
        string current = Display.Replace(" ", "");
        if (string.IsNullOrEmpty(_pendingExpression))
        {
            exprToEval = current;
        }
        else
        {
            string op = string.IsNullOrEmpty(_lastOperator) ? "+" : _lastOperator;
            exprToEval = _pendingExpression + " " + op + " " + current;
        }

        int open = CountChar(exprToEval, '(') - CountChar(exprToEval, ')');
        if (open > 0) exprToEval += new string(')', open);

        try
        {
            long result = _prog.Evaluate(exprToEval);
            _progValue = result;
            Expression = exprToEval + " =";
            Display = _prog.Format(result, _prog.ActiveBase);
            _pendingExpression = "";
            _lastOperator = "";
            _openParenCount = 0;
            _freshInput = true;
            RefreshProgrammerDisplays();
        }
        catch (CalcException ex) { ShowError(ex.Message); }
        catch (OverflowException) { ShowError("Ueberlauf."); }
    }

    private void ApplyProgrammerUnary(string op)
    {
        if (IsError) { ClearAll(); return; }
        try
        {
            SyncProgrammerFromDisplay();
            long value = _progValue;
            long result = op.ToUpperInvariant() switch
            {
                "NOT" => _prog.Normalize(~value),
                "NEG" or "PLUSMINUS" => _prog.Normalize(-value),
                "BSWAP" => _prog.ByteSwap(value),
                _ => throw new CalcException($"Unbekannte Operation: {op}")
            };
            _progValue = result;
            Display = _prog.Format(result, _prog.ActiveBase);
            _freshInput = true;
            RefreshProgrammerDisplays();
        }
        catch (CalcException ex) { ShowError(ex.Message); }
    }
}
