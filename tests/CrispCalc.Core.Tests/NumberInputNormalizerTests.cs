using CrispCalc.Core;

namespace CrispCalc.Core.Tests;

public class NumberInputNormalizerTests
{
    [Theory]
    [InlineData("1,23", "1.23")]
    [InlineData("1.23", "1.23")]
    [InlineData("1.234,56", "1234.56")]
    [InlineData("1,234.56", "1234.56")]
    [InlineData("  1 234,5 € ", "1234.5")]
    [InlineData("-1.234,56", "-1234.56")]
    [InlineData("€ 99,99", "99.99")]
    [InlineData("1\u00A0234,56", "1234.56")]
    public void NormalizeDecimalInput_Works(string input, string expected)
    {
        var actual = NumberInputNormalizer.NormalizeDecimalInput(input);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void TryParseDecimal_Works()
    {
        Assert.True(NumberInputNormalizer.TryParseDecimal("1,5", out var v));
        Assert.Equal(1.5m, v);
    }
}
