using Tupfer.Designer.Model;
using Tupfer.Designer.ViewModels;
using Xunit;

namespace Tupfer.Designer.Tests;

/// <summary>Kopieren, Ausschneiden und Einfügen von Flächen und Elementen.</summary>
public class ClipboardTests
{
    static (MainWindowViewModel Vm, PageViewModel Page, ElementViewModel Text, AreaViewModel Area) Setup()
    {
        var vm = new MainWindowViewModel { AreasOnly = false };
        var page = vm.Project.SelectedPage!;
        var text = new ElementViewModel(vm.Project, ElementKind.Text) { Text = "Hallo", X = 10, Y = 20, Width = 30, Height = 10 };
        var area = new AreaViewModel(vm.Project) { X = 50, Y = 60, Width = 20, Height = 20, Target = AreaTarget.Stop };
        page.Elements.Add(text);
        page.Areas.Add(area);
        return (vm, page, text, area);
    }

    [Fact]
    public void EinfuegenAufDerselbenSeiteVersetzt()
    {
        var (vm, page, text, area) = Setup();
        int areas = page.Areas.Count, elements = page.Elements.Count;
        page.Select([text, area]);
        Assert.False(vm.PasteCommand.CanExecute(null));
        vm.CopyCommand.Execute(null);
        vm.PasteCommand.Execute(null);
        vm.PasteCommand.Execute(null);

        Assert.Equal(areas + 2, page.Areas.Count);
        Assert.Equal(elements + 2, page.Elements.Count);
        Assert.Equal(20, page.Elements[^1].X);
        Assert.Equal("Hallo", page.Elements[^1].Text);
        Assert.Equal(60, page.Areas[^1].X);
        // Das zuletzt Eingefügte ist gewählt
        Assert.Equal(2, page.Selection.Count);
        Assert.Contains(page.Elements[^1], page.Selection);

        vm.UndoCommand.Execute(null);
        Assert.Equal(elements + 1, page.Elements.Count);
    }

    [Fact]
    public void AusschneidenUndAufAndererSeiteAnGleicherStelleEinfuegen()
    {
        var (vm, page, text, _) = Setup();
        int elements = page.Elements.Count;
        page.Select([text]);
        vm.CutCommand.Execute(null);
        Assert.Equal(elements - 1, page.Elements.Count);

        vm.AddPageCommand.Execute(null);
        var other = vm.Project.SelectedPage!;
        Assert.NotSame(page, other);
        vm.PasteCommand.Execute(null);
        var pasted = Assert.Single(other.Elements);
        Assert.Equal(10, pasted.X);
        Assert.Equal(20, pasted.Y);
    }

    [Fact]
    public void NurOidFlaechenKopiertKeineElemente()
    {
        var (vm, page, text, area) = Setup();
        int elements = page.Elements.Count;
        page.Select([text, area]);
        vm.AreasOnly = true;
        vm.CopyCommand.Execute(null);
        vm.PasteCommand.Execute(null);
        Assert.Equal(elements, page.Elements.Count);
    }
}
