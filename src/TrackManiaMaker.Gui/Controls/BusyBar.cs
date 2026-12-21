using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace TrackManiaMaker.Gui.Controls;

/// <summary>The game's orange loading bar. How long a track takes isn't known, so a piece of it runs back and forth.</summary>
public sealed class BusyBar : Control
{
    private static readonly IBrush Bar = new LinearGradientBrush
    {
        StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Color.Parse("#FFC766"), 0), new GradientStop(Color.Parse("#EE920F"), 0.5), new GradientStop(Color.Parse("#B96700"), 1) },
    };
    private static readonly IBrush Back = new SolidColorBrush(Color.Parse("#B0101412"));
    private static readonly IPen Frame = new Pen(new SolidColorBrush(Color.Parse("#90A9B5AB")));

    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly DispatcherTimer timer;

    public BusyBar()
    {
        timer = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => InvalidateVisual());
        timer.Stop();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsVisibleProperty)
            timer.IsEnabled = IsVisible;
    }

    public override void Render(DrawingContext context)
    {
        var all = new Rect(Bounds.Size).Deflate(0.5);
        context.DrawRectangle(Back, Frame, all, all.Height / 2, all.Height / 2);
        var inside = all.Deflate(3);
        var width = inside.Width * 0.3;
        var at = (1 - Math.Cos(clock.Elapsed.TotalSeconds * 2.2)) / 2;
        context.DrawRectangle(Bar, null, new Rect(inside.X + (inside.Width - width) * at, inside.Y, width, inside.Height), inside.Height / 2, inside.Height / 2);
    }
}
