using SkiaSharp;
using TrackManiaMaker.Core.Physics;

namespace TrackManiaMaker.Core.Maps;

/// <summary>Which layers a thumbnail draws on top of the track seen from above (task 14.1: all on, to see which to keep).</summary>
public sealed record ThumbnailLayers(bool Speed = true, bool Profile = true, bool Label = true)
{
    public static readonly ThumbnailLayers All = new();
}

/// <summary>Text for the thumbnail's label: the author time (ms) and the track type and seed, each optional.</summary>
public sealed record ThumbnailText(int? AuthorMs = null, string? TrackType = null, int? Seed = null);

/// <summary>
/// The map's thumbnail (task 14.1, decision 194; every block, 14.3, decision 195): the driving line seen from above (north up, as the editor shows it) on
/// stadium grass, raised road casting a shadow, the start, checkpoints and finish marked. Layers: the line coloured by
/// the simulated speed (blue slow → red fast, this track's own range), the height along the track as a strip at the
/// bottom, and a label (app name, author time, track type and seed). Everything follows from the line, the run and
/// the text, so the same track gives the same picture.
/// </summary>
public static class TrackThumbnail
{
    /// <summary>The TMNF thumbnail is a 256 × 256 JPEG (as the editor saves it).</summary>
    public const int Size = 256;

    /// <summary>The label's font, shipped in <c>data/fonts/</c> (OFL, see its licence there).</summary>
    public const string FontFile = "Audiowide-Regular.ttf";

    private const float Margin = 10;
    private const float LabelHeight = 34;
    private const float ProfileHeight = 40;
    private const float RoadWidth = 5.5f;
    private const float OutlineWidth = 2;
    /// <summary>Road heights (m) drawn as one layer: higher layers are drawn over lower ones, so bridges cross on top.</summary>
    private const double LayerStep = 4;
    /// <summary>Shadow offset per metre the road is above the lowest point, in pixels, and its largest offset.</summary>
    internal const double ShadowPerMetre = 0.12, MaxShadow = 9;

    private static readonly SKColor GrassDark = SKColor.Parse("2E5E26"), GrassLight = SKColor.Parse("356B2C");
    internal static readonly SKColor Outline = SKColor.Parse("15181B");
    private static readonly SKColor Road = SKColor.Parse("D9DCDF");
    private static readonly SKColor Shadow = SKColors.Black.WithAlpha(90), Panel = SKColors.Black.WithAlpha(128);
    private static readonly SKColor StartColor = SKColor.Parse("2FD15A"), FinishColor = SKColor.Parse("E8333A"), CheckpointColor = SKColor.Parse("2E9BFF");

    /// <summary>Slow → fast.</summary>
    private static readonly SKColor[] SpeedScale = [.. new[] { "2B5BFF", "1FC8FF", "35E06A", "F2E431", "FF8A1F", "FF2E2E" }.Select(SKColor.Parse)];

    /// <summary>The label's font from the bytes of its file.</summary>
    public static SKTypeface ReadFont(byte[] file) =>
        SKTypeface.FromData(SKData.CreateCopy(file)) ?? throw new IOException("Cannot read the label's font.");

    /// <summary>Loads the label's font from <paramref name="path"/>.</summary>
    public static SKTypeface LoadFont(string path) =>
        SKTypeface.FromFile(path) ?? throw new IOException($"Cannot read the font '{path}'.");

    /// <summary>
    /// Draws the thumbnail of a track with driving line <paramref name="line"/> and simulated run <paramref name="profile"/>
    /// (null: no speed colours); <paramref name="cellSize"/>, <paramref name="cellHeight"/> = the grid's cell size (m).
    /// With <paramref name="blocks"/> (the map's blocks, decision 195) every block is drawn and the speed is a thin line on
    /// top; without, the driving line itself is the road. <paramref name="environment"/>: the blocks' name prefix.
    /// <paramref name="scale"/>: the same picture this many times larger (the app's preview).
    /// </summary>
    public static SKBitmap Draw(DrivingLine line, SpeedProfile? profile, double cellSize, ThumbnailLayers layers, ThumbnailText text, SKTypeface font,
        IReadOnlyList<ThumbnailBlock>? blocks = null, double cellHeight = 8, string environment = "", int scale = 1)
    {
        var points = line.Points;
        var speeds = layers.Speed && profile is not null ? PointSpeeds(line, profile) : null;
        var (lo, hi) = speeds is null ? (0, 1) : (speeds.Min(), speeds.Max());
        SKColor SpeedColor(int i) => speeds is null ? Road : Scale(hi > lo ? (speeds[i] - lo) / (hi - lo) : 1);

        var top = layers.Label ? LabelHeight : 0;
        var bottom = layers.Profile ? Size - ProfileHeight : Size;
        var ground = points.Min(p => p.Height);
        var corners = points.Select(p => (p.X, p.Z)).ToList();
        if (blocks is not null)
            corners.AddRange(blocks.SelectMany(b => b.Units).SelectMany(u => new[] { (u.World.X * cellSize, u.World.Z * cellSize), ((u.World.X + 1) * cellSize, (u.World.Z + 1) * cellSize) }));
        var at = Fit(corners, SKRect.Create(Margin, top + Margin, Size - 2 * Margin, bottom - top - 2 * Margin - (float)MaxShadow));
        var bitmap = new SKBitmap(Size * scale, Size * scale, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(scale);
        Grass(canvas, at, cellSize);
        if (blocks is null)
            Track(canvas, points, at, ground, SpeedColor);
        else
        {
            Blocks.Draw(canvas, blocks, environment, at, cellSize, cellHeight, ground);
            // The racing line, thin so the road below shows.
            if (speeds is not null)
                using (var thin = Stroke(Road, 1f))
                    for (var i = 0; i < points.Count - 1; i++)
                    {
                        thin.Color = SpeedColor(i);
                        canvas.DrawLine(at(points[i].X, points[i].Z), at(points[i + 1].X, points[i + 1].Z), thin);
                    }
        }
        Markers(canvas, line, at);
        if (layers.Profile)
            HeightStrip(canvas, line, SpeedColor, bottom);
        if (layers.Label)
            Label(canvas, text, font);
        canvas.Flush();
        return bitmap;
    }

    /// <summary>
    /// The JPEG the map stores: the picture flipped top to bottom, as TMNF keeps thumbnails (decision 194: turned by 180°
    /// it showed mirrored in game).
    /// </summary>
    public static byte[] Encode(SKBitmap picture)
    {
        using var stored = new SKBitmap(Size, Size, picture.ColorType, picture.AlphaType);
        // (row by row: setting single pixels takes Skia a canvas each)
        for (var y = 0; y < Size; y++)
            picture.GetPixelSpan().Slice(y * picture.RowBytes, Size * picture.BytesPerPixel).CopyTo(stored.GetPixelSpan()[((Size - 1 - y) * stored.RowBytes)..]);
        using var image = SKImage.FromBitmap(stored);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    /// <summary>World (x, z in m) → picture: north (+Z) up, east (−X) right; the line's bounds fitted into <paramref name="area"/>, centred.</summary>
    private static Func<double, double, SKPoint> Fit(IReadOnlyList<(double X, double Z)> points, SKRect area)
    {
        var (minU, maxU) = (points.Min(p => -p.X), points.Max(p => -p.X));
        var (minV, maxV) = (points.Min(p => p.Z), points.Max(p => p.Z));
        var scale = Math.Min(area.Width / Math.Max(maxU - minU, 1), area.Height / Math.Max(maxV - minV, 1));
        var (left, top) = (area.Left + (area.Width - (maxU - minU) * scale) / 2, area.Top + (area.Height - (maxV - minV) * scale) / 2);
        return (x, z) => new SKPoint((float)(left + (-x - minU) * scale), (float)(top + (maxV - z) * scale));
    }

    /// <summary>Stadium grass, mown in stripes one grid cell wide (lined up with the track's cells).</summary>
    private static void Grass(SKCanvas canvas, Func<double, double, SKPoint> at, double cellSize)
    {
        canvas.Clear(GrassDark);
        var cellPx = at(0, 0).X - at(cellSize, 0).X;
        if (cellPx < 3)
            return;
        var x0 = at(0, 0).X;
        using var light = Fill(GrassLight);
        for (var k = (int)Math.Floor(-x0 / cellPx); x0 + k * cellPx < Size; k++)
            if (k % 2 == 0)
                canvas.DrawRect(SKRect.Create(x0 + k * cellPx, 0, cellPx, Size), light);
    }

    /// <summary>The road: its shadow, then height layer by height layer an outline and the (speed-)coloured road; jumps dotted.</summary>
    private static void Track(SKCanvas canvas, IReadOnlyList<LinePoint> points, Func<double, double, SKPoint> at, double ground, Func<int, SKColor> color)
    {
        SKPoint Point(int i) => at(points[i].X, points[i].Z);
        SKPoint Shadowed(int i)
        {
            var d = (float)Math.Min(MaxShadow, (points[i].Height - ground) * ShadowPerMetre);
            return Point(i) + new SKPoint(d, d);
        }
        var road = Enumerable.Range(0, points.Count - 1).Where(i => !points[i].Gap).ToList();
        using (var shadow = Stroke(Shadow, RoadWidth + OutlineWidth))
            foreach (var run in Runs(road))
                DrawPolyline(canvas, run, Shadowed, shadow);

        // The outline's ends are square, so where the road goes on in another layer they don't cut across it; where
        // the road really ends (start, finish, a jump) a round dot of outline closes it.
        using var outline = Stroke(Outline, RoadWidth + 2 * OutlineWidth);
        outline.StrokeCap = SKStrokeCap.Butt;
        using var paint = Stroke(Road, RoadWidth);
        using var end = Fill(Outline);
        foreach (var run in Runs(road))
            foreach (var i in new[] { run[0], run[^1] + 1 })
                canvas.DrawCircle(Point(i), RoadWidth / 2 + OutlineWidth, end);
        var layers = Layers(points, road, ground);
        foreach (var layer in road.GroupBy(i => layers[i]).OrderBy(g => g.Key))
        {
            var segments = layer.ToList();
            foreach (var run in Runs(segments))
                DrawPolyline(canvas, run, Point, outline);
            foreach (var i in segments)
            {
                paint.Color = color(i);
                canvas.DrawLine(Point(i), Point(i + 1), paint);
            }
        }

        using var jump = Stroke(SKColors.White.WithAlpha(204), 1.5f);
        jump.PathEffect = SKPathEffect.CreateDash([1.5f, 2.5f], 0);
        foreach (var run in Runs([.. Enumerable.Range(0, points.Count - 1).Where(i => points[i].Gap)]))
            DrawPolyline(canvas, run, Point, jump);
    }

    /// <summary>
    /// The height layer of each road segment (index = its first point): it changes only once the road is
    /// <see cref="LayerStep"/> above or below the layer's middle, so a road on a layer's edge doesn't flicker between two.
    /// </summary>
    private static int[] Layers(IReadOnlyList<LinePoint> points, IReadOnlyList<int> road, double ground)
    {
        var layers = new int[points.Count];
        var layer = 0;
        foreach (var i in road)
        {
            var height = Math.Max(points[i].Height, points[i + 1].Height) - ground;
            if (Math.Abs(height - (layer + 0.5) * LayerStep) > LayerStep)
                layer = (int)Math.Floor(height / LayerStep);
            layers[i] = layer;
        }
        return layers;
    }

    /// <summary>Draws the path through the points of a run of segments (each from its point to the next).</summary>
    private static void DrawPolyline(SKCanvas canvas, List<int> run, Func<int, SKPoint> point, SKPaint paint)
    {
        using var builder = new SKPathBuilder();
        builder.MoveTo(point(run[0]));
        foreach (var i in run)
            builder.LineTo(point(i + 1));
        using var path = builder.Detach();
        canvas.DrawPath(path, paint);
    }

    /// <summary>Consecutive indices grouped into runs.</summary>
    private static List<List<int>> Runs(IReadOnlyList<int> indices)
    {
        var runs = new List<List<int>>();
        foreach (var i in indices)
        {
            if (runs.Count == 0 || runs[^1][^1] != i - 1)
                runs.Add([]);
            runs[^1].Add(i);
        }
        return runs;
    }

    /// <summary>Checkpoints (blue), start (green) and finish (red) as dots on the line.</summary>
    private static void Markers(SKCanvas canvas, DrivingLine line, Func<double, double, SKPoint> at)
    {
        var points = line.Points;
        SKPoint Point(int i) => at(points[i].X, points[i].Z);
        foreach (var (_, first, last) in Checkpoints(line))
            Dot(canvas, Point((first + last) / 2), 3.5f, CheckpointColor);
        Dot(canvas, Point(0), 5, StartColor);
        Dot(canvas, Point(points.Count - 1), 5, FinishColor);
    }

    /// <summary>The line's gates but the start and finish (the gates on its first and last piece).</summary>
    internal static IEnumerable<(int Piece, int First, int Last)> Checkpoints(DrivingLine line) =>
        line.Gates.Where(g => g.Piece != 0 && g.Piece != line.FirstPoint.Count - 1);

    private static void Dot(SKCanvas canvas, SKPoint at, float radius, SKColor color)
    {
        using var paint = Fill(Outline);
        canvas.DrawCircle(at, radius + 1.5f, paint);
        paint.Color = SKColors.White;
        canvas.DrawCircle(at, radius + 0.75f, paint);
        paint.Color = color;
        canvas.DrawCircle(at, radius - 0.25f, paint);
    }

    /// <summary>The road's height over the distance driven, as a strip along the bottom: filled below, the line (speed-)coloured, checkpoints ticked.</summary>
    private static void HeightStrip(SKCanvas canvas, DrivingLine line, Func<int, SKColor> color, float top)
    {
        var points = line.Points;
        using (var panel = Fill(Panel))
            canvas.DrawRect(SKRect.Create(0, top, Size, ProfileHeight), panel);
        var (low, high) = (points.Min(p => p.Height), points.Max(p => p.Height));
        high = Math.Max(high, low + 16); // a flat track stays a low line, not a magnified wobble
        var length = Math.Max(points[^1].S, 1);
        var (left, width, floor, span) = (8f, Size - 16f, top + ProfileHeight - 6, ProfileHeight - 14);
        SKPoint At(int i) => new(left + (float)(points[i].S / length) * width, floor - (float)((points[i].Height - low) / (high - low)) * span);

        using (var tick = Stroke(CheckpointColor.WithAlpha(230), 1.5f))
            foreach (var (_, first, last) in Checkpoints(line))
            {
                var x = At((first + last) / 2).X;
                canvas.DrawLine(x, top + 4, x, floor, tick);
            }

        using (var under = Fill(SKColors.White.WithAlpha(46)))
        using (var area = new SKPathBuilder())
        {
            area.AddPoly([new SKPoint(left, floor), .. Enumerable.Range(0, points.Count).Select(At), new SKPoint(left + width, floor)], close: true);
            using var path = area.Detach();
            canvas.DrawPath(path, under);
        }
        using var paint = Stroke(Road, 2);
        for (var i = 0; i < points.Count - 1; i++)
        {
            paint.Color = color(i);
            canvas.DrawLine(At(i), At(i + 1), paint);
        }
    }

    /// <summary>"TM MAKER" and the author time on a dark band at the top, the track type and seed below the name.</summary>
    private static void Label(SKCanvas canvas, ThumbnailText text, SKTypeface typeface)
    {
        using (var panel = Fill(Panel))
            canvas.DrawRect(SKRect.Create(0, 0, Size, LabelHeight), panel);
        using var big = new SKFont(typeface, 16);
        using var small = new SKFont(typeface, 9);
        using var white = Fill(SKColors.White);
        canvas.DrawText("TM MAKER", 8, 18, SKTextAlign.Left, big, white);
        if (text.AuthorMs is { } ms)
            canvas.DrawText(FormatTime(ms), Size - 8, 18, SKTextAlign.Right, big, white);
        var detail = string.Join("   ", new[] { text.TrackType?.ToUpperInvariant().Replace('/', ' '), text.Seed is { } seed ? $"#{seed}" : null }.OfType<string>());
        white.Color = SKColors.White.WithAlpha(190);
        if (detail.Length > 0)
            canvas.DrawText(detail, 9, 29, SKTextAlign.Left, small, white);
    }

    /// <summary>As the game shows a time: m:ss.cc.</summary>
    public static string FormatTime(int ms) => $"{ms / 60_000}:{ms / 1000 % 60:00}.{ms / 10 % 100:00}";

    /// <summary>
    /// The simulated speed (km/h) at each line point: each piece's entry speed running linearly to its exit speed over
    /// its points (the run has speeds per piece, not per point).
    /// </summary>
    private static double[] PointSpeeds(DrivingLine line, SpeedProfile profile)
    {
        var points = line.Points;
        var bySpeed = profile.Pieces.ToDictionary(p => p.PieceIndex);
        var speeds = new double[points.Count];
        for (var i = 0; i < points.Count; i++)
        {
            var piece = points[i].Piece;
            if (!bySpeed.TryGetValue(piece, out var s))
                continue;
            var first = line.FirstPoint[piece];
            var end = piece + 1 < line.FirstPoint.Count ? line.FirstPoint[piece + 1] : points.Count - 1;
            var (s0, s1) = (points[first].S, points[end].S);
            var t = s1 > s0 ? Math.Clamp((points[i].S - s0) / (s1 - s0), 0, 1) : 0;
            speeds[i] = s.EntryKmh + (s.ExitKmh - s.EntryKmh) * t;
        }
        return speeds;
    }

    /// <summary>A colour on the slow → fast scale, <paramref name="t"/> in [0, 1].</summary>
    private static SKColor Scale(double t)
    {
        var x = Math.Clamp(t, 0, 1) * (SpeedScale.Length - 1);
        var k = Math.Min((int)x, SpeedScale.Length - 2);
        var (a, b, f) = (SpeedScale[k], SpeedScale[k + 1], x - k);
        byte Mix(byte p, byte q) => (byte)Math.Round(p + (q - p) * f);
        return new SKColor(Mix(a.Red, b.Red), Mix(a.Green, b.Green), Mix(a.Blue, b.Blue));
    }

    internal static SKPaint Fill(SKColor color) => new() { Color = color, IsAntialias = true, Style = SKPaintStyle.Fill };

    internal static SKPaint Stroke(SKColor color, float width) => new()
    {
        Color = color, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = width,
        StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round,
    };
}
