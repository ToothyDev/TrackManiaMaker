using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.PhysicsTestData;
using static TrackManiaMaker.Tests.TestData;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>
/// Jumps over gaps (task 9.5, decision 124): a piece that doesn't touch the one before it but lies
/// straight ahead of its exit is jumped to; the physics judges whether the car gets there and lands
/// cleanly.
/// </summary>
public class JumpTests
{
    /// <summary>
    /// Start at (16, 1, 0) facing North, <paramref name="runUp"/> straights (the listed ones turbos),
    /// a low ramp, <paramref name="gap"/> empty cells, then road one level up and the finish — the
    /// user's replays: a low ramp onto road one level up, taken at ~360 km/h, flies 130–170 m.
    /// </summary>
    private static TrackSpec LowRampJump(int gap, int runUp = 14, params int[] turbos)
    {
        var pieces = new List<SpecPiece> { Piece("road-start", 16, 1, 0) };
        var z = 1;
        for (var k = 0; k < runUp; k++)
            pieces.Add(Piece(turbos.Contains(k) ? "road-turbo" : "road-straight", 16, 1, z++));
        pieces.Add(Piece("road-ramp-low", 16, 1, z++, Direction.South));
        z += gap;
        for (var k = 0; k < 6; k++)
            pieces.Add(Piece("road-straight", 16, 2, z++));
        pieces.Add(Piece("road-finish", 16, 2, z));
        return new TrackSpec { Environment = "Stadium", Pieces = pieces };
    }

    [Fact]
    public void LowRamp_OntoRoadOneLevelUp_IsAClean_Jump()
    {
        var spec = LowRampJump(gap: 2);

        var result = ValidateWithPhysics(spec);

        AssertValid(result);
        var jump = Assert.Single(result.Profile!.Flights, f => f.Jump);
        Assert.Equal(15, jump.TakeoffPiece);
        Assert.True(jump.Gap);
        Assert.NotNull(jump.LandingPiece);
        Assert.InRange(jump.LandingAngle, 0, Table.Margins.LandingAngle.Value);
        Assert.InRange(jump.Metres, 100, 200);
    }

    [Fact]
    public void TooLongAGap_FallsShort_WithTheSpeedItNeeds()
    {
        var result = ValidateWithPhysics(LowRampJump(gap: 5));

        var error = Assert.Single(result.Errors);
        Assert.Equal("physics.jump-short", error.CheckId);
        Assert.Equal(15, error.PieceIndex);
        var needed = (double)error.Expected!["minTakeoffKmh"]!;
        var actual = (double)error.Actual!["takeoffKmh"]!;
        Assert.True(needed > actual);
        Assert.Equal(16, (int)error.Actual["landingPiece"]!);
    }

    [Fact]
    public void RoadRamp_OntoFlatRoadAtItsFoot_LandsTooSteeply()
    {
        // The ramp throws the car up at 24°; it comes down about as steeply onto flat road.
        var pieces = new List<SpecPiece> { Piece("road-start", 16, 1, 2) };
        for (var z = 3; z < 7; z++)
            pieces.Add(Piece("road-straight", 16, 1, z));
        pieces.Add(Piece("road-ramp", 16, 1, 7, Direction.South));
        for (var z = 10; z < 18; z++)
            pieces.Add(Piece("road-straight", 16, 1, z));
        pieces.Add(Piece("road-finish", 16, 1, 18));

        var result = ValidateWithPhysics(new TrackSpec { Environment = "Stadium", Pieces = pieces });

        var error = Assert.Single(result.Errors);
        Assert.Equal("physics.jump-landing", error.CheckId);
        Assert.True((double)error.Actual!["landingDegrees"]! > 20);
    }

    [Fact]
    public void RampLip_RightAgainstTheNextPiece_IsStillAJump()
    {
        // The lip leads into the air: the road in the very next cell is landed on, not driven onto.
        var spec = LowRampJump(gap: 0, runUp: 3);
        var placed = spec.Pieces.Select(p => (PlacedBlock?)Placement.Place(Stadium.Find(p.Block!)!, p)).ToList();

        var link = TrackPath.Follow(placed, Stadium.IntoAir, jumps: true).Links[4];

        Assert.NotNull(link);
        Assert.True(link.Jump);
    }

    [Fact]
    public void Gap_WithoutAPhysicsTable_IsABreak()
    {
        var result = TrackValidator.Validate(LowRampJump(gap: 2), Stadium);

        Assert.Contains(result.Errors, e => e.CheckId == "geometry.connector" && e.PieceIndex == 16);
    }

    [Fact]
    public void Piece_OffTheLineAhead_IsNoJump()
    {
        // Moved one cell sideways: the car can't steer in the air, so it's a break, not a jump.
        var spec = LowRampJump(gap: 2);
        var moved = spec.Pieces.ToList();
        moved[16] = Piece("road-straight", 17, 2, moved[16].Z);

        var result = ValidateWithPhysics(spec with { Pieces = moved });

        Assert.Contains(result.Errors, e => e.CheckId == "geometry.connector" && e.PieceIndex == 16);
    }

    [Fact]
    public void Jump_IntoACellAnotherPieceFills_IsBlocked()
    {
        var spec = LowRampJump(gap: 2);
        var blocks = spec.Pieces.Select(p => Stadium.Find(p.Block!)!).ToList();
        var placed = blocks.Select((b, i) => (PlacedBlock?)Placement.Place(b, spec.Pieces[i])).ToList();
        var path = TrackPath.Follow(placed, Stadium.IntoAir, jumps: true);
        var line = DrivingLine.Build(blocks, [.. path.Links.Select(l => (l!.Exit, l.Entry))], Table);
        var solid = TrackPhysics.Solid(placed);
        // Something standing in the first gap cell (the ramp is at z = 15), up to well above the car.
        for (var y = 0; y < 8; y++)
            solid[new GridCell(16, y, 16)] = 3;

        var profile = SpeedSimulation.Run(line, blocks, Table, solid: solid);

        var problem = Assert.Single(profile.Problems, x => x.Kind == "jump-blocked");
        Assert.Equal(15, problem.PieceIndex);
        Assert.Equal(3, problem.Flight!.BlockedPiece);
    }

    /// <summary>
    /// The demo sent to the user (fullspeed seed 2, generator 0.31.0): a big platform ramp over a
    /// platform-to-road onto the road, and a low road ramp onto a platform area. Both take off at the
    /// lip (the ramp's modelled rise starts no crest flight) and land at about 6°. Since decision 183 the first landing is refused:
    /// the car, landing about 6° sideways after a 1-in-4 takeoff, needs 59 m to settle, and the GT5 curve the user found "a little
    /// sketchy but absolutely doable" comes after 42 m. The second was refused too until flights had air drag (decision 191):
    /// it now flies 159 m instead of 179 and has room to settle before the next curve.
    /// </summary>
    [Fact]
    public void JumpTestSpec_JumpsOffBothRamps_AtTheirLips()
    {
        var spec = ReadSpec("jump-test.spec.json");

        var result = ValidateWithPhysics(spec, prefabs: Prefabs);

        Assert.Equal([(5, "physics.landing")], result.Errors.Select(e => (e.PieceIndex ?? -1, e.CheckId)));
        var jumps = result.Profile!.Flights.Where(f => f.Jump).ToList();
        Assert.Equal([5, 12], jumps.Select(f => f.TakeoffPiece));
        Assert.All(jumps, f => Assert.InRange(f.LandingAngle, 0, Table.Margins.LandingAngle.Value));
    }

    /// <summary>
    /// In-game test of jump-test (session 31): the low road ramp's jump flew into the border row
    /// the builder closed in front of the landing area's entry. The cell straight ahead of the entry,
    /// which the car flies through, and its two neighbours stay open; the rest of the row is walled
    /// (user, session 32).
    /// </summary>
    [Fact]
    public void JumpTestSpec_LandingAreaEntry_StaysOpen()
    {
        var spec = ReadSpec("jump-test.spec.json");

        var blocks = Core.Building.TrackBuilder.ToBlocks(spec, Stadium, Prefabs);

        Assert.DoesNotContain(blocks, b => b.X >= 21 && b.X <= 23 && b.Y == 6 && b.Z == 14);
        Assert.Equal([19, 20, 24], blocks.Where(b => b.Z == 14 && b.Y == 6 && b.X >= 19 && b.X <= 24 && b.Name.Contains("Border")).Select(b => b.X).Order());
        Assert.Contains(blocks, b => b.Z == 15 && b.X == 19 && b.Name.Contains("Border"));
        Assert.Contains(blocks, b => b.Z == 15 && b.X == 24 && b.Name.Contains("Border"));
    }

    /// <summary>
    /// The same jump with that entry row walled, as the builder used to close it: the physics sees
    /// the wall in the flight and reports it (it used to see only the pieces' own cells).
    /// </summary>
    [Fact]
    public void JumpTestSpec_WalledLandingEntry_IsBlocked()
    {
        var spec = ReadSpec("jump-test.spec.json");
        var layouts = spec.Pieces.Select(p => p.Area is null ? null : Core.Areas.AreaLayouts.Resolve(p, Stadium).Layout).ToList();
        var blocks = layouts.Select((l, i) => l?.Shape ?? Stadium.Find(spec.Pieces[i].Block!)!).ToList();
        var placed = blocks.Select((b, i) => (PlacedBlock?)Placement.Place(b, spec.Pieces[i])).ToList();
        var path = TrackPath.Follow(placed, Stadium.IntoAir, jumps: true);
        var walls = TrackPhysics.Walls(layouts.Select((l, i) => (l, i)).Where(a => a.l is not null)
            .Select(a => (a.l!, spec.Pieces[a.i], a.i, (false, false))), placed.SelectMany(p => p!.Cells).ToHashSet().Contains, Stadium.Grid);

        var profile = TrackPhysics.Simulate(blocks, placed, path, Table, [.. layouts.Select(l => l?.Variant)], walls)!;

        var problem = Assert.Single(profile.Problems, x => x.Kind == "jump-blocked");
        Assert.Equal(12, problem.PieceIndex);
        Assert.True(problem.Flight!.BlockedByWall);
        Assert.Equal(13, problem.Flight.BlockedPiece);
        Assert.Equal(14, problem.Flight.Blocked!.Value.Z);
    }

    /// <summary>
    /// Issue #74 (decision 212): a crest flight, not a gap jump, off a platform-to-road comes down where an earlier platform area
    /// crosses the road. With the area far enough on, the car passes below it with room.
    /// </summary>
    [Fact]
    public void CrestFlight_BelowACrossingPlatform_IsValid()
    {
        var result = ValidateWithPhysics(PlatformOverJump(closer: 0, turbo: false), prefabs: Prefabs);

        Assert.Empty(result.Errors);
        Assert.False(Assert.Single(result.Profile!.Flights, f => f.TakeoffPiece == 7).Jump);
    }

    /// <summary>
    /// The area closer by some cells, so the flight ends in its floor or its border wall. The last case is the first demo: the
    /// user hit the platform's edge there at full throttle, and only got below it by letting off before and during the flight.
    /// </summary>
    [Theory]
    [InlineData(4, true, false)]
    [InlineData(3, false, true)]
    [InlineData(2, true, true)]
    public void CrestFlight_IntoACrossingPlatform_IsBlocked(int closer, bool turbo, bool borderWall)
    {
        var result = ValidateWithPhysics(PlatformOverJump(closer, turbo), prefabs: Prefabs);

        Assert.Contains(result.Errors, e => (e.CheckId, e.PieceIndex) == ("physics.jump-blocked", 7));
        var flight = Assert.Single(result.Profile!.Flights, f => f.TakeoffPiece == 7);
        Assert.Equal((5, borderWall), (flight.BlockedPiece, flight.BlockedByWall));
    }

    /// <summary>The demo with its crossing area <paramref name="closer"/> cells nearer to the takeoff, and with the turbo strip the generated track had on it.</summary>
    private static TrackSpec PlatformOverJump(int closer, bool turbo)
    {
        var spec = ReadSpec("platform-over-jump-demo.spec.json");
        var pieces = spec.Pieces.ToList();
        pieces[4] = Shorter(pieces[4]);
        pieces[5] = pieces[5] with { X = pieces[5].X - closer, Path = [.. pieces[5].Path!.Select((s, i) => i == 3 && turbo ? s with { Floor = "circuit-turbo" } : s)] };
        pieces[6] = Shorter(pieces[6]);
        return spec with { Pieces = pieces };

        SpecPiece Shorter(SpecPiece p) => p with { Path = [p.Path![0] with { Cells = p.Path[0].Cells - closer }, .. p.Path.Skip(1)] };
    }

    [Theory]
    [InlineData(0, 0.4, 0, 0, 0)]          // no distance, no drop: any speed
    [InlineData(0, 0.4, 0, 1, double.PositiveInfinity)] // a wall right ahead
    [InlineData(10, 0, 100, 10, double.PositiveInfinity)] // flat takeoff can't reach higher road
    public void JumpSpeed_EdgeCases(double h0, double grade, double d, double h1, double expected) =>
        Assert.Equal(expected, SpeedSimulation.JumpSpeed(h0, grade, d, h1, 24));

    [Fact]
    public void JumpSpeed_IsTheSlowestSpeedThatStillReaches()
    {
        var v = SpeedSimulation.JumpSpeed(10, 0, 100, 0, 24);

        // Falling 10 m takes √(20/24) s; 100 m in that time.
        Assert.Equal(100 / Math.Sqrt(20.0 / 24), v, 6);
    }
}
