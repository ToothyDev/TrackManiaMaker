using GBX.NET;
using GBX.NET.Engines.Game;
using GBX.NET.Engines.Scene;
using TrackManiaMaker.Core.Maps;

namespace TrackManiaMaker.Core.Replays;

/// <summary>A 3D vector in metres or metres per second; the game's y axis points up.</summary>
public readonly record struct Vec3(double X, double Y, double Z)
{
    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

    /// <summary>Length of the horizontal part (x, z).</summary>
    public double Horizontal => Math.Sqrt(X * X + Z * Z);
}

/// <summary>
/// One recorded moment of a run: time since the start (s), the car's position (m) and
/// velocity (m/s), and the driver's input (gas and brake 0–1, steer −1…1).
/// </summary>
public sealed record CarSample(double Time, Vec3 Position, Vec3 Velocity, double Gas, double Brake, double Steer)
{
    /// <summary>Speed in km/h.</summary>
    public double SpeedKmh => Velocity.Length * 3.6;
}

/// <summary>What a replay tells us: the map it was driven on, the race and checkpoint times, and the car's samples.</summary>
public sealed record ReplayInfo(
    MapInfo? Map,
    string? Driver,
    TimeSpan? RaceTime,
    IReadOnlyList<TimeSpan> Checkpoints,
    double SamplePeriod,
    IReadOnlyList<CarSample> Samples);

/// <summary>
/// Reads TMNF replays (.Replay.Gbx): the first ghost's recorded samples, which the game
/// stores 10 times a second (decision 70). This is how physics numbers are measured.
/// </summary>
public static class ReplayReader
{
    public static ReplayInfo Read(string path)
    {
        GbxSetup.Ensure();
        var replay = Gbx.ParseNode<CGameCtnReplayRecord>(path);
        var ghost = replay.GetGhosts().FirstOrDefault()
            ?? throw new InvalidDataException("The replay has no ghost.");
        var data = ghost.SampleData
            ?? throw new InvalidDataException("The replay's ghost has no recorded samples.");

        var samples = new List<CarSample>();
        foreach (var s in data.Samples)
        {
            var car = s as CSceneVehicleCar.Sample;
            samples.Add(new CarSample(
                s.Time.TotalSeconds,
                new Vec3(s.Position.X, s.Position.Y, s.Position.Z),
                new Vec3(s.Velocity.X, s.Velocity.Y, s.Velocity.Z),
                car?.Gas ?? 0, car?.Brake ?? 0, car?.Steer ?? 0));
        }

        return new ReplayInfo(
            replay.Challenge is { } map ? MapReader.ToInfo(map) : null,
            ghost.GhostNickname ?? ghost.GhostLogin,
            ghost.RaceTime is { } t ? TimeSpan.FromMilliseconds(t.TotalMilliseconds) : null,
            [.. (ghost.Checkpoints ?? []).Where(c => c.Time is not null).Select(c => TimeSpan.FromMilliseconds(c.Time!.Value.TotalMilliseconds))],
            data.SamplePeriod.TotalSeconds,
            samples);
    }
}
