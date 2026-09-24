using GBX.NET;
using GBX.NET.Hashing;
using GBX.NET.LZO;

namespace TrackManiaMaker.Core.Maps;

/// <summary>
/// One-time GBX.NET setup: TMNF map bodies are LZO-compressed (GBX.NET.LZO, GPL-3.0,
/// decision 29) and map checksums need CRC32 (GBX.NET.Hashing).
/// </summary>
internal static class GbxSetup
{
    private static readonly Lock Gate = new();

    public static void Ensure()
    {
        lock (Gate)
        {
            Gbx.LZO ??= new Lzo();
            Gbx.CRC32 ??= new CRC32();
        }
    }
}
