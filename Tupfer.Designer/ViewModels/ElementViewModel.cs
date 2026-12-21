using Tupfer.Designer.Services;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tupfer.Designer.Model;

namespace Tupfer.Designer.ViewModels;

public record AlignOption(TextAlign Value, string Key)
{
    public string Name => Loc.T(Key);

    /// <summary>Zum Binden: folgt einem Sprachwechsel.</summary>
    public LocText Text => Loc.Text(Key);
}

public record PageFilterOption(PageFilter Value, string Key, string ShortKey)
{
    public string Name => Loc.T(Key);

    /// <summary>Zum Binden: folgt einem Sprachwechsel.</summary>
    public LocText Text => Loc.Text(Key);

    /// <summary>Kurzform für die Elementliste.</summary>
    public string Short => ShortKey.Length > 0 ? Loc.T(ShortKey) : "";
}

public record ColorPreset(string Value, IBrush Brush);

/// <summary>Ein Bild, Text oder eine Farbfläche auf einer Seite. Maße in mm, gedreht wird um die Mitte des Rahmens.</summary>
public partial class ElementViewModel : ObservableObject, IPolygonShape
{
    public static IReadOnlyList<PageFilterOption> PageFilterOptions { get; } =
    [
        new(PageFilter.All, Loc.N("Auf allen Seiten"), ""),
        new(PageFilter.Odd, Loc.N("Nur auf ungeraden Seiten (1, 3, 5 …)"), Loc.N("ungerade")),
        new(PageFilter.Even, Loc.N("Nur auf geraden Seiten (2, 4, 6 …)"), Loc.N("gerade")),
        new(PageFilter.First, Loc.N("Nur auf der ersten Seite"), Loc.N("erste Seite")),
        new(PageFilter.NotFirst, Loc.N("Nicht auf der ersten Seite"), Loc.N("ab Seite 2")),
        new(PageFilter.Last, Loc.N("Nur auf der letzten Seite"), Loc.N("letzte Seite")),
        new(PageFilter.Expression, Loc.N("Eigene Bedingung …"), Loc.N("Bedingung")),
    ];

    /// <summary>Auf welchen Seiten das Element erscheint (nur auf Masterfolien wirksam).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption), nameof(PageFilterOption), nameof(HasPageExpression), nameof(PageExpressionError))]
    PageFilter _pageFilter;

    /// <summary>Bedingung bei <see cref="PageFilter.Expression"/>, z. B. „seite % 2 == 0 und seite &gt; 1“.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption), nameof(PageExpressionError))]
    string _pageExpression = "";

    public bool HasPageExpression => PageFilter == PageFilter.Expression;

    /// <summary>Fehler in der Bedingung (dann erscheint das Element auf allen Seiten); leer, wenn sie stimmt.</summary>
    public string PageExpressionError => !HasPageExpression || Services.PageExpression.Parse(PageExpression, out var error) != null
        ? ""
        : error + Loc.T(" Bis das stimmt, erscheint das Element auf allen Seiten.");

    public PageFilterOption PageFilterOption
    {
        get => PageFilterOptions.First(o => o.Value == PageFilter);
        set
        {
            if (value != null)
                PageFilter = value.Value;
        }
    }

    /// <summary>Erscheint das Element (einer Masterfolie) auf Seite <paramref name="page"/> von <paramref name="count"/>?</summary>
    public static bool ShowsOn(PageFilter filter, int page, int count, string? expression = null) => filter switch
    {
        PageFilter.Expression => Services.PageExpression.Evaluate(expression, page, count),
        PageFilter.Odd => page % 2 == 1,
        PageFilter.Even => page % 2 == 0,
        PageFilter.First => page == 1,
        PageFilter.NotFirst => page != 1,
        PageFilter.Last => page == count,
        _ => true,
    };

    public bool ShowsOn(int page, int count) => ShowsOn(PageFilter, page, count, PageExpression);

    public static IReadOnlyList<AlignOption> AlignOptions { get; } = new[]
    {
        new AlignOption(TextAlign.Left, Loc.N("Links")),
        new AlignOption(TextAlign.Center, Loc.N("Mitte")),
        new AlignOption(TextAlign.Right, Loc.N("Rechts")),
    };

    /// <summary>Farben zur schnellen Auswahl für Texte und Farbflächen.</summary>
    public static IReadOnlyList<ColorPreset> ColorPresets { get; } = new[]
        {
            "#000000", "#FFFFFF", "#D32F2F", "#F57C00", "#FBC02D", "#388E3C", "#1976D2", "#7B1FA2",
        }
        .Select(c => new ColorPreset(c, new SolidColorBrush(Avalonia.Media.Color.Parse(c))))
        .ToList();

    static IReadOnlyList<string>? _fontNames;

    /// <summary>Auf dem System installierte Schriftarten.</summary>
    public static IReadOnlyList<string> FontNames => _fontNames ??= LoadFontNames();

    static IReadOnlyList<string> LoadFontNames()
    {
        try
        {
            return FontManager.Current.SystemFonts.Select(f => f.Name).Distinct().Order().ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>Schriftart für neue Texte.</summary>
    public static string DefaultFont => FontNames.Contains("Arial") ? "Arial" : "";

    /// <summary>Farbe der zuletzt geänderten Farbfläche; neue Farbflächen übernehmen sie.</summary>
    public static string LastShapeColor { get; private set; } = "#FBC02D";

    /// <summary>Rand der zuletzt geänderten Farbfläche; neue Farbflächen übernehmen ihn.</summary>
    public static double LastStrokeWidth { get; private set; }
    public static string LastStrokeColor { get; private set; } = "#000000";

    /// <summary>Neue Farbfläche (noch ohne Lage und Größe).</summary>
    public static ElementViewModel NewShape(ProjectViewModel project, AreaShape shape) =>
        new(project, ElementKind.Shape)
        {
            Color = LastShapeColor, Shape = shape, StrokeWidth = LastStrokeWidth, StrokeColor = LastStrokeColor,
        };

    partial void OnColorChanged(string value)
    {
        if (IsShape && Avalonia.Media.Color.TryParse(value, out _))
            LastShapeColor = value;
    }

    /// <summary>Breite des Rands (mm), 0 = kein Rand.</summary>
    [ObservableProperty] double _strokeWidth;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StrokeBrush))]
    string _strokeColor = "#000000";

    public IBrush StrokeBrush => Avalonia.Media.Color.TryParse(StrokeColor, out var c) ? new SolidColorBrush(c) : Brushes.Black;

    partial void OnStrokeWidthChanged(double value)
    {
        if (value < 0)
            StrokeWidth = 0;
        else if (IsShape)
            LastStrokeWidth = value;
    }

    partial void OnStrokeColorChanged(string value)
    {
        if (IsShape && Avalonia.Media.Color.TryParse(value, out _))
            LastStrokeColor = value;
    }

    /// <summary>Stift für den Rand bei <paramref name="scale"/> Pixeln pro mm, null = kein Rand.</summary>
    public IPen? StrokePen(double scale) => IsShape && StrokeWidth > 0
        ? new Pen(StrokeBrush, StrokeWidth * scale, lineJoin: Shape == AreaShape.Rectangle ? PenLineJoin.Miter : PenLineJoin.Round)
        : null;

    public ElementViewModel(ProjectViewModel project, ElementKind kind)
    {
        Project = project;
        Kind = kind;
    }

    public ProjectViewModel Project { get; }
    public ElementKind Kind { get; }
    public bool IsImage => Kind == ElementKind.Image;
    public bool IsText => Kind == ElementKind.Text;
    public bool IsShape => Kind == ElementKind.Shape;

    /// <summary>Hat eine einstellbare Farbe (Text oder Farbfläche).</summary>
    public bool HasColor => IsText || IsShape;

    [ObservableProperty] double _x;
    [ObservableProperty] double _y;
    [ObservableProperty] double _width;
    [ObservableProperty] double _height;
    [ObservableProperty] double _rotation;

    /// <summary>Absoluter Pfad des Bilds.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Image), nameof(Caption), nameof(FileName))]
    string _imagePath = "";

    public string FileName => Path.GetFileName(ImagePath);

    [ObservableProperty] double _cropX;
    [ObservableProperty] double _cropY;
    [ObservableProperty] double _cropWidth = 1;
    [ObservableProperty] double _cropHeight = 1;

    /// <summary>Kennung des Fotos in Immich, wenn das Bild von dort stammt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDetectPersons))]
    string? _immichAsset;

    /// <summary>„Personen erkennen“ geht: lokal (wo verfügbar) oder mit den Gesichtern aus Immich.</summary>
    public bool CanDetectPersons => IsImage && (MainWindowViewModel.CanDetectPersons || ImmichAsset != null);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption))]
    string _text = "";

    [ObservableProperty] double _fontSize = 24;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FontChoice))]
    string _fontFamily = "";

    /// <summary>Für die Auswahlliste: null wird ignoriert (Schriftart nicht in der Liste).</summary>
    public string? FontChoice
    {
        get => FontFamily;
        set
        {
            if (value != null)
                FontFamily = value;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ColorBrush))]
    string _color = "#000000";

    /// <summary>Form der Farbfläche bzw. des Bildzuschnitts (eingepasst in den Rahmen).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption), nameof(IsPolygon), nameof(HasCropShape), nameof(ShapeOption))]
    AreaShape _shape;

    /// <summary>Eckpunkte eines Polygons relativ zu X/Y im ungedrehten Rahmen (wird immer als Ganzes ersetzt).</summary>
    [ObservableProperty] IReadOnlyList<AreaPoint> _points = [];

    public bool IsPolygon => (IsShape || IsImage) && Shape == AreaShape.Polygon;

    /// <summary>Bild, das als Kreis/Ellipse oder Polygon zugeschnitten ist (Umriss statt Rahmen).</summary>
    public bool HasCropShape => IsImage && Shape != AreaShape.Rectangle;

    public ShapeOption ShapeOption
    {
        get => AreaViewModel.ShapeOptions.First(o => o.Value == Shape);
        set
        {
            if (value != null)
                ChangeShape(value.Value);
        }
    }

    /// <summary>Wechselt die Form im selben Rahmen; ein neues Polygon beginnt als Rechteck.</summary>
    public void ChangeShape(AreaShape shape)
    {
        if (shape == Shape)
            return;
        Points = shape == AreaShape.Polygon ? [new(0, 0), new(Width, 0), new(Width, Height), new(0, Height)] : [];
        Shape = shape;
    }

    bool _settingFrame;

    // Neue Breite/Höhe (Eingabe oder Anfasser) skaliert die Polygonpunkte mit
    partial void OnWidthChanged(double oldValue, double newValue)
    {
        if (!_settingFrame && IsPolygon && oldValue > 0 && newValue > 0)
            Points = Points.Select(p => p with { X = p.X * newValue / oldValue }).ToList();
    }

    partial void OnHeightChanged(double oldValue, double newValue)
    {
        if (!_settingFrame && IsPolygon && oldValue > 0 && newValue > 0)
            Points = Points.Select(p => p with { Y = p.Y * newValue / oldValue }).ToList();
    }

    /// <summary>Polygonpunkte in Seitenkoordinaten (mit Drehung).</summary>
    public IEnumerable<AreaPoint> PagePoints
    {
        get
        {
            var e = ToEntry(null);
            return Points.Select(p =>
            {
                var q = ToPage(e, new Point(p.X, p.Y));
                return p with { X = q.X, Y = q.Y };
            }).ToList();
        }
    }

    /// <summary>
    /// Setzt das Polygon aus Punkten in Seitenkoordinaten. Der Rahmen wird (bei gleicher Drehung)
    /// an den Umriss einschließlich der Bögen angepasst, die Punkte bleiben auf der Seite stehen.
    /// Bei einem Bild bleibt das Bild selbst stehen: der Ausschnitt wandert mit, die Ecken bleiben
    /// innerhalb des Bilds.
    /// </summary>
    public void SetPolygon(IReadOnlyList<AreaPoint> pagePoints)
    {
        var e = ToEntry(null);
        // Ganzes Bild im ungedrehten Rahmen (bei Farbflächen unbegrenzt)
        double fw = IsImage ? Width / CropWidth : 0, fh = IsImage ? Height / CropHeight : 0;
        double minX = IsImage ? -CropX * fw : double.NegativeInfinity, maxX = IsImage ? (1 - CropX) * fw : double.PositiveInfinity;
        double minY = IsImage ? -CropY * fh : double.NegativeInfinity, maxY = IsImage ? (1 - CropY) * fh : double.PositiveInfinity;
        var local = pagePoints.Select(p =>
        {
            var q = ToLocal(e, new Point(p.X, p.Y));
            return p with { X = Math.Clamp(q.X, minX, maxX), Y = Math.Clamp(q.Y, minY, maxY) };
        }).ToList();
        var (bx, by, bw, bh) = AreaGeometry.Bounds(AreaGeometry.Outline(AreaShape.Polygon, 0, 0, 0, 0, local));
        if (IsImage)
        {
            // Bögen dürfen nicht über das Bild hinausragen: Rahmen auf das Bild begrenzen
            double r = Math.Min(bx + bw, maxX), b = Math.Min(by + bh, maxY);
            bx = Math.Max(bx, minX);
            by = Math.Max(by, minY);
            bw = Math.Max(r - bx, 0.1);
            bh = Math.Max(b - by, 0.1);
        }
        var center = ToPage(e, new Point(bx + bw / 2, by + bh / 2));
        _settingFrame = true;
        try
        {
            Shape = AreaShape.Polygon;
            Width = Math.Round(bw, 2);
            Height = Math.Round(bh, 2);
            X = Math.Round(center.X - Width / 2, 2);
            Y = Math.Round(center.Y - Height / 2, 2);
            if (IsImage)
            {
                CropX = Math.Clamp(CropX + bx / fw, 0, 1);
                CropY = Math.Clamp(CropY + by / fh, 0, 1);
                CropWidth = Width / fw;
                CropHeight = Height / fh;
            }
            Points = local.Select(p => p with { X = Math.Round(p.X - bx, 3), Y = Math.Round(p.Y - by, 3) }).ToList();
        }
        finally
        {
            _settingFrame = false;
        }
    }

    /// <summary>Umriss der Farbfläche bzw. des Bildzuschnitts im ungedrehten Rahmen, in Seitenkoordinaten (mm).</summary>
    public List<(double X, double Y)> Outline() => AreaGeometry.Outline(Shape, X, Y, Width, Height, Points);

    [ObservableProperty] bool _bold;
    [ObservableProperty] bool _italic;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AlignOption))]
    TextAlign _align;

    public IImage? Image => IsImage ? Project.LoadImage(ImagePath) : null;

    public IBrush ColorBrush => Avalonia.Media.Color.TryParse(Color, out var c) ? new SolidColorBrush(c) : Brushes.Black;

    /// <summary>Nach einem Sprachwechsel: zusammengesetzte Texte neu lesen.</summary>
    public void RefreshTexts()
    {
        OnPropertyChanged(nameof(Caption));
        OnPropertyChanged(nameof(PageExpressionError));
    }

    public string Caption => Kind switch
    {
        ElementKind.Image => Loc.F($"Bild: {Path.GetFileName(ImagePath)}"),
        ElementKind.Shape => Loc.F($"Farbfläche: {ShapeOption.Name}"),
        _ => Loc.F($"Text: {Text.Split('\n')[0].Trim()}"),
    } + PageFilter switch
    {
        PageFilter.All => "",
        PageFilter.Expression => string.IsNullOrWhiteSpace(PageExpression) ? Loc.T(" (Bedingung)") : $" ({PageExpression.Trim()})",
        _ => $" ({PageFilterOption.Short})",
    };

    public AlignOption AlignOption
    {
        get => AlignOptions.First(o => o.Value == Align);
        set
        {
            if (value != null)
                Align = value.Value;
        }
    }

    public Point Center => new(X + Width / 2, Y + Height / 2);

    /// <summary>Gewählt (für die Ebenen-Liste); gehört nicht zum Projekt.</summary>
    [ObservableProperty] bool _isSelected;

    /// <summary>Umschließendes Rechteck auf der Seite (mm), auch bei gedrehten Elementen.</summary>
    public Rect Bounds()
    {
        var e = ToEntry(null);
        var corners = new[] { new Point(0, 0), new Point(Width, 0), new Point(0, Height), new Point(Width, Height) }
            .Select(p => ToPage(e, p)).ToList();
        double left = corners.Min(p => p.X), top = corners.Min(p => p.Y);
        return new Rect(left, top, corners.Max(p => p.X) - left, corners.Max(p => p.Y) - top);
    }

    partial void OnRotationChanged(double value)
    {
        // Auf -180 … 180 Grad halten
        var normalized = value - 360 * Math.Round(value / 360);
        if (normalized != value)
            Rotation = normalized;
    }

    /// <summary>Rechnet einen Punkt der Seite (mm) in den ungedrehten Rahmen um (0,0 = linke obere Ecke).</summary>
    public static Point ToLocal(ElementEntry e, Point page)
    {
        double a = -e.Rotation * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
        double dx = page.X - (e.X + e.Width / 2), dy = page.Y - (e.Y + e.Height / 2);
        return new Point(dx * cos - dy * sin + e.Width / 2, dx * sin + dy * cos + e.Height / 2);
    }

    /// <summary>Gegenstück zu <see cref="ToLocal"/>.</summary>
    public static Point ToPage(ElementEntry e, Point local)
    {
        double a = e.Rotation * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
        double dx = local.X - e.Width / 2, dy = local.Y - e.Height / 2;
        return new Point(dx * cos - dy * sin + e.X + e.Width / 2, dx * sin + dy * cos + e.Y + e.Height / 2);
    }

    public bool Contains(Point page, double toleranceMm = 0)
    {
        var p = ToLocal(ToEntry(null), page);
        if ((IsShape || IsImage) && Shape != AreaShape.Rectangle)
            return AreaGeometry.Contains(AreaGeometry.Outline(Shape, 0, 0, Width, Height, Points), p.X, p.Y);
        return p.X >= -toleranceMm && p.Y >= -toleranceMm && p.X <= Width + toleranceMm && p.Y <= Height + toleranceMm;
    }

    /// <summary>Erzeugt den Text zum Zeichnen; <paramref name="scale"/> = Pixel pro mm, <paramref name="text"/> ersetzt <see cref="Text"/> (Platzhalter).</summary>
    public FormattedText CreateText(double scale, string? text = null)
    {
        var family = string.IsNullOrWhiteSpace(FontFamily) ? Avalonia.Media.FontFamily.Default : new FontFamily(FontFamily);
        var typeface = new Typeface(family, Italic ? FontStyle.Italic : FontStyle.Normal, Bold ? FontWeight.Bold : FontWeight.Normal);
        return new FormattedText(text ?? Text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface,
            Math.Max(0.1, FontSize * 25.4 / 72 * scale), ColorBrush)
        {
            MaxTextWidth = Math.Max(1, Width * scale),
            TextAlignment = Align switch
            {
                TextAlign.Center => TextAlignment.Center,
                TextAlign.Right => TextAlignment.Right,
                _ => TextAlignment.Left,
            },
        };
    }

    [RelayCommand]
    void SetColor(string color) => Color = color;

    [RelayCommand]
    void SetStrokeColor(string color) => StrokeColor = color;

    /// <summary>Durchsichtige Füllung: nur der Rand bleibt sichtbar.</summary>
    [RelayCommand]
    void ClearFill() => Project.History.Change(() =>
    {
        Color = "#00FFFFFF";
        if (StrokeWidth <= 0)
            StrokeWidth = 0.5;
    });

    [RelayCommand]
    void Rotate(string degrees) => Rotation = Math.Round(Rotation + double.Parse(degrees, CultureInfo.InvariantCulture), 1);

    /// <summary>Zeigt wieder das ganze Bild (als Rechteck) im gleichen Maßstab, die Mitte bleibt erhalten.</summary>
    [RelayCommand]
    void ResetCrop()
    {
        if (!IsImage || (CropX == 0 && CropY == 0 && CropWidth == 1 && CropHeight == 1 && Shape == AreaShape.Rectangle))
            return;
        var start = ToEntry(null);
        double w = Width / CropWidth, h = Height / CropHeight;
        // Mitte des ganzen Bilds im ungedrehten Rahmen
        var center = ToPage(start, new Point(w * (0.5 - CropX), h * (0.5 - CropY)));
        Project.History.Change(() =>
        {
            Shape = AreaShape.Rectangle;
            Points = [];
            CropX = CropY = 0;
            CropWidth = CropHeight = 1;
            Width = Math.Round(w, 1);
            Height = Math.Round(h, 1);
            X = Math.Round(center.X - Width / 2, 1);
            Y = Math.Round(center.Y - Height / 2, 1);
        });
    }

    /// <param name="baseDir">Pfade relativ hierzu speichern, null = absolut lassen.</param>
    public ElementEntry ToEntry(string? baseDir) => new()
    {
        Kind = Kind, X = X, Y = Y, Width = Width, Height = Height, Rotation = Rotation, Pages = PageFilter,
        PageExpression = PageFilter == PageFilter.Expression ? PageExpression : null,
        ImagePath = baseDir == null || string.IsNullOrEmpty(ImagePath) ? ImagePath : Path.GetRelativePath(baseDir, ImagePath),
        CropX = CropX, CropY = CropY, CropWidth = CropWidth, CropHeight = CropHeight, ImmichAsset = ImmichAsset,
        Text = Text, FontSize = FontSize, FontFamily = FontFamily, Color = Color, Bold = Bold, Italic = Italic, Align = Align,
        Shape = Shape, Points = IsPolygon ? Points.ToList() : null, StrokeWidth = StrokeWidth, StrokeColor = StrokeColor,
    };

    public static ElementViewModel FromEntry(ProjectViewModel project, ElementEntry e, string? baseDir) => new(project, e.Kind)
    {
        X = e.X, Y = e.Y, Width = e.Width, Height = e.Height, Rotation = e.Rotation, PageFilter = e.Pages,
        PageExpression = e.PageExpression ?? "",
        ImagePath = baseDir == null || string.IsNullOrEmpty(e.ImagePath) ? e.ImagePath : Path.GetFullPath(e.ImagePath, baseDir),
        CropX = e.CropX, CropY = e.CropY, CropWidth = e.CropWidth, CropHeight = e.CropHeight, ImmichAsset = e.ImmichAsset,
        Text = e.Text, FontSize = e.FontSize, FontFamily = e.FontFamily, Color = e.Color, Bold = e.Bold, Italic = e.Italic, Align = e.Align,
        // Projekte aus 1.18 kennen nur „Ellipse“
        Shape = e.Ellipse && e.Shape == AreaShape.Rectangle ? AreaShape.Ellipse : e.Shape,
        Points = e.Points ?? [],
        StrokeWidth = e.StrokeWidth, StrokeColor = e.StrokeColor,
    };
}
