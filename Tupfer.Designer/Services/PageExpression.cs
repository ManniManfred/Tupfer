using System.Globalization;

namespace Tupfer.Designer.Services;

/// <summary>
/// Bedingung, auf welchen Seiten ein Element einer Masterfolie erscheint, z. B. <c>seite % 2 == 0 und seite &gt; 1</c>.
/// Variablen: <c>seite</c> (Nummer ab 1) und <c>seiten</c> (Anzahl). Rechnen: + - * / % (Rest), Klammern.
/// Vergleiche: == = != &lt;&gt; &lt; &lt;= &gt; &gt;=. Verknüpfen: und/&amp;&amp;, oder/||, nicht/!. Ganze Zahlen;
/// eine Zahl allein gilt als wahr, wenn sie nicht 0 ist.
/// </summary>
public sealed class PageExpression
{
    readonly Func<int, int, long> _eval;

    PageExpression(Func<int, int, long> eval) => _eval = eval;

    public bool Matches(int page, int pages) => _eval(page, pages) != 0;

    /// <summary>Liest den Ausdruck; null mit <paramref name="error"/>, wenn er nicht stimmt.</summary>
    public static PageExpression? Parse(string? text, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(text))
        {
            error = Loc.T("Keine Bedingung angegeben.");
            return null;
        }
        try
        {
            var parser = new Parser(Tokenize(text));
            var eval = parser.ParseOr();
            if (!parser.AtEnd)
                throw new FormatException(Loc.F($"Unerwartet: „{parser.Current}“."));
            return new PageExpression(eval);
        }
        catch (FormatException ex)
        {
            error = ex.Message;
            return null;
        }
    }

    /// <summary>Wertet aus; ungültige Ausdrücke und Rechenfehler (Teilen durch 0) gelten als wahr, damit nichts unbemerkt verschwindet.</summary>
    public static bool Evaluate(string? text, int page, int pages)
    {
        if (Parse(text, out _) is not { } expression)
            return true;
        try
        {
            return expression.Matches(page, pages);
        }
        catch (DivideByZeroException)
        {
            return true;
        }
    }

    static List<string> Tokenize(string text)
    {
        var tokens = new List<string>();
        int i = 0;
        while (i < text.Length)
        {
            char c = text[i];
            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }
            if (char.IsDigit(c) || char.IsLetter(c))
            {
                int start = i;
                bool digits = char.IsDigit(c);
                while (i < text.Length && (digits ? char.IsDigit(text[i]) : char.IsLetter(text[i])))
                    i++;
                tokens.Add(text[start..i].ToLowerInvariant());
                continue;
            }
            var two = i + 1 < text.Length ? text.Substring(i, 2) : "";
            if (two is "==" or "!=" or "<=" or ">=" or "<>" or "&&" or "||")
            {
                tokens.Add(two == "<>" ? "!=" : two);
                i += 2;
                continue;
            }
            if ("+-*/%()<>!=".Contains(c))
            {
                tokens.Add(c == '=' ? "==" : c.ToString());
                i++;
                continue;
            }
            throw new FormatException(Loc.F($"Unbekanntes Zeichen „{c}“."));
        }
        return tokens;
    }

    sealed class Parser(List<string> tokens)
    {
        int _pos;

        public bool AtEnd => _pos >= tokens.Count;
        public string Current => AtEnd ? Loc.T("Ende") : tokens[_pos];

        bool Accept(params string[] options)
        {
            if (!AtEnd && options.Contains(tokens[_pos]))
            {
                _pos++;
                return true;
            }
            return false;
        }

        public Func<int, int, long> ParseOr()
        {
            var left = ParseAnd();
            while (Accept("oder", "||"))
            {
                var l = left;
                var r = ParseAnd();
                left = (p, n) => l(p, n) != 0 || r(p, n) != 0 ? 1 : 0;
            }
            return left;
        }

        Func<int, int, long> ParseAnd()
        {
            var left = ParseNot();
            while (Accept("und", "&&"))
            {
                var l = left;
                var r = ParseNot();
                left = (p, n) => l(p, n) != 0 && r(p, n) != 0 ? 1 : 0;
            }
            return left;
        }

        Func<int, int, long> ParseNot()
        {
            if (Accept("nicht", "!"))
            {
                var inner = ParseNot();
                return (p, n) => inner(p, n) == 0 ? 1 : 0;
            }
            return ParseComparison();
        }

        Func<int, int, long> ParseComparison()
        {
            var left = ParseSum();
            if (AtEnd || tokens[_pos] is not ("==" or "!=" or "<" or "<=" or ">" or ">="))
                return left;
            var op = tokens[_pos++];
            var right = ParseSum();
            return op switch
            {
                "==" => (p, n) => left(p, n) == right(p, n) ? 1 : 0,
                "!=" => (p, n) => left(p, n) != right(p, n) ? 1 : 0,
                "<" => (p, n) => left(p, n) < right(p, n) ? 1 : 0,
                "<=" => (p, n) => left(p, n) <= right(p, n) ? 1 : 0,
                ">" => (p, n) => left(p, n) > right(p, n) ? 1 : 0,
                _ => (p, n) => left(p, n) >= right(p, n) ? 1 : 0,
            };
        }

        Func<int, int, long> ParseSum()
        {
            var left = ParseProduct();
            while (!AtEnd && tokens[_pos] is "+" or "-")
            {
                var op = tokens[_pos++];
                var l = left;
                var r = ParseProduct();
                left = op == "+" ? (p, n) => l(p, n) + r(p, n) : (p, n) => l(p, n) - r(p, n);
            }
            return left;
        }

        Func<int, int, long> ParseProduct()
        {
            var left = ParseUnary();
            while (!AtEnd && tokens[_pos] is "*" or "/" or "%")
            {
                var op = tokens[_pos++];
                var l = left;
                var r = ParseUnary();
                left = op switch
                {
                    "*" => (p, n) => l(p, n) * r(p, n),
                    "/" => (p, n) => l(p, n) / r(p, n),
                    // Rest immer positiv, damit z. B. (seite - 2) % 2 auch für Seite 1 passt
                    _ => (p, n) => ((l(p, n) % r(p, n)) + r(p, n)) % r(p, n),
                };
            }
            return left;
        }

        Func<int, int, long> ParseUnary()
        {
            if (Accept("-"))
            {
                var inner = ParseUnary();
                return (p, n) => -inner(p, n);
            }
            return ParseAtom();
        }

        Func<int, int, long> ParseAtom()
        {
            if (AtEnd)
                throw new FormatException(Loc.T("Der Ausdruck endet zu früh."));
            var token = tokens[_pos++];
            if (token == "(")
            {
                var inner = ParseOr();
                if (!Accept(")"))
                    throw new FormatException(Loc.T("„)“ fehlt."));
                return inner;
            }
            if (long.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                return (_, _) => value;
            return token switch
            {
                "seite" => (p, _) => p,
                "seiten" => (_, n) => n,
                "wahr" => (_, _) => 1,
                "falsch" => (_, _) => 0,
                _ => throw new FormatException(Loc.F($"Unbekannt: „{token}“ (erlaubt sind seite und seiten).")),
            };
        }
    }
}
