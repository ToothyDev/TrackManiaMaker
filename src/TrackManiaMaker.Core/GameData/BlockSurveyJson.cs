using System.Text.Json;
using TrackManiaMaker.Core.Catalog;
using TrackManiaMaker.Core.Specs;

namespace TrackManiaMaker.Core.GameData;

/// <summary>
/// Writes a <see cref="BlockSurveyResult"/> as stable JSON (same result → same bytes): the raw
/// data committed as <c>data/raw/&lt;environment&gt;-survey.json</c> (task 9.1). Only facts about
/// blocks are written, no map or replay content.
/// </summary>
public static class BlockSurveyJson
{
    public static byte[] Write(BlockSurveyResult survey)
    {
        var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions
        {
            Indented = true,
            IndentSize = 2,
            NewLine = "\n",
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            w.WriteStartObject();
            w.WriteNumber("formatVersion", 1);
            w.WriteString("tool", $"{AppInfo.Name} survey");
            w.WriteString("environment", survey.Environment);
            w.WriteNumber("maps", survey.Maps);
            w.WriteNumber("replays", survey.Replays);
            w.WriteNumber("carHeight", survey.CarHeight);
            w.WriteNumber("cellWidth", survey.CellWidth);
            w.WriteNumber("cellHeight", survey.CellHeight);

            w.WriteStartArray("clipPairs");
            foreach (var p in survey.ClipPairs)
            {
                w.WriteStartObject();
                w.WriteString("a", p.A);
                w.WriteString("b", p.B);
                w.WriteNumber("count", p.Count);
                w.WriteEndObject();
            }
            w.WriteEndArray();

            w.WriteStartArray("blocks");
            foreach (var b in survey.Blocks)
            {
                w.WriteStartObject();
                w.WriteString("name", b.Name);
                w.WriteNumber("maps", b.Maps);
                w.WriteNumber("placed", b.Placed);
                w.WriteNumber("replays", b.Replays);
                w.WriteNumber("samples", b.Samples);
                w.WriteStartObject("variants");
                foreach (var (v, n) in b.Variants)
                    w.WriteNumber(v.ToString(System.Globalization.CultureInfo.InvariantCulture), n);
                w.WriteEndObject();
                if (b.RoadVariants.Count > 0)
                {
                    w.WriteStartArray("roadVariants");
                    foreach (var v in b.RoadVariants)
                    {
                        w.WriteStartObject();
                        w.WriteNumber("variant", v.Variant);
                        w.WriteNumber("count", v.Count);
                        w.WriteStartObject("joinedSides");
                        foreach (var (sides, n) in v.Sides)
                            w.WriteNumber(sides.Length == 0 ? "none" : sides, n);
                        w.WriteEndObject();
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                }
                w.WriteStartArray("ends");
                foreach (var e in b.Ends)
                {
                    w.WriteStartObject();
                    WriteCell(w, e.Cell);
                    w.WriteString("side", e.Side.ToString());
                    if (e.Clip is not null)
                        w.WriteString("clip", e.Clip);
                    w.WriteNumber("in", e.In);
                    w.WriteNumber("out", e.Out);
                    w.WriteNumber("airborne", e.Airborne);
                    if (e.Height is { } h)
                        w.WriteNumber("height", h);
                    if (e.Grade is { } g)
                        w.WriteNumber("grade", g);
                    WriteNeighbours(w, "joins", e.Joins);
                    WriteNeighbours(w, "driven", e.Driven);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                if (b.Passes.Count > 0)
                {
                    w.WriteStartArray("passes");
                    foreach (var p in b.Passes)
                    {
                        w.WriteStartObject();
                        w.WriteString("from", $"{p.FromCell.X},{p.FromCell.Y},{p.FromCell.Z} {p.FromSide}");
                        w.WriteString("to", $"{p.ToCell.X},{p.ToCell.Y},{p.ToCell.Z} {p.ToSide}");
                        w.WriteNumber("count", p.Count);
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        buffer.WriteByte((byte)'\n');
        return buffer.ToArray();
    }

    private static void WriteCell(Utf8JsonWriter w, GridCell c)
    {
        w.WriteNumber("x", c.X);
        w.WriteNumber("y", c.Y);
        w.WriteNumber("z", c.Z);
    }

    private static void WriteNeighbours(Utf8JsonWriter w, string name, IReadOnlyList<SurveyNeighbour> list)
    {
        if (list.Count == 0)
            return;
        w.WriteStartArray(name);
        foreach (var n in list)
            w.WriteStringValue($"{n.Block} {n.Cell.X},{n.Cell.Y},{n.Cell.Z} {n.Side} {n.Count}");
        w.WriteEndArray();
    }
}
