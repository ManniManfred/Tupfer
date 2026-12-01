using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Tupfer.Designer.Model;
using Tupfer.Designer.Oid;
using Tupfer.Designer.ViewModels;

namespace Tupfer.Designer.Services;

public static class ImageConverter
{
    /// <summary>
    /// Zeichnet ein Bild- oder Textelement; <paramref name="scale"/> = Pixel pro mm. <paramref name="resolve"/> ersetzt
    /// Platzhalter in Texten (siehe <see cref="PageViewModel.ResolveText"/>).
    /// </summary>
    public static void DrawElement(DrawingContext ctx, ElementViewModel e, double scale, Func<string, string>? resolve = null)
    {
        var rect = new Rect(e.X * scale, e.Y * scale, e.Width * scale, e.Height * scale);
        using (ctx.PushTransform(RotationAround(rect.Center, e.Rotation)))
        {
            if (e.Image is { } bmp)
            {
                var size = bmp.Size;
                var source = new Rect(e.CropX * size.Width, e.CropY * size.Height, e.CropWidth * size.Width, e.CropHeight * size.Height);
                // Kreis/Ellipse oder Polygon: nur innerhalb des Umrisses zeichnen
                using (e.HasCropShape ? ctx.PushGeometryClip(CropGeometry(e, scale)) : default(DrawingContext.PushedState?))
                    ctx.DrawImage(bmp, source, rect);
            }
            else if (e.IsText)
            {
                ctx.DrawText(e.CreateText(scale, resolve?.Invoke(e.Text)), rect.TopLeft);
            }
            else if (e.IsShape)
            {
                var pen = e.StrokePen(scale);
                if (e.Shape == AreaShape.Rectangle)
                    ctx.DrawRectangle(e.ColorBrush, pen, rect);
                else
                    ctx.DrawGeometry(e.ColorBrush, pen,
                        new PolylineGeometry(e.Outline().Select(p => new Point(p.X * scale, p.Y * scale)), true));
            }
        }
    }

    /// <summary>Umriss eines als Kreis/Ellipse oder Polygon zugeschnittenen Bilds (ungedreht, in Pixeln).</summary>
    public static Geometry CropGeometry(ElementViewModel e, double scale) => e.Shape == AreaShape.Ellipse
        ? new EllipseGeometry(new Rect(e.X * scale, e.Y * scale, e.Width * scale, e.Height * scale))
        : new PolylineGeometry(e.Outline().Select(p => new Point(p.X * scale, p.Y * scale)), true);

    /// <summary>Drehung um <paramref name="center"/> im Uhrzeigersinn.</summary>
    public static Matrix RotationAround(Point center, double degrees) =>
        Matrix.CreateTranslation(-center.X, -center.Y)
        * Matrix.CreateRotation(degrees * Math.PI / 180)
        * Matrix.CreateTranslation(center.X, center.Y);

    /// <summary>
    /// Rendert Bilder und Texte einer Seite (über denen ihrer Masterfolie) auf weißem Grund. null, wenn es keine gibt.
    /// </summary>
    public static RgbImage? RenderPage(PageViewModel page, int dpi = 300)
    {
        var elements = (page.Master?.Elements ?? Enumerable.Empty<ElementViewModel>()).Concat(page.Elements).ToList();
        if (elements.Count == 0)
            return null;
        double scale = dpi / 25.4;
        int w = Math.Max(1, (int)Math.Round(page.WidthMm * scale));
        int h = Math.Max(1, (int)Math.Round(page.HeightMm * scale));

        using var target = new RenderTargetBitmap(new PixelSize(w, h), new Vector(96, 96));
        using (var ctx = target.CreateDrawingContext())
        {
            var rect = new Rect(0, 0, w, h);
            ctx.FillRectangle(Brushes.White, rect);
            using (ctx.PushClip(rect))
                foreach (var e in elements)
                    DrawElement(ctx, e, scale, page.ResolveText);
        }
        return ToRgb(target);
    }

    /// <summary>
    /// Zeichnet einen Ausschnitt <paramref name="source"/> des Bilds in den Bereich <paramref name="destination"/>
    /// eines schwarzen Bilds der Größe <paramref name="totalWidth"/> × <paramref name="totalHeight"/>;
    /// liefert die RGB-Daten Zeile für Zeile.
    /// </summary>
    public static byte[] RenderRegion(IImage bitmap, Rect source, Rect destination, int totalWidth, int totalHeight)
    {
        using var target = new RenderTargetBitmap(new PixelSize(totalWidth, totalHeight), new Vector(96, 96));
        using (var ctx = target.CreateDrawingContext())
        {
            ctx.FillRectangle(Brushes.Black, new Rect(0, 0, totalWidth, totalHeight));
            ctx.DrawImage(bitmap, source, destination);
        }
        return ToRgb(target).Rgb;
    }

    static RgbImage ToRgb(RenderTargetBitmap target)
    {
        int w = target.PixelSize.Width, h = target.PixelSize.Height;
        int stride = w * 4;
        var buffer = new byte[stride * h];
        var handle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try
        {
            target.CopyPixels(new PixelRect(0, 0, w, h), handle.AddrOfPinnedObject(), buffer.Length, stride);
        }
        finally
        {
            handle.Free();
        }

        bool bgra = target.Format == null || target.Format == PixelFormat.Bgra8888;
        var rgb = new byte[w * h * 3];
        for (int i = 0, j = 0; i < buffer.Length; i += 4, j += 3)
        {
            rgb[j] = buffer[bgra ? i + 2 : i];
            rgb[j + 1] = buffer[i + 1];
            rgb[j + 2] = buffer[bgra ? i : i + 2];
        }
        return new RgbImage(w, h, rgb);
    }
}
