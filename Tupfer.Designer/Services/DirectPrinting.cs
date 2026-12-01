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
    /// ob ein- oder beidseitig; <paramref name="booklet"/> = Bögen einer Broschüre (siehe <see cref="Booklet"/>).
    /// </summary>
    string Print(IReadOnlyList<PdfPageSpec> pages, int dpi, int pixelSize, string printer, DuplexMode duplex = DuplexMode.Simplex,
        bool booklet = false);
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
        DuplexMode.LongEdge => "Beidseitig, an der langen Kante wenden",
        DuplexMode.ShortEdge => "Beidseitig, an der kurzen Kante wenden",
        _ => "Einseitig",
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
    /// <summary>Wird am Desktop unter Windows gesetzt (siehe Program.cs); sonst null.</summary>
    public static IDirectPrinter? Printer { get; set; }
}
