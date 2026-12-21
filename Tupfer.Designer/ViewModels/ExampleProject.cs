using Tupfer.Designer.Services;

namespace Tupfer.Designer.ViewModels;

/// <summary>
/// Mitgeliefertes Beispielprojekt für „Datei → Beispiele“.
/// <paramref name="FetchAsync"/> legt die Dateien lokal ab und liefert den Pfad der Projekt- oder YAML-Datei.
/// </summary>
public record ExampleProject(string Id, string Key, Func<Task<string>> FetchAsync)
{
    public string Title => Loc.T(Key);

    /// <summary>Zum Binden: folgt einem Sprachwechsel.</summary>
    public LocText Text => Loc.Text(Key);
}
