using Tupfer.Designer.ViewModels;
using Xunit;

namespace Tupfer.Designer.Tests;

/// <summary>Mehrere Seiten wählen und gemeinsam ändern.</summary>
public class PageSelectionTests
{
    static ProjectViewModel NewProject(int pages)
    {
        var project = new ProjectViewModel(_ => { });
        for (int i = 1; i <= pages; i++)
            project.Pages.Add(new PageViewModel(project) { Name = $"Seite {i}" });
        project.Masters.Add(new PageViewModel(project) { Name = "Master", IsMaster = true });
        return project;
    }

    [Fact]
    public void MasterfolieUndGroesseFuerAlleGewaehlten()
    {
        var project = NewProject(3);
        project.SetSelectedPages([project.Pages[2], project.Pages[0]]);
        Assert.True(project.IsMultiPageSelection);
        Assert.Equal([project.Pages[0], project.Pages[2]], project.SelectedPages);
        Assert.Same(project.NoMaster, project.BulkMasterChoice);

        project.BulkMasterChoice = project.Masters[0];
        project.BulkWidthMm = "148";
        Assert.Same(project.Masters[0], project.Pages[0].Master);
        Assert.Same(project.Masters[0], project.Pages[2].Master);
        Assert.Null(project.Pages[1].Master);
        Assert.Equal(148, project.Pages[2].WidthMm);
        Assert.Equal(210, project.Pages[1].WidthMm);
    }

    [Fact]
    public void VerschiedeneWerteBleibenLeer()
    {
        var project = NewProject(2);
        project.Pages[1].WidthMm = 100;
        project.Pages[1].Master = project.Masters[0];
        project.SetSelectedPages(project.Pages);
        Assert.Equal("", project.BulkWidthMm);
        Assert.Null(project.BulkMasterChoice);

        // Ungültige Eingaben ändern nichts
        project.BulkHeightMm = "abc";
        project.BulkHeightMm = "0";
        Assert.All(project.Pages, p => Assert.Equal(297, p.HeightMm));
    }

    [Fact]
    public void GeloeschteSeitenVerlassenDieAuswahl()
    {
        var project = NewProject(3);
        project.SetSelectedPages(project.Pages);
        project.Pages.RemoveAt(0);
        Assert.Equal(2, project.SelectedPages.Count);
    }
}
