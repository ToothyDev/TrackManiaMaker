using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;
using static TrackManiaMaker.Tests.ValidatorTestData;

namespace TrackManiaMaker.Tests;

/// <summary>Banked turbos and checkpoints on a bank (task 8.15, decision 111).</summary>
public class BankGateTests
{
    private static CatalogArea Platform => Stadium.FindArea("platform-area")!;

    private static AreaLayout Lay(int width, params AreaStep[] path)
    {
        var (layout, error) = AreaLayouts.Lay(Platform, width, path);
        Assert.True(layout is not null, error);
        return layout;
    }

    /// <summary>The banked hairpin of the bank tests (two left turns of size 9, 3 rows), its first turn carrying <paramref name="turbo"/> or <paramref name="gate"/>.</summary>
    private static AreaStep[] Hairpin(string? turbo = null, string? gate = null, int rows = 3, AreaTurn turn = AreaTurn.Left) =>
        [new AreaStep(AreaTurn.Straight, 1), new AreaStep(turn, 9, Floor: turbo, Checkpoint: gate, Bank: rows), new AreaStep(turn, 9), new AreaStep(AreaTurn.Straight, 1)];

    [Fact]
    public void Catalog_ListsTheBankBlocks()
    {
        var bank = Platform.Slope!.Bank!;

        Assert.Equal("circuit-bank-straight", bank.Straight.Id);
        Assert.Equal(["circuit-turbo-left", "circuit-turbo-right"], bank.Turbos.Select(b => b.Id));
        Assert.Equal(["platform-checkpoint-left", "platform-checkpoint-right"], bank.Checkpoints.Select(b => b.Id));
    }

    /// <summary>
    /// The turns meet heading West at z = 9.5, the line's row (z = 9) is the bank's first slope
    /// straight (rising North): the checkpoint replaces the straight just past the apex, at the
    /// straight's y, facing West (driven West, its intended entry on the East), and the car must
    /// pass it (a gate on the line); every other cell of the bank stays as it was.
    /// </summary>
    [Fact]
    public void Checkpoint_ReplacesTheStraightTheLineRunsAlong()
    {
        var plain = Lay(3, Hairpin());
        var layout = Lay(3, Hairpin(gate: "platform-checkpoint-left"));

        var gate = Assert.Single(layout.Variant.Blocks, b => b.Block.Id == "platform-checkpoint-left");
        Assert.Equal((9, 1, Direction.West), (gate.Z, gate.Y, gate.Direction));
        var replaced = Assert.Single(plain.Variant.Blocks, b => (b.X, b.Z) == (gate.X, gate.Z));
        Assert.Equal(("circuit-slope-straight", 1), (replaced.Block.Id, replaced.Y));
        Assert.Equal(plain.Variant.Blocks.Count, layout.Variant.Blocks.Count);
        var (from, to, block) = Assert.Single(layout.Variant.LineGates!);
        Assert.Equal("platform-checkpoint-left", block);
        Assert.True(from < to);
        Assert.All(layout.Variant.Line!.Skip(from).Take(to - from + 1), p => Assert.Equal((gate.X, gate.Z), ((int)Math.Floor(p.X), (int)Math.Floor(p.Z))));
        // The gate is taller than the slope straight: the shape keeps the cells above it free.
        Assert.Contains(new GridCell(gate.X, gate.Y + 4, gate.Z), layout.Shape.Cells);
    }

    [Fact]
    public void Turbo_BoostsWhereTheLineReachesIt()
    {
        var layout = Lay(3, Hairpin(turbo: "circuit-turbo-left"));

        var turbo = Assert.Single(layout.Variant.Blocks, b => b.Block.Id == "circuit-turbo-left");
        Assert.Equal((9, 1, Direction.West), (turbo.Z, turbo.Y, turbo.Direction));
        var (point, block) = Assert.Single(layout.Variant.LineEffects!);
        Assert.Equal("circuit-turbo-left", block);
        var p = layout.Variant.Line![point];
        Assert.Equal((turbo.X, turbo.Z), ((int)Math.Floor(p.X), (int)Math.Floor(p.Z)));
    }

    /// <summary>A left hairpin's bank rises to the car's right: the "left" blocks (rising to the right, seen driving through); a right hairpin takes the "right" ones.</summary>
    [Theory]
    [InlineData(AreaTurn.Left, "circuit-turbo-right", "circuit-turbo-left")]
    [InlineData(AreaTurn.Left, "platform-checkpoint-right", "platform-checkpoint-left")]
    [InlineData(AreaTurn.Right, "circuit-turbo-left", "circuit-turbo-right")]
    [InlineData(AreaTurn.Right, "platform-checkpoint-left", "platform-checkpoint-right")]
    public void TheOtherTilt_IsRefused_NamingTheOneThatFits(AreaTurn turn, string wrong, string right)
    {
        var gate = wrong.Contains("checkpoint", StringComparison.Ordinal);
        var error = AreaLayouts.Lay(Platform, 3, Hairpin(gate ? null : wrong, gate ? wrong : null, turn: turn)).Error;

        Assert.Contains("tilts the wrong way", error);
        Assert.Contains($"use '{right}'", error);
        Assert.NotNull(Lay(3, Hairpin(gate ? null : right, gate ? right : null, turn: turn)));
    }

    [Theory]
    [InlineData(AreaTurn.Left, Direction.East, "circuit-turbo-left")]
    [InlineData(AreaTurn.Right, Direction.West, "circuit-turbo-right")]
    public void BankDirection_TurnsTheBlockAlongTheBank(AreaTurn turn, Direction uphill, string fits)
    {
        var bank = Platform.Slope!.Bank!;

        // Driving North with the bank rising to the East (a left turn's outside) or West.
        Assert.Equal([fits], bank.Turbos.Where(b => AreaLayouts.BankDirection(bank, b, uphill, Direction.North) is not null).Select(b => b.Id));
        Assert.Equal(Direction.North, AreaLayouts.BankDirection(bank, bank.Turbos.Single(b => b.Id == fits), uphill, Direction.North));
        Assert.NotEqual(AreaTurn.Straight, turn);
    }

    /// <summary>With 2 rows on a 3-wide band the line's row at the apex is the slope start: no banked block fits there.</summary>
    [Fact]
    public void OnlyASlopeStraightRow_CarriesIt() =>
        Assert.Contains("slope straight row", AreaLayouts.Lay(Platform, 3, Hairpin(gate: "platform-checkpoint-left", rows: 2)).Error);

    [Theory]
    [InlineData("circuit-turbo", null, "not a bank turbo")]
    [InlineData(null, "platform-checkpoint", "not a bank checkpoint")]
    [InlineData("circuit-turbo-left", "platform-checkpoint-left", "not both")]
    public void OnlyTheBanksOwnBlocks(string? turbo, string? gate, string error) =>
        Assert.Contains(error, AreaLayouts.Lay(Platform, 3, Hairpin(turbo, gate)).Error);

    [Fact]
    public void Spec_RoundTripsABankedCheckpoint()
    {
        var path = Hairpin(gate: "platform-checkpoint-left");
        var spec = new TrackSpec { Environment = "Stadium", Pieces = [new SpecPiece { Area = "platform-area", X = 3, Y = 2, Z = 4, Direction = Direction.East, Width = 3, Path = path }] };

        Assert.Equal(path, SpecJson.Read(SpecJson.WriteString(spec)).Pieces[0].Path);
    }

    [Theory]
    [InlineData("""{"left":9,"checkpoint":"platform-checkpoint-left"}""")]
    [InlineData("""{"right":9,"floor":"circuit-turbo-right"}""")]
    public void Spec_RejectsThemOnATurnWithoutABank(string step)
    {
        var json = """{"formatVersion":1,"environment":"Stadium","pieces":[{"area":"platform-area","x":0,"y":1,"z":0,"direction":"North","width":3,"path":[""" + step + "]}]}";
        Assert.IsAssignableFrom<SpecFormatException>(Record.Exception(() => SpecJson.Read(json)));
    }

    /// <summary>The banked-area demo with a checkpoint on its hairpin's bank: still valid, and the car passes the gate.</summary>
    [Fact]
    public void BankedDemo_WithACheckpointOnTheBank_IsValid()
    {
        var spec = ReadSpec("banked-area-test.spec.json");
        var hairpin = spec.Pieces.Single(p => p.Path?.Any(s => s.Bank is not null) == true);
        var path = hairpin.Path!.Select(s => s.Bank is null ? s : s with { Checkpoint = "platform-checkpoint-left" }).ToList();
        spec = spec with { Pieces = [.. spec.Pieces.Select(p => p == hairpin ? p with { Path = path } : p)] };

        var result = TrackValidator.Validate(spec, Stadium, TrackTypeTestsData.Prefabs, PhysicsTestData.Table);

        Assert.True(result.Valid && result.Warnings.Count == 0, ValidationJson.WriteString(result));
    }
}

/// <summary>The 8.15 demo (hand-made): two banked hairpins, the first with a banked checkpoint, the second with a banked turbo.</summary>
public class BankGateDemoTests
{
    [Fact]
    public void Demo_IsValid_AndBuildsTheBankedBlocks()
    {
        var spec = ReadSpec("bank-gate-test.spec.json");

        var result = TrackValidator.Validate(spec, Stadium, TrackTypeTestsData.Prefabs, PhysicsTestData.Table);
        var blocks = Core.Building.TrackBuilder.ToBlocks(spec, Stadium, TrackTypeTestsData.Prefabs);

        Assert.True(result.Valid && result.Warnings.Count == 0, ValidationJson.WriteString(result));
        Assert.Single(blocks, b => b.Name == "StadiumPlatformCheckpointLeft");
        Assert.Single(blocks, b => b.Name == "StadiumCircuitTurboRight");
        Assert.Equal(blocks.Count, blocks.Select(b => (b.X, b.Y, b.Z)).Distinct().Count());
        // The turbo's boost shows in the run: without it the same track is slower.
        var area = spec.Pieces[2];
        var bare = spec with { Pieces = [.. spec.Pieces.Select(p => p == area ? p with { Path = [.. area.Path!.Select(s => s with { Floor = null })] } : p)] };
        Assert.True(TrackValidator.Validate(bare, Stadium, TrackTypeTestsData.Prefabs, PhysicsTestData.Table).Profile!.Seconds > result.Profile!.Seconds + 0.1);
    }
}
