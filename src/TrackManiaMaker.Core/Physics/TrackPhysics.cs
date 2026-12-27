using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Physics;

/// <summary>Runs the physics model on a spec: driving line + simulated run.</summary>
public static class TrackPhysics
{
    /// <summary>
    /// The simulated run of a track, or null when the track can't be driven from start to
    /// finish geometrically (unknown blocks, pieces that don't join, fewer than 2 pieces) —
    /// the geometry checks report those.
    /// </summary>
    public static SpeedProfile? Simulate(TrackSpec spec, BlockCatalog catalog, PhysicsTable physics)
    {
        var blocks = new List<CatalogBlock>();
        foreach (var piece in spec.Pieces)
        {
            if (piece.Block is null || catalog.Find(piece.Block) is not { } block)
                return null;
            blocks.Add(block);
        }
        var placed = blocks.Select((b, i) => (PlacedBlock?)Placement.Place(b, spec.Pieces[i])).ToList();
        return Simulate(blocks, placed, TrackPath.Follow(placed, catalog.IntoAir, jumps: true), physics);
    }

    /// <summary>
    /// Same, for pieces already placed and followed (the validator has them);
    /// <paramref name="variants"/> = the prefab variant of each piece (null = a catalog block);
    /// <paramref name="walls"/> = where the areas' border walls can stand (<see cref="Walls"/>; null = not checked);
    /// <paramref name="hills"/> = the cells the ground fills (decision 221), each with a piece it is there for.
    /// </summary>
    public static SpeedProfile? Simulate(IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<PlacedBlock?> placed, TrackPath path, PhysicsTable physics, IReadOnlyList<PrefabVariant?>? variants = null,
        IReadOnlyDictionary<GridCell, int>? walls = null, IEnumerable<(GridCell Cell, int Piece)>? hills = null)
    {
        if (blocks.Count < 2 || placed.Any(p => p is null) || path.Links.Any(l => l is null))
            return null;
        var entries = new WorldConnector?[blocks.Count];
        for (var i = 1; i < blocks.Count; i++)
            entries[i] = path.Links[i - 1]!.Entry;
        var l = lists ??= new VariantLists();
        return SpeedSimulation.Run(Line(blocks, path, physics, variants), blocks, physics,
            entryBlocks: EntryBlocks(blocks, variants, entries, l.EntryBlocks), solid: WithHills(Solid(placed!), hills),
            walls: walls, prefabs: Fill(l.Prefabs, variants, static v => v is { Line: null }));
    }

    /// <summary>
    /// The driving line of a track whose pieces all join (the geometry checks passed), as <see cref="Simulate(IReadOnlyList{CatalogBlock}, IReadOnlyList{PlacedBlock?}, TrackPath, PhysicsTable, IReadOnlyList{PrefabVariant?}?, IReadOnlyDictionary{GridCell, int}?, IEnumerable{ValueTuple{GridCell, int}}?)"/>
    /// builds it; <paramref name="variants"/> placed as the validator places them. For the camera triggers (task 10.11).
    /// </summary>
    public static DrivingLine Line(IReadOnlyList<CatalogBlock> blocks, TrackPath path, PhysicsTable physics, IReadOnlyList<PrefabVariant?>? variants)
    {
        var l = lists ??= new VariantLists();
        return DrivingLine.Build(blocks, [.. path.Links.Select(l => (l!.Exit, l.Entry))], physics, Fill(l.Lines, variants, static v => v?.Line), Fill(l.Effects, variants, static v => v?.LineEffects),
            Fill(l.Knots, variants, static v => v?.LineKnots), Fill(l.Gates, variants, static v => v?.LineGates), Fill(l.Rows, variants, static v => v?.LineRows),
            Fill(l.Walls, variants, static v => v?.LineWalls), Fill(l.Rides, variants, static v => v?.LineRides));
    }

    /// <summary>
    /// The cells the areas' border walls stand in, and whose they are (task 9.5): each area piece
    /// with its layout, spec piece and whether the car jumps into and out of it (those end rows
    /// stay open, <see cref="AreaBorders.Place"/>); <paramref name="occupied"/> = the cells pieces fill.
    /// </summary>
    public static Dictionary<GridCell, int> Walls(IEnumerable<(AreaLayout Layout, SpecPiece Piece, int Index, (bool Entry, bool Exit) Jumped)> areas,
        Func<GridCell, bool> occupied, CatalogGrid grid)
    {
        var walls = new Dictionary<GridCell, int>();
        foreach (var (layout, piece, index, jumped) in areas)
            foreach (var cell in AreaBorders.WallCells(layout, piece, jumped.Entry, jumped.Exit, occupied, grid))
                walls.TryAdd(cell, index);
        return walls;
    }

    /// <summary>Adds the cells hills fill that no piece does.</summary>
    public static Dictionary<GridCell, int> WithHills(Dictionary<GridCell, int> solid, IEnumerable<(GridCell Cell, int Piece)>? hills)
    {
        foreach (var (cell, piece) in hills ?? [])
            solid.TryAdd(cell, piece);
        return solid;
    }

    /// <summary>Which piece fills each grid cell (the first, where pieces overlap): flights must not go into them (task 9.5).</summary>
    public static Dictionary<GridCell, int> Solid(IReadOnlyList<PlacedBlock?> placed)
    {
        var solid = new Dictionary<GridCell, int>();
        for (var i = 0; i < placed.Count; i++)
            foreach (var cell in placed[i]?.Cells ?? [])
                solid.TryAdd(cell, i);
        return solid;
    }

    /// <summary>
    /// The simulated run through pieces given with the road ends the car uses (entry null =
    /// the start, exit null = the finish). Used by the generator on unfinished tracks: the
    /// run then ends at the last piece's exit, and flights beyond it aren't judged yet.
    /// </summary>
    /// <param name="solid">Which piece fills each grid cell (<see cref="Solid"/>); null = flights aren't checked for pieces in their way.</param>
    public static SpeedProfile Simulate(IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<(WorldConnector? Entry, WorldConnector? Exit)> ends, PhysicsTable physics, double startKmh = 0, IReadOnlyList<PrefabVariant?>? variants = null,
        IReadOnlyDictionary<GridCell, int>? solid = null, IReadOnlyDictionary<GridCell, int>? walls = null) =>
        SimulateIf(null, blocks, ends, physics, startKmh, variants, solid, walls)!;

    /// <summary>The same, unless <paramref name="worthIt"/>, given the metres the car drives on each piece, says no: null then.</summary>
    internal static SpeedProfile? SimulateIf(Func<ReadOnlySpan<double>, bool>? worthIt, IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<(WorldConnector? Entry, WorldConnector? Exit)> ends, PhysicsTable physics, double startKmh,
        IReadOnlyList<PrefabVariant?>? variants, IReadOnlyDictionary<GridCell, int>? solid, IReadOnlyDictionary<GridCell, int>? walls)
    {
        if (blocks.Count < 2 || ends.Count != blocks.Count)
            throw new ArgumentException("A driving line needs at least 2 pieces and the road ends of each.");
        var l = lists ??= new VariantLists();
        if (l.Pieces.Length < blocks.Count)
            l.Pieces = new DrivingLine.LinePiece[Math.Max(blocks.Count, 2 * l.Pieces.Length)];
        for (var i = 0; i < blocks.Count; i++)
        {
            var v = variants?[i];
            l.Pieces[i] = new DrivingLine.LinePiece(blocks[i], ends[i].Entry, ends[i].Exit, v?.Line, v?.LineEffects, v?.LineKnots, v?.LineGates, v?.LineRows, v?.LineWalls, v?.LineRides);
        }
        var line = DrivingLine.FromPieces(l.Pieces.AsSpan(0, blocks.Count), physics, reusePoints: true);
        return SpeedSimulation.RunIf(worthIt, line, blocks, physics, startKmh, EntryBlocks(blocks, variants, ends, l.EntryBlocks), solid, walls, Fill(l.Prefabs, variants, static v => v is { Line: null }));
    }

    // The per-piece lists below are made for every simulated track (the generator simulates thousands): each thread
    // keeps one set and refills it; nothing keeps them beyond the call (the line and the simulation read their elements).
    [ThreadStatic] private static VariantLists? lists;

    private sealed class VariantLists
    {
        public DrivingLine.LinePiece[] Pieces = [];
        public readonly List<bool> Prefabs = [];
        public readonly List<IReadOnlyList<(double X, double Z)>?> Lines = [];
        public readonly List<IReadOnlyList<(int Point, string Block)>?> Effects = [];
        public readonly List<IReadOnlyList<(int Point, int Level, Incline Incline)>?> Knots = [];
        public readonly List<IReadOnlyList<LineRow>?> Rows = [];
        public readonly List<IReadOnlyList<(int From, int To, string Block)>?> Walls = [];
        public readonly List<IReadOnlyList<(int From, int To)>?> Rides = [];
        public readonly List<IReadOnlyList<(int From, int To, string Block)>?> Gates = [];
        public readonly List<string> EntryBlocks = [];
    }

    private static List<T>? Fill<T>(List<T> into, IReadOnlyList<PrefabVariant?>? variants, Func<PrefabVariant?, T> pick)
    {
        if (variants is null)
            return null;
        into.Clear();
        for (var i = 0; i < variants.Count; i++)
            into.Add(pick(variants[i]));
        return into;
    }

    /// <summary>
    /// Per piece, the block whose minimum entry speed applies (task 9.8): a prefab is entered on
    /// one of its inside blocks (a loop on its first loop half, a wallride on the road-to-platform
    /// block), so that block's value counts; a catalog block's is its own.
    /// </summary>
    private static IReadOnlyList<string>? EntryBlocks(IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<PrefabVariant?>? variants, IReadOnlyList<WorldConnector?> entries, List<string> into)
    {
        if (variants is null)
            return null;
        into.Clear();
        for (var i = 0; i < blocks.Count; i++)
            into.Add(variants[i] is { } v && entries[i] is { } e ? v.Blocks[v.ConnectorBlocks[e.Index]].Block.Id : blocks[i].Id);
        return into;
    }

    private static IReadOnlyList<string>? EntryBlocks(IReadOnlyList<CatalogBlock> blocks, IReadOnlyList<PrefabVariant?>? variants, IReadOnlyList<(WorldConnector? Entry, WorldConnector? Exit)> ends, List<string> into)
    {
        if (variants is null)
            return null;
        into.Clear();
        for (var i = 0; i < blocks.Count; i++)
            into.Add(variants[i] is { } v && ends[i].Entry is { } e ? v.Blocks[v.ConnectorBlocks[e.Index]].Block.Id : blocks[i].Id);
        return into;
    }
}
