using System.Globalization;
using System.Text.RegularExpressions;

namespace Tupfer.Designer.Services;

/// <summary>Werte für die Platzhalter einer Seite.</summary>
public record PlaceholderValues(int Page, int Pages, string PageName, string Project, string Comment, DateTime Date);

/// <summary>
/// Platzhalter in Texten, z. B. auf einer Masterfolie: „Seite {Seite} von {Seiten}“. Groß-/Kleinschreibung egal,
/// unbekannte Namen bleiben stehen.
/// </summary>
public static partial class Placeholders
{
    /// <summary>Die Platzhalter mit Erklärung (für die Hilfe in der Oberfläche).</summary>
    public static readonly IReadOnlyList<(string Name, string Description)> All =
    [
        ("Seite", Loc.N("Nummer der Seite")),
        ("Seiten", Loc.N("Anzahl der Seiten")),
        ("Seitenname", Loc.N("Name der Seite")),
        ("Projekt", Loc.N("Name der Projektdatei")),
        ("Kommentar", Loc.N("Kommentar des Projekts")),
        ("Datum", Loc.N("heutiges Datum, z. B. 01.12.2026")),
        ("Jahr", Loc.N("aktuelles Jahr")),
    ];

    /// <summary>Kurze Liste für Hinweise, z. B. „{Seite}, {Seiten}, …“.</summary>
    public static string Summary => string.Join(", ", All.Select(p => "{" + p.Name + "}"));

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Pattern();

    public static string Apply(string text, PlaceholderValues values)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains('{'))
            return text;
        return Pattern().Replace(text, m => m.Groups[1].Value.ToLowerInvariant() switch
        {
            "seite" => values.Page.ToString(CultureInfo.InvariantCulture),
            "seiten" => values.Pages.ToString(CultureInfo.InvariantCulture),
            "seitenname" => values.PageName,
            "projekt" => values.Project,
            "kommentar" => values.Comment,
            "datum" => values.Date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
            "jahr" => values.Date.Year.ToString(CultureInfo.InvariantCulture),
            _ => m.Value,
        });
    }
}
