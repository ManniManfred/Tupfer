using Tupfer.Designer.Model;
using Tupfer.Designer.Services;
using Tupfer.Designer.ViewModels;
using Xunit;

namespace Tupfer.Designer.Tests;

/// <summary>Masterfolien und Platzhalter wie {Seite}.</summary>
[Collection("Oberfläche")]
public class MasterTests
{
    static readonly PlaceholderValues Values = new(3, 12, "Tiere", "buch", "Mein Buch", new DateTime(2026, 12, 1));

    [Theory]
    [InlineData("Seite {Seite} von {Seiten}", "Seite 3 von 12")]
    [InlineData("{seite}/{SEITEN}", "3/12")]
    [InlineData("{Seitenname} – {Projekt} – {Kommentar}", "Tiere – buch – Mein Buch")]
    [InlineData("{Datum}, {Jahr}", "01.12.2026, 2026")]
    [InlineData("{Unbekannt} {Seite", "{Unbekannt} {Seite")]
    [InlineData("ohne", "ohne")]
    public void PlatzhalterErsetzen(string text, string expected) =>
        Assert.Equal(expected, Placeholders.Apply(text, Values));

    static (ProjectViewModel Project, PageViewModel Master) NewProject(int pages)
    {
        var project = new ProjectViewModel(_ => { });
        var master = new PageViewModel(project) { Name = "Master", IsMaster = true };
        project.Masters.Add(master);
        for (int i = 1; i <= pages; i++)
            project.Pages.Add(new PageViewModel(project) { Name = $"Seite {i}", Master = master });
        return (project, master);
    }

    [Fact]
    public void SeiteErsetztPlatzhalterMasterNicht()
    {
        var (project, master) = NewProject(3);
        Assert.Equal("2 von 3", project.Pages[1].ResolveText("{Seite} von {Seiten}"));
        Assert.Equal("{Seite} von {Seiten}", master.ResolveText("{Seite} von {Seiten}"));
    }

    [Fact]
    public void SpeichernUndLaden()
    {
        var (project, master) = NewProject(2);
        master.Elements.Add(new ElementViewModel(project, ElementKind.Text) { Text = "{Seite}", Width = 20, Height = 10 });
        master.Areas.Add(new AreaViewModel(project) { Width = 10, Height = 10, Target = AreaTarget.Stop });
        project.Pages[1].Master = null;

        var file = project.ToFile(Path.GetTempPath());
        Assert.Single(file.Masters!);
        Assert.Equal("Master", file.Pages[0].Master);
        Assert.Null(file.Pages[1].Master);

        var loaded = ProjectViewModel.FromFile(file, Path.GetTempPath(), _ => { });
        var m = Assert.Single(loaded.Masters);
        Assert.True(m.IsMaster);
        Assert.Same(m, loaded.Pages[0].Master);
        Assert.Null(loaded.Pages[1].Master);
        Assert.Single(m.Elements);
        // Die OID-Fläche der Masterfolie liegt auf der Seite, die sie verwendet
        Assert.Single(loaded.Pages[0].PrintedAreas);
        Assert.Empty(loaded.Pages[1].PrintedAreas);
    }

    [Fact]
    public void ProjektOhneMasterfolienBleibtUnveraendert()
    {
        var project = new ProjectViewModel(_ => { });
        project.Pages.Add(new PageViewModel(project) { Name = "Seite 1" });
        var json = ProjectStore.ToJson(project.ToFile(Path.GetTempPath()));
        Assert.DoesNotContain("Master", json);
    }

    [Fact]
    public void GeloeschteMasterfolieVerschwindetVonDenSeiten()
    {
        var (project, master) = NewProject(2);
        project.Masters.Remove(master);
        Assert.All(project.Pages, p => Assert.Null(p.Master));
        Assert.Single(project.MasterChoices);
    }

    [Fact]
    public void RueckgaengigStelltMasterfolieWiederHer()
    {
        var (project, master) = NewProject(1);
        var page = project.Pages[0];
        project.SelectedPage = page;
        page.Master = null;
        project.History.Undo();
        Assert.Same(master, page.Master);
    }

    [Fact]
    public void ErsteMasterfolieGiltFuerAlleSeitenNeueSeitenUebernehmenSie()
    {
        var vm = new MainWindowViewModel();
        vm.AddPageCommand.Execute(null);
        vm.AddMasterCommand.Execute(null);
        var master = Assert.Single(vm.Project.Masters);
        Assert.All(vm.Project.Pages, p => Assert.Same(master, p.Master));
        Assert.Same(master, vm.Project.SelectedPage);

        // Mit gewählter Masterfolie löscht „Seite löschen“ nichts
        int pages = vm.Project.Pages.Count;
        vm.RemovePageCommand.Execute(null);
        Assert.Equal(pages, vm.Project.Pages.Count);

        vm.AddPageCommand.Execute(null);
        Assert.Same(master, vm.Project.Pages[^1].Master);
        Assert.False(vm.Project.Pages[^1].IsMaster);
    }

    [Fact]
    public void DruckbildEnthaeltMasterfolieMitErsetztenPlatzhaltern()
    {
        var (withMaster, literal) = HeadlessSkia.Run(() =>
        {
            var (project, master) = NewProject(2);
            master.Elements.Add(new ElementViewModel(project, ElementKind.Shape) { X = 0, Y = 0, Width = 10, Height = 10, Color = "#000000" });
            master.Elements.Add(new ElementViewModel(project, ElementKind.Text) { Text = "Seite {Seite} von {Seiten}", X = 20, Y = 20, Width = 80, Height = 15 });
            var a = ImageConverter.RenderPage(project.Pages[1], 150)!;

            // Zum Vergleich: dieselben Elemente direkt auf der Seite, Text schon ausgeschrieben
            var other = new ProjectViewModel(_ => { });
            var page = new PageViewModel(other) { Name = "Seite" };
            other.Pages.Add(page);
            page.Elements.Add(new ElementViewModel(other, ElementKind.Shape) { X = 0, Y = 0, Width = 10, Height = 10, Color = "#000000" });
            page.Elements.Add(new ElementViewModel(other, ElementKind.Text) { Text = "Seite 2 von 2", X = 20, Y = 20, Width = 80, Height = 15 });
            return (a, ImageConverter.RenderPage(page, 150)!);
        });
        Assert.Equal(literal.Rgb, withMaster.Rgb);
        Assert.Equal(0, withMaster.Rgb[0]);
    }

    [Theory]
    [InlineData(PageFilter.All, "1,2,3,4")]
    [InlineData(PageFilter.Odd, "1,3")]
    [InlineData(PageFilter.Even, "2,4")]
    [InlineData(PageFilter.First, "1")]
    [InlineData(PageFilter.NotFirst, "2,3,4")]
    [InlineData(PageFilter.Last, "4")]
    public void SichtbarkeitsfilterDerMasterfolie(PageFilter filter, string expected)
    {
        var (project, master) = NewProject(4);
        master.Elements.Add(new ElementViewModel(project, ElementKind.Text) { Text = "{Seite}", PageFilter = filter });
        var shown = project.Pages.Where(p => p.MasterElements.Any()).Select(p => p.Number);
        Assert.Equal(expected, string.Join(",", shown));
    }

    [Fact]
    public void SichtbarkeitsfilterWirdGespeichert()
    {
        var (project, master) = NewProject(1);
        master.Elements.Add(new ElementViewModel(project, ElementKind.Text) { Text = "x", PageFilter = PageFilter.Even });
        master.Elements.Add(new ElementViewModel(project, ElementKind.Text) { Text = "y" });
        var file = project.ToFile(Path.GetTempPath());
        var json = ProjectStore.ToJson(file);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(json, "\"Pages\": \""));
        var loaded = ProjectViewModel.FromFile(file, Path.GetTempPath(), _ => { });
        Assert.Equal(PageFilter.Even, loaded.Masters[0].Elements[0].PageFilter);
        Assert.Equal(PageFilter.All, loaded.Masters[0].Elements[1].PageFilter);
        Assert.EndsWith("(gerade)", loaded.Masters[0].Elements[0].Caption);
    }
}

