namespace CrispCalc.Core;

internal sealed class ProgrammerExpressionEvaluator
{
    private readonly ProgrammerEngine _engine;
    public ProgrammerExpressionEvaluator(ProgrammerEngine engine) => _engine = engine;

    public long Evaluate(string expression)
    {
        var tokens = Tokenize(expression);
        var rpn = ToRpn(tokens);
        return EvalRpn(rpn);
    }

    private enum Kind { Number, Operator, Ident, LParen, RParen }

    private sealed record Tok(Kind Kind, string Text, long Value = 0);

    private List<Tok> Tokenize(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) throw new CalcException("Ausdruck ist leer.");
        var list = new List<Tok>();
        int i = 0;
        while (i < input.Length)
        {
            char c = input[i];
            if (char.IsWhiteSpace(c)) { i++; continue; }

            if (char.IsLetterOrDigit(c))
            {
                int start = i;
                while (i < input.Length && char.IsLetterOrDigit(input[i])) i++;
                string word = input[start..i];
                string upper = word.ToUpperInvariant();

                if (upper is "AND" or "OR" or "XOR" or "NOT" or "NAND" or "NOR" or "MOD" or "LSH" or "RSH" or "ROL" or "ROR" or "BSWAP")
                {
                    list.Add(new Tok(Kind.Ident, upper));
                    continue;
                }

                // treat as number in active base (supports hex A-F)
                bool allValid = true;
                foreach (char ch in word)
                {
                    if (!IsDigitForBase(ch, _engine.ActiveBase)) { allValid = false; break; }
                }
                if (!allValid)
                    throw new CalcException($"Unbekanntes Token: {word}");

                long val = _engine.Parse(word, _engine.ActiveBase);
                list.Add(new Tok(Kind.Number, word, val));
                continue;
            }

            if (c == '(') { list.Add(new Tok(Kind.LParen, "(")); i++; continue; }
            if (c == ')') { list.Add(new Tok(Kind.RParen, ")")); i++; continue; }

            if (c == '<' && i + 1 < input.Length && input[i + 1] == '<') { list.Add(new Tok(Kind.Ident, "LSH")); i += 2; continue; }
            if (c == '>' && i + 1 < input.Length && input[i + 1] == '>') { list.Add(new Tok(Kind.Ident, "RSH")); i += 2; continue; }

            if (c is '+' or '-' or '*' or '/' or '%' or '&' or '|' or '^' or '~')
            {
                // map symbols
                string op = c switch { '&' => "AND", '|' => "OR", '^' => "XOR", '~' => "NOT", _ => c.ToString() };
                if (c == '^') op = "XOR"; // in programmer mode ^ is XOR
                list.Add(new Tok(Kind.Operator, op));
                i++;
                continue;
            }

            throw new CalcException($"Unerwartetes Zeichen: '{c}'");
        }
        return list;
    }

    private static bool IsDigitForBase(char c, NumberBase b)
    {
        if (c >= '0' && c <= '9') return c - '0' < (int)b;
        if (b == NumberBase.Hexadecimal)
        {
            char u = char.ToUpperInvariant(c);
            return u >= 'A' && u <= 'F';
        }
        return false;
    }

    private static int Prec(string op) => op.ToUpperInvariant() switch
    {
        "NOT" or "BSWAP" or "UNOT" or "UPLUS" or "UMINUS" => 7,
        "*" or "/" or "%" or "MOD" => 6,
        "+" or "-" => 5,
        "LSH" or "RSH" or "ROL" or "ROR" => 4,
        "AND" or "NAND" => 3,
        "XOR" => 2,
        "OR" or "NOR" => 1,
        _ => 0
    };

    private static bool IsRightAssoc(string op) => op is "UNOT" or "UPLUS" or "UMINUS" or "NOT" or "BSWAP";

    private static bool IsUnaryIdent(string op) => op is "NOT" or "BSWAP";

    private static bool IsBinaryIdent(string op) => op is "AND" or "OR" or "XOR" or "NAND" or "NOR" or "LSH" or "RSH" or "MOD" or "ROL" or "ROR";

    private List<Tok> ToRpn(List<Tok> tokens)
    {
        var output = new List<Tok>();
        var ops = new Stack<Tok>();
        Tok? prev = null;

        for (int idx = 0; idx < tokens.Count; idx++)
        {
            var t = tokens[idx];
            if (t.Kind == Kind.Number)
            {
                output.Add(t);
                prev = t;
                continue;
            }

            if (t.Kind == Kind.Ident)
            {
                string op = t.Text.ToUpperInvariant();
                if (IsUnaryIdent(op))
                {
                    // unary
                    string mapped = op == "NOT" ? "UNOT" : op;
                    PushOp(ops, output, new Tok(Kind.Operator, mapped));
                    prev = t;
                    continue;
                }
                if (IsBinaryIdent(op))
                {
                    PushOp(ops, output, new Tok(Kind.Operator, op));
                    prev = t;
                    continue;
                }
                throw new CalcException($"Unbekannter Operator: {op}");
            }

            if (t.Kind == Kind.Operator)
            {
                string op = t.Text;
                if (op is "+" or "-")
                {
                    bool isUnary = prev is null || (prev.Kind == Kind.Operator && prev.Text != ")") || prev.Kind == Kind.LParen || (prev.Kind == Kind.Ident && IsBinaryIdent(prev.Text)) || (prev.Kind == Kind.Ident && IsUnaryIdent(prev.Text));
                    if (isUnary)
                        op = op == "+" ? "UPLUS" : "UMINUS";
                }
                PushOp(ops, output, new Tok(Kind.Operator, op));
                prev = t;
                continue;
            }

            if (t.Kind == Kind.LParen)
            {
                ops.Push(t);
                prev = t;
                continue;
            }

            if (t.Kind == Kind.RParen)
            {
                while (ops.Count > 0 && ops.Peek().Kind != Kind.LParen)
                    output.Add(ops.Pop());
                if (ops.Count == 0) throw new CalcException("Klammerfehler.");
                ops.Pop();
                prev = t;
                continue;
            }
        }

        while (ops.Count > 0)
        {
            var top = ops.Pop();
            if (top.Kind == Kind.LParen || top.Kind == Kind.RParen) throw new CalcException("Klammerfehler.");
            output.Add(top);
        }

        return output;
    }

    private static void PushOp(Stack<Tok> ops, List<Tok> output, Tok opTok)
    {
        string o1 = opTok.Text;
        while (ops.Count > 0 && ops.Peek().Kind == Kind.Operator)
        {
            string o2 = ops.Peek().Text;
            int p1 = Prec(o1);
            int p2 = Prec(o2);
            if ((!IsRightAssoc(o1) && p1 <= p2) || (IsRightAssoc(o1) && p1 < p2))
                output.Add(ops.Pop());
            else
                break;
        }
        ops.Push(opTok);
    }

    private long EvalRpn(List<Tok> rpn)
    {
        if (rpn.Count == 0) throw new CalcException("Ausdruck ist leer.");
        var st = new Stack<long>();
        foreach (var t in rpn)
        {
            if (t.Kind == Kind.Number) { st.Push(_engine.Normalize(t.Value)); continue; }
            if (t.Kind != Kind.Operator) throw new CalcException("Ungültiger Ausdruck.");

            switch (t.Text)
            {
                case "UPLUS": Require(st, 1); st.Push(_engine.Normalize(st.Pop())); break;
                case "UMINUS": Require(st, 1); st.Push(_engine.Normalize(-st.Pop())); break;
                case "UNOT": case "NOT": Require(st, 1); st.Push(_engine.Normalize(~st.Pop())); break;
                case "+": Require(st, 2); { var b = st.Pop(); var a = st.Pop(); st.Push(_engine.Normalize(a + b)); } break;
                case "-": Require(st, 2); { var b = st.Pop(); var a = st.Pop(); st.Push(_engine.Normalize(a - b)); } break;
                case "*": Require(st, 2); { var b = st.Pop(); var a = st.Pop(); st.Push(_engine.Normalize(a * b)); } break;
                case "/": Require(st, 2); { var b = st.Pop(); var a = st.Pop(); if (b == 0) throw new CalcException("Division durch Null."); st.Push(_engine.Normalize(a / b)); } break;
                case "%": case "MOD": Require(st, 2); { var b = st.Pop(); var a = st.Pop(); if (b == 0) throw new CalcException("Division durch Null."); st.Push(_engine.Normalize(a % b)); } break;
                case "AND": Require(st, 2); { var b = st.Pop(); var a = st.Pop(); st.Push(_engine.Normalize(a & b)); } break;
                case "OR": Require(st, 2); { var b = st.Pop(); var a = st.Pop(); st.Push(_engine.Normalize(a | b)); } break;
                case "XOR": Require(st, 2); { var b = st.Pop(); var a = st.Pop(); st.Push(_engine.Normalize(a ^ b)); } break;
                case "NAND": Require(st, 2); { var b = st.Pop(); var a = st.Pop(); st.Push(_engine.Normalize(~(a & b))); } break;
                case "NOR": Require(st, 2); { var b = st.Pop(); var a = st.Pop(); st.Push(_engine.Normalize(~(a | b))); } break;
                case "LSH": Require(st, 2); { var b = (int)st.Pop(); var a = st.Pop(); st.Push(_engine.Normalize(a << (b & 63))); } break;
                case "RSH": Require(st, 2); { var b = (int)st.Pop(); var a = st.Pop(); st.Push(_engine.Normalize(a >> (b & 63))); } break;
                case "ROL": Require(st, 2); { var b = (int)st.Pop(); var a = st.Pop(); st.Push(_engine.RotateLeft(a, b)); } break;
                case "ROR": Require(st, 2); { var b = (int)st.Pop(); var a = st.Pop(); st.Push(_engine.RotateRight(a, b)); } break;
                case "BSWAP": Require(st, 1); { var a = st.Pop(); st.Push(_engine.ByteSwap(a)); } break;
                default: throw new CalcException($"Unbekannter Operator: {t.Text}");
            }
        }
        if (st.Count != 1) throw new CalcException("Ungültiger Ausdruck.");
        return _engine.Normalize(st.Pop());
    }

    private static void Require(Stack<long> st, int n)
    {
        if (st.Count < n) throw new CalcException("Ungültiger Ausdruck.");
    }
}
