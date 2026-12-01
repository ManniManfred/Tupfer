using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace Tupfer.Designer.Services;

/// <summary>
/// Übersetzungen der Oberfläche. Wie bei gettext ist der deutsche Text selbst der Schlüssel: In den
/// .axaml-Dateien steht weiter der deutsche Text (<c>{l:Tr 'Speichern'}</c>), und fehlt eine Übersetzung,
/// erscheint er unverändert. Die Übersetzungen liegen als flache JSON-Dateien (deutscher Text → Übersetzung)
/// in <c>Lang/&lt;Sprache&gt;.json</c> und sind eingebettet, damit sie am Desktop und im Browser gleich geladen werden.
/// Eine neue Sprache: JSON-Datei anlegen und in <see cref="Languages"/> eintragen.
/// </summary>
public static class Loc
{
    /// <summary>Quellsprache der Oberfläche; für sie gibt es keine JSON-Datei.</summary>
    public const string SourceLanguage = "de";

    /// <summary>Wählbare Sprachen mit ihrem Namen in der eigenen Sprache (für das Menü).</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> Languages =
    [
        ("de", "Deutsch"),
        ("en", "English"),
        ("fr", "Français"),
        ("nl", "Nederlands"),
        ("es", "Español"),
        ("pt", "Português"),
    ];

    static Dictionary<string, string> _table = new();
    static readonly Dictionary<string, LocText> _texts = new();

    /// <summary>Aktuelle Sprache (Code aus <see cref="Languages"/>).</summary>
    public static string Current { get; private set; } = SourceLanguage;

    /// <summary>Sprache des Systems (Desktop) bzw. des Browsers; null, wenn sie nicht unterstützt wird.</summary>
    public static string? SystemLanguage
    {
        get
        {
            try
            {
                var code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                return IsSupported(code) ? code : null;
            }
            catch (CultureNotFoundException)
            {
                return null;
            }
        }
    }

    public static bool IsSupported(string? code) => code != null && Languages.Any(l => l.Code == code);

    /// <summary>Übersetzung eines deutschen Textes in die aktuelle Sprache (sonst der Text selbst).</summary>
    public static string T(string german) => _table.TryGetValue(german, out var text) && text.Length > 0 ? text : german;

    /// <summary>Name einer neuen Seite, z. B. „Seite 2“ bzw. „Page 2“ (wird im Projekt gespeichert).</summary>
    public static string PageName(int number) => $"{T("Seite")} {number}";

    /// <summary>Text zum Binden: ändert sich mit der Sprache (für die Markup-Extension <c>Tr</c>).</summary>
    public static LocText Text(string german)
    {
        if (!_texts.TryGetValue(german, out var text))
            _texts[german] = text = new LocText(german);
        return text;
    }

    /// <summary>
    /// Stellt die Sprache ein: <paramref name="setting"/> aus den Einstellungen, leer = wie das System
    /// (Deutsch, wenn die Sprache des Systems nicht unterstützt wird). Gebundene Texte wechseln sofort.
    /// </summary>
    public static void Apply(string? setting)
    {
        var code = IsSupported(setting) ? setting! : SystemLanguage ?? SourceLanguage;
        _table = code == SourceLanguage ? new() : Load(code);
        Current = code;
        foreach (var text in _texts.Values)
            text.Refresh();
    }

    /// <summary>Liest die eingebettete Übersetzung <c>Lang.&lt;code&gt;.json</c>; fehlt sie, bleibt es bei Deutsch.</summary>
    public static Dictionary<string, string> Load(string code)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Lang.{code}.json");
        if (stream == null)
            return new();
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? new();
    }
}

/// <summary>Übersetzter Text, an den die Oberfläche bindet; meldet eine Änderung, wenn die Sprache wechselt.</summary>
public sealed class LocText(string german) : INotifyPropertyChanged
{
    public string Key { get; } = german;

    public string Value => Loc.T(Key);

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));

    public override string ToString() => Value;
}
