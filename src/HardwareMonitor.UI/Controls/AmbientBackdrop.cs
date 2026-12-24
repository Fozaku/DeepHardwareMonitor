using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace HardwareMonitor.UI.Controls;

/// <summary>
/// Original ambient backdrop: soft radial glows, a sparse dot matrix and etched circuit traces.
/// It adapts to the active light/dark palette and is purely decorative.
/// </summary>
public sealed class AmbientBackdrop : Control
{
    public AmbientBackdrop()
    {
        IsHitTestVisible = false;
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    private static Color Alpha(Color color, double alpha) =>
        Color.FromArgb((byte)Math.Clamp(alpha * 255, 0, 255), color.R, color.G, color.B);

    private static IBrush Glow(Color color, double alpha)
    {
        var brush = new RadialGradientBrush
        {
            Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.5, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.5, RelativeUnit.Relative),
        };
        brush.GradientStops.Add(new GradientStop(Alpha(color, alpha), 0));
        brush.GradientStops.Add(new GradientStop(Alpha(color, alpha * 0.45), 0.45));
        brush.GradientStops.Add(new GradientStop(Alpha(color, 0), 1));
        return brush;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width < 40 || height < 40)
        {
            return;
        }

        var light = ThemePalette.IsLight;
        var cyan = Color.Parse(light ? "#0891B2" : "#22D3EE");
        var indigo = Color.Parse(light ? "#6366F1" : "#818CF8");
        var teal = Color.Parse(light ? "#14B8A6" : "#2DD4BF");
        var line = Color.Parse(light ? "#0891B2" : "#67E8F9");

        // Soft atmospheric glows.
        // Soft atmospheric glows.
        context.DrawEllipse(
            Glow(cyan, light ? 0.32 : 0.26),
            null,
            new Point(width * 0.86, height * 0.03),
            440,
            380);
        context.DrawEllipse(
            Glow(teal, light ? 0.28 : 0.30),
            null,
            new Point(width * 0.02, height * 0.08),
            420,
            360);
        context.DrawEllipse(
            Glow(indigo, light ? 0.30 : 0.32),
            null,
            new Point(width * 0.05, height * 0.86),
            460,
            380);
        context.DrawEllipse(
            Glow(teal, light ? 0.16 : 0.12),
            null,
            new Point(width * 0.58, height * 0.66),
            360,
            280);

        // Sweeping technical rings in the top-right corner.
        var ringCenter = new Point(width - 70, 60);
        for (var i = 0; i < 4; i++)
        {
            var radius = 110 + i * 52;
            context.DrawEllipse(
                null,
                new Pen(new SolidColorBrush(Alpha(line, (light ? 0.12 : 0.09) - i * 0.02)), 1),
                ringCenter,
                radius,
                radius);
        }

        // Sparse dot matrix.
        var dotBrush = new SolidColorBrush(Alpha(line, light ? 0.22 : 0.18));
        for (var row = 0; row < 9; row++)
        {
            for (var col = 0; col < 14; col++)
            {
                if ((row + col) % 3 == 0)
                {
                    continue;
                }

                var x = width - 36 - col * 26;
                var y = 26 + row * 26;
                if (x < width * 0.52)
                {
                    continue;
                }

                context.DrawEllipse(dotBrush, null, new Point(x, y), 1.3, 1.3);
            }
        }

        // Circuit traces hugging the right side and the lower-left corner.
        var tracePen = new Pen(new SolidColorBrush(Alpha(line, light ? 0.26 : 0.22)), 1.3);
        var nodeFill = new SolidColorBrush(Alpha(line, light ? 0.55 : 0.5));
        DrawTrace(context, tracePen, nodeFill, width, height,
            new Point(width - 10, height * 0.10),
            new Point(width - 128, height * 0.10),
            new Point(width - 178, height * 0.145),
            new Point(width - 252, height * 0.145));
        DrawTrace(context, tracePen, nodeFill, width, height,
            new Point(width - 10, height * 0.17),
            new Point(width - 96, height * 0.17),
            new Point(width - 146, height * 0.215),
            new Point(width - 322, height * 0.215));
        DrawTrace(context, tracePen, nodeFill, width, height,
            new Point(width - 10, height * 0.24),
            new Point(width - 70, height * 0.24),
            new Point(width - 110, height * 0.285),
            new Point(width - 110, height * 0.37),
            new Point(width - 146, height * 0.41));
        DrawTrace(context, tracePen, nodeFill, width, height,
            new Point(14, height * 0.88),
            new Point(168, height * 0.88),
            new Point(220, height * 0.84),
            new Point(292, height * 0.84));
        DrawTrace(context, tracePen, nodeFill, width, height,
            new Point(14, height * 0.94),
            new Point(128, height * 0.94),
            new Point(182, height * 0.975),
            new Point(324, height * 0.975));
    }

    private static void DrawTrace(
        DrawingContext context,
        IPen pen,
        IBrush nodeFill,
        double width,
        double height,
        params Point[] points)
    {
        if (points.Length < 2 || points[^1].X < 0 || points[^1].Y > height + 2)
        {
            return;
        }

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(points[0], false);
            for (var i = 1; i < points.Length; i++)
            {
                ctx.LineTo(points[i]);
            }

            ctx.EndFigure(false);
        }

        context.DrawGeometry(null, pen, geometry);

        var end = points[^1];
        context.DrawEllipse(nodeFill, null, end, 3.2, 3.2);
        context.DrawEllipse(null, pen, end, 7, 7);
    }
}
