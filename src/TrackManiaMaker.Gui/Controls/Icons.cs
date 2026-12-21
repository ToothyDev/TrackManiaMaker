using Avalonia;
using Avalonia.Media;

namespace TrackManiaMaker.Gui.Controls;

/// <summary>The menu's little shiny icons, drawn in a 48 × 48 box: gold for tracks, green for playing, cyan for settings, red for the way out.</summary>
public static class Icons
{
    private static readonly string[] Gold = ["FFE9A0", "F2B632", "A8690A"], Green = ["B6FF9E", "39D12F", "0F7412"],
        Cyan = ["C9FBFF", "35C9DB", "0B6B7C"], Red = ["FFB3B3", "F0444C", "9B0F19"], Gray = ["8D9691", "4C5450", "2A302D"];

    public static IImage NewTrack { get; } = Draw(Slab(24, 21, 22, 10, Gold), Road(24, 21, 22));
    public static IImage Tracks { get; } = Draw(Slab(24, 35, 19, 6, Gold), Slab(24, 26, 19, 6, Gold), Slab(24, 17, 19, 6, Gold), Road(24, 17, 19));
    public static IImage OpenFile { get; } = Draw(
        Shape("M5 12 L18 9 L21 13 L38 10 L38 34 L5 39 Z", [Gold[1], Gold[2], Gold[2]]), Shape("M12 15 L36 11 L36 28 L12 33 Z", ["FFFFFF", "EDEFED", "B8C0BA"]),
        Shape("M11 21 L45 15 L38 35 L5 41 Z", Gold));
    public static IImage Settings { get; } = Draw(Gear(24, 26, 19, Cyan[2]), Gear(24, 23, 19, Cyan), Circle(24, 23, 6.5, "0B3A44"));
    public static IImage Back { get; } = Draw(Shape("M3 27 L21 14 L21 21 L45 18 L45 33 L21 36 L21 43 Z", [Red[2], Red[2]]), Shape("M3 23 L21 10 L21 17 L45 14 L45 29 L21 32 L21 38 Z", Red));
    public static IImage Play { get; } = Draw(Shape("M8 8 L8 44 L13 44 L13 8 Z", ["FFFFFF", "B8C0BA", "6A726D"]), Shape("M13 8 Q23 3 30 9 T45 8 L45 29 Q38 34 30 29 T13 30 Z", Green),
        Shape("M13 8 L21 6 L21 17 L13 19 Z M30 9 L38 11 L38 21 L30 19 Z M21 17 L30 19 L30 29 L21 27 Z", ["FFFFFF", "DFF5DC"]));
    public static IImage SaveAs { get; } = Draw(Shape("M7 9 L37 7 L43 13 L43 41 L7 43 Z", Cyan), Shape("M14 9 L33 7.6 L33 19 L14 20 Z", ["FFFFFF", "C9D3CD"]), Shape("M13 26 L37 24.6 L37 40 L13 41.4 Z", ["F4F6F4", "B8C0BA"]));
    public static IImage Again { get; } = Draw(Shape("M24 4 L43 13 L24 23 L5 13 Z", [Green[0], Green[0], Green[1]]), Shape("M5 13 L24 23 L24 45 L5 34 Z", [Green[1], Green[1], Green[2]]),
        Shape("M43 13 L24 23 L24 45 L43 34 Z", [Green[1], Green[2], Green[2]]), Pip(24, 13.5, 4, 2), Pip(10.5, 23, 2, 2.8), Pip(14.5, 29, 2, 2.8), Pip(18.5, 35, 2, 2.8), Pip(29, 34, 2, 2.8), Pip(38, 23, 2, 2.8));
    public static IImage Delete { get; } = Draw(Shape("M11 8 L24 19 L37 8 L42 14 L31 25 L42 37 L36 42 L24 31 L12 42 L6 37 L17 25 L6 14 Z", Red));
    public static IImage Car { get; } = Draw(
        Shape("M4 16 L44 16 L44 20 L4 20 Z", ["CFE9FF", "4FA9E8"]), Shape("M19 18 L29 18 L33 36 L15 36 Z", ["BFE4FF", "2F8FD8", "0E3F68"]), Circle(24, 20, 5, "E8F6FF"), Shape("M20.5 20 L27.5 20 L27 22.5 L21 22.5 Z", ["10202C", "10202C"]),
        Shape("M2 24 L13 24 L13 39 L2 39 Z M35 24 L46 24 L46 39 L35 39 Z", ["5A6468", "1B2023", "090B0C"]), Shape("M8 36 L40 36 L43 41 L5 41 Z", ["E8F6FF", "4FA9E8", "14507F"]));

    public static IImage Medal(string light, string middle, string dark) => Draw(Shape("M14 2 L34 2 L28 18 L20 18 Z", ["F4F6F4", "2F8FD8", "0E3F68"]),
        Circle(24, 30, 16, dark), Shape("M10 29 A14 14 0 1 1 38 29 A14 14 0 1 1 10 29 Z", [light, middle, dark]), Shape("M24 20 L26.7 26 L33 26.6 L28.2 30.8 L29.7 37 L24 33.6 L18.3 37 L19.8 30.8 L15 26.6 L21.3 26 Z", ["FFFFFF", light]));

    /// <summary>Little arrows for <c>Button.arrow</c>.</summary>
    public static Geometry Left { get; } = Geometry.Parse("M10 0 L10 14 L0 7 Z");
    public static Geometry Right { get; } = Geometry.Parse("M0 0 L0 14 L10 7 Z");

    private static DrawingImage Draw(params Drawing[] parts)
    {
        // The clear square keeps every icon's box the same.
        var group = new DrawingGroup { Children = { new GeometryDrawing { Brush = Brushes.Transparent, Geometry = new RectangleGeometry(new Rect(0, 0, 48, 48)) } } };
        foreach (var part in parts)
            group.Children.Add(part);
        return new DrawingImage(group);
    }

    private static GeometryDrawing Shape(string path, string[] colors) => Fill(Geometry.Parse(path), colors);

    private static GeometryDrawing Fill(Geometry geometry, string[] colors)
    {
        var brush = new LinearGradientBrush { StartPoint = new RelativePoint(0.2, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0.8, 1, RelativeUnit.Relative) };
        for (var i = 0; i < colors.Length; i++)
            brush.GradientStops.Add(new GradientStop(Color.Parse("#" + colors[i]), colors.Length == 1 ? 0 : (double)i / (colors.Length - 1)));
        return new GeometryDrawing { Brush = brush, Geometry = geometry };
    }

    private static GeometryDrawing Circle(double x, double y, double r, string color) => Pip(x, y, r, r, color);

    private static GeometryDrawing Pip(double x, double y, double rx, double ry, string color = "F4FFF2") =>
        Fill(new EllipseGeometry(new Rect(x - rx, y - ry, 2 * rx, 2 * ry)), [color]);

    /// <summary>A block seen from above at an angle: its top around (x, y), half as deep as wide, with sides.</summary>
    private static DrawingGroup Slab(double x, double y, double half, double height, string[] colors)
    {
        var (l, r, t, b, m, h) = (N(x - half), N(x + half), N(y - half / 2), N(y + half / 2), N(y), height);
        return new DrawingGroup
        {
            Children =
            {
                Shape($"M{l} {m} L{N(x)} {b} L{N(x)} {N(y + half / 2 + h)} L{l} {N(y + h)} Z", [colors[1], colors[2]]),
                Shape($"M{r} {m} L{N(x)} {b} L{N(x)} {N(y + half / 2 + h)} L{r} {N(y + h)} Z", [colors[2], colors[2]]),
                Shape($"M{N(x)} {t} L{r} {m} L{N(x)} {b} L{l} {m} Z", [colors[0], colors[1]]),
            },
        };
    }

    /// <summary>A road with a white middle line across the top of a slab at (x, y), from edge to edge.</summary>
    private static DrawingGroup Road(double x, double y, double half)
    {
        return new DrawingGroup { Children = { Shape(Strip(0.24, 0.76), Gray), Shape(Strip(0.46, 0.54), ["FFFFFF", "FFFFFF"]) } };

        // Between two shares of the slab's upper left edge, over to the same shares of its lower right edge.
        string Strip(double from, double to) =>
            $"M{N(x - half + half * from)} {N(y - half / 2 * from)} L{N(x - half + half * to)} {N(y - half / 2 * to)} L{N(x + half * to)} {N(y + half / 2 * (1 - to))} L{N(x + half * from)} {N(y + half / 2 * (1 - from))} Z";
    }

    private static GeometryDrawing Gear(double x, double y, double r, params string[] colors)
    {
        var points = Enumerable.Range(0, 32).Select(i =>
        {
            var (angle, radius) = ((i + 0.5) * Math.PI / 16, i % 4 < 2 ? r : r * 0.74);
            return $"{N(x + radius * Math.Cos(angle))} {N(y + radius * Math.Sin(angle))}";
        });
        return Shape("M" + string.Join(" L", points) + " Z", colors);
    }

    private static string N(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
