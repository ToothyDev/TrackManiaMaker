namespace TrackManiaMaker.Core.Physics;

/// <summary>
/// One number of the physics table with where it came from (docs/physics-format.md):
/// <c>measured</c>, <c>derived</c>, <c>published</c>, <c>user</c> or <c>estimate</c>.
/// </summary>
public sealed record PhysicsValue(double Value, string Source, string? Ref = null, string? Note = null)
{
    public static implicit operator double(PhysicsValue v) => v.Value;
}

/// <summary>A value that depends on speed: points (km/h → value), joined by straight lines, flat beyond the ends.</summary>
public sealed record PhysicsCurve(IReadOnlyList<CurvePoint> Points)
{
    // The points as plain arrays: the simulation looks values up at every line point (task 11.1).
    private readonly double[] speeds = [.. Points.Select(p => p.SpeedKmh)];
    private readonly double[] values = [.. Points.Select(p => p.Value)];

    public double At(double speedKmh)
    {
        var (speeds, values) = (this.speeds, this.values);
        if (speedKmh <= speeds[0])
            return values[0];
        for (var i = 1; i < speeds.Length; i++)
        {
            if (speedKmh <= speeds[i])
                return values[i - 1] + (values[i] - values[i - 1]) * (speedKmh - speeds[i - 1]) / (speeds[i] - speeds[i - 1]);
        }
        return values[^1];
    }

    // Equal as before: by the points (the arrays are only a copy of them).
    public bool Equals(PhysicsCurve? other) => other is not null && EqualityComparer<IReadOnlyList<CurvePoint>>.Default.Equals(Points, other.Points);

    public override int GetHashCode() => EqualityComparer<IReadOnlyList<CurvePoint>>.Default.GetHashCode(Points);
}

public sealed record CurvePoint(double SpeedKmh, double Value, string Source, string? Ref = null, string? Note = null);

/// <summary>
/// Safety margins (decision 9): how much of a limit the checks allow. <see cref="LandingAngle"/>
/// (degrees): the steepest a jump over a gap may meet the landing road at; <see cref="JumpSpeed"/>
/// (factor): a jump over a gap must still reach the landing road at this share of its takeoff
/// speed (task 9.5, decision 124); <see cref="Headroom"/> (m, optional): this much above the road the car's wheels
/// would touch must be free on a flight (the car's height and how far real flights stray, decision 212);
/// <see cref="FlightLandingAngle"/> (degrees, optional): the steepest a flight that is not over a gap (a crest, a launch)
/// may meet the road at (decision 216); <see cref="UphillLandingSpeed"/> (m/s, optional): the hardest such a flight may hit
/// road that climbs, as the part of its speed straight into the road (decision 230).
/// </summary>
public sealed record PhysicsMargins(PhysicsValue CurveSpeed, PhysicsValue MinSpeed, PhysicsValue LandingClearance, PhysicsValue LandingAngle, PhysicsValue JumpSpeed, PhysicsValue? Headroom = null,
    PhysicsValue? FlightLandingAngle = null, PhysicsValue? UphillLandingSpeed = null);

/// <summary>
/// Physics facts about one catalog block beyond its shape: a minimum entry speed (loops), a
/// measured top speed, a turbo (<see cref="Turbo"/>: its strength, 1 = the table's
/// <see cref="PhysicsTable.Turbo"/>), and free wheel (<see cref="FreeWheel"/>: after this block
/// the engine is off until the next checkpoint and the car slows down by this much on flat
/// road, m/s²; turbos still work, decision 89), and a launch (<see cref="Launch"/>: leaving the
/// block through its upper road end the car takes off at this grade, rise per metre, e.g. the
/// step up from platform to road, decision 105). A ring the car flies through (task 9.17, decision 132)
/// has its opening: the car must pass at most <see cref="RingBelow"/> metres below and at most
/// <see cref="RingAbove"/> metres above the height of the ring's road ends. A bump (task 9.21,
/// decision 133) has its <see cref="Dip"/>: the road dips this many metres across the block, one
/// smooth (cosine) dip from road end to road end, deepest in the middle. A wavy road (issue #37, decision 221) rises
/// <see cref="Hump"/> metres instead, in <see cref="Humps"/> (null = 1) such humps one after the other. A pipe loop's measured path
/// (<see cref="WallPath"/>, m) grows by <see cref="WallClimb"/> metres per metre the loop climbs or drops
/// (task 10.7j, decision 163: a lane-swap loop's path is its flat one plus about its height change).
/// A ride's time is <see cref="WallTime"/> times what its speed, lost evenly along it, gives (task 10.3b,
/// decision 166: a road loop's car slows at the top and gains it back coming down). How a car lands (decision 183): taking off
/// from this block (or onto it) it spins about its up axis at <see cref="TakeoffSpin"/> rad/s (a tilted road twisting away under
/// it), instead of the table's <see cref="LandingPhysics"/> spin; and a ride on this block that ends in the air (a gap loop up)
/// comes down on the road after it <see cref="ExitSlip"/> degrees sideways and <see cref="ExitImpact"/> m/s into it.
/// A turbo whose strength varies from run to run (a roulette, issue #36, decision 220) also has its <see cref="TurboWeakest"/> and
/// <see cref="TurboStrongest"/>; <see cref="Turbo"/> is then the typical one.
/// </summary>
public sealed record BlockPhysics(
    PhysicsValue? MinEntrySpeed = null,
    PhysicsValue? MaxSpeed = null,
    PhysicsValue? Turbo = null,
    PhysicsValue? FreeWheel = null,
    PhysicsValue? Launch = null,
    PhysicsValue? RingBelow = null,
    PhysicsValue? RingAbove = null,
    PhysicsValue? Dip = null,
    PhysicsValue? Hump = null,
    PhysicsValue? Humps = null,
    PhysicsValue? WallExit = null,
    PhysicsValue? WallPath = null,
    PhysicsValue? WallClimb = null,
    PhysicsValue? WallTime = null,
    PhysicsValue? TakeoffSpin = null,
    PhysicsValue? ExitSlip = null,
    PhysicsValue? ExitImpact = null,
    PhysicsValue? TurboWeakest = null,
    PhysicsValue? TurboStrongest = null)
{
    /// <summary>The turbo's strength in one <see cref="BoostCase"/> (null = not a turbo); the same in all of them where it doesn't vary.</summary>
    public double? TurboAt(BoostCase boost) => (boost switch
    {
        BoostCase.Weakest => TurboWeakest ?? Turbo,
        BoostCase.Strongest => TurboStrongest ?? Turbo,
        _ => Turbo,
    })?.Value;

    /// <summary>
    /// A block's <c>down</c> values (task 10.7c, decision 158: a gap loop driven down, keyed by its exit pipe) are kept in the
    /// table under the block's id with this suffix.
    /// </summary>
    public const string DownSuffix = "/down";

    /// <summary>
    /// A block's <c>climb</c> values (task 10.7e, decision 160: a lane-swap pipe loop climbing at least
    /// <c>AreaLayouts.HighLoopClimb</c> levels, keyed by its loop end) are kept in the table under the block's id with this suffix.
    /// </summary>
    public const string ClimbSuffix = "/climb";

    /// <summary>
    /// A block's <c>turnaround</c> values (task 10.10: a turnaround, keyed by the area's quarter pipe) are kept in the table under
    /// the block's id with this suffix.
    /// </summary>
    public const string TurnaroundSuffix = "/turnaround";

    /// <summary>
    /// A block's <c>turnaroundRing</c> values (issue #25, decision 208: a turnaround whose lane back has a ramp and a ring checkpoint
    /// in a hole of the floor, keyed by the area's quarter pipe) are kept in the table under the block's id with this suffix.
    /// </summary>
    public const string TurnaroundRingSuffix = "/turnaround-ring";

    /// <summary>
    /// A block's <c>pipe</c> values (issue #24, decision 207: a pipe into a road loop, keyed by the loop half it comes down) are
    /// kept in the table under the block's id with this suffix.
    /// </summary>
    public const string PipeSuffix = "/pipe";

    /// <summary>
    /// A block's <c>ontoPipe</c> values (issue #26, decision 210: a road loop onto a pipe, keyed by the loop half it goes up) are
    /// kept in the table under the block's id with this suffix.
    /// </summary>
    public const string OntoPipeSuffix = "/onto-pipe";

    /// <summary>
    /// A block's <c>pipeRow</c> values (issue #68, decision 227: a row of quarter pipes into a road loop, keyed by the loop half it
    /// comes down) are kept in the table under the block's id with this suffix.
    /// </summary>
    public const string PipeRowSuffix = "/pipe-row";

    /// <summary>The variants a block's table entry can hold, as the JSON field they are written in and the suffix they are kept under.</summary>
    internal static readonly (string Field, string Suffix)[] Variants = [("down", DownSuffix), ("climb", ClimbSuffix), ("turnaround", TurnaroundSuffix), ("turnaroundRing", TurnaroundRingSuffix), ("pipe", PipeSuffix), ("ontoPipe", OntoPipeSuffix), ("pipeRow", PipeRowSuffix)];

    /// <summary>The catalog block whose physics <paramref name="id"/> (a block id, perhaps with a suffix above) are.</summary>
    public static string BlockOf(string id)
    {
        foreach (var (_, suffix) in Variants)
            if (id.EndsWith(suffix, StringComparison.Ordinal))
                return id[..^suffix.Length];
        return id;
    }
}

/// <summary>How strong the turbos that vary (roulettes) boost in a simulated run (issue #36, decision 220).</summary>
public enum BoostCase { Typical, Weakest, Strongest }

/// <summary>
/// What a turbo does (decision 89): while boosted the car accelerates at
/// <see cref="Acceleration"/> (by its speed; engine included, gravity apart), for
/// <see cref="Seconds"/> (by the speed it enters the turbo with).
/// </summary>
public sealed record TurboPhysics(PhysicsCurve Acceleration, PhysicsCurve Seconds);

/// <summary>
/// Where the car drives at a road end of one connector type (decision 88): <see cref="Height"/>
/// = metres above the floor of the road end's cell (road 0, platform 6.68, …), and the grade
/// (rise per metre) at a sloped road end of this type (null = the table's <c>slopeGrade</c>).
/// </summary>
public sealed record SurfacePhysics(PhysicsValue Height, PhysicsValue? SlopeGrade = null);

/// <summary>
/// What the road is made of on some blocks (dirt, decision 223), where that changes how the car drives: its own
/// full-throttle acceleration and cornering grip by speed (null = the table's, asphalt's), and how much of the acceleration (m/s²) is
/// lost while cornering, by the share of the grip used (null = none; the curve's "speeds" are shares here, 1 = the limit).
/// </summary>
public sealed record MaterialPhysics(string Name, PhysicsCurve? Acceleration, PhysicsCurve? CornerGrip, PhysicsCurve? CorneringLoss = null);

/// <summary>
/// How a car lands and settles (decision 183). It keeps spinning in the air at the rate it took off with, so it touches down
/// turned against its path by that spin × the airtime: <see cref="RoadSpin"/>, <see cref="CurveSpin"/> or
/// <see cref="DiagonalSpin"/> (rad/s, by what it takes off from; a block's own <c>takeoffSpin</c> wins). After touching
/// down it needs the margins' landing clearance of road to settle, plus <see cref="SettlePerDegree"/> metres per degree
/// it lands sideways (up to <see cref="MaxSlip"/> degrees: beyond, settling takes no longer) and <see cref="SettlePerImpact"/>
/// metres per m/s it hits the road with along its own up axis: <see cref="HitShare"/> of its path's speed into the road (it
/// pitches with its path in the air).
/// </summary>
public sealed record LandingPhysics(PhysicsValue RoadSpin, PhysicsValue CurveSpin, PhysicsValue DiagonalSpin, PhysicsValue SettlePerDegree,
    PhysicsValue MaxSlip, PhysicsValue SettlePerImpact, PhysicsValue HitShare)
{
    /// <summary>The road (m) the car needs after touching down <paramref name="slip"/> degrees sideways, hitting the road at
    /// <paramref name="hit"/> m/s along its up axis, beyond the landing clearance <paramref name="clearance"/>.</summary>
    public double Settle(double clearance, double slip, double hit) =>
        clearance + SettlePerDegree * Math.Min(slip, MaxSlip) + SettlePerImpact * Math.Max(0, hit);
}

/// <summary>
/// The physics table of one environment (docs/physics-format.md, <c>data/physics/</c>):
/// pure data, so measured numbers replace estimates without code changes (decision 8).
/// Units: metres, seconds, m/s² — except speeds, which are km/h like the game shows them.
/// </summary>
public sealed record PhysicsTable
{
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; init; } = CurrentFormatVersion;
    public required string Environment { get; init; }

    /// <summary>Width (and depth) of one grid cell, m.</summary>
    public required PhysicsValue CellWidth { get; init; }

    /// <summary>Height of one grid level, m.</summary>
    public required PhysicsValue CellHeight { get; init; }

    /// <summary>Gravity, m/s², in the air (flights, crests); also along slopes unless <see cref="SlopeGravity"/> is set.</summary>
    public required PhysicsValue Gravity { get; init; }

    /// <summary>
    /// Air drag in flights, 1/s: the car slows by this × its speed, against its velocity (decision 191).
    /// Null = none.
    /// </summary>
    public PhysicsValue? AirDrag { get; init; }

    /// <summary>
    /// How hard a slope pulls a car on the road along it, m/s² (times the slope's sine): the car
    /// loses more speed uphill (and gains more downhill) than free-fall gravity says (decision 102).
    /// Null = <see cref="Gravity"/>.
    /// </summary>
    public PhysicsValue? SlopeGravity { get; init; }

    /// <summary>The pull along slopes actually used: <see cref="SlopeGravity"/>, else <see cref="Gravity"/>.</summary>
    public double AlongSlopeGravity => SlopeGravity?.Value ?? Gravity.Value;

    /// <summary>Rise per metre where a road end is sloped (incline up/down).</summary>
    public required PhysicsValue SlopeGrade { get; init; }

    /// <summary>The game's speed cap, km/h.</summary>
    public required PhysicsValue MaxSpeed { get; init; }

    /// <summary>Full-throttle acceleration on flat road by speed (km/h → m/s²); negative = the car slows down.</summary>
    public required PhysicsCurve Acceleration { get; init; }

    /// <summary>Full-brake deceleration on flat road by speed (km/h → m/s²).</summary>
    public required PhysicsCurve Braking { get; init; }

    /// <summary>Largest sideways acceleration in a curve by speed (km/h → m/s²); grows with speed (downforce).</summary>
    public required PhysicsCurve CornerGrip { get; init; }

    /// <summary>How far (m) the racing line may stray from the road's centre line (cutting corners).</summary>
    public required PhysicsValue LineOffset { get; init; }

    /// <summary>Half-width (m) of the moving average that smooths the centre line into the racing line.</summary>
    public required PhysicsValue LineSmoothing { get; init; }

    /// <summary>Road (m) from where the car starts to the start block's exit.</summary>
    public required PhysicsValue StartRun { get; init; }

    /// <summary>Road (m) from the finish block's entry to the finish line.</summary>
    public required PhysicsValue FinishRun { get; init; }

    /// <summary>A "flight" that never gets higher than this (m) above the road is only a bump.</summary>
    public required PhysicsValue BumpHeight { get; init; }

    /// <summary>A car flying over a checkpoint or the finish higher than this (m) above the road misses it.</summary>
    public required PhysicsValue GateHeight { get; init; }

    public required PhysicsMargins Margins { get; init; }

    /// <summary>Extra facts per catalog block id.</summary>
    public required IReadOnlyDictionary<string, BlockPhysics> Blocks { get => blocks; init => (blocks, blockById) = (value, Hashed(value)); }

    /// <summary>The extra facts of one block; null = none.</summary>
    public BlockPhysics? Block(string id) => blockById.GetValueOrDefault(id);

    // The tables as they were given (sorted by id, so they are written in a fixed order), and hashed copies to look things up in: the simulation asks all the time.
    private readonly IReadOnlyDictionary<string, BlockPhysics> blocks = null!;
    private readonly IReadOnlyDictionary<string, MaterialPhysics> materials = new Dictionary<string, MaterialPhysics>();
    private readonly IReadOnlyDictionary<string, SurfacePhysics> surfaces = new Dictionary<string, SurfacePhysics>();
    private readonly Dictionary<string, BlockPhysics> blockById = null!;
    private readonly Dictionary<string, MaterialPhysics> materialById = [];
    private readonly Dictionary<string, SurfacePhysics> surfaceByType = [];

    private static Dictionary<string, T> Hashed<T>(IReadOnlyDictionary<string, T> table) => new(table, StringComparer.Ordinal);

    /// <summary>Per catalog block id: what its road is made of (decision 223); none listed = the table's own acceleration and grip.</summary>
    public IReadOnlyDictionary<string, MaterialPhysics> Materials { get => materials; init => (materials, materialById) = (value, Hashed(value)); }

    /// <summary>Full-throttle acceleration on a block's road.</summary>
    public PhysicsCurve AccelerationOn(string blockId) => materialById.GetValueOrDefault(blockId)?.Acceleration ?? Acceleration;

    /// <summary>Cornering grip on a block's road.</summary>
    public PhysicsCurve CornerGripOn(string blockId) => materialById.GetValueOrDefault(blockId)?.CornerGrip ?? CornerGrip;

    /// <summary>Acceleration lost while cornering on a block's road, by the share of its grip used; null = none.</summary>
    public PhysicsCurve? CorneringLossOn(string blockId) => materialById.GetValueOrDefault(blockId)?.CorneringLoss;

    /// <summary>What a turbo block does; needed when a block has a turbo.</summary>
    public TurboPhysics? Turbo { get; init; }

    /// <summary>How cars land and settle (decision 183); null = a landing needs only the margins' landing clearance.</summary>
    public LandingPhysics? Landing { get; init; }

    /// <summary>Per connector type: where the road surface is at such a road end (none listed = on the cell floor).</summary>
    public IReadOnlyDictionary<string, SurfacePhysics> Surfaces { get => surfaces; init => (surfaces, surfaceByType) = (value, Hashed(value)); }

    /// <summary>Height (m) of the road surface at a road end of this type above its cell's floor.</summary>
    public double SurfaceHeight(string type) => surfaceByType.TryGetValue(type, out var s) ? s.Height.Value : 0;

    /// <summary>Grade (rise per metre) at a sloped road end of this type.</summary>
    public double SurfaceGrade(string type) => surfaceByType.TryGetValue(type, out var s) && s.SlopeGrade is { } g ? g.Value : SlopeGrade.Value;

    public const double KmhPerMs = 3.6;
}
