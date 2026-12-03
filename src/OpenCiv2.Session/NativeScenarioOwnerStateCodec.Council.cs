using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    public const int MaximumCouncilBytes = 2 * 1024 * 1024;
    private static ReadOnlySpan<byte> CouncilOperationMagic => "OC2CNL01"u8;

    // Store prepared opinions and chosen graph nodes; captions and video resources
    // are rebound against the enclosing owner's immutable content archive.
    public static byte[] EncodeCouncil(CouncilOperationState saved)
    {
        CouncilOperation.ValidateState(saved);
        var output = new ByteWriter();
        output.Append(CouncilOperationMagic);
        output.I32(saved.Actor);
        Write(output, saved.Recipient);
        Flag(output, saved.Advice is not null);
        if (saved.Advice is { } advice)
        {
            output.I32(advice.Civilization);
            output.I32((int)advice.Era);
            output.I32(advice.Military);
            output.I32(advice.Science);
            output.I32(advice.Economic);
            output.I32(advice.Foreign);
            output.I32(advice.Domestic);
        }
        Write(output, saved.SourceSha256);
        Write(output, saved.Locale);
        Flag(output, saved.Anarchy);
        Write(output, saved.Active is { } active ? (int?)active : null);
        output.U8((byte)saved.Selected.Count);
        foreach (var category in saved.Selected)
        {
            output.U8((byte)category.Advisor);
            output.U8((byte)category.Responses.Count);
            foreach (string response in category.Responses)
            { Write(output, response); }
        }
        Write(output, saved.Prompt);
        Require(output.Count <= MaximumCouncilBytes - 32, "council byte budget exceeded");
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    public static CouncilOperationState DecodeCouncil(ReadOnlySpan<byte> bytes)
    {
        Require(bytes.Length is >= 42 and <= MaximumCouncilBytes && bytes.StartsWith(CouncilOperationMagic)
            && SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]), "invalid council envelope");
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            int actor = input.I32();
            var recipient = ReadParticipantId(ref input);
            CouncilAdvice? advice = Flag(ref input) ? new(input.I32(), (CouncilEra)input.I32(), input.I32(), input.I32(), input.I32(), input.I32(), input.I32()) : null;
            string? source = ReadString(ref input), locale = ReadString(ref input);
            bool anarchy = Flag(ref input);
            int? active = ReadNullableInt32(ref input);
            int count = input.U8();
            Require(count <= 5, "invalid council category count");
            var selected = new CouncilCategoryState[count];
            for (int i = 0; i < count; ++i)
            {
                var advisor = (CouncilAdvisor)input.U8();
                int responses = input.U8();
                Require(responses <= 2, "invalid council response count");
                var ids = new string[responses];
                for (int j = 0; j < responses; ++j)
                { ids[j] = Required(ReadString(ref input)); }
                selected[i] = new(advisor, new(ids));
            }
            var prompt = Required(ReadInteractionSpec(ref input));
            Require(input.Remaining.IsEmpty, "trailing council data");
            var saved = new CouncilOperationState(actor, recipient, advice, source, locale, anarchy,
                active is { } value ? (CouncilAdvisor?)value : null, new(selected), prompt);
            CouncilOperation.ValidateState(saved);
            return saved;
        }
        catch (Exception error) when (error is ArgumentException or DecodeException or OverflowException)
        { throw new InvalidDataException("Invalid council state", error); }
    }
}
