namespace CrispCalc.Core.Tests;

using CrispCalc.ViewModels;

public class CalculatorViewModelTests
{
    [Fact]
    public void ModeSwitch_StandardToScientific_UpdatesState()
    {
        var vm = new CalculatorViewModel();
        Assert.True(vm.IsStandardMode);
        Assert.False(vm.IsScientificMode);
        Assert.Equal("Standard", vm.ModeTitle);

        vm.SetMode(CalculatorMode.Scientific);

        Assert.False(vm.IsStandardMode);
        Assert.True(vm.IsScientificMode);
        Assert.Equal("Wissenschaftlich", vm.ModeTitle);
    }

    [Fact]
    public void ModeSwitch_ScientificToStandard_ResetsSecondFunction()
    {
        var vm = new CalculatorViewModel();
        vm.SetMode(CalculatorMode.Scientific);
        vm.IsSecondFunction = true;

        vm.SetMode(CalculatorMode.Standard);

        Assert.True(vm.IsStandardMode);
        Assert.False(vm.IsSecondFunction);
    }

    [Fact]
    public void SecondFunction_Toggle_UpdatesLabels()
    {
        var vm = new CalculatorViewModel();
        Assert.Equal("sin", vm.SinLabel);
        Assert.Equal("x²", vm.SquareLabel);

        vm.ToggleSecondFunctionCommand.Execute(null);

        Assert.True(vm.IsSecondFunction);
        Assert.Equal("sin⁻¹", vm.SinLabel);
        Assert.Equal("cos⁻¹", vm.CosLabel);
        Assert.Equal("tan⁻¹", vm.TanLabel);
        Assert.Equal("x³", vm.SquareLabel);
        Assert.Equal("∛x", vm.SqrtLabel);
    }

    [Fact]
    public void AngleMode_Cycles_DegRadGrad()
    {
        var vm = new CalculatorViewModel();
        Assert.Equal("DEG", vm.AngleModeLabel);

        vm.CycleAngleMode();
        Assert.Equal("RAD", vm.AngleModeLabel);

        vm.CycleAngleMode();
        Assert.Equal("GRAD", vm.AngleModeLabel);

        vm.CycleAngleMode();
        Assert.Equal("DEG", vm.AngleModeLabel);
    }

    [Fact]
    public void Scientific_Sin_UsesDegreeModeByDefault()
    {
        var vm = new CalculatorViewModel();
        vm.SetMode(CalculatorMode.Scientific);
        vm.InputDigit("3");
        vm.InputDigit("0");
        vm.ApplyUnary("sin");

        Assert.Equal("0.5", vm.Display);
    }

    [Fact]
    public void Scientific_SecondFunction_Asin_Works()
    {
        var vm = new CalculatorViewModel();
        vm.SetMode(CalculatorMode.Scientific);
        vm.InputDigit("0");
        vm.InputDot();
        vm.InputDigit("5");
        vm.ApplyUnary("asin");

        Assert.Equal("30", vm.Display);
    }

    [Fact]
    public void CompactOverlay_TogglesAndForcesStandard()
    {
        var vm = new CalculatorViewModel();
        vm.SetMode(CalculatorMode.Scientific);
        vm.ToggleCompactOverlay();

        Assert.True(vm.IsCompactOverlay);
        Assert.True(vm.IsStandardMode);

        vm.ToggleCompactOverlay();
        Assert.False(vm.IsCompactOverlay);
    }
}
