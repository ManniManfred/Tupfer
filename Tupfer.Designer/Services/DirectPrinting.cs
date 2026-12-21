using Tupfer.Designer.Oid;

namespace Tupfer.Designer.Services;

/// <summary>
/// Drucker, der Seiten selbst in Druckerpixeln zeichnet, ohne PDF-Programm dazwischen. PDF-Programme wie der
/// Acrobat Reader verändern die feinen OID-Punkte beim Drucken teils so, dass der Stift sie nicht mehr erkennt,
/// selbst mit „Tatsächliche Größe“.
/// </summary>
public interface IDirectPrinter
{
    IReadOnlyList<string> Printers();

    string? DefaultPrinter();

    /// <summary>
    /// Druckt die Seiten in Originalgröße; liefert eine Meldung, wie gedruckt wurde. <paramref name="duplex"/> sagt,
    /// ob ein- oder beidseitig; <paramref name="booklet"/> = Bögen einer Broschüre (siehe <see cref="Booklet"/>);
    /// <paramref name="copies"/> = Anzahl der Exemplare (sortiert, Exemplar für Exemplar); <paramref name="monochrome"/> =
    /// schwarzweiß (Bilder in Graustufen, der Drucker nimmt nur Schwarz).
    /// </summary>
    string Print(IReadOnlyList<PdfPageSpec> pages, int dpi, int pixelSize, string printer, DuplexMode duplex = DuplexMode.Simplex,
        bool booklet = false, int copies = 1, bool monochrome = false);
}

/// <summary>Ein- oder beidseitiger Druck und an welcher Kante das Blatt gewendet wird.</summary>
public enum DuplexMode
{
    Simplex,
    LongEdge,
    ShortEdge,
}

public static class DuplexModes
{
    public static readonly IReadOnlyList<DuplexMode> All = [DuplexMode.Simplex, DuplexMode.LongEdge, DuplexMode.ShortEdge];

    public static string Label(DuplexMode mode) => mode switch
    {
        DuplexMode.LongEdge => Loc.T("Beidseitig, an der langen Kante wenden"),
        DuplexMode.ShortEdge => Loc.T("Beidseitig, an der kurzen Kante wenden"),
        _ => Loc.T("Einseitig"),
    };

    /// <summary>Wert für CUPS (<c>lp -o sides=…</c>).</summary>
    public static string CupsSides(DuplexMode mode) => mode switch
    {
        DuplexMode.LongEdge => "two-sided-long-edge",
        DuplexMode.ShortEdge => "two-sided-short-edge",
        _ => "one-sided",
    };
}

public static class DirectPrinting
{
    /// <summary>Höchstzahl der Exemplare im Druckdialog.</summary>
    public const int MaxCopies = 99;

    /// <summary>
    /// Seitenfolge für mehrere Exemplare, wenn der Drucker selbst keine Kopien macht: alle Seiten Exemplar für Exemplar
    /// (sortiert). Beidseitig mit ungerader Seitenzahl kommt nach jedem Exemplar außer dem letzten eine leere Seite,
    /// damit das nächste Exemplar auf einem neuen Blatt beginnt.
    /// </summary>
    public static List<PdfPageSpec> RepeatCopies(IReadOnlyList<PdfPageSpec> pages, int copies, bool duplex)
    {
        var result = new List<PdfPageSpec>();
        copies = Math.Max(1, copies);
        for (var c = 0; c < copies; c++)
        {
            result.AddRange(pages);
            if (duplex && pages.Count % 2 == 1 && c < copies - 1)
                result.Add(new PdfPageSpec { WidthMm = pages[^1].WidthMm, HeightMm = pages[^1].HeightMm });
        }
        return result;
    }

    /// <summary>Wandelt ein Bild in Graustufen um (Helligkeit nach ITU-R BT.601, weiterhin 3 Bytes je Pixel).</summary>
    public static RgbImage ToGray(RgbImage image)
    {
        var gray = new byte[image.Rgb.Length];
        for (var i = 0; i + 2 < image.Rgb.Length; i += 3)
        {
            var y = (byte)Math.Clamp((int)Math.Round(0.299 * image.Rgb[i] + 0.587 * image.Rgb[i + 1] + 0.114 * image.Rgb[i + 2]), 0, 255);
            gray[i] = gray[i + 1] = gray[i + 2] = y;
        }
        return new RgbImage(image.Width, image.Height, gray);
    }

    /// <summary>Dieselben Seiten mit Hintergrund in Graustufen (Codes, Texte und Rahmen bleiben).</summary>
    public static List<PdfPageSpec> ToGray(IReadOnlyList<PdfPageSpec> pages) => pages.Select(p =>
    {
        var gray = new PdfPageSpec { WidthMm = p.WidthMm, HeightMm = p.HeightMm, Background = p.Background is { } bg ? ToGray(bg) : null };
        gray.Areas.AddRange(p.Areas);
        gray.Texts.AddRange(p.Texts);
        gray.Frames.AddRange(p.Frames);
        return gray;
    }).ToList();

    /// <summary>Hinweis für die Meldung nach dem Drucken, z. B. „3 Exemplare.“; leer bei einem.</summary>
    public static string CopiesNote(int copies) => copies > 1 ? Loc.F($" {copies} Exemplare.") : "";

    /// <summary>Wird am Desktop unter Windows gesetzt (siehe Program.cs); sonst null.</summary>
    public static IDirectPrinter? Printer { get; set; }
}
