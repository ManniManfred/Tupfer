using System.ComponentModel;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Data;
using Tupfer.Designer.Services;
using Tupfer.Designer.Views;
using Xunit;

namespace Tupfer.Designer.Tests;

/// <summary>Sprachwechsel verändert die gemeinsame Tabelle von <see cref="Loc"/>: nicht parallel zu anderen Tests.</summary>
[CollectionDefinition("Sprache", DisableParallelization = true)]
public class SpracheCollection;

/// <summary>Übersetzungen der Oberfläche: vollständig, ohne veraltete Einträge, Sprachwechsel wirkt sofort.</summary>
[Collection("Sprache")]
public class LocTests : IDisposable
{
    public void Dispose() => Loc.Apply(Loc.SourceLanguage);

    static HashSet<string> UiKeys() => LocKeys.Find(Repository());

    static string Repository()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Tupfer.sln")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir.FullName;
    }

    public static TheoryData<string> Translations() =>
        new(Loc.Languages.Select(l => l.Code).Where(c => c != Loc.SourceLanguage));

    [Theory]
    [MemberData(nameof(Translations))]
    public void UebersetzungVollstaendigUndAktuell(string code)
    {
        var keys = UiKeys();
        var table = Loc.Load(code);
        Assert.NotEmpty(keys);
        Assert.DoesNotContain(keys, k => !table.ContainsKey(k) || table[k].Length == 0); // fehlende Übersetzungen
        Assert.DoesNotContain(table.Keys, k => !keys.Contains(k));                       // veraltete Einträge
    }

    [Theory]
    [MemberData(nameof(Translations))]
    public void PlatzhalterUndZeilenBleibenErhalten(string code)
    {
        foreach (var (german, text) in Loc.Load(code))
        {
            Assert.True(german.Count(c => c == '\n') == text.Count(c => c == '\n'), $"{code}: Zeilen in „{german}“");
            Assert.True(Placeholders(german).SequenceEqual(Placeholders(text)), $"{code}: Platzhalter in „{german}“");
            Assert.True(Edges(german) == Edges(text), $"{code}: Leerzeichen am Rand von „{german}“");
            Assert.True(german.EndsWith('…') == text.EndsWith('…'), $"{code}: „…“ in „{german}“");
        }
    }

    /// <summary>Platzhalter samt Format in beliebiger Reihenfolge, z. B. „{0}“, „{1:0.0}“, „%s“.</summary>
    static IEnumerable<string> Placeholders(string text) =>
        Regex.Matches(text, @"\{\d+[^}]*\}|%s").Select(m => m.Value).Order(StringComparer.Ordinal);

    /// <summary>Leerzeichen am Rand zählen, weil manche Texte aneinandergehängt werden.</summary>
    static (int, int) Edges(string text) => (text.Length - text.TrimStart(' ').Length, text.Length - text.TrimEnd(' ').Length);

    /// <summary>Texte der Web-Version (texte.js): gleiche Sprachen wie der Designer, vollständig und ohne veraltete Einträge.</summary>
    [Fact]
    public void TexteDerWebseitenSindUebersetzt()
    {
        var root = Path.Combine(Repository(), "Tupfer.Designer.Browser", "wwwroot");
        var script = File.ReadAllText(Path.Combine(root, "texte.js")).ReplaceLineEndings("\n");
        var json = Regex.Match(script, @"const texts = (\{.*?\n    \});", RegexOptions.Singleline).Groups[1].Value;
        var table = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json)!;
        var languages = Loc.Languages.Select(l => l.Code).Where(c => c != Loc.SourceLanguage).Order().ToList();

        var keys = new HashSet<string>();
        foreach (var file in Directory.GetFiles(root).Where(f => Path.GetExtension(f) is ".js" or ".html" && Path.GetFileName(f) != "texte.js"))
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"\bt\('([^']+)'"))
                keys.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(text, @"<(\w+)[^>]*\sdata-t\b[^>]*>(.*?)</\1>", RegexOptions.Singleline))
                keys.Add(Regex.Replace(m.Groups[2].Value, @"\s+", " ").Trim());
        }
        Assert.Equal(keys.Order(StringComparer.Ordinal), table.Keys.Order(StringComparer.Ordinal));
        foreach (var (german, texts) in table)
        {
            Assert.Equal(languages, texts.Keys.Order());
            Assert.All(texts.Values, t => Assert.Equal(Placeholders(german), Placeholders(t)));
        }
    }

    /// <summary>Nextcloud-App: Texte aus PHP (l10n), Dateien-App (tupfer-files.js) und Beschreibung (info.xml) in allen Sprachen.</summary>
    [Fact]
    public void TexteDerNextcloudAppSindUebersetzt()
    {
        var root = Path.Combine(Repository(), "nextcloud", "tupfer");
        var languages = Loc.Languages.Select(l => l.Code).Order().ToList();

        var php = Directory.GetFiles(Path.Combine(root, "lib"), "*.php", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Path.Combine(root, "templates"), "*.php"));
        var keys = php.SelectMany(f => Regex.Matches(File.ReadAllText(f), @"->t\('([^']+)'")).Select(m => m.Groups[1].Value)
            .Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.NotEmpty(keys);
        var files = Directory.GetFiles(Path.Combine(root, "l10n"), "*.json");
        Assert.Equal(languages, files.Select(f => Path.GetFileNameWithoutExtension(f)!).Order());
        foreach (var file in files)
        {
            using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            var texts = json.RootElement.GetProperty("translations").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
            // Deutsch ist der Schlüssel; die leere Datei braucht Nextcloud, um die Sprache zu kennen
            Assert.Equal(Path.GetFileNameWithoutExtension(file) == Loc.SourceLanguage ? [] : keys, texts.Keys.Order(StringComparer.Ordinal));
            static List<string> Values(string text) => Regex.Matches(text, @"%(\d+\$)?s").Select(m => m.Value).Order().ToList();
            Assert.All(texts, t => Assert.Equal(Values(t.Key), Values(t.Value)));
        }

        var script = File.ReadAllText(Path.Combine(root, "js", "tupfer-files.js"));
        Assert.Equal(languages, Regex.Matches(script, @"^\t\t(\w\w): \{ open: '[^']+', project: '[^']+', name: '[^']+', defaultName: '[^']+' \},", RegexOptions.Multiline)
            .Select(m => m.Groups[1].Value).Order());

        var info = System.Xml.Linq.XDocument.Load(Path.Combine(root, "appinfo", "info.xml")).Root!;
        foreach (var name in new[] { "summary", "description" })
            Assert.Equal(languages, info.Elements(name).Select(e => (string?)e.Attribute("lang") ?? "en").Order());
    }

    [Fact]
    public void TextMitWertenWirdUebersetzt()
    {
        var (path, seconds) = ("a{b}.wav", 1.25);
        Assert.Equal($"Gespeichert: {path}", Loc.F($"Gespeichert: {path}"));
        Assert.Equal($"{{x}} {seconds:0.0} s, {path}", Loc.F($"{{x}} {seconds:0.0} s, " + $"{path}"));
        Loc.Apply("en");
        Assert.Equal("Saved: a{b}.wav", Loc.F($"Gespeichert: {path}"));
        Assert.Equal("Error – Print booklet: x", Loc.F($"Fehler bei {Loc.T("Broschüre drucken")}: {"x"}"));
    }

    [Fact]
    public void StiftSprichtInDerSpracheDesProjekts()
    {
        Loc.Apply("en");
        Assert.Equal("en", Loc.SpeechLanguage);
        Assert.Equal("Wo ist {0}?", Loc.In("de", "Wo ist {0}?"));
        Assert.Equal("Où est {0} ?", Loc.In("fr", "Wo ist {0}?"));
        Assert.Equal("Wo ist {0}?", Loc.In("it", "Wo ist {0}?"));
        Loc.Apply("pt"); // keine portugiesische Stimme vorhanden
        Assert.Equal("de", Loc.SpeechLanguage);
    }

    [Fact]
    public void AuswahllistenUndStimmenFolgenDemSprachwechsel()
    {
        var project = new ViewModels.ProjectViewModel(_ => { }) { Language = "de", Voice = "de_DE-kerstin-low" };
        project.Speak.Add(new ViewModels.SpeakViewModel { Name = "a", Text = "A", Voice = "de_DE-ramona-low" });
        Assert.Contains(project.VoiceOptions, v => v.Name == "Kerstin – weiblich");
        Assert.Equal("Keine", project.NoMaster.Name);
        Loc.Apply("en");
        project.RefreshTexts();
        Assert.Contains(project.VoiceOptions, v => v.Name == "Kerstin – female");
        Assert.Equal("None", project.NoMaster.Name);
        Assert.Equal("de_DE-kerstin-low", project.Voice);
        Assert.Equal("de_DE-ramona-low", project.Speak[0].Voice);
        Assert.All(ViewModels.ElementViewModel.AlignOptions, o => Assert.Equal(Loc.T(o.Key), o.Text.Value));
    }

    [Fact]
    public void UnbekannteSpracheBleibtDeutsch()
    {
        Assert.Empty(Loc.Load("xx"));
        Loc.Apply("xx");
        Assert.True(Loc.IsSupported(Loc.Current));
        Loc.Apply("de");
        Assert.Equal("de", Loc.Current);
        Assert.Equal("_Speichern", Loc.T("_Speichern"));
        Assert.Equal("Gibt es nicht", Loc.T("Gibt es nicht"));
    }

    [Fact]
    public void NeueSeiteHeisstInDerAktuellenSprache()
    {
        Assert.Equal("Seite 2", Loc.PageName(2));
        Loc.Apply("fr");
        Assert.Equal("Page 1", Loc.PageName(1));
        Assert.Equal("Nouveau projet", Loc.T("Neues Projekt"));
        Loc.Apply("nl");
        Assert.Equal("Pagina 3", Loc.PageName(3));
    }

    [Fact]
    public void GebundenerTextFolgtDemSprachwechsel()
    {
        var text = Loc.Text("_Speichern");
        var changes = new List<string?>();
        ((INotifyPropertyChanged)text).PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        Loc.Apply("fr");
        Assert.Equal("_Enregistrer", text.Value);
        Loc.Apply("en");
        Assert.Equal("_Save", text.Value);
        Loc.Apply("de");
        Assert.Equal("_Speichern", text.Value);
        Assert.Equal([nameof(LocText.Value), nameof(LocText.Value), nameof(LocText.Value)], changes);
    }

    [Fact]
    public void MarkupExtensionBindetAnDieUebersetzung()
    {
        var (before, after) = HeadlessSkia.Run(() =>
        {
            var block = new TextBlock();
            block.Bind(TextBlock.TextProperty, (BindingBase)new TrExtension("Neue Seite").ProvideValue(null!));
            var german = block.Text;
            Loc.Apply("nl");
            return (german, block.Text);
        });
        Assert.Equal("Neue Seite", before);
        Assert.Equal("Nieuwe pagina", after);
    }
}
