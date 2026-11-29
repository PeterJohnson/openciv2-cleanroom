using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// OC2OWN03 nested technology extension. Only explicit owned values cross this boundary.
public static partial class NativeScenarioOwnerStateCodec
{
    // OC2CMD02 shares the declared grant/prompt value layouts with OC2OWN03.
    internal static void WriteScenarioTechnology(ByteWriter output, ScenarioTechnologyCommandState? value)
    {
        Flag(output, value is not null);
        if (value is not null)
        {
            WriteGrant(output, value.Grant, 0);
            Write(output, value.Prepared);
        }
    }
    internal static ScenarioTechnologyCommandState? ReadScenarioTechnology(ref ByteReader input) =>
        !Flag(ref input) ? null : new(Required(ReadGrant(ref input, 0)), Required(ReadInteractionSpec(ref input)));

    private static void Write(ByteWriter output, ScenarioGrantState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.U64(value.EventIdentity);
        Write(output, Required(value.Call));
        Flag(output, value.Started);
        Write(output, value.Result);
        WriteGrant(output, value.Grant, 0);
        Budget(output);
    }
    private static ScenarioGrantState? ReadScenarioGrantState(ref ByteReader input) => !Flag(ref input) ? null :
        new(input.U64(), Required(ReadString(ref input)), Flag(ref input), ReadNullableInt32(ref input), ReadGrant(ref input, 0));
    private static void WriteGrant(ByteWriter output, ResearchGrantState? value, int depth)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Require(depth < ResearchGrants.MaximumCheckpointDepth, "grant nesting budget exceeded");
        output.I32(value.Civilization);
        output.I32(value.Advance);
        output.I32(value.Source);
        Flag(output, value.SkipPedia);
        Write(output, Required(value.Call));
        Flag(output, value.Retained);
        output.U8((byte)value.Phase);
        Flag(output, value.FirstDiscovery);
        Write(output, value.Emissary);
        Write(output, value.Government);
        WriteGrant(output, value.Library, depth + 1);
        Write(output, Required(value.PresentationFailures));
        Budget(output);
    }
    private static ResearchGrantState? ReadGrant(ref ByteReader input, int depth)
    {
        if (!Flag(ref input))
        { return null; }
        Require(depth < ResearchGrants.MaximumCheckpointDepth, "grant nesting budget exceeded");
        return new(input.I32(), input.I32(), input.I32(), Flag(ref input), Required(ReadString(ref input)), Flag(ref input),
            (ResearchGrantPhase)input.U8(), Flag(ref input), ReadEmissaryReceptionState(ref input), ReadResearchGovernmentState(ref input),
            ReadGrant(ref input, depth + 1), Required(ReadOwnedListString(ref input)));
    }
    private static void Write(ByteWriter output, ResearchGovernmentState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        output.I32(value.Advance);
        Flag(output, value.Completed);
        Flag(output, value.Pending is not null);
        if (value.Pending is { } choice)
        {
            output.I32(choice.Civilization);
            output.I32(choice.Advance);
            output.I32((int)choice.Current);
            output.I32((int)choice.Proposed);
            Flag(output, choice.Monarchy);
        }
        Budget(output);
    }
    private static ResearchGovernmentState? ReadResearchGovernmentState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null; }
        int civilization = input.I32(), advance = input.I32();
        bool completed = Flag(ref input);
        ResearchGovernmentChoice? pending = Flag(ref input) ? new(input.I32(), input.I32(), (Government)input.I32(), (Government)input.I32(), Flag(ref input)) : null;
        return new(civilization, advance, completed, pending);
    }
    private static void Write(ByteWriter output, EmissaryReceptionState? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Counterpart);
        Flag(output, value.Focus.HasValue);
        if (value.Focus is { } focus)
        { Write(output, focus); }
        Write(output, Required(value.Call));
        output.U8((byte)value.Phase);
        output.I32(value.Attempt);
        Flag(output, value.Forced);
        Flag(output, value.Accepted.HasValue);
        if (value.Accepted is { } accepted)
        { Flag(output, accepted); }
        switch (value.Pending)
        {
            case null:
                output.U8(0);
                break;
            case EmissaryDecision.Receive receive:
                output.U8(1);
                Write(output, receive.Offer.Actor);
                Write(output, receive.Offer.Counterpart);
                output.I32(receive.Offer.AttitudeCategory);
                Flag(output, receive.Offer.AllowIntelligence);
                break;
            case EmissaryDecision.Intelligence report:
                output.U8(2);
                output.I32(report.Visit.Observer);
                output.I32(report.Visit.Counterpart);
                break;
            default:
                throw new InvalidDataException("Unknown emissary decision");
        }
        Write(output, Required(value.PresentationFailures));
        Budget(output);
    }
    private static EmissaryReceptionState? ReadEmissaryReceptionState(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null; }
        int actor = input.I32(), counterpart = input.I32();
        OpenCiv2.Contracts.MapPoint? focus = Flag(ref input) ? ReadMapPoint(ref input) : null;
        string call = Required(ReadString(ref input));
        var phase = (EmissaryPhase)input.U8();
        int attempt = input.I32();
        bool forced = Flag(ref input);
        bool? accepted = Flag(ref input) ? Flag(ref input) : null;
        EmissaryDecision? pending = input.U8() switch
        {
            0 => null,
            1 => new EmissaryDecision.Receive(new(ReadEmissarySpeaker(ref input), ReadEmissarySpeaker(ref input), input.I32(), Flag(ref input))),
            2 => new EmissaryDecision.Intelligence(new(input.I32(), input.I32())),
            _ => throw new InvalidDataException("Unknown emissary decision tag")
        };
        return new(actor, counterpart, focus, call, phase, attempt, forced, accepted, pending, Required(ReadOwnedListString(ref input)));
    }
    private static void Write(ByteWriter output, EmissarySpeaker value)
    {
        output.I32(value.Civilization);
        Write(output, Required(value.Leader));
        Write(output, Required(value.Title));
        Write(output, Required(value.Plural));
        Write(output, Required(value.Adjective));
        Flag(output, value.Female);
        Budget(output);
    }
    private static EmissarySpeaker ReadEmissarySpeaker(ref ByteReader input) => new(input.I32(), Required(ReadString(ref input)),
        Required(ReadString(ref input)), Required(ReadString(ref input)), Required(ReadString(ref input)), Flag(ref input));
}
