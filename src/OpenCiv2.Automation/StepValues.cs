using System.Text.Json;
using System.Text.Json.Nodes;

namespace OpenCiv2.Automation;

internal static class StepValues
{
    internal static bool Name(string? name) => name is { Length: > 0 and <= 64 } && char.IsAsciiLetterLower(name[0])
        && name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-');
    internal static void Fields(JsonElement root, string[] names, string prefix)
    {
        if (root.ValueKind != JsonValueKind.Object)
        { throw new ArgumentException(prefix + "_object_required"); }
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (var property in root.EnumerateObject())
        { if (!names.Contains(property.Name) || !seen.Add(property.Name)) { throw new ArgumentException(prefix + "_unknown_or_duplicate_field"); } }
    }
    internal static string Data(string text, string prefix)
    {
        if (LuaMachine.Utf8.GetByteCount(text) > 8192)
        { throw new ArgumentException(prefix + "_data_budget"); }
        using var json = JsonDocument.Parse(text, new() { MaxDepth = 2 });
        if (json.RootElement.ValueKind != JsonValueKind.Object)
        { throw new ArgumentException(prefix + "_data_required"); }
        var fields = new SortedDictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var field in json.RootElement.EnumerateObject())
        {
            if (!Name(field.Name) || !fields.TryAdd(field.Name, field.Value) || fields.Count > 64
                || !(field.Value.ValueKind is JsonValueKind.True or JsonValueKind.False
                    || field.Value.ValueKind == JsonValueKind.Number && field.Value.TryGetInt32(out _)
                    || field.Value.ValueKind == JsonValueKind.String && LuaMachine.Utf8.GetByteCount(field.Value.GetString()!) <= 1024))
            { throw new ArgumentException(prefix + "_data_invalid"); }
        }
        var canonical = new JsonObject();
        foreach (var (name, value) in fields)
        {
            canonical[name] = value.ValueKind switch
            {
                JsonValueKind.String => JsonValue.Create(value.GetString()),
                JsonValueKind.Number => JsonValue.Create(value.GetInt32()),
                _ => JsonValue.Create(value.GetBoolean())
            };
        }
        string result = canonical.ToJsonString();
        if (LuaMachine.Utf8.GetByteCount(result) > 8192)
        { throw new ArgumentException(prefix + "_data_budget"); }
        return result;
    }
}
