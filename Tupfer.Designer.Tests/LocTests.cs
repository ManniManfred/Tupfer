using System.ComponentModel;
using System.Net;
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

    static readonly Regex TrPattern = new(@"\{l:Tr '((?:[^'\\]|\\.)*)'\}");

    /// <summary>Alle Schlüssel aus den .axaml-Dateien (deutscher Text, wie ihn die Markup-Extension erhält).</summary>
    static HashSet<string> XamlKeys()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Tupfer.sln")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var keys = new HashSet<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(dir.FullName, "Tupfer.Designer", "Views"), "*.axaml"))
            foreach (Match m in TrPattern.Matches(File.ReadAllText(file)))
                keys.Add(WebUtility.HtmlDecode(Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1")));
        return keys;
    }

    public static TheoryData<string> Translations() =>
        new(Loc.Languages.Select(l => l.Code).Where(c => c != Loc.SourceLanguage));

    [Theory]
    [MemberData(nameof(Translations))]
    public void UebersetzungVollstaendigUndAktuell(string code)
    {
        var keys = XamlKeys();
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
            Assert.True(Regex.Matches(german, @"\{\d+\}|%s").Count == Regex.Matches(text, @"\{\d+\}|%s").Count, $"{code}: Platzhalter in „{german}“");
            Assert.True(german.EndsWith('…') == text.EndsWith('…'), $"{code}: „…“ in „{german}“");
        }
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
