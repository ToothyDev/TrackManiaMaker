using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SkiaSharp;

namespace TrackManiaMaker.Gui.Controls;

/// <summary>
/// The menu's background: a glass globe turning in green light. The light is one still picture; the globe is worked
/// out pixel by pixel off the UI thread, <see cref="FramesPerSecond"/> times a second while <see cref="Moving"/>.
/// </summary>
public sealed class GlobeBackdrop : Control
{
    private const int GlobePixels = 720, LightWidth = 1280, LightHeight = 720;
    /// <summary>The light is all soft: painted at half its size, nobody sees it, and it is ready four times sooner.</summary>
    private const int LightShrink = 2;
    private const int FramesPerSecond = 20;
    private const double SecondsPerTurn = 90;

    private readonly WriteableBitmap globe = NewBitmap(GlobePixels, GlobePixels);
    private readonly WriteableBitmap light = NewBitmap(LightWidth / LightShrink, LightHeight / LightShrink);
    private readonly Task<GlobePainter> painter;
    private bool painted;
    private CancellationTokenSource? turning;
    private double turn = 0.97;
    private bool moving;

    /// <summary>Everything is worked out off the UI thread, so the window opens at once and the background fades in.</summary>
    public GlobeBackdrop()
    {
        Opacity = 0;
        Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromSeconds(0.35) }];
        painter = Task.Run(() => new GlobePainter(GlobePixels));
        Prepare();
        DetachedFromVisualTree += (_, _) => Moving = false;
    }

    private async void Prepare()
    {
        var lighting = Task.Run(Light);
        var first = await painter;
        var globePixels = await Task.Run(() => first.Paint(turn));
        using var lightPicture = await lighting;
        Copy(lightPicture.GetPixelSpan(), light);
        Copy(globePixels, globe);
        painted = true;
        Opacity = 1;
        InvalidateVisual();
    }

    /// <summary>Whether the globe turns (off: it stands still and costs nothing).</summary>
    public bool Moving
    {
        get => moving;
        set
        {
            if (moving == value)
                return;
            moving = value;
            turning?.Cancel();
            turning = null;
            if (value)
                Turn((turning = new CancellationTokenSource()).Token);
        }
    }

    private async void Turn(CancellationToken stop)
    {
        var paint = await painter;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1.0 / FramesPerSecond));
        try
        {
            while (await timer.WaitForNextTickAsync(stop))
            {
                if (!painted)
                    continue;
                turn = (turn + 1 / (SecondsPerTurn * FramesPerSecond)) % 1;
                var at = turn;
                var pixels = await Task.Run(() => paint.Paint(at), stop);
                // Stopped meanwhile: another loop may already be painting into the same pixels.
                if (stop.IsCancellationRequested)
                    return;
                Copy(pixels, globe);
                InvalidateVisual();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public override void Render(DrawingContext context)
    {
        if (!painted)
            return;
        var (w, h) = (Bounds.Width, Bounds.Height);
        var scale = Math.Max(w / LightWidth, h / LightHeight);
        // The light's middle (GlobeX) stays behind the globe whatever the window's shape.
        var center = new Point(w * GlobeX, h / 2);
        var left = Math.Clamp(center.X - LightWidth * scale * GlobeX, w - LightWidth * scale, 0);
        context.DrawImage(light, new Rect(left, (h - LightHeight * scale) / 2, LightWidth * scale, LightHeight * scale));
        var size = Math.Min(h * 0.92, w * 0.8);
        context.DrawImage(globe, new Rect(center.X - size / 2, center.Y - size / 2, size, size));
    }

    /// <summary>Where the globe's middle is, as a share of the width: right of centre, as the menu covers the left.</summary>
    private const double GlobeX = 0.56;

    /// <summary>The green light with rays coming from behind the globe.</summary>
    private static SKBitmap Light()
    {
        var bitmap = new SKBitmap(LightWidth / LightShrink, LightHeight / LightShrink, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);
        canvas.Scale(1f / LightShrink);
        var center = new SKPoint((float)(LightWidth * GlobeX), LightHeight / 2f);
        using var glow = new SKPaint();
        glow.Shader = SKShader.CreateRadialGradient(center, 860, [Hex("A6E8AE"), Hex("4FA35C"), Hex("1F6B2E"), Hex("0B2A13")], [0.25f, 0.48f, 0.68f, 1f], SKShaderTileMode.Clamp);
        canvas.DrawRect(0, 0, LightWidth, LightHeight, glow);
        foreach (var (x, y, r, color) in new[] { (1180f, 640f, 230f, "AA06200C"), (420f, 690f, 220f, "9006200C"), (1120f, 60f, 170f, "6006200C"), (980f, 700f, 120f, "507CE08A") })
        {
            using var blob = new SKPaint { Color = Hex(color), MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, r * 0.45f) };
            canvas.DrawCircle(x, y, r * 0.7f, blob);
        }
        // Rays (degrees clockwise from the right, width, strength): bundles up left, up and to the right.
        foreach (var (angle, width, alpha) in new[] { (-8f, 9f, 120), (-15f, 4f, 90), (3f, 5f, 70), (-97f, 3f, 130), (-104f, 5f, 150), (-112f, 3f, 120), (-121f, 7f, 110),
            (-133f, 4f, 80), (-84f, 4f, 80), (-60f, 5f, 45), (40f, 7f, 35), (152f, 6f, 40), (200f, 5f, 60) })
        {
            using var ray = new SKPaint { IsAntialias = true, BlendMode = SKBlendMode.Screen, MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, 7) };
            ray.Shader = SKShader.CreateRadialGradient(center, 640, [new SKColor(220, 255, 225, (byte)alpha), new SKColor(200, 255, 210, 0)], [0.45f, 1f], SKShaderTileMode.Clamp);
            using var outline = new SKPathBuilder();
            outline.MoveTo(center);
            outline.LineTo(Around(center, angle - width / 2, 1500));
            outline.LineTo(Around(center, angle + width / 2, 1500));
            outline.Close();
            using var path = outline.Detach();
            canvas.DrawPath(path, ray);
        }
        return bitmap;

        static SKColor Hex(string hex) => SKColor.Parse(hex);
        static SKPoint Around(SKPoint c, float degrees, float r) =>
            new(c.X + r * MathF.Cos(degrees * MathF.PI / 180), c.Y + r * MathF.Sin(degrees * MathF.PI / 180));
    }

    private static WriteableBitmap NewBitmap(int width, int height) =>
        new(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);

    private static void Copy(ReadOnlySpan<byte> pixels, WriteableBitmap to)
    {
        using var locked = to.Lock();
        var row = to.PixelSize.Width * 4;
        for (var y = 0; y < to.PixelSize.Height; y++)
            unsafe
            {
                pixels.Slice(y * row, row).CopyTo(new Span<byte>((byte*)locked.Address + y * locked.RowBytes, row));
            }
    }
}

/// <summary>Paints the glass globe: the near land on top, the far land showing through, light on the glass.</summary>
internal sealed class GlobePainter
{
    private const double Tilt = 18 * Math.PI / 180;

    private readonly int size;
    private readonly byte[] pixels;
    private readonly byte[] shade, land;
    private readonly int mapWidth, mapHeight;
    private readonly Spot[] spots;

    /// <summary>
    /// What never changes about a pixel of the globe: where on the map it looks (near and far side; the row as an index
    /// into the map, the column in 1/256 pixels), the light on it, its glass (premultiplied), how much the far land adds
    /// to its cover, and the outline's softness.
    /// </summary>
    private readonly record struct Spot(int Pixel, int NearRow, int NearColumn, int FarRow, int FarColumn, float Light,
        float GlassR, float GlassG, float GlassB, float GlassA, float FarA, float Edge);

    public GlobePainter(int size)
    {
        this.size = size;
        pixels = new byte[size * size * 4];
        using var stream = AssetLoader.Open(new Uri("avares://TrackManiaMaker.Gui/Assets/globe.png"));
        using var map = SKBitmap.Decode(stream);
        (mapWidth, mapHeight) = (map.Width, map.Height);
        if (!int.IsPow2(mapWidth))
            throw new InvalidDataException("The globe's map must be a power of two wide.");
        (shade, land) = (new byte[mapWidth * mapHeight], new byte[mapWidth * mapHeight]);
        var colors = map.Pixels;
        for (var i = 0; i < colors.Length; i++)
            (shade[i], land[i]) = (colors[i].Red, colors[i].Green);
        spots = [.. Spots()];
    }

    /// <summary>The globe (BGRA, premultiplied) after <paramref name="turn"/> turns (0-1). Runs many times a second: kept lean.</summary>
    public byte[] Paint(double turn)
    {
        const float Unit = 1 / 255f;
        var offset = (int)((1 - turn % 1) * mapWidth * 256);
        var columns = mapWidth - 1;
        foreach (ref readonly var s in spots.AsSpan())
        {
            // The far land darkens the glass.
            var far = land[s.FarRow + (((s.FarColumn + offset) >> 8) & columns)] * Unit;
            var dim = 1 - 0.34f * far;
            var (r, g, b, a) = (s.GlassR * dim, s.GlassG * dim, s.GlassB * dim, s.GlassA + s.FarA * far);
            // The near land covers it; between two map pixels, both count.
            var column = s.NearColumn + offset;
            var (i, j, part) = (s.NearRow + ((column >> 8) & columns), s.NearRow + (((column >> 8) + 1) & columns), column & 255);
            var near = (land[i] * (256 - part) + land[j] * part) * (Unit / 256);
            if (near > 0)
            {
                var lit = (shade[i] * (256 - part) + shade[j] * part) * (Unit / 256) * s.Light;
                var glass = 1 - near;
                // A thin bright line where land meets glass.
                var coast = 1.4f * near * glass * s.Light;
                r = r * glass + near * (0.07f + 0.62f * lit) + coast;
                g = g * glass + near * (0.09f + 0.62f * lit) + coast;
                b = b * glass + near * (0.07f + 0.47f * lit) + coast;
                a = a * glass + near;
            }
            // Premultiplied: no colour above its cover.
            a = Math.Min(a, 1) * s.Edge;
            var most = a * 255;
            var to = s.Pixel * 4;
            pixels[to] = (byte)Math.Min(b * s.Edge * 255, most);
            pixels[to + 1] = (byte)Math.Min(g * s.Edge * 255, most);
            pixels[to + 2] = (byte)Math.Min(r * s.Edge * 255, most);
            pixels[to + 3] = (byte)most;
        }
        return pixels;
    }

    private IEnumerable<Spot> Spots()
    {
        var radius = size / 2.0 - 1;
        for (var py = 0; py < size; py++)
            for (var px = 0; px < size; px++)
            {
                var (x, y) = ((px + 0.5 - size / 2.0) / radius, (size / 2.0 - py - 0.5) / radius);
                var d = Math.Sqrt(x * x + y * y);
                if (d > 1 + 0.5 / radius)
                    continue;
                var z = Math.Sqrt(Math.Max(0, 1 - d * d));
                var (nearRow, nearColumn) = OnMap(x, y, z);
                var (farRow, farColumn) = OnMap(x, y, -z);
                // Light from the upper right.
                var light = Math.Clamp(0.35 + 0.75 * (0.42 * x + 0.62 * y + 0.55 * z), 0.12, 1.1);
                // The glass: a bright sky mirrored in the upper half, ending in a curve, darker below.
                var horizon = -0.12 - 0.16 * Math.Sqrt(Math.Max(0, 1 - x * x));
                var above = Math.Clamp((y - horizon) * 60 + 0.5, 0, 1);
                var sky = 0.25 + 0.55 * Math.Exp(-((x * x) * 1.6 + (y - horizon) * (y - horizon) * 2.2));
                var floor = 0.10 + 0.22 * Math.Exp(-(x * x * 2 + (y + 0.95) * (y + 0.95) * 3));
                var white = floor + (sky - floor) * above;
                var rim = Math.Pow(1 - z, 3.2) * (0.55 + 0.45 * Math.Abs(y * 0.6 + x * 0.5));
                var bright = Math.Min(1, white + rim);
                var cover = Math.Min(1, 0.5 + 0.3 * white + rim);
                yield return new Spot(py * size + px, nearRow * mapWidth, (int)(nearColumn * 256), farRow * mapWidth, (int)(farColumn * 256), (float)(light + 0.7 * rim),
                    (float)((0.16 + 0.68 * bright) * cover), (float)((0.42 + 0.58 * bright) * cover), (float)((0.22 + 0.66 * bright) * cover),
                    (float)cover, (float)(0.25 * (1 - cover)), (float)Math.Clamp((1 - d) * radius + 0.5, 0, 1));
            }
    }

    /// <summary>The map pixel a point of the sphere (x right, y up, z towards the viewer) shows.</summary>
    private (int Row, float Column) OnMap(double x, double y, double z)
    {
        var (up, front) = (y * Math.Cos(Tilt) + z * Math.Sin(Tilt), z * Math.Cos(Tilt) - y * Math.Sin(Tilt));
        var (latitude, longitude) = (Math.Asin(Math.Clamp(up, -1, 1)), Math.Atan2(x, front));
        return (Math.Clamp((int)((0.5 - latitude / Math.PI) * mapHeight), 0, mapHeight - 1), (float)((longitude / (2 * Math.PI) + 0.5) * mapWidth));
    }
}
