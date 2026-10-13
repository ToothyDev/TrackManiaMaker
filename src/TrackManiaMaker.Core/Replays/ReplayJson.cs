using System.Text.Json;

namespace TrackManiaMaker.Core.Replays;

/// <summary>
/// Writes a replay's measured numbers and its samples as stable JSON (same replay → same
/// bytes; decimals rounded to 3 places). Only the car's movement and the map's name are
/// written, no game content.
/// </summary>
public static class ReplayJson
{
    public static byte[] Write(ReplayInfo replay, ReplaySummary summary)
    {
        return JsonFormat.Write(w =>
        {
            w.WriteStartObject();
            w.WriteNumber("formatVersion", 1);
            w.WriteString("tool", $"{AppInfo.Name} analyze-replay");
            if (replay.Map is { } map)
            {
                w.WriteStartObject("map");
                w.WriteString("name", map.Name);
                w.WriteString("environment", map.Environment);
                if (map.AuthorTime is { } at)
                    w.WriteRounded("authorTime", at.TotalSeconds, 3);
                w.WriteEndObject();
            }
            if (replay.Driver is not null)
                w.WriteString("driver", replay.Driver);
            if (replay.RaceTime is { } rt)
                w.WriteRounded("raceTime", rt.TotalSeconds, 3);
            w.WriteStartArray("checkpoints");
            foreach (var cp in replay.Checkpoints)
                w.WriteNumberValue(Math.Round(cp.TotalSeconds, 3));
            w.WriteEndArray();
            w.WriteRounded("samplePeriod", replay.SamplePeriod, 3);

            w.WriteStartObject("measured");
            w.WriteNumber("runs", summary.Runs);
            w.WriteRounded("topSpeedKmh", summary.TopSpeedKmh, 3);
            if (summary.Gravity is { } g)
                w.WriteRounded("gravity", g, 3);
            w.WriteNumber("gravitySamples", summary.GravitySamples);
            Bands(w, "acceleration", summary.Acceleration);
            Bands(w, "braking", summary.Braking);
            Bands(w, "cornering", summary.Cornering);
            w.WriteEndObject();

            w.WriteStartArray("samples");
            foreach (var s in replay.Samples)
            {
                w.WriteStartObject();
                w.WriteRounded("t", s.Time, 3);
                w.WriteRounded("x", s.Position.X, 3);
                w.WriteRounded("y", s.Position.Y, 3);
                w.WriteRounded("z", s.Position.Z, 3);
                w.WriteRounded("vx", s.Velocity.X, 3);
                w.WriteRounded("vy", s.Velocity.Y, 3);
                w.WriteRounded("vz", s.Velocity.Z, 3);
                w.WriteRounded("kmh", s.SpeedKmh, 3);
                w.WriteRounded("gas", s.Gas, 3);
                w.WriteRounded("brake", s.Brake, 3);
                w.WriteRounded("steer", s.Steer, 3);
                if (s.Attitude is { } a)
                {
                    // How the car lies (decision 183): rotation, spin (rad/s), wheels down and sliding (front left, front right,
                    // rear right, rear left: "1101"), and how far it points away from its path, horizontally (degrees).
                    w.WriteStartArray("rotation");
                    foreach (var c in new[] { a.Rotation.X, a.Rotation.Y, a.Rotation.Z, a.Rotation.W })
                        w.WriteNumberValue(Math.Round(c, 4));
                    w.WriteEndArray();
                    w.WriteStartArray("spin");
                    foreach (var c in new[] { a.AngularVelocity.X, a.AngularVelocity.Y, a.AngularVelocity.Z })
                        w.WriteNumberValue(Math.Round(c, 3));
                    w.WriteEndArray();
                    w.WriteString("wheelsDown", string.Concat(a.Wheels.Select(x => x.OnGround ? '1' : '0')));
                    w.WriteString("wheelsSliding", string.Concat(a.Wheels.Select(x => x.Sliding ? '1' : '0')));
                    w.WriteRounded("slipDegrees", ReplayAnalysis.Slip(s), 3);
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        });
    }

    /// <summary>The pooled numbers of many replays (a folder), with one line per replay used.</summary>
    public static byte[] WritePooled(IReadOnlyList<(string File, ReplayInfo Replay)> runs, IReadOnlyList<(string File, string Reason)> skipped, ReplaySummary summary)
    {
        return JsonFormat.Write(w =>
        {
            w.WriteStartObject();
            w.WriteNumber("formatVersion", 1);
            w.WriteString("tool", $"{AppInfo.Name} analyze-replay");
            w.WriteStartObject("measured");
            w.WriteNumber("runs", summary.Runs);
            w.WriteRounded("topSpeedKmh", summary.TopSpeedKmh, 3);
            if (summary.Gravity is { } g)
                w.WriteRounded("gravity", g, 3);
            w.WriteNumber("gravitySamples", summary.GravitySamples);
            Bands(w, "acceleration", summary.Acceleration);
            Bands(w, "braking", summary.Braking);
            Bands(w, "cornering", summary.Cornering);
            w.WriteEndObject();
            w.WriteStartArray("replays");
            foreach (var (file, replay) in runs)
            {
                w.WriteStartObject();
                w.WriteString("file", file);
                if (replay.Map is { } map)
                    w.WriteString("map", map.Name);
                if (replay.RaceTime is { } rt)
                    w.WriteRounded("raceTime", rt.TotalSeconds, 3);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("skipped");
            foreach (var (file, reason) in skipped)
            {
                w.WriteStartObject();
                w.WriteString("file", file);
                w.WriteString("reason", reason);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        });
    }

    private static void Bands(Utf8JsonWriter w, string name, IReadOnlyList<SpeedBand> bands)
    {
        w.WriteStartArray(name);
        foreach (var b in bands)
        {
            w.WriteStartObject();
            w.WriteRounded("fromKmh", b.FromKmh, 3);
            w.WriteRounded("toKmh", b.ToKmh, 3);
            w.WriteRounded("value", b.Value, 3);
            w.WriteNumber("samples", b.Count);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }
}
