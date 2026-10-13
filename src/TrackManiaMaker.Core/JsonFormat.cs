using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace TrackManiaMaker.Core;

/// <summary>A data file that breaks its format: the check that failed, where (a JSON Pointer) and why.</summary>
public abstract class DataFormatException(string checkId, string path, string message) : Exception(message)
{
    public string CheckId { get; } = checkId;
    public string Path { get; } = path;

    /// <summary>What kind of file it is, for messages ("Catalog", "Prefab", …).</summary>
    public abstract string FileKind { get; }
}

/// <summary>
/// What the hand-written JSON readers and writers share:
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

    /// <summary>Makes the exception for a check id's ending (e.g. <c>invalid-value</c>), a JSON Pointer and a message.</summary>
    public delegate Exception Fail(string check, string path, string message);

    /// <summary>
    /// The plainer rules of the physics table and track types: an object's fields by name; unknown fields (when
    /// <paramref name="allowed"/> is given), nulls and duplicates are errors.
    /// </summary>
    public static Dictionary<string, JsonElement> PlainFields(JsonElement element, string path, string[]? allowed, Fail fail)
    {
        if (element.ValueKind != JsonValueKind.Object)
            throw fail("invalid-value", path, "Expected an object.");
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var fieldPath = path + "/" + property.Name;
            if (allowed is not null && !allowed.Contains(property.Name))
                throw fail("unknown-field", fieldPath, $"Unknown field '{property.Name}'.");
            if (property.Value.ValueKind == JsonValueKind.Null)
                throw fail("invalid-value", fieldPath, $"Field '{property.Name}' is null.");
            if (!fields.TryAdd(property.Name, property.Value))
                throw fail("duplicate-field", fieldPath, DuplicateMessage(property.Name));
        }
        return fields;
    }

    public static JsonElement Required(Dictionary<string, JsonElement> f, string name, string path, Fail fail) =>
        f.TryGetValue(name, out var element) ? element : throw fail("missing-field", path + "/" + name, $"Field '{name}' is missing.");

    /// <summary>A finite number (the plainer rules).</summary>
    public static double Number(JsonElement element, string path, Fail fail) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out var v) && double.IsFinite(v)
            ? v
            : throw fail("invalid-value", path, "Expected a number.");

    /// <summary>An integer (the plainer rules).</summary>
    public static int Integer(JsonElement element, string path, Fail fail) =>
        element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var v)
            ? v
            : throw fail("invalid-value", path, "Expected an integer.");

    /// <summary>A non-empty string (the plainer rules).</summary>
    public static string Text(JsonElement element, string path, Fail fail) =>
        element.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(element.GetString())
            ? element.GetString()!
            : throw fail("invalid-value", path, "Expected a non-empty string.");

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

    /// <summary>Writes the field only when it has a value.</summary>
    public static void WriteOptional(this Utf8JsonWriter w, string name, string? value)
    {
        if (value is not null)
            w.WriteString(name, value);
    }

    /// <summary>Writes a number rounded to <paramref name="digits"/> decimals.</summary>
    public static void WriteRounded(this Utf8JsonWriter w, string name, double value, int digits) => w.WriteNumber(name, Math.Round(value, digits));
}
