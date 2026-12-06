using Tupfer.Designer.Gme;
using Tupfer.Designer.Model;
using Tupfer.Designer.Services;
using Tupfer.Designer.ViewModels;
using Xunit;

namespace Tupfer.Designer.Tests;

/// <summary>Beispiel „Flucht aus der Erfindervilla“: Escape-Rätselbuch mit Zahlenschloss, Tipps und Wertung.</summary>
public class ErfindervillaTests
{
    static readonly string Dir = Path.Combine(AppContext.BaseDirectory, "Programme", "erfindervilla");

    static (ProjectFile File, PenSimulator Pen) Load()
    {
        var file = ProjectStore.Load(Path.Combine(Dir, "erfindervilla.tupfer.json"));
        var pen = new PenSimulator();
        pen.Load(file);
        return (file, pen);
    }

    /// <summary>Tippt einen dreistelligen Code ein und liefert alles, was dabei gespielt wird.</summary>
    static List<string> Code(PenSimulator pen, string code) =>
        code.SelectMany(c => pen.Tap("z" + c).Media).ToList();

    [Fact]
    public void OhneTippsDurchgespieltGibtDreiSterne()
    {
        var (_, pen) = Load();
        Assert.Equal(["willkommen"], pen.Start().Media);
        Assert.Equal(["r1_intro"], pen.Tap("geschichte").Media);
        // Räume, die man noch nicht betreten hat, verraten nichts
        Assert.Equal(["noch_zu"], pen.Tap("glocke_klein").Media);
        Assert.Equal(["ruck_leer"], pen.Tap("rucksack").Media);

        Assert.Equal(["z4", "z7", "z2", "klick", "r1_offen"], Code(pen, "472"));
        Assert.Equal(["glocke_klein"], pen.Tap("glocke_klein").Media);
        Assert.Equal(["kuckuck_zu"], pen.Tap("kuckucksuhr").Media);
        Assert.Equal(["z3", "z8", "z5", "klick", "r2_offen"], Code(pen, "385"));
        Assert.Equal(["kuckuck_offen"], pen.Tap("kuckucksuhr").Media);
        Assert.Equal(["ruck_blau"], pen.Tap("rucksack").Media);
        Assert.Equal(["z6", "z3", "z4", "klick", "r3_offen"], Code(pen, "634"));
        Assert.Equal(["z7", "z3", "z5", "klick", "r4_offen"], Code(pen, "735"));
        Assert.Equal(["ruck_blau", "ruck_gruen", "ruck_gelb"], pen.Tap("rucksack").Media);
        Assert.Equal(["z4", "z9", "z2", "klick", "r5_offen", "sterne3"], Code(pen, "492"));
        Assert.Equal(["frei"], pen.Tap("z1").Media);

        // Start beginnt ein neues Spiel
        pen.Start();
        Assert.Equal(["r1_intro"], pen.Tap("geschichte").Media);
    }

    [Fact]
    public void FalscherCodeTippsUndLoeschen()
    {
        var (_, pen) = Load();
        pen.Start();
        Assert.Equal(["z1", "z2", "z3", "falsch"], Code(pen, "123"));
        // Der Code des nächsten Raums öffnet die erste Tür nicht
        Assert.Equal(["z3", "z8", "z5", "falsch"], Code(pen, "385"));
        // Löschen setzt eine angefangene Eingabe zurück
        pen.Tap("z4");
        Assert.Equal(["geloescht"], pen.Tap("loeschen").Media);
        Assert.Equal(["z4", "z7", "z2", "klick", "r1_offen"], Code(pen, "472"));

        // Raum 2: Tipp 1, Tipp 2, Lösung, danach wiederholt sich die Lösung
        Assert.Equal(["r2_tipp1"], pen.Tap("hilfe").Media);
        Assert.Equal(["r2_tipp2"], pen.Tap("hilfe").Media);
        Assert.Equal(["r2_loesung"], pen.Tap("hilfe").Media);
        Assert.Equal(["r2_loesung"], pen.Tap("hilfe").Media);
        Assert.Equal(5, pen.Registers["$tipps"]);
        Code(pen, "385");
        // Im neuen Raum fangen die Tipps wieder vorne an
        Assert.Equal(["r3_tipp1"], pen.Tap("hilfe").Media);
        Code(pen, "634");
        Code(pen, "735");
        Assert.Equal(["z4", "z9", "z2", "klick", "r5_offen", "sterne1"], Code(pen, "492"));
        Assert.Equal(2, pen.Registers["$fehler"]);
    }

    [Fact]
    public void WenigeTippsGebenZweiSterne()
    {
        var (_, pen) = Load();
        pen.Start();
        foreach (var code in new[] { "472", "385", "634", "735" })
            Code(pen, code);
        Assert.Equal(["r5_tipp1"], pen.Tap("hilfe").Media);
        Assert.Equal("sterne2", Code(pen, "492")[^1]);
    }

    [Fact]
    public void AlleFlaechenHabenSkripteUndAlleTexteGibtEs()
    {
        var (file, pen) = Load();
        var scripts = file.Scripts.Select(s => s.Name).ToHashSet();
        var texts = file.Speak.Select(s => s.Name).ToHashSet();
        Assert.Equal(6, file.Pages.Count);
        foreach (var area in file.Pages.SelectMany(p => p.Areas).Where(a => a.Target == AreaTarget.Script))
            Assert.Contains(area.Script, scripts);
        // Zahlenschloss und Knöpfe auf jeder Raumseite
        foreach (var page in file.Pages.Skip(1))
            Assert.Equal(14, page.Areas.Count(a => a.Script is "geschichte" or "hilfe" or "rucksack" or "loeschen" || a.Label.StartsWith("Ziffer")));
        pen.Start();
        foreach (var script in file.Scripts)
            Assert.All(pen.Tap(script.Name).Media, m => Assert.Contains(m, texts));
        Assert.NotEmpty(GmeBuilder.Build(file, Dir, (_, _) => Audio.Wav(new short[100])));
    }

    [Fact]
    public void SeitenSindSvgGrafiken()
    {
        var file = ProjectStore.Load(Path.Combine(Dir, "erfindervilla.tupfer.json"));
        var images = HeadlessSkia.Run(() =>
            ProjectViewModel.FromFile(file, Dir, _ => { }).Pages.Select(p => p.Elements.First().Image).ToList());
        Assert.Equal(6, images.Count);
        Assert.All(images, i => Assert.IsType<SvgImage>(i));
    }
}
