using TrackManiaMaker.Core.Areas;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Terrain;
using TrackManiaMaker.Core.Validation.Checks;

namespace TrackManiaMaker.Core.Validation;

/// <summary>
/// What the checks work on: the spec, its catalog and each piece's catalog block, or for a
/// prefab piece its variant's shape (null when the piece can't be resolved; that is already
/// reported, and checks skip such pieces). A prefab piece is placed and connected like one
/// big block; <see cref="Expanded"/> has the game blocks inside it (decision 62).
/// <see cref="Physics"/> is the physics table (null = no physics checks).
/// </summary>
public sealed class ValidationContext(TrackSpec spec, BlockCatalog catalog, IReadOnlyList<CatalogBlock?> blocks, IReadOnlyList<PrefabVariant?> variants, PhysicsTable? physics = null,
    IReadOnlyList<AreaLayout?>? layouts = null)
{
    public TrackSpec Spec { get; } = spec;
    public BlockCatalog Catalog { get; } = catalog;
    public IReadOnlyList<CatalogBlock?> Blocks { get; } = blocks;

    /// <summary>Each piece's prefab variant (null for block pieces and unresolved pieces).</summary>
    public IReadOnlyList<PrefabVariant?> Variants { get; } = variants;

    public PhysicsTable? Physics { get; } = physics;

    /// <summary>Each area piece's layout (null for other pieces), for its border walls.</summary>
    public IReadOnlyList<AreaLayout?> Layouts { get; } = layouts ?? new AreaLayout?[blocks.Count];

    /// <summary>The simulated run, set by the physics check when it ran.</summary>
    public SpeedProfile? Profile { get; set; }

    public List<ValidationIssue> Errors { get; } = [];
    public List<ValidationIssue> Warnings { get; } = [];

    /// <summary>Each piece placed in the world (null for unresolved pieces).</summary>
    public IReadOnlyList<PlacedBlock?> Placed => placed ??=
        [.. Blocks.Select((b, i) => b is null ? null : Placement.Place(b, Spec.Pieces[i]))];

    /// <summary>
    /// How each piece leads into the next (<see cref="TrackPath"/>), shared by several checks. Jumps
    /// (task 9.5) only with a physics table, which judges them; without one they are breaks.
    /// </summary>
    public TrackPath Path => path ??= Physics is null ? TrackPath.Follow(Placed) : TrackPath.Follow(Placed, Catalog.IntoAir, jumps: true);

    /// <summary>Every game block of the track in driving order, with piece and block index.</summary>
    public IReadOnlyList<ExpandedBlock> Expanded => expanded ??= PrefabExpansion.ExpandTrack(Spec, Blocks, Variants, Path);

    /// <summary>The ground under the track (decision 221); null when no block needs any.</summary>
    public TerrainSolver? Terrain => (terrain ??= new(() => TerrainLayer.Solve(Spec, Catalog, Blocks, Variants, Placed))).Value;

    private Lazy<TerrainSolver?>? terrain;
    private IReadOnlyList<PlacedBlock?>? placed;
    private TrackPath? path;
    private IReadOnlyList<ExpandedBlock>? expanded;

    public static string PiecePath(int index) => $"/pieces/{index}";
}

/// <summary>
/// Runs every check on a spec (Phase 4). Checks are pure functions of the spec and catalog,
/// run in a fixed order, so the same spec always gives the same result (decision 6).
/// </summary>
public static class TrackValidator
{
    /// <summary>The checks in the order they run and report.</summary>
    private static readonly Action<ValidationContext>[] Checks =
    [
        StartFinishCheck.Run,
        ConnectorCheck.Run,
        BoundsCheck.Run,
        OverlapCheck.Run,
        TerrainCheck.Run,
        AreaEdgeCheck.Run,
        CheckpointCheck.Run,
        ApproachCheck.Run,
        PhysicsCheck.Run,
    ];

    /// <param name="prefabs">The environment's prefabs; null = none (tracks of blocks only).</param>
    /// <param name="physics">The physics table; with it the physics checks run too, after the geometry ones.</param>
    public static ValidationResult Validate(TrackSpec spec, BlockCatalog catalog, PrefabLibrary? prefabs = null, PhysicsTable? physics = null)
    {
        if (spec.Environment != catalog.Environment)
            return ValidationResult.FromError(new ValidationIssue("spec.environment",
                $"The spec is for '{spec.Environment}' but the catalog is for '{catalog.Environment}'.", Path: "/environment"));

        var errors = new List<ValidationIssue>();
        var blocks = new CatalogBlock?[spec.Pieces.Count];
        var variants = new PrefabVariant?[spec.Pieces.Count];
        var layouts = new AreaLayout?[spec.Pieces.Count];
        for (var i = 0; i < spec.Pieces.Count; i++)
        {
            var piece = spec.Pieces[i];
            var path = ValidationContext.PiecePath(i);
            if (piece.Block is not null)
            {
                if ((blocks[i] = catalog.Find(piece.Block)) is null)
                    errors.Add(new ValidationIssue("spec.unknown-block",
                        $"Piece {i}: block '{piece.Block}' is not in the {catalog.Environment} catalog.", i, path + "/block"));
            }
            else if (piece.Area is not null)
            {
                var (layout, variant, error, field) = AreaLayouts.Resolve(piece, catalog);
                layouts[i] = layout;
                if (variant is null)
                    errors.Add(new ValidationIssue(field == "area" ? "spec.unknown-area" : "spec.invalid-area", $"Piece {i}: {error}", i, path + "/" + field));
                else
                    (blocks[i], variants[i]) = (variant.Shape, variant);
            }
            else if (prefabs?.Find(piece.Prefab!) is not { } prefab)
            {
                errors.Add(new ValidationIssue("spec.unknown-prefab",
                    $"Piece {i}: prefab '{piece.Prefab}' is not in the {catalog.Environment} prefabs.", i, path + "/prefab"));
            }
            else
            {
                var (variant, error, param) = prefab.Resolve(piece.Params);
                if (variant is null)
                    errors.Add(new ValidationIssue("spec.invalid-param", $"Piece {i}: {error}", i,
                        path + "/params/" + param!.Replace("~", "~0").Replace("/", "~1")));
                else
                    (blocks[i], variants[i]) = (variant.Shape, variant.Placed(piece));
            }
        }

        var context = new ValidationContext(spec, catalog, blocks, variants, physics, layouts);
        context.Errors.AddRange(errors);
        foreach (var check in Checks)
            check(context);
        return new ValidationResult(context.Errors, context.Warnings, context.Profile);
    }
}
