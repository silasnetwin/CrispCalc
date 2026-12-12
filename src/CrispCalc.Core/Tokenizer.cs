using System.Globalization;

namespace CrispCalc.Core;

public enum TokenKind
{
    Number,
    Identifier,
    Operator,
    LeftParen,
    RightParen,
    Comma
}

public sealed record Token(TokenKind Kind, string Text, decimal NumberValue = 0m);

public static class Tokenizer
{
    public static List<Token> Tokenize(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            throw new CalcException("Ausdruck ist leer.");

        var tokens = new List<Token>();
        int i = 0;
        while (i < input.Length)
        {
            char c = input[i];

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            if (char.IsDigit(c) || (c == '.' && i + 1 < input.Length && char.IsDigit(input[i + 1])))
            {
                int start = i;
                while (i < input.Length && char.IsDigit(input[i]))
                    i++;

                if (i < input.Length && input[i] == '.')
                {
                    i++;
                    while (i < input.Length && char.IsDigit(input[i]))
                        i++;
                }

                // scientific notation: 1e3, 1.2E-5 (but not 'e' constant in isolation)
                if (i < input.Length && (input[i] == 'e' || input[i] == 'E'))
                {
                    int save = i;
                    i++; // consume e/E
                    if (i < input.Length && (input[i] == '+' || input[i] == '-'))
                        i++;
                    int expStart = i;
                    while (i < input.Length && char.IsDigit(input[i]))
                        i++;
                    if (i == expStart)
                    {
                        // not scientific notation, roll back (e.g. "2e" where e is constant not possible since e is letter; but be safe)
                        i = save;
                    }
                }

                string text = input[start..i];
                if (text == ".") throw new CalcException("Ungültige Zahl.");
                if (!decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                    throw new CalcException($"Ungültige Zahl: {text}");
                tokens.Add(new Token(TokenKind.Number, text, value));
                continue;
            }

            if (char.IsLetter(c) || c == '_')
            {
                int start = i;
                while (i < input.Length && (char.IsLetterOrDigit(input[i]) || input[i] == '_'))
                    i++;
                string text = input[start..i];
                tokens.Add(new Token(TokenKind.Identifier, text));
                continue;
            }

            if (c == '(')
            {
                tokens.Add(new Token(TokenKind.LeftParen, "("));
                i++;
                continue;
            }

            if (c == ')')
            {
                tokens.Add(new Token(TokenKind.RightParen, ")"));
                i++;
                continue;
            }

            if (c == ',')
            {
                tokens.Add(new Token(TokenKind.Comma, ","));
                i++;
                continue;
            }

            if (IsOperatorChar(c))
            {
                // Handle multi-char operators could go here; for now single char.
                tokens.Add(new Token(TokenKind.Operator, c.ToString()));
                i++;
                continue;
            }

            throw new CalcException($"Unerwartetes Zeichen: '{c}'");
        }

        return tokens;
    }

    private static bool IsOperatorChar(char c) =>
        c is '+' or '-' or '*' or '/' or '^' or '%' or '!' or '×' or '÷' or '−';
}
