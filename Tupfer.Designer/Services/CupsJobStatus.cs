using System.Text.RegularExpressions;

namespace Tupfer.Designer.Services;

/// <summary>
/// Wertet Ausgaben von CUPS aus (<c>lp</c>, <c>lpstat -l -o</c>, <c>ipptool</c>), um nach dem Absenden zu erkennen,
/// ob ein Auftrag hängt, z. B. weil der Drucker wegen leerem Toner angehalten hat.
/// </summary>
public static partial class CupsJobStatus
{
    /// <summary>Auftragsnummer aus der Ausgabe von <c>lp</c> („request id is Drucker-43 (1 file(s))“), sonst null.</summary>
    public static string? JobId(string lpOutput) =>
        RequestId().Match(lpOutput) is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>
    /// Statuszeile des Auftrags aus <c>lpstat -l -o</c> (englisch); leer, wenn der Auftrag ohne Statuszeile in der
    /// Liste steht, null, wenn er nicht (mehr) darin steht, also fertig an den Drucker übergeben ist.
    /// </summary>
    public static string? Status(string lpstatOutput, string jobId)
    {
        var lines = lpstatOutput.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0 || char.IsWhiteSpace(lines[i][0]) || lines[i].Split(' ', 2)[0] != jobId)
                continue;
            // Folgezeilen des Auftrags sind eingerückt
            for (var j = i + 1; j < lines.Length && lines[j].Length > 0 && char.IsWhiteSpace(lines[j][0]); j++)
                if (lines[j].Trim() is var line && line.StartsWith("Status:", StringComparison.Ordinal))
                    return line["Status:".Length..].Trim();
            return "";
        }
        return null;
    }

    /// <summary>Ob die Statuszeile sagt, dass der Auftrag nicht weiterkommt (Drucker nicht bereit oder nicht erreichbar).</summary>
    public static bool IsStuck(string status) =>
        StuckMarkers.Any(m => status.Contains(m, StringComparison.OrdinalIgnoreCase));

    static readonly string[] StuckMarkers =
    [
        "No suitable destination", "retrying later", "Waiting for printer to become available", "not responding",
        "Unable to locate printer", "Unable to connect", "printer is stopped", "offline",
    ];

    /// <summary>
    /// Geräteadresse aus <c>lpoptions -p Drucker</c> („device-uri=ipps://…“); bei Warteschlangen von cups-browsed
    /// steht hier der echte Drucker statt „implicitclass://“. Null, wenn sie fehlt oder nicht per IPP erreichbar ist.
    /// </summary>
    public static string? DeviceUri(string lpoptionsOutput) =>
        DeviceUriOption().Match(lpoptionsOutput) is { Success: true } m && m.Groups[1].Value.StartsWith("ipp", StringComparison.Ordinal)
            ? m.Groups[1].Value
            : null;

    /// <summary>
    /// Was der Drucker selbst meldet, aus <c>ipptool -tv … get-printer-attributes.test</c>: Zustandsgründe (auf Deutsch,
    /// soweit bekannt) und die Meldung des Druckers, z. B. „Toner leer – Replace cyan cartridge“; leer, wenn nichts vorliegt.
    /// </summary>
    public static string PrinterProblem(string ipptoolOutput)
    {
        var reasons = Attribute(ipptoolOutput, "printer-state-reasons")?.Split(',')
            .Select(r => r.Trim()).Where(r => r is not ("" or "none") && !r.EndsWith("-report", StringComparison.Ordinal))
            .Select(Reason).Distinct().ToList() ?? [];
        var alert = Attribute(ipptoolOutput, "printer-alert-description");
        var parts = new List<string>();
        if (reasons.Count > 0)
            parts.Add(string.Join(", ", reasons));
        if (!string.IsNullOrWhiteSpace(alert))
            parts.Add(Loc.F($"„{alert}“"));
        return string.Join(" – ", parts);
    }

    /// <summary>Zustandsgrund nach RFC 8011 auf Deutsch, z. B. „toner-empty-error“ → „Toner leer“; Unbekanntes bleibt.</summary>
    public static string Reason(string keyword)
    {
        var name = Regex.Replace(keyword, "-(error|warning|report)$", "");
        return name switch
        {
            "toner-empty" or "marker-supply-empty" => Loc.T("Toner leer"),
            "toner-low" or "marker-supply-low" => Loc.T("Toner fast leer"),
            "media-empty" or "media-needed" => Loc.T("Papier leer"),
            "media-jam" => Loc.T("Papierstau"),
            "door-open" or "cover-open" => Loc.T("Klappe offen"),
            "offline" => Loc.T("Drucker offline"),
            "paused" => Loc.T("Drucker angehalten"),
            "shutdown" => Loc.T("Drucker ausgeschaltet"),
            "connecting-to-device" => Loc.T("Verbindung zum Drucker wird aufgebaut"),
            "marker-waste-full" or "marker-waste-almost-full" => Loc.T("Resttonerbehälter voll"),
            _ => keyword,
        };
    }

    /// <summary>Wert eines Attributs in der Ausgabe von <c>ipptool -tv</c> („name (typ) = wert“), Escapes entfernt.</summary>
    static string? Attribute(string output, string name) =>
        Regex.Match(output, $@"^\s*{Regex.Escape(name)} \([^)]*\) = (.*)$", RegexOptions.Multiline) is { Success: true } m
            ? m.Groups[1].Value.Trim().Replace("\\", "")
            : null;

    [GeneratedRegex(@"request id is (\S+)")]
    private static partial Regex RequestId();

    [GeneratedRegex(@"(?:^|\s)device-uri=(\S+)")]
    private static partial Regex DeviceUriOption();
}
