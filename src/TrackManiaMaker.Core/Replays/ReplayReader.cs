using GBX.NET;
using GBX.NET.Engines.Game;
using GBX.NET.Engines.Scene;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Maps;

namespace TrackManiaMaker.Core.Replays;

/// <summary>A 3D vector in metres or metres per second; the game's y axis points up.</summary>
public readonly record struct Vec3(double X, double Y, double Z)
{
    public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

    /// <summary>Length of the horizontal part (x, z).</summary>
    public double Horizontal => Math.Sqrt(X * X + Z * Z);

    /// <summary>The grid cell this position lies in, for cells <paramref name="width"/> (x, z) and <paramref name="height"/> (y) metres big.</summary>
    public GridCell Cell(double width, double height) => new((int)Math.Floor(X / width), (int)Math.Floor(Y / height), (int)Math.Floor(Z / width));
}

/// <summary>The car's rotation as a unit quaternion (the game's axes: y up).</summary>
public readonly record struct Quat(double X, double Y, double Z, double W)
{
    /// <summary>This rotation applied to <paramref name="v"/>.</summary>
    public Vec3 Rotate(Vec3 v)
    {
        // v + 2w(q × v) + 2 q × (q × v)
        var (cx, cy, cz) = (Y * v.Z - Z * v.Y, Z * v.X - X * v.Z, X * v.Y - Y * v.X);
        var (dx, dy, dz) = (Y * cz - Z * cy, Z * cx - X * cz, X * cy - Y * cx);
        return new Vec3(v.X + 2 * (W * cx + dx), v.Y + 2 * (W * cy + dy), v.Z + 2 * (W * cz + dz));
    }
}

/// <summary>One wheel: touching the ground, sliding, and its suspension's travel (the game's dampen length).</summary>
public readonly record struct WheelSample(bool OnGround, bool Sliding, double Damper);

/// <summary>
/// How the car lies and moves about itself (decision 184: how it lands): its rotation, spin (rad/s), sideways speed (as the
/// game stores it) and its wheels, front left, front right, rear right, rear left.
/// </summary>
public sealed record CarAttitude(Quat Rotation, Vec3 AngularVelocity, double SideSpeed, IReadOnlyList<WheelSample> Wheels);

/// <summary>
/// One recorded moment of a run: time since the start (s), the car's position (m) and
/// velocity (m/s), and the driver's input (gas and brake 0–1, steer −1…1); <see cref="Attitude"/> when the replay has it.
/// </summary>
public sealed record CarSample(double Time, Vec3 Position, Vec3 Velocity, double Gas, double Brake, double Steer, CarAttitude? Attitude = null)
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
    IReadOnlyList<CarSample> Samples)
{
    /// <summary>The samples up to the finish (the car is no longer driven after it), with a hair of slack for the last one.</summary>
    public IReadOnlyList<CarSample> SamplesToFinish()
    {
        var end = RaceTime?.TotalSeconds ?? double.MaxValue;
        return [.. Samples.Where(s => s.Time <= end + 0.05)];
    }
}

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
                car?.Gas ?? 0, car?.Brake ?? 0, car?.Steer ?? 0,
                car is null ? null : new CarAttitude(
                    new Quat(car.Rotation.X, car.Rotation.Y, car.Rotation.Z, car.Rotation.W),
                    new Vec3(car.AngularVelocity.X, car.AngularVelocity.Y, car.AngularVelocity.Z),
                    car.SpeedSideward,
                    [
                        new(car.FLOnGround, car.FLIsSliding, car.FLDampenLen), new(car.FROnGround, car.FRIsSliding, car.FRDampenLen),
                        new(car.RROnGround, car.RRIsSliding, car.RRDampenLen), new(car.RLOnGround, car.RLIsSliding, car.RLDampenLen),
                    ])));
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
