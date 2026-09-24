using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Physics;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation.Checks;

namespace TrackManiaMaker.Core.Validation;

/// <summary>
/// What the checks work on: the spec, its catalog and each piece's catalog block (null when
/// the piece can't be resolved; that is already reported, and checks skip such pieces), and
/// the physics table (null = no physics checks).
/// </summary>
public sealed class ValidationContext(TrackSpec spec, BlockCatalog catalog, IReadOnlyList<CatalogBlock?> blocks, PhysicsTable? physics = null)
{
    public TrackSpec Spec { get; } = spec;
    public BlockCatalog Catalog { get; } = catalog;
    public IReadOnlyList<CatalogBlock?> Blocks { get; } = blocks;
    public PhysicsTable? Physics { get; } = physics;

    /// <summary>The simulated run, set by the physics check when it ran.</summary>
    public SpeedProfile? Profile { get; set; }

    public List<ValidationIssue> Errors { get; } = [];
    public List<ValidationIssue> Warnings { get; } = [];

    /// <summary>Each piece placed in the world (null for unresolved pieces).</summary>
    public IReadOnlyList<PlacedBlock?> Placed => placed ??=
        [.. Blocks.Select((b, i) => b is null ? null : Placement.Place(b, Spec.Pieces[i]))];

    /// <summary>How each piece leads into the next (<see cref="TrackPath"/>), shared by several checks.</summary>
    public TrackPath Path => path ??= TrackPath.Follow(Placed);

    private IReadOnlyList<PlacedBlock?>? placed;
    private TrackPath? path;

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
        CheckpointCheck.Run,
        PhysicsCheck.Run,
    ];

    /// <summary>Checks a spec; with a physics table, the physics checks run too (after the geometry ones).</summary>
    public static ValidationResult Validate(TrackSpec spec, BlockCatalog catalog, PhysicsTable? physics = null)
    {
        if (spec.Environment != catalog.Environment)
            return ValidationResult.FromError(new ValidationIssue("spec.environment",
                $"The spec is for '{spec.Environment}' but the catalog is for '{catalog.Environment}'.", Path: "/environment"));

        var errors = new List<ValidationIssue>();
        var blocks = new CatalogBlock?[spec.Pieces.Count];
        for (var i = 0; i < spec.Pieces.Count; i++)
        {
            var piece = spec.Pieces[i];
            if (piece.Block is null)
                errors.Add(new ValidationIssue("spec.prefab-not-supported",
                    $"Piece {i} is a prefab ('{piece.Prefab}'); prefabs come in Phase 6.", i, ValidationContext.PiecePath(i) + "/prefab"));
            else if ((blocks[i] = catalog.Find(piece.Block)) is null)
                errors.Add(new ValidationIssue("spec.unknown-block",
                    $"Piece {i}: block '{piece.Block}' is not in the {catalog.Environment} catalog.", i, ValidationContext.PiecePath(i) + "/block"));
        }

        var context = new ValidationContext(spec, catalog, blocks, physics);
        context.Errors.AddRange(errors);
        foreach (var check in Checks)
            check(context);
        return new ValidationResult(context.Errors, context.Warnings, context.Profile);
    }
}
