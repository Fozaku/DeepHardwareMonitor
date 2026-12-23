using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace HardwareMonitor.UI.Controls;

public sealed class MeterBar : Control
{
    private static readonly IBrush DefaultBarBrush = new SolidColorBrush(Color.Parse("#22D3EE"));
    private static readonly IBrush DefaultTrackBrush = new SolidColorBrush(Color.Parse("#243044"));

    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<MeterBar, double>(nameof(Value));

    public static readonly StyledProperty<IBrush?> BarBrushProperty =
        AvaloniaProperty.Register<MeterBar, IBrush?>(nameof(BarBrush));

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<MeterBar, IBrush?>(nameof(TrackBrush));

    static MeterBar()
    {
        AffectsRender<MeterBar>(ValueProperty, BarBrushProperty, TrackBrushProperty);
    }

    public double Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public IBrush? BarBrush
    {
        get => GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    public IBrush? TrackBrush
    {
        get => GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) => new(0, 5);

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var bounds = new Rect(Bounds.Size);
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var radius = Math.Min(bounds.Height / 2, bounds.Width / 2);
        var track = new RoundedRect(bounds, radius);
        var trackBrush = TrackBrush ?? DefaultTrackBrush;
        context.DrawRectangle(trackBrush, null, track);

        var percent = double.IsNaN(Value) ? 0 : Math.Clamp(Value, 0, 100);
        if (percent <= 0)
        {
            return;
        }

        var width = bounds.Width * percent / 100.0;
        var fillRadius = Math.Min(radius, width / 2);
        var fill = new Rect(0, 0, width, bounds.Height);
        var fillBrush = BarBrush ?? DefaultBarBrush;
        context.DrawRectangle(fillBrush, null, new RoundedRect(fill, fillRadius));
    }
}
