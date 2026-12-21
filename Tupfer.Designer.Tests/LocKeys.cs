using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Tupfer.Designer.Tests;

/// <summary>
/// Findet alle zu übersetzenden Texte: <c>{l:Tr '…'}</c> in den .axaml-Dateien und im C#-Code (Desktop und Browser)
/// <c>Loc.T</c>, <c>Loc.F</c>, <c>Loc.N</c>, <c>Loc.In</c> sowie den ersten Text von <c>Guard</c>.
/// </summary>
public static class LocKeys
{
    static readonly Regex TrPattern = new(@"\{l:Tr '((?:[^'\\]|\\.)*)'\}");

    public static HashSet<string> Find(string repository)
    {
        var keys = new HashSet<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(repository, "Tupfer.Designer", "Views"), "*.axaml"))
            foreach (Match m in TrPattern.Matches(File.ReadAllText(file)))
                keys.Add(WebUtility.HtmlDecode(Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1")));
        foreach (var project in new[] { "Tupfer.Designer", "Tupfer.Designer.Browser" })
        {
            var source = Path.Combine(repository, project);
            foreach (var file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
                         .Where(f => Path.GetRelativePath(source, f).Split('/', '\\')[0] is not ("obj" or "bin")))
                foreach (var call in CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
                    if (Argument(call) is { } text)
                        foreach (var key in Keys(text))
                            keys.Add(key);
        }
        return keys;
    }

    static ExpressionSyntax? Argument(InvocationExpressionSyntax call)
    {
        var args = call.ArgumentList.Arguments;
        return call.Expression.ToString() switch
        {
            "Loc.T" or "Loc.F" or "Loc.N" or "T" or "Guard" when args.Count > 0 => args[0].Expression,
            "Loc.In" when args.Count > 1 => args[1].Expression,
            _ => null,
        };
    }

    /// <summary>Text eines Literals, einer Verkettung oder beider Zweige von <c>a ? "…" : "…"</c>; Variablen liefern nichts.</summary>
    static IEnumerable<string> Keys(ExpressionSyntax text)
    {
        if (text is ParenthesizedExpressionSyntax p)
            return Keys(p.Expression);
        if (text is ConditionalExpressionSyntax c)
            return Keys(c.WhenTrue).Concat(Keys(c.WhenFalse));
        var key = new StringBuilder();
        int values = 0;
        return Append(text, key, ref values) ? [key.ToString()] : [];
    }

    static bool Append(ExpressionSyntax text, StringBuilder key, ref int values)
    {
        switch (text)
        {
            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression):
                key.Append(literal.Token.ValueText);
                return true;
            case BinaryExpressionSyntax sum when sum.IsKind(SyntaxKind.AddExpression):
                return Append(sum.Left, key, ref values) && Append(sum.Right, key, ref values);
            case InterpolatedStringExpressionSyntax interpolated:
                foreach (var part in interpolated.Contents)
                    if (part is InterpolationSyntax value)
                        key.Append('{').Append(values++).Append(value.FormatClause is { } f ? ":" + f.FormatStringToken.ValueText : "").Append('}');
                    else
                        key.Append(((InterpolatedStringTextSyntax)part).TextToken.ValueText);
                return true;
            default:
                return false;
        }
    }
}
