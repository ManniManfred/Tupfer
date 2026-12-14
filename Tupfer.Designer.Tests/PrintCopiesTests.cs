using Tupfer.Designer.Oid;
using Tupfer.Designer.Services;
using Tupfer.Designer.Views;
using Xunit;

namespace Tupfer.Designer.Tests;

/// <summary>Mehrere Exemplare drucken: Seitenfolge, wenn der Drucker keine Kopien kann, und Aufruf von lp.</summary>
public class PrintCopiesTests
{
    static List<PdfPageSpec> Pages(int count) =>
        Enumerable.Range(0, count).Select(_ => new PdfPageSpec { WidthMm = 210, HeightMm = 297 }).ToList();

    [Fact]
    public void EinExemplarLaesstDieSeitenUnveraendert()
    {
        var pages = Pages(3);
        Assert.Equal(pages, DirectPrinting.RepeatCopies(pages, 1, duplex: false));
        Assert.Equal(pages, DirectPrinting.RepeatCopies(pages, 0, duplex: true));
    }

    [Fact]
    public void ExemplareWerdenSortiertWiederholt()
    {
        var pages = Pages(3);
        var result = DirectPrinting.RepeatCopies(pages, 2, duplex: false);
        Assert.Equal([pages[0], pages[1], pages[2], pages[0], pages[1], pages[2]], result);
    }

    [Fact]
    public void BeidseitigMitUngeraderSeitenzahlBeginntJedesExemplarAufNeuemBlatt()
    {
        var pages = Pages(3);
        var result = DirectPrinting.RepeatCopies(pages, 3, duplex: true);
        // 3 Seiten + Leerseite, 3 Seiten + Leerseite, 3 Seiten (nach dem letzten keine)
        Assert.Equal(11, result.Count);
        Assert.Equal(pages, result.Take(3));
        Assert.Equal(pages, result.Skip(4).Take(3));
        Assert.Equal(pages, result.Skip(8));
        foreach (var blank in new[] { result[3], result[7] })
        {
            Assert.DoesNotContain(blank, pages);
            Assert.Null(blank.Background);
            Assert.Empty(blank.Areas);
            Assert.Empty(blank.Texts);
            Assert.Equal(210, blank.WidthMm);
            Assert.Equal(297, blank.HeightMm);
        }
    }

    [Fact]
    public void BeidseitigMitGeraderSeitenzahlOhneLeerseite()
    {
        var pages = Pages(4);
        Assert.Equal(8, DirectPrinting.RepeatCopies(pages, 2, duplex: true).Count);
    }

    [Fact]
    public void LpBekommtExemplareSortiert()
    {
        var args = StorageFileDialogs.LpArguments("Drucker", DuplexMode.LongEdge, [0, 1, 2, 4], 3, "/tmp/a.pdf");
        Assert.Equal(["-d", "Drucker", "-o", "print-scaling=none", "-o", "sides=two-sided-long-edge",
            "-P", "1-3,5", "-n", "3", "-o", "collate=true", "/tmp/a.pdf"], args);
    }

    [Fact]
    public void LpOhneExemplareBeiEinemExemplar()
    {
        var args = StorageFileDialogs.LpArguments("Drucker", DuplexMode.Simplex, null, 1, "/tmp/a.pdf");
        Assert.Equal(["-d", "Drucker", "-o", "print-scaling=none", "-o", "sides=one-sided", "/tmp/a.pdf"], args);
        Assert.DoesNotContain("-n", args);
    }

    [Fact]
    public void MeldungNenntExemplare()
    {
        Assert.Equal("", DirectPrinting.CopiesNote(1));
        Assert.Equal(" 3 Exemplare.", DirectPrinting.CopiesNote(3));
    }
}
