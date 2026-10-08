using System.Text.Encodings.Web;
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
        var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions
        {
            Indented = true,
            IndentSize = 2,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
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
                    Number(w, "authorTime", at.TotalSeconds);
                w.WriteEndObject();
            }
            if (replay.Driver is not null)
                w.WriteString("driver", replay.Driver);
            if (replay.RaceTime is { } rt)
                Number(w, "raceTime", rt.TotalSeconds);
            w.WriteStartArray("checkpoints");
            foreach (var cp in replay.Checkpoints)
                w.WriteNumberValue(Math.Round(cp.TotalSeconds, 3));
            w.WriteEndArray();
            Number(w, "samplePeriod", replay.SamplePeriod);

            w.WriteStartObject("measured");
            w.WriteNumber("runs", summary.Runs);
            Number(w, "topSpeedKmh", summary.TopSpeedKmh);
            if (summary.Gravity is { } g)
                Number(w, "gravity", g);
            w.WriteNumber("gravitySamples", summary.GravitySamples);
            Bands(w, "acceleration", summary.Acceleration);
            Bands(w, "braking", summary.Braking);
            Bands(w, "cornering", summary.Cornering);
            w.WriteEndObject();

            w.WriteStartArray("samples");
            foreach (var s in replay.Samples)
            {
                w.WriteStartObject();
                Number(w, "t", s.Time);
                Number(w, "x", s.Position.X);
                Number(w, "y", s.Position.Y);
                Number(w, "z", s.Position.Z);
                Number(w, "vx", s.Velocity.X);
                Number(w, "vy", s.Velocity.Y);
                Number(w, "vz", s.Velocity.Z);
                Number(w, "kmh", s.SpeedKmh);
                Number(w, "gas", s.Gas);
                Number(w, "brake", s.Brake);
                Number(w, "steer", s.Steer);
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
                    Number(w, "slipDegrees", ReplayAnalysis.Slip(s));
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        buffer.WriteByte((byte)'\n');
        return buffer.ToArray();
    }

    /// <summary>The pooled numbers of many replays (a folder), with one line per replay used.</summary>
    public static byte[] WritePooled(IReadOnlyList<(string File, ReplayInfo Replay)> runs, IReadOnlyList<(string File, string Reason)> skipped, ReplaySummary summary)
    {
        var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions
        {
            Indented = true,
            IndentSize = 2,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            w.WriteStartObject();
            w.WriteNumber("formatVersion", 1);
            w.WriteString("tool", $"{AppInfo.Name} analyze-replay");
            w.WriteStartObject("measured");
            w.WriteNumber("runs", summary.Runs);
            Number(w, "topSpeedKmh", summary.TopSpeedKmh);
            if (summary.Gravity is { } g)
                Number(w, "gravity", g);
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
                    Number(w, "raceTime", rt.TotalSeconds);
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
        }
        buffer.WriteByte((byte)'\n');
        return buffer.ToArray();
    }

    private static void Bands(Utf8JsonWriter w, string name, IReadOnlyList<SpeedBand> bands)
    {
        w.WriteStartArray(name);
        foreach (var b in bands)
        {
            w.WriteStartObject();
            Number(w, "fromKmh", b.FromKmh);
            Number(w, "toKmh", b.ToKmh);
            Number(w, "value", b.Value);
            w.WriteNumber("samples", b.Count);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    private static void Number(Utf8JsonWriter w, string name, double value) => w.WriteNumber(name, Math.Round(value, 3));
}
