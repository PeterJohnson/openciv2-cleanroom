using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

/// <summary>Ordinary classic-world continuation with exact selected rule sources.
/// This is not a VM/full-engine checkpoint; F06 loading still uses the host's selected RNG seeds.</summary>
public sealed record RuleContinuation(GameRuleIdentity Identity, GameplayBundle Bundle, OwnedList<byte> ClassicSave)
{ public RuleDefinitions? Definitions { get; init; } public GameRuleIdentity? LiveIdentity { get; init; } public OwnedList<uint>? UnitFlags { get; init; } public OwnedList<TribeRuleParameters>? Tribes { get; init; } }

/// <summary>Bounded version-1/2/3 rule capsule. No paths are opened, no code executes, and the
/// installed-rule fingerprint must additionally match at the candidate installation boundary.</summary>
public static class RuleContinuationCodec
{
    public const int MaximumSaveBytes = 32 * 1024 * 1024;
    public const int MaximumBytes = MaximumSaveBytes + GameplayArchive.MaximumBytes + 512 * 1024 + NativeProcessCodec.MaximumBytes;
    private const int MaximumIdentityBytes = 64 * 1024, MaximumTextBytes = 4096;
    private static ReadOnlySpan<byte> Magic => "OC2RULE1"u8;
    private static ReadOnlySpan<byte> DefinitionMagic => "OC2RULE2"u8;
    private static ReadOnlySpan<byte> TribeMagic => "OC2RULE3"u8;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    internal static void Match(GameRuleIdentity identity, GameplayBundle bundle)
    {
        if (identity.BundleId != bundle.Id || identity.Revision != bundle.Revision || identity.CustomMode != bundle.CustomMode
            || identity.GameplaySha256 != bundle.SemanticSha256 || identity.BehaviorSha256 != bundle.BehaviorSha256
            || (bundle.Hooks.Count != 0) != (identity.HookBindingsSha256 is not null)
            || (bundle.Calculations.Count != 0) != (identity.CalculationBindingsSha256 is not null))
        {
            throw new InvalidDataException("Continuation rule identity does not match its selected sources.");
        }
    }

    public static byte[] Encode(GameRuleIdentity identity, GameplayBundle bundle, ReadOnlySpan<byte> classicSave, RuleDefinitions? definitions = null, GameRuleIdentity? liveIdentity = null, OwnedList<uint>? unitFlags = null, OwnedList<TribeRuleParameters>? tribes = null)
    {
        var archive = bundle.Archive ?? throw new InvalidDataException("Continuation requires the exact selected gameplay sources.");
        if (archive.Load() != bundle)
        {
            throw new InvalidDataException("Selected gameplay values differ from their source archive.");
        }

        Match(identity, bundle);
        if ((definitions is null) != (liveIdentity is null) || definitions is null && (unitFlags is not null || tribes is not null))
        { throw new InvalidDataException("Live definitions and their identity must be supplied together"); }
        var output = new ByteWriter();
        output.Append(tribes is not null ? TribeMagic : definitions is null ? Magic : DefinitionMagic);
        void Block(ReadOnlySpan<byte> value, int maximum)
        {
            if (value.Length == 0 || value.Length > maximum || (long)output.Count + value.Length + 4 + 32 > MaximumBytes)
            {
                throw new InvalidDataException("Continuation block exceeds its byte budget.");
            }

            output.I32(value.Length);
            output.Append(value);
        }
        void Text(string value) => Block(Utf8.GetBytes(value), MaximumTextBytes);
        Block(GameRuleIdentityContent.Encode(identity), MaximumIdentityBytes);
        Block(archive.Manifest.ToArray(), GameplayArchive.MaximumBytes);
        output.I32(archive.Resources.Count);
        foreach (var resource in archive.Resources.OrderBy(r => r.Path, StringComparer.Ordinal))
        {
            Text(resource.Path);
            Text(resource.Identity);
            Block(resource.Bytes.ToArray(), GameplayArchive.MaximumBytes);
        }
        if (definitions is not null)
        {
            RuleContinuationCodec.Match(liveIdentity!, bundle);
            GameRuleIdentityContent.ValidateDefinitions(liveIdentity!, definitions);
            Block(GameRuleIdentityContent.Encode(liveIdentity!), 64 * 1024);
            Block(NativeProcessCodec.EncodeDefinitions(definitions, unitFlags), NativeProcessCodec.MaximumBytes);
            if (tribes is not null)
            { Block(TribeRuleStateCodec.Encode(tribes), TribeRuleStateCodec.Size); }
        }
        Block(classicSave, MaximumSaveBytes);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static RuleContinuation Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 60 or > MaximumBytes || !(bytes.StartsWith(Magic) || bytes.StartsWith(DefinitionMagic) || bytes.StartsWith(TribeMagic)))
        {
            throw new InvalidDataException("Unsupported rule continuation capsule.");
        }

        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        {
            throw new InvalidDataException("Rule continuation integrity failure.");
        }

        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            static byte[] Block(ref ByteReader input, int maximum)
            {
                int length = input.I32();
                if (length < 1 || length > maximum)
                {
                    throw new InvalidDataException("Continuation block length is invalid.");
                }

                return input.Take(length).ToArray();
            }
            var identity = GameRuleIdentityContent.Decode(Block(ref input, MaximumIdentityBytes));
            var manifest = Block(ref input, GameplayArchive.MaximumBytes);
            int count = input.I32();
            if (count is < 1 or > GameplayArchive.MaximumResources)
            {
                throw new InvalidDataException("Continuation resource count is invalid.");
            }

            var resources = new List<GameplayResource>();
            long total = manifest.Length;
            string? previous = null;
            for (int i = 0; i < count; ++i)
            {
                string path = Utf8.GetString(Block(ref input, MaximumTextBytes));
                if (previous is not null && string.CompareOrdinal(previous, path) >= 0)
                {
                    throw new InvalidDataException("Continuation resources must have unique canonical ordering.");
                }

                previous = path;
                string source = Utf8.GetString(Block(ref input, MaximumTextBytes));
                byte[] data = Block(ref input, checked((int)(GameplayArchive.MaximumBytes - total)));
                total += data.Length;
                resources.Add(new(path, source, new(data)));
            }
            bool hasDefinitions = bytes.StartsWith(DefinitionMagic) || bytes.StartsWith(TribeMagic);
            var liveIdentity = hasDefinitions ? GameRuleIdentityContent.Decode(Block(ref input, 64 * 1024)) : null;
            var definitionState = hasDefinitions
                ? NativeProcessCodec.DecodeDefinitionState(Block(ref input, NativeProcessCodec.MaximumBytes)) : null;
            var definitions = definitionState?.Definitions;
            var tribes = bytes.StartsWith(TribeMagic) ? TribeRuleStateCodec.Decode(Block(ref input, TribeRuleStateCodec.Size)) : null;
            if (definitions is not null)
            { GameRuleIdentityContent.ValidateDefinitions(liveIdentity!, definitions); }
            var save = Block(ref input, MaximumSaveBytes);
            if (!input.Remaining.IsEmpty)
            {
                throw new InvalidDataException("Trailing continuation bytes.");
            }

            var bundle = new GameplayArchive(new(manifest), new(resources)).Load();
            Match(identity, bundle);
            if (liveIdentity is not null)
            { Match(liveIdentity, bundle); }
            return new(identity, bundle, new(save)) { Definitions = definitions, LiveIdentity = liveIdentity, UnitFlags = definitionState?.UnitFlags, Tribes = tribes };
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated rule continuation.", error); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("Invalid continuation text.", error); }
    }
}
