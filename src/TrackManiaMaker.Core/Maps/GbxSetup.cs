using System.IO.Compression;
using GBX.NET;
using GBX.NET.Extensions;
using GBX.NET.Hashing;
using GBX.NET.LZO;

namespace TrackManiaMaker.Core.Maps;

/// <summary>
/// One-time GBX.NET setup: TMNF map bodies are LZO-compressed (GBX.NET.LZO, GPL-3.0,
/// decision 29), map checksums need CRC32 (GBX.NET.Hashing) and replay ghosts are
/// zlib-compressed (.NET's own zlib, decision 70).
/// </summary>
internal static class GbxSetup
{
    private static readonly Lock Gate = new();
    private static bool zlibSet;

    public static void Ensure()
    {
        lock (Gate)
        {
            Gbx.LZO ??= new Lzo();
            Gbx.CRC32 ??= new CRC32();
            if (!zlibSet) // Gbx.ZLib's getter throws while it is unset
            {
                Gbx.ZLib = new DotNetZLib();
                zlibSet = true;
            }
        }
    }

    /// <summary>
    /// zlib via .NET's built-in <see cref="ZLibStream"/>, instead of the GBX.NET.ZLib package
    /// whose zlib code is Ms-PL licensed, which doesn't mix with GPL-3.0.
    /// </summary>
    private sealed class DotNetZLib : IZLib
    {
        public void Compress(Stream input, Stream output)
        {
            using var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true);
            input.CopyTo(zlib);
        }

        public void Decompress(Stream input, Stream output)
        {
            using var zlib = new ZLibStream(input, CompressionMode.Decompress, leaveOpen: true);
            zlib.CopyTo(output);
        }

        public Stream Decompress(Stream input) => new ZLibStream(input, CompressionMode.Decompress, leaveOpen: true);
    }
}
