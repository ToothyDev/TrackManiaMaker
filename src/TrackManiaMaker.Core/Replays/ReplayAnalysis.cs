namespace TrackManiaMaker.Core.Replays;

/// <summary>A measured value for a range of speeds: the median of <see cref="Count"/> samples.</summary>
public sealed record SpeedBand(double FromKmh, double ToKmh, double Value, int Count);

/// <summary>
/// Physics numbers measured from one run (decision 71): the highest speed, the in-air
/// gravity, and on flat road the full-throttle acceleration and the braking deceleration
/// by speed (m/s²). Null / empty when the run has no fitting moments.
/// </summary>
public sealed record ReplaySummary(
    double TopSpeedKmh,
    double? Gravity,
    int GravitySamples,
    IReadOnlyList<SpeedBand> Acceleration,
    IReadOnlyList<SpeedBand> Braking);

/// <summary>
/// Measures physics numbers from recorded samples (pure functions, decision 71). Each
/// sample's acceleration comes from its two neighbours (central difference), so a moment
/// counts only when the car does the same thing before and after it:
/// <list type="bullet">
/// <item><b>In the air:</b> falling faster than <see cref="AirborneMinFall"/> for at least
///   <see cref="AirborneMinRun"/> samples in a row; gravity = the median fall acceleration.</item>
/// <item><b>Flat road:</b> hardly any vertical speed or vertical acceleration.</item>
/// <item><b>Full throttle:</b> gas only, no brake, no steering. <b>Braking:</b> brake only, no gas.</item>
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

    /// <summary>Width of the speed bands in km/h.</summary>
    public const double BandWidthKmh = 25;

    public static ReplaySummary Summarize(IReadOnlyList<CarSample> samples)
    {
        var n = samples.Count;
        var accel = new double[n];
        var vertical = new double[n];
        for (var i = 1; i + 1 < n; i++)
        {
            var dt = samples[i + 1].Time - samples[i - 1].Time;
            if (dt <= 0)
                continue;
            accel[i] = (samples[i + 1].Velocity.Length - samples[i - 1].Velocity.Length) / dt;
            vertical[i] = (samples[i + 1].Velocity.Y - samples[i - 1].Velocity.Y) / dt;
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

        var throttle = new List<(double Speed, double Value)>();
        var braking = new List<(double Speed, double Value)>();
        for (var i = 1; i + 1 < n; i++)
        {
            if (!Flat(samples, vertical, i))
                continue;
            var window = new[] { samples[i - 1], samples[i], samples[i + 1] };
            var speed = samples[i].SpeedKmh;
            if (window.All(s => s.Gas >= 0.99 && s.Brake <= 0.01 && Math.Abs(s.Steer) <= 0.01))
                throttle.Add((speed, accel[i]));
            else if (window.All(s => s.Brake >= 0.99 && s.Gas <= 0.01))
                braking.Add((speed, -accel[i]));
        }

        return new ReplaySummary(
            n == 0 ? 0 : samples.Max(s => s.SpeedKmh),
            falling.Count == 0 ? null : Median(falling),
            falling.Count,
            Bands(throttle),
            Bands(braking));
    }

    private static bool Flat(IReadOnlyList<CarSample> samples, double[] vertical, int i) =>
        Math.Abs(vertical[i]) <= FlatMaxVerticalAcceleration
        && Math.Abs(samples[i - 1].Velocity.Y) <= FlatMaxVerticalSpeed
        && Math.Abs(samples[i].Velocity.Y) <= FlatMaxVerticalSpeed
        && Math.Abs(samples[i + 1].Velocity.Y) <= FlatMaxVerticalSpeed;

    private static List<SpeedBand> Bands(List<(double Speed, double Value)> points) =>
        [.. points
            .GroupBy(p => Math.Floor(p.Speed / BandWidthKmh))
            .OrderBy(g => g.Key)
            .Select(g => new SpeedBand(g.Key * BandWidthKmh, (g.Key + 1) * BandWidthKmh, Median([.. g.Select(p => p.Value)]), g.Count()))];

    private static double Median(List<double> values)
    {
        values.Sort();
        var mid = values.Count / 2;
        return values.Count % 2 == 1 ? values[mid] : (values[mid - 1] + values[mid]) / 2;
    }
}
