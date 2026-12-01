using Tupfer.Designer.Model;
using Tupfer.Designer.Services;
using Tupfer.Designer.ViewModels;
using Xunit;

namespace Tupfer.Designer.Tests;

/// <summary>Eigene Bedingungen für Elemente der Masterfolie.</summary>
public class PageExpressionTests
{
    static string Pages(string expression, int count = 8) =>
        string.Join(",", Enumerable.Range(1, count).Where(p => PageExpression.Parse(expression, out _)!.Matches(p, count)));

    [Theory]
    [InlineData("seite % 2 == 0", "2,4,6,8")]
    [InlineData("seite % 2 = 1 und seite > 1", "3,5,7")]
    [InlineData("seite % 4 == 1", "1,5")]
    [InlineData("seite >= 3 && seite <= seiten - 2", "3,4,5,6")]
    [InlineData("nicht (seite == 1 oder seite == seiten)", "2,3,4,5,6,7")]
    [InlineData("!(seite <> 3)", "3")]
    [InlineData("(seite - 2) % 3 == 0", "2,5,8")]
    [InlineData("SEITE * 2 > seiten", "5,6,7,8")]
    [InlineData("seite / 3 == 1", "3,4,5")]
    [InlineData("-seite + 2 >= 0", "1,2")]
    [InlineData("wahr", "1,2,3,4,5,6,7,8")]
    [InlineData("falsch || seite == 8", "8")]
    public void Auswerten(string expression, string expected) => Assert.Equal(expected, Pages(expression));

    [Theory]
    [InlineData("")]
    [InlineData("seite ==")]
    [InlineData("(seite == 1")]
    [InlineData("zeile == 1")]
    [InlineData("seite # 2")]
    [InlineData("seite 2")]
    public void FehlerWerdenGemeldet(string expression)
    {
        Assert.Null(PageExpression.Parse(expression, out var error));
        Assert.NotEqual("", error);
    }

    [Fact]
    public void UngueltigOderTeilenDurchNullGiltAlsWahr()
    {
        Assert.True(PageExpression.Evaluate("seite ==", 2, 5));
        Assert.True(PageExpression.Evaluate("seite % 0 == 1", 2, 5));
    }

    [Fact]
    public void ElementMitBedingungSpeichernUndAnzeigen()
    {
        var project = new ProjectViewModel(_ => { });
        var master = new PageViewModel(project) { Name = "Master", IsMaster = true };
        project.Masters.Add(master);
        for (int i = 1; i <= 4; i++)
            project.Pages.Add(new PageViewModel(project) { Name = $"Seite {i}", Master = master });
        var e = new ElementViewModel(project, ElementKind.Text) { Text = "{Seite}", PageFilter = PageFilter.Expression, PageExpression = "seite > 2" };
        master.Elements.Add(e);

        Assert.Equal([3, 4], project.Pages.Where(p => p.MasterElements.Any()).Select(p => p.Number));
        Assert.Equal("", e.PageExpressionError);
        Assert.EndsWith("(seite > 2)", e.Caption);

        var loaded = ProjectViewModel.FromFile(project.ToFile(Path.GetTempPath()), Path.GetTempPath(), _ => { });
        Assert.Equal("seite > 2", loaded.Masters[0].Elements[0].PageExpression);
        Assert.Equal(PageFilter.Expression, loaded.Masters[0].Elements[0].PageFilter);

        e.PageExpression = "seite >";
        Assert.NotEqual("", e.PageExpressionError);
        Assert.Equal(4, project.Pages.Count(p => p.MasterElements.Any()));
    }
}
