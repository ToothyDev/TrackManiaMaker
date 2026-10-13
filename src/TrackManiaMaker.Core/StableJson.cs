using System.Text.Encodings.Web;
using System.Text.Json;

namespace TrackManiaMaker.Core;

/// <summary>
/// The layout of the JSON files the tool writes (same content → same bytes): 2-space indent, "\n" line ends, no
/// escaping of non-ASCII text, and a final newline.
/// </summary>
internal static class StableJson
{
    public static byte[] Write(Action<Utf8JsonWriter> write)
    {
        var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions
        {
            Indented = true,
            IndentSize = 2,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
            write(w);
        buffer.WriteByte((byte)'\n');
        return buffer.ToArray();
    }
}
