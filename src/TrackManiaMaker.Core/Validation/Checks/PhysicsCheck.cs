using System.Text.Json.Nodes;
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
/// <item><c>physics.stuck</c> — the car can't climb a piece.</item>
/// </list>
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

        var profile = TrackPhysics.Simulate([.. blocks.Select(b => b!)], context.Placed, context.Path, physics, context.Variants);
        if (profile is null)
            return;
        context.Profile = profile;
        foreach (var problem in profile.Problems)
            context.Errors.Add(Issue(problem, context, physics));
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
                var need = physics.Margins.LandingClearance.Value;
                var where = f.CurveGap < 0
                    ? $"flies over the curve or diagonal at piece {f.CurveHit}"
                    : $"lands {R(f.CurveGap)} m before the curve or diagonal at piece {f.CurveHit} (needs {R(need)} m of road to settle)";
                return new ValidationIssue("physics.landing",
                    $"Piece {p.PieceIndex} ('{id}'): at {R(f.SpeedKmh)} km/h the car takes off here and {where}. " +
                    "Add straight road before the curve, or make the car slower here.",
                    p.PieceIndex, path,
                    Expected: new() { ["landingClearanceMetres"] = R(need) },
                    Actual: new() { ["takeoffKmh"] = R(f.SpeedKmh), ["flightMetres"] = R(f.Metres), ["curvePiece"] = f.CurveHit, ["curveGapMetres"] = R(f.CurveGap) },
                    Delta: new() { ["metres"] = R(need - f.CurveGap) });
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
