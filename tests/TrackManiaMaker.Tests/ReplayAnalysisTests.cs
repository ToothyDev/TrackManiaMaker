using TrackManiaMaker.Core.Replays;

namespace TrackManiaMaker.Tests;

public class ReplayAnalysisTests
{
    private const double Dt = 0.1;

    /// <summary>A run along +Z sampled every 0.1 s, from a function giving (height, vertical speed, forward speed) per time.</summary>
    private static List<CarSample> Run(int count, Func<double, (double Y, double Vy, double V)> motion, double gas = 1, double brake = 0, double steer = 0) =>
        [.. Enumerable.Range(0, count).Select(i =>
        {
            var t = i * Dt;
            var (y, vy, v) = motion(t);
            return new CarSample(t, new Vec3(0, y, 0), new Vec3(0, vy, v), gas, brake, steer);
        })];

    [Fact]
    public void FullThrottleOnFlatRoad_GivesTheAccelerationBySpeed()
    {
        var samples = Run(18, t => (9, 0, 12 * t)); // 12 m/s² from standstill: 0 → 73 km/h

        var summary = ReplayAnalysis.Summarize(samples);

        Assert.Equal([0.0, 25, 50], summary.Acceleration.Select(b => b.FromKmh));
        Assert.All(summary.Acceleration, b => Assert.Equal(12, b.Value, 6));
        Assert.Empty(summary.Braking);
        Assert.Null(summary.Gravity);
    }

    [Fact]
    public void BrakingOnFlatRoad_GivesTheDecelerationBySpeed()
    {
        var samples = Run(10, t => (9, 0, 50 - 20 * t), gas: 0, brake: 1); // 180 → 108 km/h

        var summary = ReplayAnalysis.Summarize(samples);

        Assert.Empty(summary.Acceleration);
        Assert.NotEmpty(summary.Braking);
        Assert.All(summary.Braking, b => Assert.Equal(20, b.Value, 6));
    }

    [Fact]
    public void FreeFall_GivesTheGravity()
    {
        var samples = Run(12, t => (50 - 12 * t * t, -24 * t, 40)); // falling at 24 m/s²

        var summary = ReplayAnalysis.Summarize(samples);

        Assert.Equal(24, summary.Gravity!.Value, 6);
        Assert.Equal(10, summary.GravitySamples);
    }

    [Fact]
    public void SteeringOrSlopes_AreNotCountedAsFlatThrottle()
    {
        var steering = Run(10, t => (9, 0, 12 * t), steer: 1);
        var climbing = Run(10, t => (9 + 2 * t, 2, 12 * t));

        Assert.Empty(ReplayAnalysis.Summarize(steering).Acceleration);
        Assert.Empty(ReplayAnalysis.Summarize(climbing).Acceleration);
    }

    [Fact]
    public void ShortDips_AreNotFreeFall()
    {
        var samples = Run(10, t => (9, t is > 0.25 and < 0.45 ? -3 : 0, 30)); // 2 samples of sharp vertical change

        Assert.Null(ReplayAnalysis.Summarize(samples).Gravity);
    }
}

/// <summary>The user's real replays (testdata/replays, decision 78).</summary>
public class RealReplayTests
{
    private static string Replay(string name) => Path.Combine(AppContext.BaseDirectory, "testdata", "replays", name);

    [Fact]
    public void PhysicsTestReplay_GivesTheMeasuredNumbers()
    {
        var replay = ReplayReader.Read(Replay("physics-test.Replay.Gbx"));

        Assert.Equal("TMMaker physics test", replay.Map!.Name);
        Assert.Equal(27.39, replay.RaceTime!.Value.TotalSeconds, 2);
        var s = ReplayAnalysis.Summarize(replay.Samples, replay.RaceTime.Value.TotalSeconds);
        Assert.Equal(24, s.Gravity!.Value, 0);
        Assert.Equal(15.8, s.Acceleration.First(b => b.FromKmh == 25).Value, 0);
        Assert.Equal(7.0, s.Acceleration.First(b => b.FromKmh == 250).Value, 0);
        Assert.InRange(s.TopSpeedKmh, 330, 345);
    }

    /// <summary>The samples carry how the car lies and its wheels (decision 183): driving off, upright on four wheels; in the air, on none.</summary>
    [Fact]
    public void Replay_ReadsTheCarsAttitude()
    {
        var replay = ReplayReader.Read(Replay("physics-test.Replay.Gbx"));

        Assert.All(replay.Samples, s => Assert.Equal(4, s.Attitude!.Wheels.Count));
        // (the first samples are the car dropping onto the start)
        var driving = replay.Samples.First(s => s.SpeedKmh > 50).Attitude!;
        Assert.All(driving.Wheels, w => Assert.True(w.OnGround && !w.Sliding));
        Assert.True(driving.Rotation.Rotate(new Vec3(0, 1, 0)).Y > 0.99, "upright");
        Assert.Contains(replay.Samples, s => s.Attitude!.Wheels.All(w => !w.OnGround));
        Assert.InRange(ReplayAnalysis.Slip(replay.Samples.First(s => s.SpeedKmh > 50)), 0, 5);
    }

    /// <summary>The user drove TrackMaster's 014 in 23.64 s; the careful simulated run is close.</summary>
    [Fact]
    public void TrackMasterReplay_MatchesTheSimulation()
    {
        var replay = ReplayReader.Read(Replay("trackmaster-014.Replay.Gbx"));
        var spec = TrackManiaMaker.Core.Maps.MapImporter.Import(replay.Map!, ValidatorTestData.Stadium);

        var simulated = TrackManiaMaker.Core.Physics.TrackPhysics.Simulate(spec, ValidatorTestData.Stadium, PhysicsTestData.Table)!.Seconds;

        Assert.Equal(23.64, replay.RaceTime!.Value.TotalSeconds, 2);
        Assert.InRange(simulated, 23.64 * 0.9, 23.64 * 1.1);
    }
}
