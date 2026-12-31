using System.Globalization;

namespace ZDoomWiki2MD.Conversion.Wikitext;

/// <summary>The arithmetic subset of <c>#expr</c>: numbers, parentheses, + - * /, comparisons, and, or.</summary>
internal struct ExpressionEvaluator
{
    private static readonly string[][] s_levels =
        [["or"], ["and"], ["<=", ">=", "!=", "<>", "<", ">", "="], ["+", "-"], ["*", "/"]];

    private readonly string _text;
    private int _index;

    private ExpressionEvaluator(string text) => _text = text;

    /// <summary>Null if the text is not a valid expression.</summary>
    public static double? Evaluate(string text)
    {
        var evaluator = new ExpressionEvaluator(text.ToLowerInvariant());
        double? value = evaluator.Binary(0);
        evaluator.SkipSpaces();
        return evaluator._index == evaluator._text.Length ? value : null;
    }

    private double? Binary(int level)
    {
        if (level == s_levels.Length)
        {
            return Unary();
        }

        double? left = Binary(level + 1);
        while (left is { } a && Operator(s_levels[level]) is { } symbol)
        {
            if (Binary(level + 1) is not { } b)
            {
                return null;
            }

            left = symbol switch
            {
                "+" => a + b,
                "-" => a - b,
                "*" => a * b,
                "/" => b == 0 ? null : a / b,
                "<" => a < b ? 1 : 0,
                ">" => a > b ? 1 : 0,
                "<=" => a <= b ? 1 : 0,
                ">=" => a >= b ? 1 : 0,
                "=" => a == b ? 1 : 0,
                "and" => a != 0 && b != 0 ? 1 : 0,
                "or" => a != 0 || b != 0 ? 1 : 0,
                _ => a != b ? 1 : 0,
            };
        }

        return left;
    }

    private double? Unary()
    {
        SkipSpaces();
        if (Operator(["-", "+"]) is { } sign)
        {
            return sign == "-" ? -Unary() : Unary();
        }

        if (Operator(["("]) is not null)
        {
            double? value = Binary(0);
            return Operator([")"]) is null ? null : value;
        }

        int start = _index;
        while (_index < _text.Length && (char.IsAsciiDigit(_text[_index]) || _text[_index] == '.'))
        {
            _index++;
        }

        return double.TryParse(_text.AsSpan(start, _index - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number)
            ? number
            : null;
    }

    private string? Operator(string[] symbols)
    {
        SkipSpaces();
        foreach (string symbol in symbols)
        {
            if (_text.AsSpan(_index).StartsWith(symbol, StringComparison.Ordinal))
            {
                _index += symbol.Length;
                return symbol;
            }
        }

        return null;
    }

    private void SkipSpaces()
    {
        while (_index < _text.Length && char.IsWhiteSpace(_text[_index]))
        {
            _index++;
        }
    }
}
