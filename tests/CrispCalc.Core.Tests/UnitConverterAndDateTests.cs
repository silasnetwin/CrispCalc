using CrispCalc.Core;

namespace CrispCalc.Core.Tests;

public class UnitConverterAndDateTests
{
    [Fact]
    public void Length_MeterToKilometer()
    {
        var v = UnitConverterEngine.Convert("length", "m", "km", 1500m);
        Assert.Equal(1.5m, v);
    }

    [Fact]
    public void Temperature_CelsiusFahrenheit_KnownPoints()
    {
        Assert.Equal(32m, UnitConverterEngine.Convert("temperature", "C", "F", 0m));
        Assert.Equal(212m, UnitConverterEngine.Convert("temperature", "C", "F", 100m));
        Assert.Equal(-40m, UnitConverterEngine.Convert("temperature", "C", "F", -40m));
        Assert.Equal(-40m, UnitConverterEngine.Convert("temperature", "F", "C", -40m));
    }

    [Fact]
    public void Data_DecimalVsBinary()
    {
        Assert.Equal(1000m, UnitConverterEngine.Convert("data", "KB", "B", 1m));
        Assert.Equal(1024m, UnitConverterEngine.Convert("data", "KiB", "B", 1m));
        Assert.Equal(0.95367431640625m, UnitConverterEngine.Convert("data", "MB", "MiB", 1m)); // 1,000,000 / 1,048,576
    }

    [Fact]
    public void Weight_PoundsToKg()
    {
        var kg = UnitConverterEngine.Convert("weight", "lb", "kg", 1m);
        Assert.Equal(0.45359237m, kg);
    }

    [Fact]
    public void DateDifference_LeapYear()
    {
        var r = DateCalculatorEngine.Difference(new DateTime(2024, 2, 28), new DateTime(2024, 3, 1));
        Assert.Equal(2, r.TotalDays);
        Assert.Equal(0, r.Years);
        Assert.Equal(0, r.Months);
    }

    [Fact]
    public void DateDifference_YearsMonthsDays()
    {
        var r = DateCalculatorEngine.Difference(new DateTime(2020, 1, 15), new DateTime(2023, 3, 20));
        Assert.Equal(3, r.Years);
        Assert.Equal(2, r.Months);
        Assert.Equal(5, r.Days);
    }

    [Fact]
    public void DateAdd_Subtract_Works()
    {
        var r = DateCalculatorEngine.Add(new DateTime(2024, 2, 29), 1, 0, 0, subtract: false);
        Assert.Equal(new DateTime(2025, 2, 28), r.Date);

        var r2 = DateCalculatorEngine.Add(new DateTime(2024, 3, 1), 0, 0, 2, subtract: true);
        Assert.Equal(new DateTime(2024, 2, 28), r2.Date);
    }
}
