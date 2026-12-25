namespace TrackManiaMaker.Core.Replays;

/// <summary>A measured value for a range of speeds, from <see cref="Count"/> samples.</summary>
public sealed record SpeedBand(double FromKmh, double ToKmh, double Value, int Count);

/// <summary>
/// Physics numbers measured from one or more runs (decisions 71, 78): the highest speed, the
/// in-air gravity, and on flat road the full-throttle acceleration and the braking
/// deceleration (medians by speed, m/s²) and the cornering grip (sideways acceleration while
/// steering: the 90th percentile by speed, m/s²). Empty when no run has fitting moments.
/// </summary>
public sealed record ReplaySummary(
    double TopSpeedKmh,
    double? Gravity,
    int GravitySamples,
    IReadOnlyList<SpeedBand> Acceleration,
    IReadOnlyList<SpeedBand> Braking,
    IReadOnlyList<SpeedBand> Cornering,
    int Runs = 1);

/// <summary>The raw measurements of one run, before they are pooled with other runs.</summary>
public sealed record RunMeasurements(
    double TopSpeedKmh,
    IReadOnlyList<double> Falling,
    IReadOnlyList<(double Kmh, double Value)> Throttle,
    IReadOnlyList<(double Kmh, double Value)> Braking,
    IReadOnlyList<(double Kmh, double Value)> Cornering);

/// <summary>
/// Measures physics numbers from recorded samples (pure functions, decisions 71, 78). Each
/// sample's acceleration comes from its two neighbours (central difference), so a moment
/// counts only when the car does the same thing before and after it. Samples after the race
/// time are ignored (the car is no longer driven then).
/// <list type="bullet">
/// <item><b>In the air:</b> falling faster than <see cref="AirborneMinFall"/> for at least
///   <see cref="AirborneMinRun"/> samples in a row; gravity = the median fall acceleration.</item>
/// <item><b>Flat road:</b> hardly any vertical speed or vertical acceleration.</item>
/// <item><b>Full throttle:</b> gas only, no brake, no steering. <b>Braking:</b> brake only,
///   no gas. <b>Cornering:</b> gas only, steering fully, how fast the direction of travel
///   turns × speed.</item>
/// </list>
/// </summary>
public static class ReplayAnalysis
{
    /// <summary>Vertical acceleration (m/s², downwards) above which the car counts as falling freely.</summary>
    public const double AirborneMinFall = 15;

    public const int AirborneMinRun = 3;

    /// <summary>Largest vertical speed (m/s) and vertical acceleration (m/s²) on "flat road".</summary>
    public const double FlatMaxVerticalSpeed = 0.3;
    public const double FlatMaxVerticalAcceleration = 2;

    /// <summary>Gas, brake or steering counts as fully on from <see cref="Full"/> and as off up to <see cref="None"/>.</summary>
    private const double Full = 0.99, None = 0.01;

    /// <summary>Width of the speed bands in km/h.</summary>
    public const double BandWidthKmh = 25;

    /// <summary>
    /// How far the car points away from its path, seen from above (degrees, 0–180; decision 183: a car lands this far turned
    /// when it spun in the air); 0 without attitude or when it barely moves.
    /// </summary>
    public static double Slip(CarSample s)
    {
        if (s.Attitude is not { } a || s.Velocity.Horizontal < 1)
            return 0;
        var f = a.Rotation.Rotate(new Vec3(0, 0, 1));
        if (f.Horizontal < 0.1)
            return 0;
        var v = s.Velocity;
        return Math.Abs(PortableMath.Atan2(f.X * v.Z - f.Z * v.X, f.X * v.X + f.Z * v.Z)) * 180 / Math.PI;
    }

    private const double Median = 0.5;

    /// <summary>Which share of cornering samples may be below the reported grip (sharp steering, not every curve is at the limit).</summary>
    public const double CorneringPercentile = 0.9;

    public static ReplaySummary Summarize(IReadOnlyList<CarSample> samples, double? raceTime = null) =>
        Summarize([Measure(samples, raceTime)]);

    /// <summary>Pools the measurements of several runs.</summary>
    public static ReplaySummary Summarize(IReadOnlyList<RunMeasurements> runs)
    {
        var falling = runs.SelectMany(r => r.Falling).ToList();
        return new ReplaySummary(
            runs.Count == 0 ? 0 : runs.Max(r => r.TopSpeedKmh),
            falling.Count == 0 ? null : Quantile(falling, Median),
            falling.Count,
            Bands([.. runs.SelectMany(r => r.Throttle)], Median),
            Bands([.. runs.SelectMany(r => r.Braking)], Median),
            Bands([.. runs.SelectMany(r => r.Cornering)], CorneringPercentile),
            runs.Count);
    }

    public static RunMeasurements Measure(IReadOnlyList<CarSample> all, double? raceTime = null)
    {
        var samples = raceTime is { } rt ? [.. all.Where(s => s.Time <= rt + 1e-9)] : all;
        var n = samples.Count;
        var accel = new double[n];
        var vertical = new double[n];
        var turn = new double[n];
        for (var i = 1; i + 1 < n; i++)
        {
            var (a, b) = (samples[i - 1], samples[i + 1]);
            var dt = b.Time - a.Time;
            if (dt <= 0)
                continue;
            accel[i] = (b.Velocity.Length - a.Velocity.Length) / dt;
            vertical[i] = (b.Velocity.Y - a.Velocity.Y) / dt;
            var cross = a.Velocity.X * b.Velocity.Z - a.Velocity.Z * b.Velocity.X;
            var dot = a.Velocity.X * b.Velocity.X + a.Velocity.Z * b.Velocity.Z;
            turn[i] = Math.Abs(PortableMath.Atan2(cross, dot)) / dt * samples[i].Velocity.Horizontal;
        }

        var falling = new List<double>();
        var run = new List<double>();
        for (var i = 1; i + 1 < n; i++)
        {
            if (vertical[i] <= -AirborneMinFall)
            {
                run.Add(-vertical[i]);
                continue;
            }
            if (run.Count >= AirborneMinRun)
                falling.AddRange(run);
            run.Clear();
        }
        if (run.Count >= AirborneMinRun)
            falling.AddRange(run);

        var throttle = new List<(double, double)>();
        var braking = new List<(double, double)>();
        var cornering = new List<(double, double)>();
        for (var i = 1; i + 1 < n; i++)
        {
            if (!Flat(samples, vertical, i))
                continue;
            var window = new[] { samples[i - 1], samples[i], samples[i + 1] };
            var speed = samples[i].SpeedKmh;
            if (window.All(s => s.Gas >= Full && s.Brake <= None && Math.Abs(s.Steer) <= None))
                throttle.Add((speed, accel[i]));
            else if (window.All(s => s.Brake >= Full && s.Gas <= None))
                braking.Add((speed, -accel[i]));
            else if (speed > 30 && window.All(s => s.Gas >= Full && s.Brake <= None && Math.Abs(s.Steer) >= Full))
                cornering.Add((speed, turn[i]));
        }

        return new RunMeasurements(n == 0 ? 0 : samples.Max(s => s.SpeedKmh), falling, throttle, braking, cornering);
    }

    private static bool Flat(IReadOnlyList<CarSample> samples, double[] vertical, int i) =>
        Math.Abs(vertical[i]) <= FlatMaxVerticalAcceleration
        && Math.Abs(samples[i - 1].Velocity.Y) <= FlatMaxVerticalSpeed
        && Math.Abs(samples[i].Velocity.Y) <= FlatMaxVerticalSpeed
        && Math.Abs(samples[i + 1].Velocity.Y) <= FlatMaxVerticalSpeed;

    private static List<SpeedBand> Bands(List<(double Speed, double Value)> points, double quantile) =>
        [.. points
            .GroupBy(p => Math.Floor(p.Speed / BandWidthKmh))
            .OrderBy(g => g.Key)
            .Select(g => new SpeedBand(g.Key * BandWidthKmh, (g.Key + 1) * BandWidthKmh, Quantile([.. g.Select(p => p.Value)], quantile), g.Count()))];

    /// <summary>The value below which <paramref name="q"/> of the values lie (0.5 = median, averaging the middle two).</summary>
    private static double Quantile(List<double> values, double q)
    {
        values.Sort();
        if (q == Median)
        {
            var mid = values.Count / 2;
            return values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2;
        }
        return values[Math.Min(values.Count - 1, (int)Math.Floor(q * values.Count))];
    }
}
