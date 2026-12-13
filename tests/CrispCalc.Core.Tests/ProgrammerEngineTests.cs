using CrispCalc.Core;

namespace CrispCalc.Core.Tests;

public class ProgrammerEngineTests
{
    [Fact]
    public void Byte_Overflow_WrapsAsTwosComplement()
    {
        var eng = new ProgrammerEngine { WordSize = WordSize.Byte, ActiveBase = NumberBase.Decimal };
        Assert.Equal(-128, eng.Evaluate("127 + 1"));
        Assert.Equal(127, eng.Evaluate("-128 - 1"));
    }

    [Fact]
    public void Word_And_DWord_Masking_Works()
    {
        var eng = new ProgrammerEngine { WordSize = WordSize.Word, ActiveBase = NumberBase.Decimal };
        Assert.Equal(-1, eng.Evaluate("65535"));
        Assert.Equal(0, eng.Evaluate("65536"));

        eng.WordSize = WordSize.DWord;
        Assert.Equal(-1, eng.Evaluate("4294967295"));
    }

    [Fact]
    public void Hex_Binary_Octal_Conversions()
    {
        var eng = new ProgrammerEngine { WordSize = WordSize.QWord, ActiveBase = NumberBase.Hexadecimal };
        Assert.Equal(255, eng.Evaluate("FF"));
        Assert.Equal("FF", eng.Format(255, NumberBase.Hexadecimal));
        Assert.Equal("0000 0000 0000 0000 0000 0000 0000 0000 0000 0000 0000 0000 0000 0000 1111 1111", eng.Format(255, NumberBase.Binary));
        Assert.Equal("377", eng.Format(255, NumberBase.Octal));

        var eng8 = new ProgrammerEngine { WordSize = WordSize.Byte, ActiveBase = NumberBase.Hexadecimal };
        Assert.Equal("1111 1111", eng8.Format(255, NumberBase.Binary));
        Assert.Equal("FF", eng8.Format(-1, NumberBase.Hexadecimal));
    }

    [Fact]
    public void Bitwise_Operations_Work()
    {
        var eng = new ProgrammerEngine { WordSize = WordSize.Byte, ActiveBase = NumberBase.Hexadecimal };
        Assert.Equal(0x0F, eng.Evaluate("FF AND 0F"));
        Assert.Equal(0xFFF0, new ProgrammerEngine { WordSize = WordSize.DWord, ActiveBase = NumberBase.Hexadecimal }.Evaluate("FF0F XOR 00FF"));
        Assert.Equal(-1, eng.Evaluate("F0 OR 0F")); // 0xFF in signed byte
        Assert.Equal(-16, eng.Evaluate("NOT 0F")); // 0F -> F0 in byte, signed = -16
    }

    [Fact]
    public void Nand_Nor_Shifts_Work()
    {
        var eng8 = new ProgrammerEngine { WordSize = WordSize.Byte, ActiveBase = NumberBase.Decimal };
        Assert.Equal(eng8.Normalize(~(6 & 3)), eng8.Evaluate("6 NAND 3"));
        Assert.Equal(eng8.Normalize(~(6 | 3)), eng8.Evaluate("6 NOR 3"));
        Assert.Equal(8, eng8.Evaluate("1 LSH 3"));
        Assert.Equal(2, eng8.Evaluate("8 RSH 2"));
    }

    [Fact]
    public void ToggleBit_Works()
    {
        var eng = new ProgrammerEngine { WordSize = WordSize.Byte, ActiveBase = NumberBase.Decimal };
        Assert.Equal(2, eng.ToggleBit(0, 1));
        Assert.Equal(0, eng.ToggleBit(2, 1));
        Assert.Equal(-128, eng.ToggleBit(0, 7)); // sign bit in byte
    }

    [Fact]
    public void DivisionAndModulo_AreInteger()
    {
        var eng = new ProgrammerEngine { WordSize = WordSize.QWord, ActiveBase = NumberBase.Decimal };
        Assert.Equal(2, eng.Evaluate("5 / 2"));
        Assert.Equal(1, eng.Evaluate("5 % 2"));
    }

    [Fact]
    public void RotateLeftRight_RespectWordSize()
    {
        var b = new ProgrammerEngine { WordSize = WordSize.Byte, ActiveBase = NumberBase.Decimal };
        Assert.Equal(unchecked((long)(sbyte)0x80), b.RotateLeft(1, 7)); // 0x01 rol7 = 0x80
        Assert.Equal(1, b.RotateRight(unchecked((long)(sbyte)0x80), 7));
        Assert.Equal(2, b.RotateLeft(unchecked((long)(sbyte)0x80), 2)); // 10000000 rol1=00000001 rol2=00000010
        Assert.Equal(1, b.RotateLeft(1, 8)); // full rotation
    }

    [Fact]
    public void ByteSwap_WorksPerWordSize()
    {
        var w = new ProgrammerEngine { WordSize = WordSize.Word, ActiveBase = NumberBase.Hexadecimal };
        Assert.Equal(unchecked((short)0x3412), (short)w.ByteSwap(0x1234));

        var d = new ProgrammerEngine { WordSize = WordSize.DWord, ActiveBase = NumberBase.Hexadecimal };
        Assert.Equal(unchecked((int)0x78563412), (int)d.ByteSwap(0x12345678));
    }

    [Fact]
    public void UnsignedDecimal_Format()
    {
        var b = new ProgrammerEngine { WordSize = WordSize.Byte, ActiveBase = NumberBase.Decimal };
        Assert.Equal("255", b.FormatUnsignedDecimal(-1));
        Assert.Equal("-1", b.Format(-1, NumberBase.Decimal));
    }

    [Fact]
    public void Evaluator_Supports_RolRorBswap()
    {
        var b = new ProgrammerEngine { WordSize = WordSize.Byte, ActiveBase = NumberBase.Decimal };
        Assert.Equal(b.RotateLeft(1, 2), b.Evaluate("1 ROL 2"));
        Assert.Equal(b.RotateRight(8, 1), b.Evaluate("8 ROR 1"));
        var w = new ProgrammerEngine { WordSize = WordSize.Word, ActiveBase = NumberBase.Hexadecimal };
        Assert.Equal(w.ByteSwap(0x1234), w.Evaluate("BSWAP 1234"));
    }
}
