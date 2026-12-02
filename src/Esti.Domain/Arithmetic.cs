using System.Globalization;

namespace Esti.Domain;

/// <summary>
/// Evaluates a plain arithmetic expression in decimal: + − × ÷ (also * and /), parentheses, unary minus,
/// a trailing % on a number (×0.01) and ROUND(x, places). No variables, units or other functions.
/// </summary>
public static class Arithmetic
{
    public static decimal Evaluate(string expression)
    {
        var text = expression.Replace('×', '*').Replace('÷', '/').Replace('−', '-');
        var parser = new Parser(text);
        var value = parser.Expression();
        parser.End();
        return value;
    }

    private sealed class Parser(string text)
    {
        private int position;
        private int depth;

        public void End()
        {
            Skip();
            if (position < text.Length) throw new FormatException($"Unexpected '{text[position]}'.");
        }

        public decimal Expression()
        {
            var value = Term();
            while (true)
            {
                Skip();
                if (Take('+')) value = Checked(() => value + Term());
                else if (Take('-')) value = Checked(() => value - Term());
                else return value;
            }
        }

        private decimal Term()
        {
            var value = Factor();
            while (true)
            {
                Skip();
                if (Take('*')) value = Checked(() => value * Factor());
                else if (Take('/'))
                {
                    var divisor = Factor();
                    if (divisor == 0) throw new DivideByZeroException("Cannot divide by zero.");
                    value = Checked(() => value / divisor);
                }
                else return value;
            }
        }

        private decimal Factor()
        {
            Skip();
            if (Take('-')) return -Factor();
            if (Take('+')) return Factor();
            if (++depth > 64) throw new FormatException("The expression is nested too deeply.");
            try
            {
                decimal value;
                if (Take('('))
                {
                    value = Expression();
                    Expect(')');
                }
                else if (Word("ROUND"))
                {
                    Expect('(');
                    var number = Expression();
                    Skip();
                    Expect(',');
                    var places = Expression();
                    Expect(')');
                    if (places != decimal.Truncate(places) || places is < 0 or > 10)
                        throw new FormatException("ROUND needs 0 to 10 decimal places.");
                    value = Math.Round(number, (int)places, MidpointRounding.AwayFromZero);
                }
                else value = Number();
                Skip();
                if (Take('%')) value /= 100;
                Skip();
                if (Take('^'))
                {
                    // Whole-number powers only, so results stay exact decimals.
                    var exponent = Factor();
                    if (exponent != decimal.Truncate(exponent) || exponent is < -28 or > 28)
                        throw new FormatException("Use a whole-number power between -28 and 28.");
                    var result = 1m;
                    for (var count = 0; count < Math.Abs(exponent); count++) result = Checked(() => result * value);
                    if (exponent < 0)
                    {
                        if (result == 0) throw new DivideByZeroException("Cannot divide by zero.");
                        result = 1 / result;
                    }
                    value = result;
                }
                return value;
            }
            finally { depth--; }
        }

        private decimal Number()
        {
            Skip();
            var start = position;
            while (position < text.Length && (char.IsDigit(text[position]) || text[position] == '.')) position++;
            if (start == position) throw new FormatException(position < text.Length ? $"Unexpected '{text[position]}'." : "The expression is incomplete.");
            return decimal.TryParse(text[start..position], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value)
                ? value : throw new FormatException($"'{text[start..position]}' is not a number.");
        }

        private bool Word(string word)
        {
            Skip();
            if (string.Compare(text, position, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) != 0) return false;
            position += word.Length;
            return true;
        }

        private void Expect(char character)
        {
            Skip();
            if (!Take(character)) throw new FormatException($"Expected '{character}'.");
        }

        private bool Take(char character)
        {
            if (position >= text.Length || text[position] != character) return false;
            position++;
            return true;
        }

        private void Skip()
        {
            while (position < text.Length && char.IsWhiteSpace(text[position])) position++;
        }

        private static decimal Checked(Func<decimal> operation)
        {
            try { return operation(); }
            catch (OverflowException) { throw new OverflowException("The result is too large."); }
        }
    }
}
