using System.Text.Json;

namespace TrackManiaMaker.Core.Physics;

/// <summary>Writes a simulated run as stable JSON (same run → same bytes; numbers rounded to 0.1).</summary>
public static class SpeedProfileJson
{
    public static byte[] Write(SpeedProfile profile, IReadOnlyList<string> pieceBlocks)
    {
        return JsonFormat.Write(w =>
        {
            w.WriteStartObject();
            if (double.IsFinite(profile.Seconds))
                w.WriteRounded("estimatedSeconds", profile.Seconds, 2);
            w.WriteRounded("metres", profile.Metres, 1);
            w.WriteStartArray("pieces");
            foreach (var p in profile.Pieces)
            {
                w.WriteStartObject();
                w.WriteNumber("pieceIndex", p.PieceIndex);
                w.WriteString("block", pieceBlocks[p.PieceIndex]);
                w.WriteRounded("entryKmh", p.EntryKmh, 1);
                w.WriteRounded("exitKmh", p.ExitKmh, 1);
                w.WriteRounded("minKmh", p.MinKmh, 1);
                w.WriteRounded("maxKmh", p.MaxKmh, 1);
                if (p.LimitKmh < 999)
                    w.WriteRounded("limitKmh", p.LimitKmh, 1);
                w.WriteRounded("seconds", p.Seconds, 2);
                w.WriteRounded("metres", p.Metres, 1);
                if (p.AirborneMetres > 0)
                    w.WriteRounded("airborneMetres", p.AirborneMetres, 1);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("flights");
            foreach (var f in profile.Flights)
            {
                w.WriteStartObject();
                w.WriteNumber("takeoffPiece", f.TakeoffPiece);
                w.WriteRounded("takeoffKmh", f.SpeedKmh, 1);
                w.WriteRounded("metres", f.Metres, 1);
                w.WriteRounded("heightMetres", f.Height, 1);
                if (f.Jump)
                    w.WriteBoolean("jump", true);
                if (f.LandingPiece is { } landing)
                {
                    w.WriteNumber("landingPiece", landing);
                    w.WriteRounded("landingKmh", f.LandingKmh, 1);
                    w.WriteRounded("landingDegrees", f.LandingAngle, 1);
                    w.WriteRounded("intoRoadMs", f.IntoRoad, 1);
                    w.WriteRounded("slipDegrees", f.Slip, 1);
                    w.WriteRounded("impactMs", f.Impact, 1);
                }
                if (f.CurveHit is { } curve)
                {
                    w.WriteNumber("curvePiece", curve);
                    w.WriteRounded("curveGapMetres", f.CurveGap, 1);
                    w.WriteRounded("settleMetres", f.CurveRoom, 1);
                }
                if (f.GateMissed is { } gate)
                {
                    w.WriteNumber("gateMissedPiece", gate);
                    w.WriteRounded("gateHeightMetres", f.GateHeight, 1);
                }
                if (f.RingMissed is { } ring)
                {
                    w.WriteNumber("ringMissedPiece", ring);
                    if (double.IsFinite(f.RingOffset))
                        w.WriteRounded("ringOffsetMetres", f.RingOffset, 1);
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        });
    }
}
