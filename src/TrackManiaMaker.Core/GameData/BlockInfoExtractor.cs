using GBX.NET;
using GBX.NET.Engines.Game;
using GBX.NET.Managers;
using GBX.NET.PAK;
using TrackManiaMaker.Core.Maps;

namespace TrackManiaMaker.Core.GameData;

/// <summary>A connector ("clip") reference of a block unit: the clip's id and/or the file it lives in.</summary>
public sealed record ClipRef(string? Id, string? File);

/// <summary>One grid cell of a block as the game defines it (task 3.2 raw data).</summary>
public sealed record BlockUnitRecord(
    int X,
    int Y,
    int Z,
    string? Surface,
    bool Underground,
    IReadOnlyDictionary<string, IReadOnlyList<ClipRef>> Clips);

/// <summary>What the game's BlockInfo file says about one block, or why it couldn't be read.</summary>
public sealed record BlockInfoRecord(
    string Pak,
    string Path,
    string ClassName,
    string? Name,
    string? Collection,
    int? CopperPrice,
    string? WayPointType,
    IReadOnlyList<BlockUnitRecord> GroundUnits,
    IReadOnlyList<BlockUnitRecord> AirUnits,
    string? Error);

/// <summary>Summary of one pak: how many files of which class it holds, or why it couldn't be opened.</summary>
public sealed record PakSummary(
    string Name,
    bool HasKey,
    int FileCount,
    IReadOnlyDictionary<string, int> ClassCounts,
    string? Error);

public sealed record BlockInfoDump(IReadOnlyList<PakSummary> Paks, IReadOnlyList<BlockInfoRecord> Blocks);

/// <summary>
/// Reads the block definitions (BlockInfo files: name, cells, clips, copper price, start/
/// finish/checkpoint) out of the game's own <c>.pak</c> files (task 3.2). TMNF keeps the
/// decryption keys in <c>packlist.dat</c> next to the paks. Every failure is recorded in the
/// dump instead of stopping, so one run on the user's machine tells us as much as possible.
/// </summary>
public static class BlockInfoExtractor
{
    public static BlockInfoDump Extract(string packsDirectory, TextWriter? log = null)
    {
        GbxSetup.Ensure();

        var packListPath = Path.Combine(packsDirectory, PakList.FileName);
        if (!File.Exists(packListPath))
            throw new FileNotFoundException($"No {PakList.FileName} in {packsDirectory}. Point --packs at the game's Packs folder.", packListPath);

        var keys = PakList.Parse(packListPath).ToKeyInfoDictionary();
        var paks = new List<PakSummary>();
        var blocks = new List<BlockInfoRecord>();

        var pakPaths = Directory.GetFiles(packsDirectory, "*.pak")
            .OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase);
        foreach (var pakPath in pakPaths)
        {
            var pakName = Path.GetFileNameWithoutExtension(pakPath);
            keys.TryGetValue(pakName, out var key);
            log?.WriteLine($"Reading {Path.GetFileName(pakPath)}{(key is null ? " (no key in packlist)" : "")} ...");
            try
            {
                paks.Add(ReadPak(pakPath, pakName, key, blocks, log));
            }
            catch (Exception e)
            {
                paks.Add(new PakSummary(pakName, key is not null, 0, new Dictionary<string, int>(), Describe(e)));
            }
        }

        blocks.Sort((a, b) =>
        {
            var byName = string.CompareOrdinal(a.Name, b.Name);
            if (byName != 0) return byName;
            var byPak = string.CompareOrdinal(a.Pak, b.Pak);
            return byPak != 0 ? byPak : string.CompareOrdinal(a.Path, b.Path);
        });
        return new BlockInfoDump(paks, blocks);
    }

    private static PakSummary ReadPak(string pakPath, string pakName, byte[]? key, List<BlockInfoRecord> blocks, TextWriter? log)
    {
        using var stream = File.OpenRead(pakPath);
        using var pak = Pak.Parse(stream, key);

        var classCounts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var found = 0;
        foreach (var (path, file) in pak.Files.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            var className = ClassManager.GetName(file.ClassId) ?? $"0x{file.ClassId:X8}";
            classCounts[className] = classCounts.GetValueOrDefault(className) + 1;

            var type = ClassManager.GetType(file.ClassId);
            if (type is null || !typeof(CGameCtnBlockInfo).IsAssignableFrom(type))
                continue;

            var logicalPath = path.Replace('\\', '/');
            blocks.Add(ReadBlockInfo(pak, file, pakName, logicalPath, className));
            found++;
        }

        log?.WriteLine($"  {pak.Files.Count} files, {found} block infos");
        return new PakSummary(pakName, key is not null, pak.Files.Count, classCounts, null);
    }

    private static BlockInfoRecord ReadBlockInfo(Pak pak, PakFile file, string pakName, string path, string className)
    {
        try
        {
            var gbx = pak.OpenGbxFile(file, importExternalNodesFromRefTable: true);
            if (gbx.Node is not CGameCtnBlockInfo info)
                return Failed($"not a block info: {gbx.Node?.GetType().Name ?? "no node"}");

            var ground = info.GroundBlockUnitInfos ?? info.VariantBaseGround?.BlockUnitModels;
            var air = info.AirBlockUnitInfos ?? info.VariantBaseAir?.BlockUnitModels;
            return new BlockInfoRecord(pakName, path, className,
                info.Ident.Id, info.Ident.Collection.ToString(), info.CopperPrice, info.WayPointType.ToString(),
                Units(ground), Units(air), null);
        }
        catch (Exception e)
        {
            return Failed(Describe(e));
        }

        BlockInfoRecord Failed(string error) =>
            new(pakName, path, className, null, null, null, null, [], [], error);
    }

    private static List<BlockUnitRecord> Units(CGameCtnBlockUnitInfo[]? units) =>
        units is null ? [] : [.. units.Select(Unit)];

    private static BlockUnitRecord Unit(CGameCtnBlockUnitInfo unit)
    {
        // Older files (TMNF) may store all clips in one list, newer ones per side; keep whatever is there.
        var clips = new SortedDictionary<string, IReadOnlyList<ClipRef>>(StringComparer.Ordinal);
        Add("all", unit.Clips);
        Add("north", unit.ClipsNorth);
        Add("east", unit.ClipsEast);
        Add("south", unit.ClipsSouth);
        Add("west", unit.ClipsWest);
        Add("top", unit.ClipsTop);
        Add("bottom", unit.ClipsBottom);
        return new BlockUnitRecord(unit.RelativeOffset.X, unit.RelativeOffset.Y, unit.RelativeOffset.Z,
            unit.Surface, unit.Underground, clips);

        void Add(string side, External<CGameCtnBlockInfoClip>[]? list)
        {
            if (list is { Length: > 0 })
                clips[side] = [.. list.Select(Clip)];
        }
    }

    private static ClipRef Clip(External<CGameCtnBlockInfoClip> clip)
    {
        string? id;
        try
        {
            id = (clip.Node ?? clip.GetNode())?.Ident.Id;
        }
        catch
        {
            id = null; // the clip file lives in another pak or can't be parsed; its file name still identifies it
        }
        return new ClipRef(string.IsNullOrEmpty(id) ? null : id, clip.File?.FilePath.Replace('\\', '/'));
    }

    private static string Describe(Exception e) => $"{e.GetType().Name}: {e.Message}";
}
