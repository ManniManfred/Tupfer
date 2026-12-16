using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Tupfer.Designer.Services;

namespace Tupfer.Designer.Views;

/// <summary>
/// Zeigt eine Aufnahme als Wellenform (in der eingestellten Lautstärke). Anfang und Ende des Ausschnitts
/// (Anteile 0–1) lassen sich mit der Maus bzw. dem Finger ziehen: an den Kanten oder außerhalb des Ausschnitts
/// bewegt sich die nächste Kante; Ziehen innerhalb markiert eine Stelle (zum Herausschneiden). Was außerhalb
/// liegt oder herausgeschnitten ist, ist blass, übersteuerte Stellen sind rot; beim Anhören zeigt eine
/// orange Linie die Stelle, die gerade erklingt.
/// </summary>
public class WaveformView : Control
{
    public static readonly StyledProperty<float[]?> SamplesProperty =
        AvaloniaProperty.Register<WaveformView, float[]?>(nameof(Samples));

    public static readonly StyledProperty<double> StartProperty =
        AvaloniaProperty.Register<WaveformView, double>(nameof(Start), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> EndProperty =
        AvaloniaProperty.Register<WaveformView, double>(nameof(End), 1, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> GainProperty =
        AvaloniaProperty.Register<WaveformView, double>(nameof(Gain), 1);

    /// <summary>Herausgeschnittene Stellen (blass dargestellt).</summary>
    public static readonly StyledProperty<IReadOnlyList<TimeRange>?> CutsProperty =
        AvaloniaProperty.Register<WaveformView, IReadOnlyList<TimeRange>?>(nameof(Cuts));

    /// <summary>Markierte Stelle (Anteile); negativ = keine.</summary>
    public static readonly StyledProperty<double> MarkStartProperty =
        AvaloniaProperty.Register<WaveformView, double>(nameof(MarkStart), -1, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<double> MarkEndProperty =
        AvaloniaProperty.Register<WaveformView, double>(nameof(MarkEnd), -1, defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Stelle der laufenden Wiedergabe (Anteil); negativ = keine.</summary>
    public static readonly StyledProperty<double> PositionProperty =
        AvaloniaProperty.Register<WaveformView, double>(nameof(Position), -1);

    static WaveformView()
    {
        AffectsRender<WaveformView>(SamplesProperty, StartProperty, EndProperty, GainProperty, PositionProperty,
            CutsProperty, MarkStartProperty, MarkEndProperty);
    }

    public WaveformView()
    {
        Cursor = new Cursor(StandardCursorType.SizeWestEast);
        ClipToBounds = true;
        // Farben kommen aus dem Theme (App.axaml): bei Hell/Dunkel-Wechsel neu zeichnen
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    public float[]? Samples { get => GetValue(SamplesProperty); set => SetValue(SamplesProperty, value); }
    public double Start { get => GetValue(StartProperty); set => SetValue(StartProperty, value); }
    public double End { get => GetValue(EndProperty); set => SetValue(EndProperty, value); }
    public double Gain { get => GetValue(GainProperty); set => SetValue(GainProperty, value); }
    public double Position { get => GetValue(PositionProperty); set => SetValue(PositionProperty, value); }
    public IReadOnlyList<TimeRange>? Cuts { get => GetValue(CutsProperty); set => SetValue(CutsProperty, value); }
    public double MarkStart { get => GetValue(MarkStartProperty); set => SetValue(MarkStartProperty, value); }
    public double MarkEnd { get => GetValue(MarkEndProperty); set => SetValue(MarkEndProperty, value); }

    /// <summary>So nah (Pixel) muss man an einer Kante ansetzen, um sie zu ziehen statt zu markieren.</summary>
    const double EdgeGrip = 14;

    /// <summary>Lautester Wert je Bildspalte, für die aktuelle Breite berechnet.</summary>
    float[]? _columns;
    float[]? _columnsOf;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SamplesProperty || change.Property == BoundsProperty)
            _columns = null;
    }

    float[] Columns(int width)
    {
        if (_columns is { } c && c.Length == width && _columnsOf == Samples)
            return c;
        var samples = Samples ?? [];
        c = new float[width];
        for (int x = 0; x < width; x++)
        {
            int from = (int)((long)samples.Length * x / width), to = (int)((long)samples.Length * (x + 1) / width);
            float peak = 0;
            for (int i = from; i < to; i++)
                peak = Math.Max(peak, Math.Abs(samples[i]));
            c[x] = peak;
        }
        _columnsOf = Samples;
        return _columns = c;
    }

    /// <summary>Farbe aus den Theme-Ressourcen (App.axaml, Hell bzw. Dunkel).</summary>
    IBrush Brush(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) && value is IBrush brush ? brush : Brushes.Gray;

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        IBrush background = Brush("WaveformBackground"), selected = Brush("WaveformSelected"),
            outside = Brush("WaveformOutside"), clipped = Brush("WaveformClipped"), handle = Brush("WaveformEdge"),
            playheadBrush = Brush("WaveformPlayhead"), markBrush = Brush("WaveformMark");
        IPen axis = new Pen(Brush("WaveformAxis"), 1), edge = new Pen(handle, 2), playhead = new Pen(playheadBrush, 2);
        context.FillRectangle(background, bounds);
        int width = (int)bounds.Width;
        if (width <= 0 || Samples is not { Length: > 0 })
            return;
        double mid = bounds.Height / 2, half = mid - 4;
        context.DrawLine(axis, new Point(0, mid), new Point(bounds.Width, mid));
        var columns = Columns(width);
        double start = Start * width, end = End * width;
        var cuts = Cuts ?? [];
        if (MarkStart >= 0 && MarkEnd > MarkStart)
            context.FillRectangle(markBrush, new Rect(MarkStart * width, 0, Math.Max(1, (MarkEnd - MarkStart) * width), bounds.Height));
        for (int x = 0; x < width; x++)
        {
            double value = columns[x] * Gain;
            double center = (x + 0.5) / width;
            bool inside = x + 0.5 >= start && x + 0.5 <= end && !cuts.Any(c => c.Contains(center));
            var brush = !inside ? outside : value > 1.001 ? clipped : selected;
            double h = Math.Max(0.5, Math.Min(value, 1) * half);
            context.FillRectangle(brush, new Rect(x, mid - h, 1, 2 * h));
        }
        foreach (var x in new[] { start, end })
        {
            context.DrawLine(edge, new Point(x, 0), new Point(x, bounds.Height));
            context.FillRectangle(handle, new Rect(x - 5, 0, 10, 10));
            context.FillRectangle(handle, new Rect(x - 5, bounds.Height - 10, 10, 10));
        }
        if (Position >= 0)
        {
            double x = Position * width;
            context.DrawLine(playhead, new Point(x, 0), new Point(x, bounds.Height));
            var arrow = new StreamGeometry();
            using (var g = arrow.Open())
            {
                g.BeginFigure(new Point(x - 6, 0), true);
                g.LineTo(new Point(x + 6, 0));
                g.LineTo(new Point(x, 8));
                g.EndFigure(true);
            }
            context.DrawGeometry(playheadBrush, null, arrow);
        }
    }

    enum Drag { None, Start, End, Mark }

    Drag _drag;

    /// <summary>Wo das Markieren begonnen hat (Anteil).</summary>
    double _markAnchor;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Bounds.Width <= 0)
            return;
        double px = e.GetPosition(this).X, x = px / Bounds.Width;
        double toStart = Math.Abs(px - Start * Bounds.Width), toEnd = Math.Abs(px - End * Bounds.Width);
        if (x < Start || x > End || Math.Min(toStart, toEnd) <= EdgeGrip)
        {
            _drag = x > End || (x >= Start && toEnd < toStart) ? Drag.End : Drag.Start;
            Move(x);
        }
        else
        {
            // Innerhalb des Ausschnitts: neue Markierung (ein Klick ohne Ziehen hebt sie auf)
            _drag = Drag.Mark;
            _markAnchor = x;
            MarkStart = MarkEnd = -1;
        }
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_drag != Drag.None && Bounds.Width > 0)
            Move(e.GetPosition(this).X / Bounds.Width);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _drag = Drag.None;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _drag = Drag.None;
    }

    void Move(double x)
    {
        x = Math.Clamp(x, 0, 1);
        switch (_drag)
        {
            case Drag.End:
                End = x;
                break;
            case Drag.Start:
                Start = x;
                break;
            case Drag.Mark:
                // Erst ab ein paar Pixeln gilt es als Markierung, sonst war es nur ein Klick
                x = Math.Clamp(x, Start, End);
                if (Math.Abs(x - _markAnchor) * Bounds.Width < 3)
                {
                    MarkStart = MarkEnd = -1;
                    break;
                }
                // Erst das Ende setzen bzw. den Anfang, damit nie Anfang > Ende gilt
                double from = Math.Min(x, _markAnchor), to = Math.Max(x, _markAnchor);
                MarkEnd = -1;
                MarkStart = from;
                MarkEnd = to;
                break;
        }
    }
}
