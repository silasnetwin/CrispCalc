namespace CrispCalc.Core;

public enum WordSize
{
    Byte = 8,
    Word = 16,
    DWord = 32,
    QWord = 64
}

public enum NumberBase
{
    Binary = 2,
    Octal = 8,
    Decimal = 10,
    Hexadecimal = 16
}

public sealed class ProgrammerEngine
{
    public WordSize WordSize { get; set; } = WordSize.QWord;
    public NumberBase ActiveBase { get; set; } = NumberBase.Decimal;

    public long MaskForSize(WordSize size) => size switch
    {
        WordSize.Byte => 0xFFL,
        WordSize.Word => 0xFFFFL,
        WordSize.DWord => 0xFFFFFFFFL,
        WordSize.QWord => -1L,
        _ => -1L
    };

    public long SignBit(WordSize size) => 1L << ((int)size - 1);

    public long Normalize(long value)
    {
        int bits = (int)WordSize;
        if (bits == 64) return value;
        long mask = MaskForSize(WordSize);
        long masked = value & mask;
        long sign = SignBit(WordSize);
        // sign-extend
        return (masked ^ sign) - sign;
    }

    public ulong UnsignedValue(long value)
    {
        int bits = (int)WordSize;
        if (bits == 64) return unchecked((ulong)value);
        return (ulong)(value & MaskForSize(WordSize));
    }

    public long ToggleBit(long value, int bitIndex)
    {
        if (bitIndex < 0 || bitIndex >= (int)WordSize)
            throw new CalcException("Bitindex außerhalb des Bereichs.");
        long toggled = value ^ (1L << bitIndex);
        return Normalize(toggled);
    }

    public bool GetBit(long value, int bitIndex)
    {
        if (bitIndex < 0 || bitIndex >= 64) return false;
        if (bitIndex >= (int)WordSize) return false;
        return ((Normalize(value) >> bitIndex) & 1L) != 0;
    }

    public long RotateLeft(long value, int count)
    {
        int bits = (int)WordSize;
        int n = ((count % bits) + bits) % bits;
        if (n == 0) return Normalize(value);
        ulong v = UnsignedValue(value);
        if (bits == 64)
        {
            ulong r = (v << n) | (v >> (64 - n));
            return Normalize(unchecked((long)r));
        }
        ulong mask = (ulong)MaskForSize(WordSize);
        ulong r2 = ((v << n) | (v >> (bits - n))) & mask;
        return Normalize(unchecked((long)r2));
    }

    public long RotateRight(long value, int count)
    {
        int bits = (int)WordSize;
        int n = ((count % bits) + bits) % bits;
        if (n == 0) return Normalize(value);
        ulong v = UnsignedValue(value);
        if (bits == 64)
        {
            ulong r = (v >> n) | (v << (64 - n));
            return Normalize(unchecked((long)r));
        }
        ulong mask = (ulong)MaskForSize(WordSize);
        ulong r2 = ((v >> n) | (v << (bits - n))) & mask;
        return Normalize(unchecked((long)r2));
    }

    public long ByteSwap(long value)
    {
        ulong v = UnsignedValue(value);
        ulong r = WordSize switch
        {
            WordSize.Byte => v & 0xFF,
            WordSize.Word => ((v & 0x00FFUL) << 8) | ((v & 0xFF00UL) >> 8),
            WordSize.DWord => ((v & 0x000000FFUL) << 24) | ((v & 0x0000FF00UL) << 8) | ((v & 0x00FF0000UL) >> 8) | ((v & 0xFF000000UL) >> 24),
            WordSize.QWord => System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(v),
            _ => v
        };
        return Normalize(unchecked((long)r));
    }

    public long Parse(string text, NumberBase numberBase)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new CalcException("Ungültige Zahl.");

        string s = text.Trim().Replace("_", "").Replace(" ", "");
        bool negative = false;
        if (s.StartsWith("-", StringComparison.Ordinal))
        {
            negative = true;
            s = s[1..];
        }
        else if (s.StartsWith("+", StringComparison.Ordinal))
        {
            s = s[1..];
        }

        if (s.Length == 0) throw new CalcException("Ungültige Zahl.");

        try
        {
            long raw = numberBase switch
            {
                NumberBase.Decimal => long.Parse(s, System.Globalization.CultureInfo.InvariantCulture),
                NumberBase.Hexadecimal => Convert.ToInt64(s, 16),
                NumberBase.Octal => Convert.ToInt64(s, 8),
                NumberBase.Binary => Convert.ToInt64(s, 2),
                _ => throw new CalcException("Unbekannte Basis.")
            };
            if (negative) raw = -raw;
            return Normalize(raw);
        }
        catch (OverflowException)
        {
            // allow unsigned-style hex/bin input that sets sign bit
            if (numberBase != NumberBase.Decimal)
            {
                try
                {
                    ulong uraw = numberBase switch
                    {
                        NumberBase.Hexadecimal => Convert.ToUInt64(s, 16),
                        NumberBase.Octal => Convert.ToUInt64(s, 8),
                        NumberBase.Binary => Convert.ToUInt64(s, 2),
                        _ => throw new CalcException("Unbekannte Basis.")
                    };
                    long raw = unchecked((long)uraw);
                    if (negative) raw = -raw;
                    return Normalize(raw);
                }
                catch
                {
                    throw new CalcException("Zahl ist für die aktuelle Wortbreite ungültig.");
                }
            }
            throw new CalcException("Zahl ist für die aktuelle Wortbreite ungültig.");
        }
        catch (CalcException) { throw; }
        catch
        {
            throw new CalcException("Ungültige Zahl.");
        }
    }

    public string Format(long value, NumberBase numberBase)
    {
        long v = Normalize(value);
        return numberBase switch
        {
            NumberBase.Decimal => FormatDecimal(v),
            NumberBase.Hexadecimal => FormatHex(v),
            NumberBase.Octal => FormatOctal(v),
            NumberBase.Binary => FormatBinary(v),
            _ => v.ToString()
        };
    }

    public string FormatUnsignedDecimal(long value) => UnsignedValue(value).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private string FormatDecimal(long value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private string FormatHex(long value)
    {
        int bits = (int)WordSize;
        ulong masked = bits == 64 ? unchecked((ulong)value) : (ulong)(value & MaskForSize(WordSize));
        string raw = masked.ToString("X");
        // group by 4
        int groupSize = 4;
        return GroupLeft(raw, groupSize);
    }

    private string FormatOctal(long value)
    {
        int bits = (int)WordSize;
        ulong masked = bits == 64 ? unchecked((ulong)value) : (ulong)(value & MaskForSize(WordSize));
        string raw = Convert.ToString((long)masked, 8);
        // for 64-bit negative values Convert.ToString(long,8) gives signed; handle via ulong
        raw = ToBaseString(masked, 8);
        return GroupLeft(raw, 3);
    }

    private string FormatBinary(long value)
    {
        int bits = (int)WordSize;
        ulong masked = bits == 64 ? unchecked((ulong)value) : (ulong)(value & MaskForSize(WordSize));
        string raw = ToBaseString(masked, 2).PadLeft(bits, '0');
        return GroupLeft(raw, 4);
    }

    private static string ToBaseString(ulong value, int baseNum)
    {
        if (value == 0) return "0";
        const string chars = "0123456789ABCDEF";
        var stack = new Stack<char>();
        while (value > 0)
        {
            stack.Push(chars[(int)(value % (ulong)baseNum)]);
            value /= (ulong)baseNum;
        }
        return new string(stack.ToArray());
    }

    private static string GroupLeft(string raw, int groupSize)
    {
        if (raw.Length <= groupSize) return raw;
        var chars = raw.ToCharArray();
        var sb = new System.Text.StringBuilder(raw.Length + raw.Length / groupSize);
        int first = raw.Length % groupSize;
        if (first == 0) first = groupSize;
        sb.Append(chars, 0, first);
        for (int i = first; i < chars.Length; i += groupSize)
        {
            sb.Append(' ');
            sb.Append(chars, i, groupSize);
        }
        return sb.ToString();
    }

    public long Evaluate(string expression)
    {
        var evaluator = new ProgrammerExpressionEvaluator(this);
        return evaluator.Evaluate(expression);
    }
}
