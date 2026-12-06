using Tupfer.Designer.ViewModels;

namespace Tupfer.Designer;

/// <summary>
/// Beispielprojekte aus <c>examples/</c>, die mit der Web-App unter <c>examples/</c> ausgeliefert werden
/// (siehe .csproj). Beim Öffnen werden sie vom Server in ein neues Arbeitsverzeichnis geladen.
/// </summary>
static class Examples
{
    /// <summary>Id (für ?beispiel=…), Titel, Projektdatei und weitere Dateien, relativ zu <c>examples/</c>.</summary>
    static readonly (string Id, string Title, string Main, string[] Files)[] List =
    [
        ("tic-tac-toi", "Tic-Tac-Toe", "tic-tac-toi/tic-tac-toi.tupfer.json", ["tic-tac-toi/tic-tac-toi.png"]),
        ("meine-leute", "Meine Leute (für die Kleinsten)", "meine-leute/meine-leute.tupfer.json",
            [.. new[] { "mama", "papa", "oma", "opa", "geschwister", "ich" }.Select(p => $"meine-leute/foto-{p}.png")]),
        ("wo-ist", "Wo ist …? (Suchspiel)", "wo-ist/wo-ist.tupfer.json",
            [.. new[] { "katze", "hund", "kuh", "ente", "pferd", "schwein", "schaf", "huhn", "lupe", "ohr" }.Select(p => $"wo-ist/{p}.png")]),
        ("weihnachten", "Die Weihnachtsgeschichte (Comic-Broschüre)", "weihnachten/weihnachten.tupfer.json",
            [.. Enumerable.Range(1, 4).Select(n => $"weihnachten/seite{n}.svg")]),
        ("erfindervilla", "Flucht aus der Erfindervilla (Escape-Rätselbuch)", "erfindervilla/erfindervilla.tupfer.json",
            [.. Enumerable.Range(1, 6).Select(n => $"erfindervilla/seite{n}.svg")]),
    ];

    public static IReadOnlyList<ExampleProject> Create(Uri baseUri)
    {
        var http = new HttpClient { BaseAddress = new Uri(baseUri, "examples/") };
        return List.Select(e => new ExampleProject(e.Id, e.Title, () => FetchAsync(http, e.Main, e.Files))).ToList();
    }

    static async Task<string> FetchAsync(HttpClient http, string main, string[] files)
    {
        // Ordnerstruktur beibehalten, damit relative Pfade wie ../tic-tac-toi/… stimmen
        var dir = BrowserFileDialogs.NewWorkDir();
        foreach (var file in files.Prepend(main))
        {
            var path = Path.Combine(dir, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, await http.GetByteArrayAsync(file));
        }
        var mainPath = Path.Combine(dir, main);
        Environment.CurrentDirectory = Path.GetDirectoryName(mainPath)!;
        return mainPath;
    }
}
