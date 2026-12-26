using System.Text.Json.Nodes;
using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Physics;

namespace TrackManiaMaker.Core.Validation.Checks;

/// <summary>
/// Tasks 7.3–7.5: simulates a natural run (<see cref="SpeedSimulation"/>) and reports where it
/// breaks a physics rule (decision 76):
/// <list type="bullet">
/// <item><c>physics.landing</c> — a flight passes over a curve or diagonal (task 8.14) or lands too close before one
///   (on the takeoff piece);</item>
/// <item><c>physics.landing-speed</c> — a flight passes over road it would have to steer or
///   brake for, or lands with too little road to brake down to what follows (task 8.14; on the
///   takeoff piece);</item>
/// <item><c>physics.gate-overflight</c> — a flight passes a checkpoint or the finish higher
///   than the gate (on the takeoff piece);</item>
/// <item><c>physics.area-takeoff</c> — the car takes off inside a platform area (decision 105:
///   full-speed maps keep the car on the floor there; a downward slope taken straight on at
///   speed throws it far through the air);</item>
/// <item><c>physics.curve-speed</c> — the car arrives at a curve faster than it can be taken,
///   because it couldn't brake in time (e.g. in the air);</item>
/// <item><c>physics.min-speed</c> — a block with a minimum speed (loops) is entered too slowly;</item>
/// <item><c>physics.stuck</c> — the car can't climb a piece (nothing behind it is judged: the car never gets there);</item>
/// <item><c>physics.jump-short</c> — a jump over a gap (task 9.5) doesn't reach the road beyond it
///   with margin (at the <c>jumpSpeed</c> share of its takeoff speed), or not at all;</item>
/// <item><c>physics.landing-angle</c> — off a crest it can't brake for in time, or off a launch, the car meets the road steeper than
///   <c>flightLandingAngle</c> (decision 216);</item>
/// <item><c>physics.uphill-landing</c> — the same where the car hits climbing road harder than <c>uphillLandingSpeed</c> (decision 230);</item>
/// <item><c>physics.jump-landing</c> — after a gap the car meets the road steeper than
///   <c>landingAngle</c>: a rough landing;</item>
/// <item><c>physics.jump-blocked</c> — over a gap the car flies into a cell another piece fills, or anywhere on a jump's flight into an area's border wall.</item>
/// <item><c>physics.jump-ring</c> — a jump doesn't fly through the opening of a ring checkpoint (task 9.17), at its
///   takeoff speed or at the <c>jumpSpeed</c> share of it (on the ring's piece).</item>
/// </list>
/// A track with turbo roulettes must pass with them at their weakest and strongest too (decision 220); an error only
/// such a run gives says so (<c>actual.boost</c>).
/// Runs only with a physics table and only on tracks whose geometry is sound (every piece
/// known and joined, start first, finish last); otherwise the geometry errors come first.
/// </summary>
public static class PhysicsCheck
{
    public static void Run(ValidationContext context)
    {
        if (context.Physics is not { } physics || context.Errors.Count > 0)
            return;
        var blocks = context.Blocks;
        if (blocks.Count < 2 || blocks[0]?.Role != BlockRole.Start || blocks[^1]?.Role != BlockRole.Finish)
            return;

        var profile = TrackPhysics.Simulate([.. blocks.Select(b => b!)], context.Placed, context.Path, physics, context.Variants,
            TrackPhysics.Walls(context.Layouts.Select((l, i) => (l, i)).Where(a => a.l is not null)
                .Select(a => (a.l!, context.Spec.Pieces[a.i], a.i, AreaBorders.Jumped(a.i, context.Path))),
                context.Placed.SelectMany(p => p?.Cells ?? []).ToHashSet().Contains, context.Catalog.Grid), context.Terrain?.Solid());
        if (profile is null)
            return;
        context.Profile = profile;
        foreach (var problem in profile.Problems)
            context.Errors.Add(WithBoost(Issue(problem, context, physics), problem.Boost));
    }

    /// <summary>Says so when only a run with the roulettes at their weakest or strongest breaks the rule (decision 220).</summary>
    private static ValidationIssue WithBoost(ValidationIssue issue, BoostCase boost)
    {
        if (boost == BoostCase.Typical)
            return issue;
        var name = boost == BoostCase.Weakest ? "weakest" : "strongest";
        var actual = issue.Actual ?? [];
        actual["boost"] = name;
        return issue with { Message = $"{issue.Message} This happens when the turbo roulettes before it boost at their {name}.", Actual = actual };
    }

    private static ValidationIssue Issue(PhysicsProblem p, ValidationContext context, PhysicsTable physics)
    {
        var path = ValidationContext.PiecePath(p.PieceIndex);
        var id = context.Blocks[p.PieceIndex]!.Id;
        switch (p.Kind)
        {
            case "landing":
            {
                var f = p.Flight!;
                // The road the car needs to settle after touching down (decision 183): more the more it lands sideways or hard.
                var need = f.CurveRoom;
                var what = f.StuntHit ? "stunt" : "curve or diagonal";
                var touchdown = f.Slip > 0 || f.Impact > 0 ? $", touching down about {R(f.Slip)}° sideways and {R(f.Impact)} m/s into the road" : "";
                var where = f.CurveGap < 0
                    ? $"flies over the {what} at piece {f.CurveHit}"
                    : $"lands {R(f.CurveGap)} m before the {what} at piece {f.CurveHit} (needs {R(need)} m of road to settle{touchdown})";
                return new ValidationIssue("physics.landing",
                    $"Piece {p.PieceIndex} ('{id}'): at {R(f.SpeedKmh)} km/h the car takes off here and {where}. " +
                    $"Add straight road before the {what}, or make the car slower here.",
                    p.PieceIndex, path,
                    Expected: new() { ["settleMetres"] = R(need) },
                    Actual: new() { ["takeoffKmh"] = R(f.SpeedKmh), ["flightMetres"] = R(f.Metres), ["curvePiece"] = f.CurveHit, ["curveGapMetres"] = R(f.CurveGap),
                        ["slipDegrees"] = R(f.Slip), ["impactMs"] = R(f.Impact) },
                    Delta: new() { ["metres"] = R(need - f.CurveGap) });
            }
            case "ride-landing":
            {
                var f = p.Flight!;
                var what = f.StuntHit ? "stunt" : "curve or diagonal";
                return new ValidationIssue("physics.ride-landing",
                    $"Piece {p.PieceIndex} ('{id}'): the car comes out of this stunt through the air and lands about {R(f.Slip)}° sideways and " +
                    $"{R(f.Impact)} m/s into the road, then needs {R(f.CurveRoom)} m of road to settle, but the {what} at piece {f.CurveHit} starts " +
                    $"{R(f.CurveGap)} m after it. Add straight road after the stunt.",
                    p.PieceIndex, path,
                    Expected: new() { ["settleMetres"] = R(f.CurveRoom) },
                    Actual: new() { ["curvePiece"] = f.CurveHit, ["curveGapMetres"] = R(f.CurveGap) },
                    Delta: new() { ["metres"] = R(f.CurveRoom - f.CurveGap) });
            }
            case "landing-speed":
            {
                var f = p.Flight!;
                var where = f.LandingPiece is null || f.SpeedHit < f.LandingPiece
                    ? $"flies over piece {f.SpeedHit} at {R(p.ActualKmh)} km/h, where the road allows only {R(p.LimitKmh)} km/h (no steering in the air)"
                    : $"lands at {R(p.ActualKmh)} km/h with too little road to brake for piece {f.SpeedHit} (it would have to land at {R(p.LimitKmh)} km/h at most)";
                return new ValidationIssue("physics.landing-speed",
                    $"Piece {p.PieceIndex} ('{id}'): at {R(f.SpeedKmh)} km/h the car takes off here and {where}. " +
                    "Add straight road after the landing, or end the track here (fly into the finish).",
                    p.PieceIndex, path,
                    Expected: new() { ["maxKmh"] = R(p.LimitKmh) },
                    Actual: new() { ["takeoffKmh"] = R(f.SpeedKmh), ["flightMetres"] = R(f.Metres), ["kmh"] = R(p.ActualKmh), ["limitPiece"] = f.SpeedHit },
                    Delta: new() { ["kmh"] = R(p.ActualKmh - p.LimitKmh) });
            }
            case "landing-angle":
            {
                var f = p.Flight!;
                var max = physics.Margins.FlightLandingAngle!.Value;
                return new ValidationIssue("physics.landing-angle",
                    $"Piece {p.PieceIndex} ('{id}'): the car takes off here at {R(f.SpeedKmh)} km/h and meets the road of piece {f.LandingPiece} at {R(f.LandingAngle)}°, " +
                    $"steeper than a flight may land ({R(max)}° at most). Drop less, land on road that falls away (a slope down), or make the car slower here.",
                    p.PieceIndex, path,
                    Expected: new() { ["maxLandingDegrees"] = R(max) },
                    Actual: new() { ["takeoffKmh"] = R(f.SpeedKmh), ["landingPiece"] = f.LandingPiece, ["landingDegrees"] = R(f.LandingAngle) },
                    Delta: new() { ["degrees"] = R(f.LandingAngle - max) });
            }
            case "uphill-landing":
            {
                var f = p.Flight!;
                var max = physics.Margins.UphillLandingSpeed!.Value;
                return new ValidationIssue("physics.uphill-landing",
                    $"Piece {p.PieceIndex} ('{id}'): the car takes off here at {R(f.SpeedKmh)} km/h and hits the climbing road of piece {f.LandingPiece} at {R(f.IntoRoad)} m/s " +
                    $"straight into it, harder than it may ({R(max)} m/s at most), so it would be thrown up again. Land on level road before the climb, or make the car slower here.",
                    p.PieceIndex, path,
                    Expected: new() { ["maxIntoRoadMs"] = R(max) },
                    Actual: new() { ["takeoffKmh"] = R(f.SpeedKmh), ["landingPiece"] = f.LandingPiece, ["intoRoadMs"] = R(f.IntoRoad), ["landingDegrees"] = R(f.LandingAngle) },
                    Delta: new() { ["ms"] = R(f.IntoRoad - max) });
            }
            case "gate-overflight":
            {
                var f = p.Flight!;
                return new ValidationIssue("physics.gate-overflight",
                    $"Piece {p.PieceIndex} ('{id}'): at {R(f.SpeedKmh)} km/h the car takes off here and flies over the gate at piece {f.GateMissed} " +
                    $"{R(f.GateHeight)} m above the road, higher than the gate ({R(physics.GateHeight)} m), so it would miss it.",
                    p.PieceIndex, path,
                    Expected: new() { ["maxHeightMetres"] = R(physics.GateHeight) },
                    Actual: new() { ["takeoffKmh"] = R(f.SpeedKmh), ["gatePiece"] = f.GateMissed, ["heightMetres"] = R(f.GateHeight) },
                    Delta: new() { ["metres"] = R(f.GateHeight - physics.GateHeight) });
            }
            case "area-takeoff":
            {
                var f = p.Flight!;
                return new ValidationIssue("physics.area-takeoff",
                    $"Piece {p.PieceIndex} ('{id}'): at {R(f.SpeedKmh)} km/h the car takes off inside this area and flies {R(f.Metres)} m, " +
                    $"up to {R(f.Height)} m above the floor. The car must stay on the floor in an area: make it slower before the crest, " +
                    "or leave out the slope (a downward slope taken straight on is the usual cause).",
                    p.PieceIndex, path,
                    Expected: new() { ["maxHeightMetres"] = R(physics.BumpHeight) },
                    Actual: new() { ["takeoffKmh"] = R(f.SpeedKmh), ["flightMetres"] = R(f.Metres), ["heightMetres"] = R(f.Height) },
                    Delta: new() { ["metres"] = R(f.Height - physics.BumpHeight) });
            }
            case "curve-speed":
                return new ValidationIssue("physics.curve-speed",
                    $"Piece {p.PieceIndex} ('{id}'): the car arrives at {R(p.ActualKmh)} km/h but the curve can only be taken at {R(p.LimitKmh)} km/h, " +
                    "and there is no road left to brake on.",
                    p.PieceIndex, path,
                    Expected: new() { ["maxKmh"] = R(p.LimitKmh) },
                    Actual: new() { ["kmh"] = R(p.ActualKmh) },
                    Delta: new() { ["kmh"] = R(p.ActualKmh - p.LimitKmh) });
            case "jump-short":
            {
                var f = p.Flight!;
                var need = double.IsPositiveInfinity(p.LimitKmh)
                    ? "no takeoff speed would get it there: lower the road after the gap, or shorten the gap"
                    : $"it would need {R(p.LimitKmh)} km/h at takeoff (the jump must still work {R(100 * (1 - physics.Margins.JumpSpeed.Value))} % slower)";
                return new ValidationIssue("physics.jump-short",
                    $"Piece {p.PieceIndex} ('{id}'): the car jumps here at {R(f.SpeedKmh)} km/h and doesn't safely reach the road of piece {f.ShortPiece} beyond the gap: {need}. " +
                    "If the pieces were meant to join, piece " + (p.PieceIndex + 1) + " must start right where this one ends.",
                    p.PieceIndex, path,
                    Expected: new() { ["minTakeoffKmh"] = double.IsPositiveInfinity(p.LimitKmh) ? null : R(p.LimitKmh) },
                    Actual: new() { ["takeoffKmh"] = R(f.SpeedKmh), ["landingPiece"] = f.ShortPiece },
                    Delta: double.IsPositiveInfinity(p.LimitKmh) ? null : new() { ["kmh"] = R(p.LimitKmh - f.SpeedKmh) });
            }
            case "jump-landing":
            {
                var f = p.Flight!;
                var max = physics.Margins.LandingAngle.Value;
                return new ValidationIssue("physics.jump-landing",
                    $"Piece {p.PieceIndex} ('{id}'): the car jumps here at {R(f.SpeedKmh)} km/h and meets the road of piece {f.LandingPiece} at {R(f.LandingAngle)}°, " +
                    $"steeper than a clean landing ({R(max)}° at most). Land on road that falls away (a slope down), drop less, or take off flatter.",
                    p.PieceIndex, path,
                    Expected: new() { ["maxLandingDegrees"] = R(max) },
                    Actual: new() { ["takeoffKmh"] = R(f.SpeedKmh), ["landingPiece"] = f.LandingPiece, ["landingDegrees"] = R(f.LandingAngle) },
                    Delta: new() { ["degrees"] = R(f.LandingAngle - max) });
            }
            case "jump-blocked":
            {
                var f = p.Flight!;
                var cell = f.Blocked!.Value;
                return new ValidationIssue("physics.jump-blocked",
                    $"Piece {p.PieceIndex} ('{id}'): the car takes off here at {R(f.SpeedKmh)} km/h and flies into cell ({cell.X}, {cell.Y}, {cell.Z}), " +
                    (f.BlockedByWall ? $"where the border wall of area piece {f.BlockedPiece} stands. " : $"which piece {f.BlockedPiece} fills. ") +
                    "Keep the car's way through the air free.",
                    p.PieceIndex, path,
                    Actual: new() { ["takeoffKmh"] = R(f.SpeedKmh), ["blockedPiece"] = f.BlockedPiece, ["borderWall"] = f.BlockedByWall, ["cell"] = new JsonObject { ["x"] = cell.X, ["y"] = cell.Y, ["z"] = cell.Z } });
            }
            case "jump-ring":
            {
                var f = p.Flight!;
                // Too slow to get as far as the ring at all: there is no distance to it (and JSON has no infinity, issue #113).
                if (double.IsInfinity(f.RingOffset))
                    return new ValidationIssue("physics.jump-ring",
                        $"Piece {p.PieceIndex} ('{id}'): the car jumps at piece {f.TakeoffPiece} at {R(f.SpeedKmh)} km/h and falls down before this ring " +
                        $"(it must still get through {R(100 * (1 - physics.Margins.JumpSpeed.Value))} % slower). Add a run-up before the takeoff.",
                        p.PieceIndex, path,
                        Actual: new() { ["takeoffPiece"] = f.TakeoffPiece, ["takeoffKmh"] = R(f.SpeedKmh), ["offsetMetres"] = null });
                var where = f.RingOffset > 0 ? $"{R(f.RingOffset)} m above its opening" : $"{R(-f.RingOffset)} m below its opening";
                var fix = f.RingOffset > 0 ? "Put the ring higher" : "Put the ring lower";
                return new ValidationIssue("physics.jump-ring",
                    $"Piece {p.PieceIndex} ('{id}'): the car jumps at piece {f.TakeoffPiece} at {R(f.SpeedKmh)} km/h and passes this ring {where} " +
                    $"(it must still get through {R(100 * (1 - physics.Margins.JumpSpeed.Value))} % slower). {fix}, or move it nearer the takeoff.",
                    p.PieceIndex, path,
                    Actual: new() { ["takeoffPiece"] = f.TakeoffPiece, ["takeoffKmh"] = R(f.SpeedKmh), ["offsetMetres"] = R(f.RingOffset) },
                    Delta: new() { ["metres"] = R(f.RingOffset) });
            }
            case "min-speed":
                return new ValidationIssue("physics.min-speed",
                    $"Piece {p.PieceIndex} ('{id}'): the car gets here at only {R(p.ActualKmh)} km/h; it needs {R(p.LimitKmh)} km/h. Add a run-up before it.",
                    p.PieceIndex, path,
                    Expected: new() { ["minKmh"] = R(p.LimitKmh) },
                    Actual: new() { ["kmh"] = R(p.ActualKmh) },
                    Delta: new() { ["kmh"] = R(p.LimitKmh - p.ActualKmh) });
            default:
                return new ValidationIssue("physics.stuck",
                    $"Piece {p.PieceIndex} ('{id}'): the car can't climb this at the speed it gets here with.",
                    p.PieceIndex, path);
        }
    }

    private static double R(double v) => Math.Round(v, 1);
}
