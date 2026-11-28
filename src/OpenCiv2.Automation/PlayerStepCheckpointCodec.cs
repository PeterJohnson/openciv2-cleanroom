using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Automation;

/// <summary>Task metadata only. Restoring requires the matching live or independently restored
/// Session lease/command records; these bytes are not a world or VM checkpoint.</summary>
public static partial class PlayerStepCheckpointCodec
{
    public const int MaximumBytes = 32768;
    private static ReadOnlySpan<byte> Magic => "OC2PST01"u8;
    private sealed record Image(ClientIdentity Identity, string ScriptSha256, uint ApiVersion, uint StateVersion, ScriptLimits Limits,
        ScriptStatus Status, string Phase, string Data, ulong? Pending, ulong? Previous,
        ulong[] Commands, ulong SubmissionCursor, uint Resumes, int Attempts, string Error);
    [JsonSourceGenerationOptions(UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
    [JsonSerializable(typeof(Image))]
    private partial class PlayerCodecJson : JsonSerializerContext { }

    public static byte[] Encode(PlayerStepCheckpoint value)
    {
        PlayerStepTask.Validate(value);
        var body = JsonSerializer.SerializeToUtf8Bytes(new Image(value.Identity, value.ScriptSha256, value.ApiVersion, value.StateVersion, value.Limits,
            value.Status, value.Phase, value.Data, value.Pending?.Value, value.Previous?.Value,
            value.Commands.Select(c => c.Value).ToArray(), value.SubmissionCursor, value.Resumes, value.Attempts, value.Error), PlayerCodecJson.Default.Image);
        if (body.Length + 40 > MaximumBytes)
        { throw new ArgumentException("player_step_checkpoint_budget"); }
        byte[] result = new byte[body.Length + 40];
        Magic.CopyTo(result);
        body.CopyTo(result, 8);
        SHA256.HashData(result.AsSpan(0, result.Length - 32)).CopyTo(result, result.Length - 32);
        return result;
    }

    public static PlayerStepCheckpoint Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 42 or > MaximumBytes || !bytes.StartsWith(Magic)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new ArgumentException("player_step_checkpoint_integrity"); }
        try
        {
            var image = JsonSerializer.Deserialize(bytes[8..^32], PlayerCodecJson.Default.Image)
                ?? throw new ArgumentException("player_step_checkpoint_invalid");
            if (image.Identity is null || image.Limits is null || image.Commands is null || image.Error is null || image.Data is null)
            { throw new ArgumentException("player_step_checkpoint_invalid"); }
            var value = new PlayerStepCheckpoint(image.Identity, image.ScriptSha256, image.ApiVersion, image.StateVersion, image.Limits, image.Status,
                image.Phase, image.Data, image.Pending is { } pending ? new(pending) : null,
                image.Previous is { } previous ? new(previous) : null, new(image.Commands.Select(c => new CommandId(c))),
                image.SubmissionCursor, image.Resumes, image.Attempts, image.Error);
            // Canonical bytes reject duplicate fields, alternate numeric encodings and missing
            // fields that a serializer could otherwise silently replace with defaults.
            if (!Encode(value).AsSpan().SequenceEqual(bytes))
            { throw new ArgumentException("player_step_checkpoint_noncanonical"); }
            return value;
        }
        catch (JsonException error) { throw new ArgumentException("player_step_checkpoint_invalid", error); }
    }
}
