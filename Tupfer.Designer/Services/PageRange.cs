namespace Tupfer.Designer.Services;

/// <summary>Auswahl der zu druckenden Seiten wie „1-3, 5, 8-“ (Seitennummern ab 1).</summary>
public static class PageRange
{
    /// <summary>
    /// Liest die Auswahl für <paramref name="pageCount"/> Seiten: Nummern und Bereiche („2-4“, „-3“, „5-“),
    /// getrennt durch Komma, Semikolon oder Leerzeichen. Leer = alle Seiten. Liefert die Seitenindizes (ab 0)
    /// aufsteigend ohne Doppelte, oder null mit <paramref name="error"/>, wenn die Angabe ungültig ist.
    /// </summary>
    public static List<int>? Parse(string? text, int pageCount, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(text))
            return Enumerable.Range(0, pageCount).ToList();

        var pages = new SortedSet<int>();
        // „1 - 3“ zusammenziehen, damit Leerzeichen als Trenner gehen
        var normalized = System.Text.RegularExpressions.Regex.Replace(text.Replace('–', '-'), @"\s*-\s*", "-");
        foreach (var part in normalized.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            int from, to;
            var dash = part.IndexOf('-');
            if (dash < 0)
            {
                if (!int.TryParse(part, out from))
                    return Fail(out error, Loc.F($"„{part}“ ist keine Seitenzahl."));
                to = from;
            }
            else
            {
                var left = part[..dash];
                var right = part[(dash + 1)..];
                if (left.Length == 0 && right.Length == 0)
                    return Fail(out error, Loc.T("„-“ ohne Seitenzahl."));
                if (left.Length == 0) from = 1;
                else if (!int.TryParse(left, out from))
                    return Fail(out error, Loc.F($"„{part}“ ist kein Seitenbereich."));
                if (right.Length == 0) to = pageCount;
                else if (!int.TryParse(right, out to))
                    return Fail(out error, Loc.F($"„{part}“ ist kein Seitenbereich."));
                if (from > to)
                    return Fail(out error, Loc.F($"„{part}“: Die erste Seite ist größer als die letzte."));
            }
            if (from < 1 || to > pageCount)
                return Fail(out error, pageCount == 1
                    ? Loc.T("Es gibt nur eine Seite.")
                    : Loc.F($"„{part}“ liegt außerhalb der Seiten 1 bis {pageCount}."));
            for (var p = from; p <= to; p++)
                pages.Add(p - 1);
        }
        if (pages.Count == 0)
            return Fail(out error, Loc.T("Keine Seite angegeben."));
        return pages.ToList();
    }

    /// <summary>Kurze Schreibweise der Indizes (ab 0) als Seitennummern, z. B. „1-3,5“ (für CUPS „lp -P“).</summary>
    public static string Format(IReadOnlyList<int> indices)
    {
        var parts = new List<string>();
        for (var i = 0; i < indices.Count; i++)
        {
            var start = indices[i];
            while (i + 1 < indices.Count && indices[i + 1] == indices[i] + 1)
                i++;
            parts.Add(start == indices[i] ? $"{start + 1}" : $"{start + 1}-{indices[i] + 1}");
        }
        return string.Join(",", parts);
    }

    static List<int>? Fail(out string error, string message)
    {
        error = message;
        return null;
    }
}
