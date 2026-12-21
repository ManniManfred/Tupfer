using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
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
    static readonly ConcurrentDictionary<string, Dictionary<string, string>> _tables = new();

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

    /// <summary>
    /// Übersetzung eines Textes mit eingesetzten Werten: <c>Loc.F($"Gespeichert: {path}")</c>. Schlüssel ist der Text mit
    /// Platzhaltern (<c>Gespeichert: {0}</c>, mit Format <c>{0:0.0} s</c>). Lange Texte lassen sich mit <c>+</c> teilen,
    /// dann muss jeder Teil mit <c>$</c> beginnen.
    /// </summary>
    public static string F(LocFormat text) => text.Format(T(text.Key));

    /// <summary>
    /// Merkt einen Text nur zum Übersetzen vor (wie <c>N_</c> bei gettext) und gibt ihn unverändert zurück – für Listen, die
    /// einmal angelegt und erst bei der Anzeige mit <see cref="T"/> übersetzt werden.
    /// </summary>
    public static string N(string german) => german;

    /// <summary>
    /// Übersetzung in eine bestimmte Sprache statt der der Oberfläche – für Texte, die der Stift in der Sprache des Projekts
    /// spricht. Nicht unterstützte Sprachen: der deutsche Text.
    /// </summary>
    public static string In(string? language, string german)
    {
        if (!IsSupported(language) || language == SourceLanguage)
            return german;
        var table = _tables.GetOrAdd(language!, Load);
        return table.TryGetValue(german, out var text) && text.Length > 0 ? text : german;
    }

    /// <summary>Sprache für neue Projekte: die der Oberfläche, wenn es dafür eine Stimme gibt, sonst Deutsch.</summary>
    public static string SpeechLanguage => Gme.Voices.Default(Current) != null ? Current : SourceLanguage;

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

/// <summary>Sammelt einen interpolierten Text als Schlüssel mit nummerierten Platzhaltern und die Werte dazu (für <see cref="Loc.F"/>).</summary>
[InterpolatedStringHandler]
public readonly struct LocFormat(int literalLength, int formattedCount)
{
    readonly StringBuilder _key = new(literalLength + formattedCount * 3);
    readonly List<object?> _values = new(formattedCount);

    public string Key => _key.ToString();

    public void AppendLiteral(string text) => _key.Append(text.Replace("{", "{{").Replace("}", "}}"));

    public void AppendFormatted<T>(T value) => Append(value, "");

    public void AppendFormatted<T>(T value, string? format) => Append(value, ":" + format);

    void Append(object? value, string format)
    {
        _key.Append('{').Append(_values.Count).Append(format).Append('}');
        _values.Add(value);
    }

    public string Format(string translation) => string.Format(CultureInfo.CurrentCulture, translation, _values.ToArray());
}
