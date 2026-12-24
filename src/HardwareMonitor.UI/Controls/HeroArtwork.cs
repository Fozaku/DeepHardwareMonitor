using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace HardwareMonitor.UI.Controls;

/// <summary>
/// Original vector illustration of a processor die, memory bars and signal traces.
/// Drawn at runtime so it stays crisp and matches both light and dark themes.
/// </summary>
public sealed class HeroArtwork : Control
{
    public HeroArtwork()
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
            GradientOrigin = new RelativePoint(0.5, 0.48, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.5, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.5, RelativeUnit.Relative),
        };
        brush.GradientStops.Add(new GradientStop(Alpha(color, alpha), 0));
        brush.GradientStops.Add(new GradientStop(Alpha(color, alpha * 0.4), 0.55));
        brush.GradientStops.Add(new GradientStop(Alpha(color, 0), 1));
        return brush;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (Bounds.Width < 60 || Bounds.Height < 40)
        {
            return;
        }

        var light = ThemePalette.IsLight;
        var accent = Color.Parse(light ? "#0891B2" : "#22D3EE");
        var accentBright = Color.Parse(light ? "#0EA5E9" : "#67E8F9");
        var violet = Color.Parse(light ? "#6366F1" : "#818CF8");
        var surface = Color.Parse(light ? "#FFFFFF" : "#0D1A2B");
        var ink = Color.Parse(light ? "#123A55" : "#D7F4FF");

        var scale = Math.Min(Bounds.Width / 320.0, Bounds.Height / 176.0);
        var offsetX = (Bounds.Width - 320 * scale) / 2;
        var offsetY = (Bounds.Height - 176 * scale) / 2;

        Point P(double x, double y) => new(offsetX + x * scale, offsetY + y * scale);
        double S(double v) => v * scale;

        // Halo behind the chip.
        var center = P(198, 88);
        context.DrawEllipse(Glow(accent, light ? 0.28 : 0.34), null, center, S(142), S(88));
        context.DrawEllipse(Glow(violet, light ? 0.16 : 0.18), null, P(150, 120), S(96), S(58));

        // Orbital rings.
        context.DrawEllipse(null, new Pen(new SolidColorBrush(Alpha(accent, 0.26)), S(1.2)), center, S(106), S(70));
        context.DrawEllipse(null, new Pen(new SolidColorBrush(Alpha(accent, 0.12)), S(1)), center, S(130), S(86));

        // Signal traces with terminal nodes.
        var tracePen = new Pen(new SolidColorBrush(Alpha(accent, 0.5)), S(1.6));
        var nodeFill = new SolidColorBrush(Alpha(accentBright, 0.85));
        (double X, double Y)[] endpoints =
        [
            (54, 38), (38, 66), (52, 136), (52, 154), (116, 16), (296, 48), (304, 118), (286, 160),
        ];
        Point[][] traces =
        [
            [P(168, 64), P(126, 64), P(104, 42), P(54, 38)],
            [P(158, 88), P(112, 88), P(88, 66), P(38, 66)],
            [P(170, 112), P(124, 112), P(102, 134), P(52, 136)],
            [P(186, 46), P(186, 28), P(160, 16), P(116, 16)],
            [P(252, 70), P(274, 70), P(296, 48)],
            [P(254, 104), P(278, 104), P(290, 116), P(304, 118)],
            [P(204, 132), P(204, 148), P(230, 160), P(286, 160)],
            [P(170, 118), P(136, 118), P(114, 146), P(52, 154)],
        ];

        foreach (var trace in traces)
        {
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(trace[0], false);
                for (var i = 1; i < trace.Length; i++)
                {
                    ctx.LineTo(trace[i]);
                }

                ctx.EndFigure(false);
            }

            context.DrawGeometry(null, tracePen, geometry);
            var end = trace[^1];
            context.DrawEllipse(nodeFill, null, end, S(3.2), S(3.2));
            context.DrawEllipse(null, new Pen(new SolidColorBrush(Alpha(accent, 0.45)), S(1)), end, S(6.4), S(6.4));
        }

        // Memory sticks on the left.
        DrawMemoryBar(context, P(28, 76), S(78), S(20), S(6), surface, accent, light);
        DrawMemoryBar(context, P(38, 104), S(68), S(20), S(6), surface, accent, light);

        // Chip pins.
        var pinPen = new Pen(new SolidColorBrush(Alpha(accent, 0.78)), S(2.2));
        for (var i = 0; i < 5; i++)
        {
            var x = 170 + i * 14;
            context.DrawLine(pinPen, P(x, 40), P(x, 48));
            context.DrawLine(pinPen, P(x, 128), P(x, 136));
            var y = 60 + i * 14;
            context.DrawLine(pinPen, P(146, y), P(156, y));
            context.DrawLine(pinPen, P(240, y), P(250, y));
        }

        // Processor package.
        var packageRect = new Rect(P(156, 46), new Size(S(84), S(84)));
        context.DrawRectangle(
            new SolidColorBrush(surface, 0.94),
            new Pen(new SolidColorBrush(Alpha(accent, 0.9)), S(1.8)),
            packageRect,
            S(15),
            S(15));

        // Subtle package highlight line.
        context.DrawRectangle(
            null,
            new Pen(new SolidColorBrush(Alpha(accentBright, 0.28)), S(1)),
            new Rect(P(162, 52), new Size(S(72), S(72))),
            S(11),
            S(11));

        // Die gradient.
        var dieBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
        };
        dieBrush.GradientStops.Add(new GradientStop(Alpha(accentBright, 0.96), 0));
        dieBrush.GradientStops.Add(new GradientStop(Alpha(violet, 0.9), 1));

        var dieRect = new Rect(P(171, 61), new Size(S(54), S(54)));
        context.DrawRectangle(Glow(accent, light ? 0.26 : 0.42), null, new Rect(P(158, 48), new Size(S(80), S(80))), S(16), S(16));
        context.DrawRectangle(dieBrush, null, dieRect, S(9), S(9));

        // Core detail traces on the die.
        var dieLine = new Pen(new SolidColorBrush(Alpha(ink, 0.72)), S(1.4));
        context.DrawRectangle(null, new Pen(new SolidColorBrush(Alpha(ink, 0.55)), S(1.3)), new Rect(P(181, 71), new Size(S(34), S(34))), S(5), S(5));
        context.DrawLine(dieLine, P(188, 71), P(188, 105));
        context.DrawLine(dieLine, P(208, 71), P(208, 105));
        context.DrawLine(dieLine, P(181, 82), P(215, 82));
        context.DrawLine(dieLine, P(181, 94), P(215, 94));
        context.DrawEllipse(new SolidColorBrush(Alpha(ink, 0.9)), null, P(198, 88), S(4), S(4));

        // Corner register marks.
        var markPen = new Pen(new SolidColorBrush(Alpha(accent, 0.75)), S(1.6));
        context.DrawLine(markPen, P(148, 40), P(142, 40));
        context.DrawLine(markPen, P(148, 40), P(148, 46));
        context.DrawLine(markPen, P(248, 40), P(254, 40));
        context.DrawLine(markPen, P(248, 40), P(248, 46));
        context.DrawLine(markPen, P(148, 136), P(142, 136));
        context.DrawLine(markPen, P(148, 136), P(148, 130));
        context.DrawLine(markPen, P(248, 136), P(254, 136));
        context.DrawLine(markPen, P(248, 136), P(248, 130));

        // Live-style waveform at the lower left.
        Point[] wave =
        [
            P(24, 150), P(46, 150), P(54, 142), P(62, 158), P(72, 146), P(84, 150), P(96, 150),
        ];
        var waveGeometry = new StreamGeometry();
        using (var ctx = waveGeometry.Open())
        {
            ctx.BeginFigure(wave[0], false);
            for (var i = 1; i < wave.Length; i++)
            {
                ctx.LineTo(wave[i]);
            }

            ctx.EndFigure(false);
        }

        context.DrawGeometry(null, new Pen(new SolidColorBrush(Alpha(accentBright, 0.8)), S(1.8)), waveGeometry);

        // Sparse sparkles.
        var sparkle = new SolidColorBrush(Alpha(accentBright, 0.75));
        context.DrawEllipse(sparkle, null, P(282, 82), S(2.4), S(2.4));
        context.DrawEllipse(new SolidColorBrush(Alpha(violet, 0.8)), null, P(112, 56), S(2), S(2));
        context.DrawEllipse(new SolidColorBrush(Alpha(accent, 0.7)), null, P(238, 20), S(1.8), S(1.8));
    }

    private static void DrawMemoryBar(
        DrawingContext context,
        Point topLeft,
        double width,
        double height,
        double radius,
        Color surface,
        Color accent,
        bool light)
    {
        var rect = new Rect(topLeft.X, topLeft.Y, width, height);
        context.DrawRectangle(
            new SolidColorBrush(surface, 0.86),
            new Pen(new SolidColorBrush(Alpha(accent, 0.42)), 1.2),
            rect,
            radius,
            radius);

        var cellBrush = new SolidColorBrush(Alpha(accent, light ? 0.34 : 0.45));
        var cellSize = height * 0.42;
        for (var i = 0; i < 4; i++)
        {
            var x = topLeft.X + 9 + i * (cellSize + 6);
            context.DrawRectangle(
                cellBrush,
                null,
                new Rect(x, topLeft.Y + height * 0.29, cellSize, cellSize),
                2,
                2);
        }
    }
}
