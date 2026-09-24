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
            Number(w, "topSpeedKmh", summary.TopSpeedKmh);
            if (summary.Gravity is { } g)
                Number(w, "gravity", g);
            w.WriteNumber("gravitySamples", summary.GravitySamples);
            Bands(w, "acceleration", summary.Acceleration);
            Bands(w, "braking", summary.Braking);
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
