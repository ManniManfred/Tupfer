using System.Text.Json.Serialization;

namespace Tupfer.Designer.Model;

/// <summary>Speicherformat eines Designer-Projekts (projekt.json in *.tupfer, früher *.tupfer.json).</summary>
public class ProjectFile
{
    public int Version { get; set; } = 1;
    public uint ProductId { get; set; } = 900;
    public string Comment { get; set; } = "";
    public string Language { get; set; } = "de";

    /// <summary>Stimme der natürlichen Sprachausgabe (siehe Gme.Voices); null = Standard der Sprache.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Voice { get; set; }
    public string GmeLang { get; set; } = "";
    public string Init { get; set; } = "";
    public string Welcome { get; set; } = "";
    public string MediaPath { get; set; } = "";
    public string ExtraYaml { get; set; } = "";

    public int? Replay { get; set; }
    public int? Stop { get; set; }

    public string TttoolPath { get; set; } = "tttool";

    /// <summary>GME mit dem externen tttool statt mit dem eingebauten Builder erstellen.</summary>
    public bool UseTttool { get; set; }

    /// <summary>Bei neuen Mikrofonaufnahmen das Hintergrundrauschen unterdrücken.</summary>
    public bool DenoiseRecordings { get; set; } = true;
    public int Dpi { get; set; } = 1200;
    public int PixelSize { get; set; } = 2;

    /// <summary>Bilder im PDF als CMYK ohne Schwarzanteil schreiben, Schwarz nur für die Codes.</summary>
    public bool CmykWithoutBlack { get; set; }

    public List<ScriptEntry> Scripts { get; set; } = new();
    public List<SpeakEntry> Speak { get; set; } = new();
    public List<PageEntry> Pages { get; set; } = new();

    /// <summary>Masterfolien: Inhalt, der auf allen Seiten erscheint, die sie verwenden (<see cref="PageEntry.Master"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PageEntry>? Masters { get; set; }
}

public class ScriptEntry
{
    public string Name { get; set; } = "";
    public int? Code { get; set; }
    public List<string> Lines { get; set; } = new();
}

public class SpeakEntry
{
    public string Name { get; set; } = "";
    public string Text { get; set; } = "";

    /// <summary>Eigene Stimme für diesen Text; null = Stimme des Projekts.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Voice { get; set; }

    /// <summary>Eigene Aufnahme (Audiodatei relativ zum Projekt); wird statt der Sprachausgabe verwendet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Recording { get; set; }
}

public class PageEntry
{
    public string Name { get; set; } = "";
    public double WidthMm { get; set; } = 210;
    public double HeightMm { get; set; } = 297;

    /// <summary>Name der Masterfolie, deren Inhalt unter der Seite liegt; null = keine.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Master { get; set; }

    /// <summary>Nur noch zum Laden alter Projekte: wird beim Öffnen in ein Bildelement umgewandelt.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? BackgroundImage { get; set; }

    /// <summary>Bilder und Texte in Zeichenreihenfolge (das letzte liegt oben).</summary>
    public List<ElementEntry> Elements { get; set; } = new();
    public List<AreaEntry> Areas { get; set; } = new();
}

public enum ElementKind
{
    Image,
    Text,

    /// <summary>Farbige Fläche (Rechteck oder Ellipse) in <see cref="ElementEntry.Color"/>.</summary>
    Shape,
}

/// <summary>Auf welchen Seiten ein Element einer Masterfolie erscheint.</summary>
public enum PageFilter
{
    All,
    Odd,
    Even,
    First,
    NotFirst,
    Last,

    /// <summary>Eigene Bedingung in <see cref="ElementEntry.PageExpression"/> (siehe Services.PageExpression).</summary>
    Expression,
}

public enum TextAlign
{
    Left,
    Center,
    Right,
}

/// <summary>
/// Ein Bild oder Text auf der Seite. X/Y/Width/Height (mm) beschreiben den ungedrehten Rahmen,
/// gedreht wird um dessen Mitte.
/// </summary>
public class ElementEntry
{
    public ElementKind Kind { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }

    /// <summary>Drehung im Uhrzeigersinn in Grad.</summary>
    public double Rotation { get; set; }

    /// <summary>Nur auf einer Masterfolie: auf welchen Seiten das Element erscheint (z. B. nur ungerade).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public PageFilter Pages { get; set; }

    /// <summary>Bedingung bei <see cref="PageFilter.Expression"/>, z. B. „seite % 2 == 0 und seite &gt; 1“.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PageExpression { get; set; }

    // Bild
    public string ImagePath { get; set; } = "";

    /// <summary>Sichtbarer Ausschnitt des Bilds als Anteil (0–1) von Breite und Höhe; seine Form steht in <see cref="Shape"/>/<see cref="Points"/>.</summary>
    public double CropX { get; set; }
    public double CropY { get; set; }
    public double CropWidth { get; set; } = 1;
    public double CropHeight { get; set; } = 1;

    /// <summary>Kennung des Fotos in Immich, wenn das Bild von dort stammt (für die Gesichter bei „Personen erkennen“).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ImmichAsset { get; set; }

    // Text
    public string Text { get; set; } = "";
    public double FontSize { get; set; } = 24;
    public string FontFamily { get; set; } = "";
    public string Color { get; set; } = "#000000";
    public bool Bold { get; set; }
    public bool Italic { get; set; }
    public TextAlign Align { get; set; }

    // Farbfläche (Farbe wie beim Text) bzw. Form des Bildzuschnitts; Form und Polygonpunkte (relativ zu X/Y, ungedreht) wie bei OID-Flächen
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public AreaShape Shape { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(AreaPointListConverter))]
    public List<AreaPoint>? Points { get; set; }

    /// <summary>Breite des Rands der Farbfläche (mm), 0 = kein Rand.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double StrokeWidth { get; set; }

    public string StrokeColor { get; set; } = "#000000";

    /// <summary>Nur zum Lesen von Projekten aus Version 1.18: Ellipse statt Rechteck.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Ellipse { get; set; }
}

public enum AreaTarget
{
    Script,
    Product,
    Replay,
    Stop,
}

public enum AreaShape
{
    Rectangle,
    Ellipse,
    Polygon,
}

/// <summary>
/// Eckpunkt eines Polygons in mm, relativ zur oberen linken Ecke der Fläche.
/// <paramref name="Bulge"/> beschreibt die Kante zum nächsten Punkt: 0 = gerade, sonst ein Kreisbogen
/// mit Bulge = tan(Bogenwinkel / 4) = 2 · Stichhöhe / Sehnenlänge (wie in DXF). Positiv wölbt
/// sich der Bogen nach links (in Laufrichtung, y nach unten), negativ nach rechts.
/// Gespeichert als <c>[x,y]</c> bzw. <c>[x,y,bulge]</c> (siehe <see cref="AreaPointConverter"/>).
/// </summary>
[JsonConverter(typeof(AreaPointConverter))]
public record AreaPoint(double X, double Y, double Bulge = 0);

/// <summary>
/// Eine OID-Fläche. X/Y/Width/Height (mm) sind der umschließende Rahmen; bei einer Ellipse
/// ist sie in diesen Rahmen eingepasst, ein Polygon wird durch <see cref="Points"/> beschrieben.
/// </summary>
public class AreaEntry
{
    public string Label { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public AreaShape Shape { get; set; }

    /// <summary>Nur bei <see cref="AreaShape.Polygon"/>: die Eckpunkte (mindestens drei).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonConverter(typeof(AreaPointListConverter))]
    public List<AreaPoint>? Points { get; set; }

    public AreaTarget Target { get; set; }
    public string Script { get; set; } = "";
}
