using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Specs;
using static TrackManiaMaker.Tests.AreaTestData;

namespace TrackManiaMaker.Tests;

/// <summary>
/// <see cref="AreaLayouts.Reach"/> (decision 201) never claims more than the layout really has: the generator drops a drawn
/// layout by it without laying it out, so a reach too far would silently lose tracks.
/// </summary>
public class AreaReachTests
{
    private static AreaStep Go(int cells) => new(AreaTurn.Straight, cells);

    /// <summary>The kinds of step the generator draws, each between straights and with a turn after it.</summary>
    public static TheoryData<string> Kinds => [.. Steps.Keys];

    private static readonly Dictionary<string, AreaStep[]> Steps = new()
    {
        ["straight"] = [Go(4)],
        ["turn"] = [new(AreaTurn.Left, 7), new(AreaTurn.Right, 9)],
        ["slope"] = [new(AreaTurn.Straight, 3, Slope: AreaSlopeWay.Up), new(AreaTurn.Straight, 4, Slope: AreaSlopeWay.Down)],
        ["sideways"] = [new(AreaTurn.Straight, 12, Slope: AreaSlopeWay.Up, Side: AreaSide.Left, Rows: 2), new(AreaTurn.Straight, 14, Slope: AreaSlopeWay.Down, Side: AreaSide.Right, Rows: 3)],
        ["sloped turn"] = [new(AreaTurn.Left, 10, Slope: AreaSlopeWay.Down, Rows: 2), new(AreaTurn.Right, 12, Slope: AreaSlopeWay.Up, Rows: 3)],
        ["bank"] = [new(AreaTurn.Right, 9, Bank: 3), new(AreaTurn.Left, 11, Bank: 4)],
        ["banked curve"] = [new(AreaTurn.Right, 9, Bank: 3, RunOut: 13), new(AreaTurn.Left, 11, Bank: 4, RunIn: 17)],
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void Reach_StaysInsideTheRealLayout(string kind)
    {
        var laid = 0;
        foreach (var step in Steps[kind])
            foreach (var path in new AreaStep[][] { [step], [Go(2), step, Go(2)], [Go(1), step, Go(1), new(AreaTurn.Right, 9), Go(2)], [step, new(AreaTurn.Left, 10)], [Go(1), step, new(step.Turn, 12), Go(1)] })
                for (var width = 1; width <= 5; width++)
                {
                    var (min, max) = AreaLayouts.ShiftRange(width, path);
                    foreach (var shift in new[] { 0, min, max }.Distinct())
                        if (AreaLayouts.Lay(Platform, width, path, shift).Layout is { } layout)
                        {
                            AssertInside(layout);
                            laid++;
                        }
                }
        Assert.True(laid >= 20, $"only {laid} {kind} layouts can be laid out");
    }

    /// <summary>The same for the areas of real generated tracks (walled turns, loops and turnarounds among them).</summary>
    [Fact]
    public void Reach_StaysInsideTheAreasOfGeneratedTracks()
    {
        foreach (var (_, spec) in GeneratedTracks.First(8, GeneratedTracks.Fullspeed))
            foreach (var piece in spec.Pieces.Where(p => p.Area is not null))
                AssertInside(AreaLayouts.Lay(Platform, piece.Width!.Value, piece.Path!, piece.Shift ?? 0).Layout!);
    }

    private static void AssertInside(AreaLayout layout)
    {
        var reach = AreaLayouts.Reach(layout.Area, layout.Width, layout.Path, layout.Shift);
        var (cells, exit) = (layout.Shape.Cells, layout.Shape.Connectors[1]);
        var what = $"width {layout.Width}, shift {layout.Shift}: {string.Join(" / ", layout.Path)}\n{reach}";
        Assert.True(reach.Exit == exit.Cell && reach.ExitSide == exit.Side, $"exit is {exit.Cell} {exit.Side}; {what}");
        var lowest = new GridCell(cells.Min(c => c.X), cells.Min(c => c.Y), cells.Min(c => c.Z));
        var highest = new GridCell(cells.Max(c => c.X), cells.Max(c => c.Y), cells.Max(c => c.Z));
        Assert.True(reach.Min.X >= lowest.X && reach.Min.Y >= lowest.Y && reach.Min.Z >= lowest.Z
            && reach.Max.X <= highest.X && reach.Max.Y <= highest.Y && reach.Max.Z <= highest.Z, $"real cells {lowest} to {highest}; {what}");
    }
}
