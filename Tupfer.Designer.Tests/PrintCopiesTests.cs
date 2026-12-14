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
    public void LpMitSeitenauswahl()
    {
        var args = StorageFileDialogs.LpArguments("Drucker", DuplexMode.LongEdge, [0, 1, 2, 4], "/tmp/a.pdf");
        Assert.Equal(["-d", "Drucker", "-o", "print-scaling=none", "-o", "sides=two-sided-long-edge",
            "-P", "1-3,5", "/tmp/a.pdf"], args);
    }

    [Fact]
    public void LpOhneKopienanzahl()
    {
        // Exemplare sind getrennte Aufträge (mit -n landeten Kopien einer Seite beidseitig auf einem Blatt)
        var args = StorageFileDialogs.LpArguments("Drucker", DuplexMode.Simplex, null, "/tmp/a.pdf");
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

/// <summary>Schwarzweiß drucken: Bilder in Graustufen, lp mit print-color-mode=monochrome.</summary>
public class PrintMonochromeTests
{
    [Fact]
    public void BildWirdInGraustufenUmgewandelt()
    {
        var image = new RgbImage(3, 1, [0, 255, 255, 255, 255, 255, 255, 0, 0]);
        var gray = DirectPrinting.ToGray(image);
        Assert.Equal(3, gray.Width);
        Assert.Equal(1, gray.Height);
        // Cyan wird hellgrau (0,587·255 + 0,114·255 = 179), Weiß bleibt weiß, Rot wird 76
        Assert.Equal(new byte[] { 179, 179, 179, 255, 255, 255, 76, 76, 76 }, gray.Rgb);
    }

    [Fact]
    public void SeitenBehaltenCodesTexteUndRahmen()
    {
        var page = new PdfPageSpec { WidthMm = 100, HeightMm = 50, Background = new RgbImage(1, 1, [0, 128, 255]) };
        page.Areas.Add(new OidArea(1, 2, 3, 4, 2666));
        page.Texts.Add(new PdfText(1, 1, 10, "Hallo"));
        page.Frames.Add((1, 1, 2, 2));
        var gray = DirectPrinting.ToGray([page, new PdfPageSpec()]);
        Assert.Equal(2, gray.Count);
        Assert.Equal(100, gray[0].WidthMm);
        Assert.Equal(50, gray[0].HeightMm);
        Assert.Equal(page.Areas, gray[0].Areas);
        Assert.Equal(page.Texts, gray[0].Texts);
        Assert.Equal(page.Frames, gray[0].Frames);
        var px = gray[0].Background!.Rgb;
        Assert.True(px[0] == px[1] && px[1] == px[2]);
        Assert.Null(gray[1].Background);
        // Das Original bleibt farbig
        Assert.Equal(new byte[] { 0, 128, 255 }, page.Background!.Rgb);
    }

    [Fact]
    public void LpDrucktSchwarzweiss()
    {
        var args = StorageFileDialogs.LpArguments("Drucker", DuplexMode.Simplex, null, "/tmp/a.pdf", monochrome: true);
        Assert.Equal(["-d", "Drucker", "-o", "print-scaling=none", "-o", "sides=one-sided",
            "-o", "print-color-mode=monochrome", "/tmp/a.pdf"], args);
        Assert.DoesNotContain("print-color-mode=monochrome",
            StorageFileDialogs.LpArguments("Drucker", DuplexMode.Simplex, null, "/tmp/a.pdf"));
    }
}
