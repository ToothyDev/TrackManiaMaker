import sys, os

root = sys.argv[1]
areas = os.path.join(root, 'src/TrackManiaMaker.Core/Areas')

# --- wrap Lay
p = os.path.join(areas, 'AreaLayout.Lay.cs')
s = open(p).read()
old = 'public static (AreaLayout? Layout, string? Error) Lay(CatalogArea area, int width, IReadOnlyList<AreaStep> path, int shift = 0)\n    {'
assert s.count(old) == 1
new = '''public static (AreaLayout? Layout, string? Error) Lay(CatalogArea area, int width, IReadOnlyList<AreaStep> path, int shift = 0)
    {
        var result = LayCore(area, width, path, shift);
        LayLog.Lay(area, width, path, shift, result.Layout, result.Error);
        return result;
    }

    private static (AreaLayout? Layout, string? Error) LayCore(CatalogArea area, int width, IReadOnlyList<AreaStep> path, int shift = 0)
    {'''
s = s.replace(old, new)
open(p, 'w').write(s)

# --- wrap Place
p = os.path.join(areas, 'AreaBorders.cs')
s = open(p).read()
old = '''    public static IReadOnlyList<ExpandedBlock> Place(IReadOnlyList<(int Index, AreaLayout Layout, SpecPiece Piece)> areas, ISet<GridCell> occupied, CatalogGrid grid,
        TrackPath? path = null)
    {'''
assert s.count(old) == 1
new = '''    public static IReadOnlyList<ExpandedBlock> Place(IReadOnlyList<(int Index, AreaLayout Layout, SpecPiece Piece)> areas, ISet<GridCell> occupied, CatalogGrid grid,
        TrackPath? path = null)
    {
        var result = PlaceCore(areas, occupied, grid, path);
        LayLog.Place(areas, occupied, grid, path, result);
        return result;
    }

    private static IReadOnlyList<ExpandedBlock> PlaceCore(IReadOnlyList<(int Index, AreaLayout Layout, SpecPiece Piece)> areas, ISet<GridCell> occupied, CatalogGrid grid,
        TrackPath? path = null)
    {'''
s = s.replace(old, new)
open(p, 'w').write(s)

open(os.path.join(areas, 'LayLog.cs'), 'w').write(r'''using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Geometry;
using TrackManiaMaker.Core.Prefabs;
using TrackManiaMaker.Core.Specs;
using TrackManiaMaker.Core.Validation;

namespace TrackManiaMaker.Core.Areas;

public static class LayLog
{
    private static readonly object Gate = new();
    private static readonly string? File_ = Environment.GetEnvironmentVariable("LAY_LOG");

    private static string D(double d) => BitConverter.DoubleToInt64Bits(d).ToString("x");

    private static string Hash(string s) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(s)))[..16];

    private static void Write(string line)
    {
        if (File_ is null)
            return;
        lock (Gate)
            File.AppendAllText(File_, line + "\n");
    }

    public static string Digest(AreaLayout? l, string? error)
    {
        var sb = new StringBuilder();
        sb.Append("E:").Append(error).Append('\n');
        if (l is null)
            return sb.ToString();
        sb.Append("W:").Append(l.Width).Append(',').Append(l.Shift).Append('\n');
        sb.Append("SC:").Append(string.Join(";", l.Shape.Cells.Select(c => $"{c.X},{c.Y},{c.Z}"))).Append('\n');
        sb.Append("CN:").Append(string.Join(";", l.Shape.Connectors.Select(c => $"{c.Cell.X},{c.Cell.Y},{c.Cell.Z},{c.Side},{c.Type},{c.Flow}"))).Append('\n');
        var v = l.Variant;
        sb.Append("B:").Append(string.Join(";", v.Blocks.Select(b => $"{b.Block.Id},{b.X},{b.Y},{b.Z},{b.Direction},{b.Skin}"))).Append('\n');
        sb.Append("CB:").Append(string.Join(",", v.ConnectorBlocks)).Append('\n');
        sb.Append("L:").Append(string.Join(";", v.Line!.Select(p => $"{D(p.X)},{D(p.Z)}"))).Append('\n');
        sb.Append("LE:").Append(v.LineEffects is null ? "null" : string.Join(";", v.LineEffects.Select(e => $"{e.Point},{e.Block}"))).Append('\n');
        sb.Append("LK:").Append(v.LineKnots is null ? "null" : string.Join(";", v.LineKnots.Select(e => $"{e.Point},{e.Level},{e.Incline}"))).Append('\n');
        sb.Append("LR:").Append(v.LineRows is null ? "null" : string.Join(";", v.LineRows.Select(r => $"{r.Level0},{r.Grade0},{r.Level1},{r.Grade1},{D(r.T)},{D(r.Rate)}"))).Append('\n');
        sb.Append("LG:").Append(v.LineGates is null ? "null" : string.Join(";", v.LineGates.Select(e => $"{e.From},{e.To},{e.Block}"))).Append('\n');
        sb.Append("LW:").Append(v.LineWalls is null ? "null" : string.Join(";", v.LineWalls.Select(e => $"{e.From},{e.To},{e.Block}"))).Append('\n');
        sb.Append("LD:").Append(v.LineRides is null ? "null" : string.Join(";", v.LineRides.Select(e => $"{e.From},{e.To}"))).Append('\n');
        sb.Append("F:").Append(string.Join(";", l.Floor.Select(c => $"{c.X},{c.Y},{c.Z}"))).Append('\n');
        sb.Append("R:").Append(string.Join(";", l.Ring.Select(c => $"{c.X},{c.Y},{c.Z}"))).Append('\n');
        sb.Append("EE:").Append(string.Join(";", l.EntryEnd.Select(c => $"{c.X},{c.Y},{c.Z}"))).Append('\n');
        sb.Append("XE:").Append(string.Join(";", l.ExitEnd.Select(c => $"{c.X},{c.Y},{c.Z}"))).Append('\n');
        return sb.ToString();
    }

    public static void Lay(CatalogArea area, int width, IReadOnlyList<AreaStep> path, int shift, AreaLayout? layout, string? error)
    {
        if (File_ is null)
            return;
        var input = $"{area.Id}|{width}|{shift}|{string.Join(";", path.Select(s => s.ToString()))}";
        Write($"LAY {Hash(input)} {Hash(Digest(layout, error))}");
    }

    public static void Place(IReadOnlyList<(int Index, AreaLayout Layout, SpecPiece Piece)> areas, ISet<GridCell> occupied, CatalogGrid grid, TrackPath? path, IReadOnlyList<ExpandedBlock> result)
    {
        if (File_ is null)
            return;
        var input = string.Join("|", areas.Select(a => $"{a.Index},{Hash(Digest(a.Layout, null))},{a.Piece.X},{a.Piece.Y},{a.Piece.Z},{a.Piece.Direction}"))
            + "#" + string.Join(";", occupied.OrderBy(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.Z).Select(c => $"{c.X},{c.Y},{c.Z}"))
            + "#" + (path is null ? "null" : string.Join(",", path.Links.Select(k => k?.Jump == true ? "J" : "-")));
        var res = string.Join(";", result.Select(b => $"{b.PieceIndex},{b.BlockIndex},{b.Block.Id},{b.X},{b.Y},{b.Z},{b.Direction},{b.Skin}"));
        Write($"PLACE {Hash(input)} {Hash(res)}");
    }
}
''')
