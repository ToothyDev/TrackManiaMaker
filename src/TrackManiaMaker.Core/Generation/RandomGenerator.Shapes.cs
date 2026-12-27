using System.Collections.Concurrent;
using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Generation;

/// <summary>
/// What the search asks again and again of the parts it tries, wherever they lie (decision 239): worked out once, when first asked for, and shared by all
/// start spots of a run (so it is the same whichever asks first).
/// </summary>
public static partial class RandomGenerator
{
    private sealed class Shapes(BlockCatalog catalog, PhysicsTable physics, Func<(string Type, Incline Incline), int?> roomToEnd)
    {
        private readonly ConcurrentDictionary<object, Shape> shapes = new(ReferenceEqualityComparer.Instance);
        private readonly ConcurrentDictionary<(string Type, Incline Incline, Direction Side), Way[]?[]> ways = new();
        private readonly ConcurrentDictionary<(double, double, double, double), double> jumpSpeeds = new();

        /// <summary>A block, or the shape of a prefab's variant or an area's layout (<paramref name="variant"/>: what is inside).</summary>
        public Shape Of(CatalogBlock block, PrefabVariant? variant)
        {
            // (a placed variant shares its blocks with the unplaced one)
            var key = (object?)variant?.Blocks ?? block;
            return shapes.TryGetValue(key, out var known) ? known : shapes.GetOrAdd(key, new Shape(catalog, block, variant));
        }

        /// <summary>
        /// The ways onto the shapes of <paramref name="part"/> through a road end of a type, incline and side like <paramref name="exit"/>, one of
        /// <paramref name="parts"/> parts in all: by shape, then direction, then road end.
        /// </summary>
        public Way[] Into(Part part, WorldConnector exit, int parts)
        {
            var key = (exit.Type, exit.Incline, exit.Side);
            if (!ways.TryGetValue(key, out var known))
                known = ways.GetOrAdd(key, new Way[]?[parts]);
            if (known[part.Index] is { } found)
                return found;
            var into = new List<Way>();
            for (var i = 0; i < part.Shapes.Count; i++)
                AddWays(part, i, part.Shapes[i].Shape, part.Shapes[i].Variant, exit, into);
            return known[part.Index] = [.. into];
        }

        /// <summary>The ways onto one shape through a road end like <paramref name="exit"/>.</summary>
        public void AddWays(Part part, int number, CatalogBlock block, PrefabVariant? variant, WorldConnector exit, List<Way> into)
        {
            // (nothing is driven onto from a road end that leads into the air)
            if (catalog.IntoAir(exit.Type))
                return;
            var facing = Placement.Opposite(exit.Side);
            Shape? shape = null;
            foreach (var direction in block.Directions)
            {
                var turned = (shape ??= Of(block, variant)).Facing(direction);
                foreach (var entry in turned.Connectors)
                {
                    if (!Enterable(block, entry) || entry.Side != facing || !catalog.Fits(exit.Type, entry.Type) || Placement.Reverse(entry.Incline) != exit.Incline)
                        continue;
                    var leaves = TrackPath.Exits(turned.Origin, entry)
                        .Select(e => (e.Target, e.Side, catalog.IntoAir(e.Type) ? 0 : roomToEnd((e.Type, e.Incline)) ?? int.MaxValue)).ToArray();
                    into.Add(new Way(shape, turned, entry, variant, number, part.Prefab is { WeighsOptions: true } prefab && variant is not null ? prefab.VariantWeight(variant) : 1, leaves));
                }
            }
        }

        /// <summary><see cref="SpeedSimulation.JumpSpeed"/>: the same few takeoffs, gaps and landings come up all the time.</summary>
        public double JumpSpeed(double h0, double grade, double d, double h1) =>
            jumpSpeeds.TryGetValue((h0, grade, d, h1), out var known) ? known
                : jumpSpeeds.GetOrAdd((h0, grade, d, h1), SpeedSimulation.JumpSpeed(h0, grade, d, h1, physics.Gravity, physics.AirDrag?.Value ?? 0));
    }

    /// <summary>A shape: its cells turned each way, and where its blocks can stand.</summary>
    private sealed class Shape(BlockCatalog catalog, CatalogBlock block, PrefabVariant? variant)
    {
        public CatalogBlock Block => block;

        private readonly Turned?[] turns = new Turned?[4];

        // Whether it may stand at each height (on the ground or in the air, each block of it), by its y (0 = not asked yet, 1 = yes, 2 = no).
        private readonly byte[] stands = new byte[catalog.Grid.SizeY];

        public Turned Facing(Direction direction) => turns[(int)direction] ??= new Turned(catalog, block, variant, direction);

        /// <summary>Whether its blocks may stand on the ground or in the air as they do with the shape at height <paramref name="y"/>.</summary>
        public bool StandsAt(int y)
        {
            if ((uint)y >= (uint)stands.Length)
                return Stands(y);
            if (stands[y] == 0)
                stands[y] = Stands(y) ? (byte)1 : (byte)2;
            return stands[y] == 1;
        }

        private bool Stands(int y)
        {
            if (variant is null)
                return FitsPlacement(catalog, block, y);
            foreach (var b in variant.Blocks)
                if (!FitsPlacement(catalog, b.Block, y + b.Y))
                    return false;
            return true;
        }
    }

    /// <summary>A shape turned to face a direction, at the origin: placing it somewhere only moves this.</summary>
    private sealed class Turned(BlockCatalog catalog, CatalogBlock block, PrefabVariant? variant, Direction direction)
    {
        public Direction Direction => direction;

        private readonly (int MinX, int MinZ) min = Placement.TurnedMin(block.Cells, direction);
        private PlacedBlock? origin;
        private GridCell[]? cells;
        private Edges? edges;

        /// <summary>It as a placed block at (0, 0, 0).</summary>
        public PlacedBlock Origin => origin ??= At(0, 0, 0);

        public IReadOnlyList<WorldConnector> Connectors => Origin.Connectors;

        /// <summary>It placed at (x, y, z); its cells are only worked out when read (most candidates are never kept).</summary>
        public PlacedBlock At(int x, int y, int z) => Placement.PlaceLazily(block, x, y, z, direction, min);

        /// <summary>Its cells as the block has them, and where <see cref="At"/> puts them.</summary>
        public ReadOnlySpan<GridCell> Cells => cells ??= block.Cells as GridCell[] ?? [.. block.Cells];

        public CellMove MoveTo(int x, int y, int z)
        {
            // (turned right once, (x, z) is (−z, x): decision 33)
            var (xx, xz, zx, zz) = direction switch { Direction.North => (1, 0, 0, 1), Direction.East => (0, -1, 1, 0), Direction.South => (-1, 0, 0, -1), _ => (0, 1, -1, 0) };
            return new CellMove(xx, xz, zx, zz, x - min.MinX, y, z - min.MinZ);
        }

        /// <summary>
        /// Its area floor (flat floor, strips, checkpoints) and slope border walls (<see cref="AreaBorders.FloorAndSlopeWalls"/>), placed at the origin; most
        /// blocks and prefabs have neither.
        /// </summary>
        public Edges Edges => edges ??= FindEdges();

        private Edges FindEdges()
        {
            var piece = new SpecPiece { X = 0, Y = 0, Z = 0, Direction = direction };
            var (floor, walls) = AreaBorders.FloorAndSlopeWalls(variant is null ? [new ExpandedBlock(0, null, block, 0, 0, 0, direction)] : PrefabExpansion.Expand(0, piece, variant), catalog.Areas);
            return new Edges([.. floor.Select(f => new GridCell(f.X, f.Y, f.Z))], [.. walls.Select(w => new EdgeWall(w.X, w.Y, w.Z, w.Y + w.Block.Cells.Max(c => c.Y)))],
                walls.Any(w => Directions.Any(d => AreaBorders.Beside((w.X, w.Z), d) is var beside && floor.Any(f => (f.X, f.Z) == beside && AreaBorders.Covers(w, f.Y)))));
        }
    }

    /// <summary>Turns and moves a shape's cells to where it lies.</summary>
    private readonly record struct CellMove(int XX, int XZ, int ZX, int ZZ, int X, int Y, int Z)
    {
        public GridCell Of(GridCell c) => new(X + XX * c.X + XZ * c.Z, Y + c.Y, Z + ZX * c.X + ZZ * c.Z);
    }

    /// <summary>A shape's area floor and slope border walls at the origin; <see cref="Open"/>: some of its floor lies open beside one of its walls.</summary>
    private sealed record Edges(GridCell[] Floor, EdgeWall[] Walls, bool Open);

    /// <summary>A slope's border wall: its column and the levels it covers.</summary>
    private readonly record struct EdgeWall(int X, int Y, int Z, int Top);

    /// <summary>
    /// A way onto a shape: turned so, entered through <see cref="Entry"/> (at the origin). <see cref="Number"/>: the shape's in its part;
    /// <see cref="Leaves"/>: the road ends it can then be left through: the cell each leads into, its side, and the cells the track needs from there to
    /// the map's edge (<see cref="RoomAhead"/>; 0 into the air).
    /// </summary>
    private sealed record Way(Shape Shape, Turned Turned, WorldConnector Entry, PrefabVariant? Variant, int Number, int Weight, (GridCell Target, Direction Side, int Needed)[] Leaves);

    private static readonly Direction[] Directions = Enum.GetValues<Direction>();

    private static bool FitsPlacement(BlockCatalog catalog, CatalogBlock block, int y)
    {
        var onGround = y == catalog.Grid.GroundY;
        return block.Placement switch
        {
            BlockPlacement.Ground => onGround || block.Terrain is not null,
            BlockPlacement.Air => !onGround,
            _ => true,
        };
    }
}
