using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.Physics;

public sealed partial class DrivingLine
{
    /// <summary>One piece of the centre line: where it starts, which way it goes, how it turns and climbs.</summary>
    private sealed record SegmentShape(
        double Length, double Radius, (double X, double Z) Start, (double X, double Z) HeadingIn, (double X, double Z) HeadingOut,
        double H0, double H1, double G0, double G1, bool Complex = false, Polyline? Poly = null,
        IReadOnlyList<(double S, double H, double G)>? Knots = null, bool Shifts = false,
        IReadOnlyList<(double S, double H, double G, double C)>? Surface = null, double Dip = 0, int Waves = 1)
    {
        /// <summary>
        /// The point at fraction <paramref name="t"/> of the piece: cubic Hermite for the heights,
        /// from entry to exit or, with <see cref="Knots"/>, between the two around it; minus a bump's
        /// <see cref="Dip"/>, a cosine from road end to road end (decision 133); a wavy road's humps are
        /// <see cref="Waves"/> dips upwards (decision 221).
        /// </summary>
        public CentrePoint At(int piece, double t)
        {
            var (h, dh, ddh) = Surface is { Count: > 1 } surface ? SurfaceAt(surface, t * Length)
                : Knots is { Count: > 1 } knots ? Profile(knots, t * Length) : Hermite(H0, H1, G0, G1, Length, t);
            if (Dip != 0)
            {
                var w = 2 * Math.PI * Waves / Length;
                h -= Dip / 2 * (1 - PortableMath.Cos(w * t * Length));
                dh -= Dip / 2 * w * PortableMath.Sin(w * t * Length);
                ddh -= Dip / 2 * w * w * PortableMath.Cos(w * t * Length);
            }

            double x, z;
            if (Poly is { } poly)
                (x, z) = poly.At(t * Length);
            else if (Radius == 0)
                (x, z) = (Start.X + HeadingIn.X * t * Length, Start.Z + HeadingIn.Z * t * Length);
            else
            {
                // Quarter circle turning from HeadingIn towards HeadingOut; its centre lies Radius towards HeadingOut.
                var angle = t * Math.PI / 2;
                var (cx, cz) = (Start.X + HeadingOut.X * Radius, Start.Z + HeadingOut.Z * Radius);
                x = cx - Radius * HeadingOut.X * PortableMath.Cos(angle) + Radius * HeadingIn.X * PortableMath.Sin(angle);
                z = cz - Radius * HeadingOut.Z * PortableMath.Cos(angle) + Radius * HeadingIn.Z * PortableMath.Sin(angle);
            }
            return new CentrePoint(piece, x, z, h, dh, ddh);
        }

        /// <summary>The first of the piece's <paramref name="n"/> steps at or after the point <paramref name="index"/> of its <see cref="Poly"/>.</summary>
        public int StepFrom(int index, int n) => (int)Math.Ceiling(Poly!.Along(index) / Length * n - 1e-9);

        /// <summary>The last of the piece's <paramref name="n"/> steps at or before the point <paramref name="index"/> of its <see cref="Poly"/>.</summary>
        public int StepUpTo(int index, int n) => (int)Math.Floor(Poly!.Along(index) / Length * n + 1e-9);

        private static (double H, double Dh, double Ddh) Profile(IReadOnlyList<(double S, double H, double G)> knots, double s)
        {
            var k = 1;
            while (k < knots.Count - 1 && knots[k].S < s)
                k++;
            var (a, b) = (knots[k - 1], knots[k]);
            var l = b.S - a.S;
            return l < 1e-9 ? (b.H, b.G, 0) : Hermite(a.H, b.H, a.G, b.G, l, Math.Clamp((s - a.S) / l, 0, 1));
        }

        /// <summary>
        /// Heights between the line's points from their heights and grades (smooth); the
        /// curvature is the road's own, interpolated, not that of the height profile: a line
        /// curving over a plane slope rises and falls without a crest (decision 110).
        /// </summary>
        private static (double H, double Dh, double Ddh) SurfaceAt(IReadOnlyList<(double S, double H, double G, double C)> surface, double s)
        {
            // The first row from 1 on at or past s (the last if none): S only grows along the line, so
            // a binary search finds it (an area's line has hundreds of rows, task 11.3).
            var (k, hi) = (1, surface.Count - 1);
            while (k < hi)
            {
                var mid = (k + hi) / 2;
                if (surface[mid].S < s)
                    k = mid + 1;
                else
                    hi = mid;
            }
            var (a, b) = (surface[k - 1], surface[k]);
            var l = b.S - a.S;
            if (l < 1e-9)
                return (b.H, b.G, b.C);
            var t = Math.Clamp((s - a.S) / l, 0, 1);
            var (h, dh, _) = Hermite(a.H, b.H, a.G, b.G, l, t);
            return (h, dh, a.C + (b.C - a.C) * t);
        }

        public static (double H, double Dh, double Ddh) Hermite(double h0, double h1, double g0, double g1, double l, double t)
        {
            var (t2, t3) = (t * t, t * t * t);
            var h = (2 * t3 - 3 * t2 + 1) * h0 + (t3 - 2 * t2 + t) * l * g0 + (-2 * t3 + 3 * t2) * h1 + (t3 - t2) * l * g1;
            var dh = ((6 * t2 - 6 * t) * h0 + (3 * t2 - 4 * t + 1) * l * g0 + (-6 * t2 + 6 * t) * h1 + (3 * t2 - 2 * t) * l * g1) / l;
            var ddh = ((12 * t - 6) * h0 + (6 * t - 4) * l * g0 + (-12 * t + 6) * h1 + (6 * t - 2) * l * g1) / (l * l);
            return (h, dh, ddh);
        }
    }

    /// <summary>A line given as points (m), walked by distance along it.</summary>
    private sealed class Polyline
    {
        private readonly (double X, double Z)[] points;
        private readonly double[] along;

        public Polyline(IReadOnlyList<(double X, double Z)> points)
        {
            this.points = [.. points];
            along = new double[this.points.Length];
            for (var i = 1; i < this.points.Length; i++)
                along[i] = along[i - 1] + Hypot(this.points[i].X - this.points[i - 1].X, this.points[i].Z - this.points[i - 1].Z);
        }

        public double Length => along[^1];

        /// <summary>Distance (m) along the line to its point <paramref name="index"/>.</summary>
        public double Along(int index) => along[Math.Clamp(index, 0, along.Length - 1)];

        /// <summary>Total change of direction (radians) along the line.</summary>
        public double Turning()
        {
            double sum = 0;
            for (var i = 2; i < points.Length; i++)
            {
                var a = PortableMath.Atan2(points[i - 1].Z - points[i - 2].Z, points[i - 1].X - points[i - 2].X);
                var b = PortableMath.Atan2(points[i].Z - points[i - 1].Z, points[i].X - points[i - 1].X);
                sum += Math.Abs(Math.IEEERemainder(b - a, 2 * Math.PI));
            }
            return sum;
        }

        public (double X, double Z) At(double s)
        {
            var i = Array.BinarySearch(along, s);
            if (i >= 0)
                return points[i];
            i = ~i;
            if (i <= 0)
                return points[0];
            if (i >= points.Length)
                return points[^1];
            var f = (s - along[i - 1]) / (along[i] - along[i - 1]);
            return (points[i - 1].X + f * (points[i].X - points[i - 1].X), points[i - 1].Z + f * (points[i].Z - points[i - 1].Z));
        }
    }

    /// <summary>
    /// An area piece: along its own line (cells → m), flat at its entry's height or through its
    /// knots (slopes, decision 101: level above the entry and incline at a line point, with the
    /// area's surface height and slope grade); a curve when the line turns.
    /// </summary>
    private static SegmentShape AreaSegment(WorldConnector entry, WorldConnector exit, IReadOnlyList<(double X, double Z)> line,
        IReadOnlyList<(int Point, int Level, Incline Incline)>? knots, IReadOnlyList<LineRow>? rows, PhysicsTable physics)
    {
        var width = physics.CellWidth.Value;
        var poly = new Polyline([.. line.Select(p => (p.X * width, p.Z * width))]);
        var d = Heading(Placement.Opposite(entry.Side));
        double HeightAt(int level) => (entry.Cell.Y + level) * physics.CellHeight + physics.SurfaceHeight(entry.Type);
        List<(double S, double H, double G, double C)>? surface = null;
        if (rows is { Count: > 1 })
        {
            // Across a slope row as across a slope block (decision 101), at the angle the line crosses
            // it; a row sloped at both edges (a slope straight) is a plane: it bends nowhere.
            var grade = physics.SurfaceGrade(entry.Type);
            surface = [.. rows.Select((r, i) =>
            {
                var (h, dh, ddh) = SegmentShape.Hermite(HeightAt(r.Level0), HeightAt(r.Level1), r.Grade0 * grade, r.Grade1 * grade, width, r.T);
                return (poly.Along(i), h, dh * r.Rate, r.Grade0 != 0 && r.Grade1 != 0 ? 0 : ddh * r.Rate * r.Rate);
            })];
        }
        List<(double S, double H, double G)>? profile = null;
        if (knots is { Count: > 0 })
        {
            profile = [(0, Height(entry, physics), 0)];
            profile.AddRange(knots.Select(k => (poly.Along(k.Point), HeightAt(k.Level), Sign(k.Incline) * physics.SurfaceGrade(entry.Type))));
            profile.Add((poly.Length, Height(exit, physics), 0));
        }
        return new SegmentShape(poly.Length, 0, poly.At(0), d, Heading(exit.Side),
            Height(entry, physics), Height(exit, physics), 0, 0, Complex: poly.Turning() > 0.1, Poly: poly, Knots: profile, Surface: surface);
    }

    private static SegmentShape Segment(WorldConnector? entry, WorldConnector? exit, PhysicsTable physics)
    {
        double width = physics.CellWidth;

        if (entry is null && exit is null)
            throw new ArgumentException("A piece needs an entry or an exit.");
        if (entry is null)
        {
            // The start: from the spawn point straight to the exit.
            ArgumentNullException.ThrowIfNull(exit);
            var h = Height(exit, physics);
            var g = Grade(exit, physics);
            var (px, pz) = Point(exit, width);
            var d = Heading(exit.Side);
            var run = physics.StartRun.Value;
            return new SegmentShape(run, 0, (px - d.X * run, pz - d.Z * run), d, d, h - g * run, h, g, g);
        }
        if (exit is null)
        {
            // The finish: from the entry straight to the finish line.
            var h = Height(entry, physics);
            var g = -Grade(entry, physics);
            var d = Heading(Placement.Opposite(entry.Side));
            return new SegmentShape(physics.FinishRun, 0, Point(entry, width), d, d, h, h + g * physics.FinishRun, g, g);
        }

        var (ex, ez) = Point(entry, width);
        var (xx, xz) = Point(exit, width);
        var chord = Hypot(xx - ex, xz - ez);
        var headingIn = Placement.Opposite(entry.Side);
        var headingOut = exit.Side;
        double length, radius;
        var (hx, hz) = Heading(headingIn);
        var alongIn = (xx - ex) * hx + (xz - ez) * hz;
        bool complex;
        if (headingOut != headingIn && headingOut != Placement.Opposite(headingIn) && Math.Abs(alongIn - chord / Math.Sqrt(2)) < 1e-6)
        {
            // A quarter turn whose ends lie on one circle: a curve.
            radius = chord / Math.Sqrt(2);
            length = Math.PI / 2 * radius;
            complex = false;
        }
        else
        {
            // Straight on (a diagonal shifts sideways less than it goes forward: plain road, the
            // racing line limits its speed), or something a single arc can't describe (a prefab
            // such as a loop or a wallride that comes out beside or behind where it went in): a
            // straight line between its road ends, at least one cell long, and a hazard like a
            // curve (decision 79).
            var sideways = Math.Sqrt(Math.Max(0, chord * chord - alongIn * alongIn));
            complex = headingIn != headingOut || alongIn <= sideways + 1e-6;
            (length, radius) = (Math.Max(chord, complex ? width : 0), 0);
        }

        var dIn = radius == 0 && chord > 0 ? ((xx - ex) / chord, (xz - ez) / chord) : Heading(headingIn);
        return new SegmentShape(length, radius, (ex, ez), dIn, Heading(headingOut),
            Height(entry, physics), Height(exit, physics),
            -Grade(entry, physics), Grade(exit, physics), complex, Shifts: !complex && radius == 0 && chord > alongIn + 1e-6);
    }

    /// <summary>Unit vector of a direction in (x, z): North = +Z, East = −X.</summary>
    private static (double X, double Z) Heading(Direction d) => Placement.Step(d);

    /// <summary>The middle of the connector's cell side, in metres.</summary>
    private static (double X, double Z) Point(WorldConnector c, double width)
    {
        var (dx, dz) = Heading(c.Side);
        return ((c.Cell.X + 0.5 + dx / 2) * width, (c.Cell.Z + 0.5 + dz / 2) * width);
    }
}
