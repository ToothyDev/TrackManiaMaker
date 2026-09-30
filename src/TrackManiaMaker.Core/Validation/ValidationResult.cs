using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrackManiaMaker.Core.Validation;

/// <summary>
/// One problem found in a spec (decision 7): which check (<see cref="CheckId"/>), which piece
/// (0-based <see cref="PieceIndex"/>, null = the whole spec), which block inside a prefab
/// piece (<see cref="BlockIndex"/>, prefab order; null = the piece as a whole), the JSON Pointer
/// <see cref="Path"/> into the spec, a message, and where useful what was expected, what
/// was found and the difference.
/// </summary>
public sealed record ValidationIssue(
    string CheckId,
    string Message,
    int? PieceIndex = null,
    string? Path = null,
    JsonObject? Expected = null,
    JsonObject? Actual = null,
    JsonObject? Delta = null,
    int? BlockIndex = null);

/// <summary>
/// The outcome of validating a spec. Errors make a track invalid (it is never built);
/// warnings only point out lower driving quality, e.g. a checkpoint driven backwards (decision 60).
/// <see cref="Profile"/> is the simulated run when the physics checks ran.
/// </summary>
public sealed record ValidationResult(IReadOnlyList<ValidationIssue> Errors, IReadOnlyList<ValidationIssue> Warnings, Physics.SpeedProfile? Profile = null)
{
    public bool Valid => Errors.Count == 0;

    public static ValidationResult FromError(ValidationIssue error) => new([error], []);
}

/// <summary>Writes validation results as stable JSON (same result → same bytes).</summary>
public static class ValidationJson
{
    public static byte[] Write(ValidationResult result)
    {
        var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer, new JsonWriterOptions
        {
            Indented = true,
            IndentSize = 2,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }))
        {
            w.WriteStartObject();
            w.WriteBoolean("valid", result.Valid);
            if (result.Profile is { } profile && double.IsFinite(profile.Seconds))
                w.WriteNumber("estimatedSeconds", Math.Round(profile.Seconds, 2));
            WriteIssues(w, "errors", result.Errors);
            WriteIssues(w, "warnings", result.Warnings);
            w.WriteEndObject();
        }
        buffer.WriteByte((byte)'\n');
        return buffer.ToArray();
    }

    public static string WriteString(ValidationResult result) => System.Text.Encoding.UTF8.GetString(Write(result));

    private static void WriteIssues(Utf8JsonWriter w, string name, IReadOnlyList<ValidationIssue> issues)
    {
        w.WriteStartArray(name);
        foreach (var issue in issues)
        {
            w.WriteStartObject();
            if (issue.PieceIndex is { } index)
                w.WriteNumber("pieceIndex", index);
            if (issue.BlockIndex is { } blockIndex)
                w.WriteNumber("blockIndex", blockIndex);
            if (issue.Path is not null)
                w.WriteString("path", issue.Path);
            w.WriteString("checkId", issue.CheckId);
            w.WriteString("message", issue.Message);
            WriteObject(w, "expected", issue.Expected);
            WriteObject(w, "actual", issue.Actual);
            WriteObject(w, "delta", issue.Delta);
            w.WriteEndObject();
        }
        w.WriteEndArray();
    }

    private static void WriteObject(Utf8JsonWriter w, string name, JsonObject? value)
    {
        if (value is null)
            return;
        w.WritePropertyName(name);
        value.WriteTo(w);
    }
}
