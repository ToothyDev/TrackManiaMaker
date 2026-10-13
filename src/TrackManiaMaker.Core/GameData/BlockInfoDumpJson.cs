using System.Text.Json;

namespace TrackManiaMaker.Core.GameData;

/// <summary>
/// Writes a <see cref="BlockInfoDump"/> as stable JSON (same dump → same bytes), the raw data
/// the user commits to <c>data/raw/</c> (task 3.2). Only facts about blocks are written, no
/// game assets.
/// </summary>
public static class BlockInfoDumpJson
{
    public static byte[] Write(BlockInfoDump dump)
    {
        return JsonFormat.Write(w =>
        {
            w.WriteStartObject();
            w.WriteNumber("formatVersion", 1);
            w.WriteString("tool", $"{AppInfo.Name} extract-blocks");

            w.WriteStartArray("paks");
            foreach (var pak in dump.Paks)
            {
                w.WriteStartObject();
                w.WriteString("name", pak.Name);
                w.WriteBoolean("hasKey", pak.HasKey);
                w.WriteNumber("fileCount", pak.FileCount);
                if (pak.Error is not null) w.WriteString("error", pak.Error);
                w.WriteStartObject("classCounts");
                foreach (var (name, count) in pak.ClassCounts.OrderBy(c => c.Key, StringComparer.Ordinal))
                    w.WriteNumber(name, count);
                w.WriteEndObject();
                w.WriteEndObject();
            }
            w.WriteEndArray();

            w.WriteStartArray("blocks");
            foreach (var block in dump.Blocks)
            {
                w.WriteStartObject();
                w.WriteOptional("name", block.Name);
                w.WriteOptional("collection", block.Collection);
                w.WriteString("class", block.ClassName);
                w.WriteString("pak", block.Pak);
                w.WriteString("path", block.Path);
                if (block.CopperPrice is { } price) w.WriteNumber("copperPrice", price);
                w.WriteOptional("wayPointType", block.WayPointType);
                w.WriteOptional("error", block.Error);
                WriteUnits(w, "groundUnits", block.GroundUnits);
                WriteUnits(w, "airUnits", block.AirUnits);
                w.WriteEndObject();
            }
            w.WriteEndArray();

            w.WriteEndObject();
        });
    }

    private static void WriteUnits(Utf8JsonWriter w, string name, IReadOnlyList<BlockUnitRecord> units)
    {
        w.WriteStartArray(name);
        foreach (var unit in units)
        {
            w.WriteStartObject();
            w.WriteNumber("x", unit.X);
            w.WriteNumber("y", unit.Y);
            w.WriteNumber("z", unit.Z);
            w.WriteOptional("surface", unit.Surface);
            if (unit.Underground) w.WriteBoolean("underground", true);
            w.WriteStartObject("clips");
            foreach (var (side, clips) in unit.Clips.OrderBy(c => c.Key, StringComparer.Ordinal))
            {
                w.WriteStartArray(side);
                foreach (var clip in clips)
                {
                    w.WriteStartObject();
                    w.WriteOptional("id", clip.Id);
                    w.WriteOptional("file", clip.File);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }
            w.WriteEndObject();
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }
}
