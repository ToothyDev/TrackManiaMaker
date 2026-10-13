using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace TrackManiaMaker.Core.Specs;

/// <summary>
/// What the hand-written JSON readers and writers (specs, catalogs, validation results) share:
/// the strict rules for reading (decision 41) and the stable layout for writing.
/// </summary>
internal static class JsonFormat
{
    /// <summary>
    /// Parses UTF-8 JSON, skipping a leading BOM. Text that isn't JSON becomes the exception
    /// <paramref name="notJson"/> makes from the message.
    /// </summary>
    public static JsonDocument Parse(ReadOnlyMemory<byte> utf8Json, Func<string, Exception> notJson)
    {
        if (utf8Json.Span.StartsWith(Encoding.UTF8.Preamble))
            utf8Json = utf8Json[Encoding.UTF8.Preamble.Length..];
        try
        {
            return JsonDocument.Parse(utf8Json);
        }
        catch (JsonException e)
        {
            throw notJson($"Not valid JSON (line {e.LineNumber + 1}, byte {e.BytePositionInLine + 1}): {e.Message}");
        }
    }

    /// <summary>
    /// The object's fields by name; unknown and duplicate fields are errors, made by <paramref name="fail"/> from
    /// the check id's ending (<c>unknown-field</c>, <c>duplicate-field</c>), the field's JSON Pointer and a message.
    /// </summary>
    public static Dictionary<string, JsonElement> Fields(JsonElement obj, string path, string[] allowed, Func<string, string, string, Exception> fail)
    {
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in obj.EnumerateObject())
        {
            var fieldPath = path + "/" + Escape(property.Name);
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
                throw fail("unknown-field", fieldPath, $"Unknown field '{property.Name}'. Allowed: {string.Join(", ", allowed)}.");
            if (!fields.TryAdd(property.Name, property.Value))
                throw fail("duplicate-field", fieldPath, DuplicateMessage(property.Name));
        }
        return fields;
    }

    public static string DuplicateMessage(string name) => $"Field '{name}' appears more than once.";

    /// <summary>Escapes a field name for a JSON Pointer (RFC 6901).</summary>
    public static string Escape(string name) => name.Replace("~", "~0").Replace("/", "~1");

    /// <summary>
    /// Reads a JSON number as an int. Only plain integers: "1.0" and "1e2" are rejected even though they are
    /// whole numbers.
    /// </summary>
    public static bool TryGetInt(JsonElement number, out int value)
    {
        value = 0;
        var raw = number.GetRawText();
        return !raw.Contains('.') && !raw.Contains('e') && !raw.Contains('E') && number.TryGetInt32(out value);
    }

    /// <summary>The bytes of the JSON <paramref name="write"/> writes: no BOM, "\n", 2-space indent, final newline.</summary>
    public static byte[] Write(Action<Utf8JsonWriter> write)
    {
        using var buffer = new MemoryStream();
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
