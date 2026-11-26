using System.Text.Json;
using System.Text.Json.Serialization;
using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

/// <summary>Versioned authored player content. No recipient, authority or engine object is supplied by a script.</summary>
public sealed record PlayerDialogOption(string Id, string Label, string Detail = "");
public sealed record PlayerDialogText(string Label, string Initial, int MaximumLength, string Submit);
public sealed record PlayerDialog(int Version, string Kind, string Prompt, PlayerDialogOption[] Options,
    int? TimeoutMs = null, string? Default = null, PlayerDialogText? Text = null)
{
    public const string CommandName = "ui.dialog";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 8
    };

    private static readonly PlayerDialogJsonContext JsonContext = new(JsonOptions);

    public static PlayerDialog Parse(string json)
    {
        try
        {
            if (System.Text.Encoding.UTF8.GetByteCount(json) > 32768)
            {
                throw new ArgumentException("dialog_payload_budget");
            }
            // Duplicate keys must not silently change the declared content.
            using var document = JsonDocument.Parse(json, new() { MaxDepth = 8 });
            void Unique(JsonElement element)
            {
                if (element.ValueKind == JsonValueKind.Object)
                {
                    var keys = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var property in element.EnumerateObject())
                    {
                        if (!keys.Add(property.Name))
                        {
                            throw new ArgumentException("invalid_dialog");
                        }

                        Unique(property.Value);
                    }
                }
                else if (element.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in element.EnumerateArray())
                    {
                        Unique(item);
                    }
                }
            }
            Unique(document.RootElement);
            var value = JsonSerializer.Deserialize(json, JsonContext.PlayerDialog);
            if (value is null || value.Version != 1 || value.Kind is not ("message" or "choose")
                || !TextValid(value.Prompt, 4096, false) || value.Options is null
                || value.Options.Length is < 1 or > 16
                || value.Options.Any(o => o is null || !IdValid(o.Id) || !TextValid(o.Label, 256, false) || !TextValid(o.Detail, 1024))
                || value.Options.Select(o => o.Id).Distinct(StringComparer.Ordinal).Count() != value.Options.Length
                || value.Kind == "message" && (value.Options.Length != 1 || value.Options[0].Id != "ack" || value.Text is not null)
                || value.TimeoutMs is < 1 or > 3600000
                || value.Default is not null && (value.TimeoutMs is null || !value.Options.Any(o => o.Id == value.Default))
                || value.Text is { } text && (!TextValid(text.Label, 128, false) || text.MaximumLength is < 1 or > 256
                    || !TextValid(text.Initial, text.MaximumLength) || !value.Options.Any(o => o.Id == text.Submit)))
            {
                throw new ArgumentException("invalid_dialog");
            }

            return value;
        }
        catch (JsonException) { throw new ArgumentException("invalid_dialog"); }
    }

    private static bool IdValid(string? value) => value is { Length: >= 1 and <= 64 }
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.');
    private static bool TextValid(string? value, int limit, bool empty = true) => value is not null
        && (empty || !string.IsNullOrWhiteSpace(value)) && !value.Contains('\0') && value.EnumerateRunes().Count() <= limit;

    public static CommandRequest Request(string json) => new(CommandName, new([new("spec", new CommandValue.Text(json))]));
}

[JsonSerializable(typeof(PlayerDialog))]
internal partial class PlayerDialogJsonContext : JsonSerializerContext { }
