using System.Text.Encodings.Web;
using System.Text.Json;

namespace TrackManiaMaker.Core.Physics;

/// <summary>Writes a simulated run as stable JSON (same run → same bytes; numbers rounded to 0.1).</summary>
public static class SpeedProfileJson
{
    public static byte[] Write(SpeedProfile profile, IReadOnlyList<string> pieceBlocks)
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
            if (double.IsFinite(profile.Seconds))
                Number(w, "estimatedSeconds", profile.Seconds, 2);
            Number(w, "metres", profile.Metres);
            w.WriteStartArray("pieces");
            foreach (var p in profile.Pieces)
            {
                w.WriteStartObject();
                w.WriteNumber("pieceIndex", p.PieceIndex);
                w.WriteString("block", pieceBlocks[p.PieceIndex]);
                Number(w, "entryKmh", p.EntryKmh);
                Number(w, "exitKmh", p.ExitKmh);
                Number(w, "minKmh", p.MinKmh);
                Number(w, "maxKmh", p.MaxKmh);
                if (p.LimitKmh < 999)
                    Number(w, "limitKmh", p.LimitKmh);
                Number(w, "seconds", p.Seconds, 2);
                Number(w, "metres", p.Metres);
                if (p.AirborneMetres > 0)
                    Number(w, "airborneMetres", p.AirborneMetres);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("flights");
            foreach (var f in profile.Flights)
            {
                w.WriteStartObject();
                w.WriteNumber("takeoffPiece", f.TakeoffPiece);
                Number(w, "takeoffKmh", f.SpeedKmh);
                Number(w, "metres", f.Metres);
                Number(w, "heightMetres", f.Height);
                if (f.Jump)
                    w.WriteBoolean("jump", true);
                if (f.LandingPiece is { } landing)
                {
                    w.WriteNumber("landingPiece", landing);
                    Number(w, "landingKmh", f.LandingKmh);
                    if (f.Gap)
                        Number(w, "landingDegrees", f.LandingAngle);
                    Number(w, "slipDegrees", f.Slip);
                    Number(w, "impactMs", f.Impact);
                }
                if (f.CurveHit is { } curve)
                {
                    w.WriteNumber("curvePiece", curve);
                    Number(w, "curveGapMetres", f.CurveGap);
                    Number(w, "settleMetres", f.CurveRoom);
                }
                if (f.GateMissed is { } gate)
                {
                    w.WriteNumber("gateMissedPiece", gate);
                    Number(w, "gateHeightMetres", f.GateHeight);
                }
                if (f.RingMissed is { } ring)
                {
                    w.WriteNumber("ringMissedPiece", ring);
                    Number(w, "ringOffsetMetres", f.RingOffset);
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        buffer.WriteByte((byte)'\n');
        return buffer.ToArray();
    }

    private static void Number(Utf8JsonWriter w, string name, double value, int digits = 1) => w.WriteNumber(name, Math.Round(value, digits));
}
