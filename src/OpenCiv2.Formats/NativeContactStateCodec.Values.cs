// OC2CON01 layout from docs/content/native-contact-state-schema.json.
// Regenerate with tools/dotnet/generate_contact_codec.py; review schema changes as format changes.
using OpenCiv2.Base;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

public static partial class NativeContactStateCodec
{
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ScenarioUnitCreationState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Resolved, limits, depth + 1);
        Write(output, value.EventIdentity, limits, depth + 1);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        output.I32(value.Owner);
        Write(output, value.Result, limits, depth + 1);
        Write(output, value.Creation, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ScenarioUnitCreationState? ReadCoreScenarioUnitCreationState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ScenarioUnitCreationState(ReadCoreScenarioUnitCreation(ref input, limits, depth + 1),
            ReadulongOptional(ref input, limits, depth + 1),
            Required(ReadText(ref input)),
            ReadCoreScenarioUnitCreationPhase(ref input, limits, depth + 1),
            input.I32(),
            ReadintOptional(ref input, limits, depth + 1),
            ReadCoreUnitsUnitCreationState(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ScenarioUnitCreation? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        output.I32(value.Type);
        Write(output, Required(value.Locations), limits, depth + 1);
        Flag(output, value.Veteran);
        Text(output, value.Home);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ScenarioUnitCreation? ReadCoreScenarioUnitCreation(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ScenarioUnitCreation(input.I32(),
            input.I32(),
            Required(ReadListContractsMapPoint(ref input, limits, depth + 1)),
            Flag(ref input),
            ReadText(ref input));
    }
    private static void Write(ByteWriter output, OwnedList<global::OpenCiv2.Contracts.MapPoint>? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Count(output, value?.Count ?? -1);
        if (value is null)
        { return; }
        foreach (var item in value)
        { Write(output, item, limits, depth + 1); }
        Budget(output);
    }
    private static OwnedList<global::OpenCiv2.Contracts.MapPoint>? ReadListContractsMapPoint(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var items = new global::OpenCiv2.Contracts.MapPoint[count];
        for (int i = 0; i < count; ++i)
        { items[i] = ReadContractsMapPoint(ref input, limits, depth + 1); }
        return new(items);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.MapPoint value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(value.X);
        output.I32(value.Y);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.MapPoint ReadContractsMapPoint(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Contracts.MapPoint(input.I32(),
            input.I32());
    }
    private static void Write(ByteWriter output, ulong? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.U64(value.Value);
        Budget(output);
    }
    private static ulong? ReadulongOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return input.U64();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ScenarioUnitCreationPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.ScenarioUnitCreationPhase ReadCoreScenarioUnitCreationPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.ScenarioUnitCreationPhase)input.I32();
    }
    private static void Write(ByteWriter output, int? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Value);
        Budget(output);
    }
    private static int? ReadintOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.UnitCreationState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Type, limits, depth + 1);
        Write(output, value.Owner, limits, depth + 1);
        Write(output, value.Position, limits, depth + 1);
        Text(output, Required(value.Call));
        Flag(output, value.RetainedRevelation);
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Created, limits, depth + 1);
        Write(output, value.Result, limits, depth + 1);
        Write(output, value.Revelation, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.UnitCreationState? ReadCoreUnitsUnitCreationState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Units.UnitCreationState(ReadContractsUnitType(ref input, limits, depth + 1),
            ReadContractsCivilizationSlot(ref input, limits, depth + 1),
            ReadContractsMapPoint(ref input, limits, depth + 1),
            Required(ReadText(ref input)),
            Flag(ref input),
            ReadCoreUnitsUnitCreationPhase(ref input, limits, depth + 1),
            ReadContractsUnitTargetOptional(ref input, limits, depth + 1),
            ReadContractsUnitSlotOptional(ref input, limits, depth + 1),
            ReadCoreUnitsUnitRevelationState(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitType value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.U8(value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitType ReadContractsUnitType(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Contracts.UnitType(input.U8());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CivilizationSlot value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.U8(value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CivilizationSlot ReadContractsCivilizationSlot(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Contracts.CivilizationSlot(input.U8());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.UnitCreationPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.UnitCreationPhase ReadCoreUnitsUnitCreationPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.Units.UnitCreationPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitTarget? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitTarget? ReadContractsUnitTargetOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return ReadContractsUnitTarget(ref input, limits, depth + 1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitTarget value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Write(output, value.Slot, limits, depth + 1);
        Write(output, value.Token, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitTarget ReadContractsUnitTarget(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Contracts.UnitTarget(ReadContractsUnitSlot(ref input, limits, depth + 1),
            ReadContractsUnitToken(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitSlot value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.U16(value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitSlot ReadContractsUnitSlot(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Contracts.UnitSlot(input.U16());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitToken value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.U32(value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitToken ReadContractsUnitToken(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Contracts.UnitToken(input.U32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.UnitSlot? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.UnitSlot? ReadContractsUnitSlotOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return ReadContractsUnitSlot(ref input, limits, depth + 1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.UnitRevelationState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Slot);
        Flag(output, value.AllowContact);
        Text(output, Required(value.Call));
        Flag(output, value.RetainedContact);
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Entry, limits, depth + 1);
        Write(output, value.Neighbor, limits, depth + 1);
        Write(output, value.Contact, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.UnitRevelationState? ReadCoreUnitsUnitRevelationState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Units.UnitRevelationState(input.I32(),
            Flag(ref input),
            Required(ReadText(ref input)),
            Flag(ref input),
            ReadCoreUnitsUnitRevelationPhase(ref input, limits, depth + 1),
            ReadCoreUnitsRevelationEntry(ref input, limits, depth + 1),
            ReadCoreUnitsRevelationNeighbor(ref input, limits, depth + 1),
            ReadCoreDiplomaticContactState(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.UnitRevelationPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.UnitRevelationPhase ReadCoreUnitsUnitRevelationPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.Units.UnitRevelationPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.RevelationEntry? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Origin, limits, depth + 1);
        output.I32(value.Owner);
        Write(output, value.Domain, limits, depth + 1);
        Flag(output, value.Extended);
        Flag(output, value.Hidden);
        Flag(output, value.OriginOcean);
        Flag(output, value.FullMap);
        Flag(output, value.OriginPublished);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.RevelationEntry? ReadCoreUnitsRevelationEntry(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Units.RevelationEntry(ReadContractsMapPoint(ref input, limits, depth + 1),
            input.I32(),
            ReadCoreRulesRuleDomain(ref input, limits, depth + 1),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Rules.RuleDomain value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.Rules.RuleDomain ReadCoreRulesRuleDomain(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.Rules.RuleDomain)checked((byte)input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.RevelationNeighbor? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Direction);
        Write(output, value.Position, limits, depth + 1);
        Write(output, value.Unit, limits, depth + 1);
        Write(output, value.Owner, limits, depth + 1);
        Write(output, value.Type, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.RevelationNeighbor? ReadCoreUnitsRevelationNeighbor(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Units.RevelationNeighbor(input.I32(),
            ReadContractsMapPoint(ref input, limits, depth + 1),
            ReadintOptional(ref input, limits, depth + 1),
            ReadintOptional(ref input, limits, depth + 1),
            ReadintOptional(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticContactState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.First);
        output.I32(value.Second);
        Write(output, value.Focus, limits, depth + 1);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Permission, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Audience, limits, depth + 1);
        Flag(output, value.SecondAudience);
        Write(output, value.Exchange, limits, depth + 1);
        Write(output, value.Help, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticContactState? ReadCoreDiplomaticContactState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticContactState(input.I32(),
            input.I32(),
            ReadContractsMapPoint(ref input, limits, depth + 1),
            Required(ReadText(ref input)),
            ReadCoreDiplomaticContactPhase(ref input, limits, depth + 1),
            ReadCoreScenarioPermissionState(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Audience = ReadCoreDiplomaticAudienceState(ref input, limits, depth + 1),
            SecondAudience = Flag(ref input),
            Exchange = ReadCoreAiAiAdvanceExchangeState(ref input, limits, depth + 1),
            Help = ReadCoreAllyHelpState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticContactPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticContactPhase ReadCoreDiplomaticContactPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.DiplomaticContactPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ScenarioPermissionState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.First);
        output.I32(value.Second);
        Flag(output, value.Schism);
        Text(output, Required(value.Call));
        Flag(output, value.SelectedPermission);
        Write(output, value.Allowed, limits, depth + 1);
        Write(output, value.Dispatch, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ScenarioPermissionState? ReadCoreScenarioPermissionState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ScenarioPermissionState(input.I32(),
            input.I32(),
            Flag(ref input),
            Required(ReadText(ref input)),
            Flag(ref input),
            ReadboolOptional(ref input, limits, depth + 1),
            ReadCoreScenarioDispatchState(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, bool? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Flag(output, value.Value);
        Budget(output);
    }
    private static bool? ReadboolOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return Flag(ref input);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ScenarioDispatchState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.U64(value.EventIdentity);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Text, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Technology, limits, depth + 1);
        Write(output, value.Creation, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ScenarioDispatchState? ReadCoreScenarioDispatchState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ScenarioDispatchState(input.U64(),
            Required(ReadText(ref input)),
            ReadCoreScenarioDispatchPhase(ref input, limits, depth + 1),
            ReadCoreScenarioText(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Technology = ReadCoreScenarioGrantState(ref input, limits, depth + 1),
            Creation = ReadCoreScenarioUnitCreationState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ScenarioDispatchPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.ScenarioDispatchPhase ReadCoreScenarioDispatchPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.ScenarioDispatchPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ScenarioText? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Lines), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ScenarioText? ReadCoreScenarioText(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ScenarioText(input.I32(),
            Required(ReadListstring(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, OwnedList<string>? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Count(output, value?.Count ?? -1);
        if (value is null)
        { return; }
        foreach (var item in value)
        { Text(output, Required(item)); }
        Budget(output);
    }
    private static OwnedList<string>? ReadListstring(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var items = new string[count];
        for (int i = 0; i < count; ++i)
        { items[i] = Required(ReadText(ref input)); }
        return new(items);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ScenarioGrantState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.U64(value.EventIdentity);
        Text(output, Required(value.Call));
        Flag(output, value.Started);
        Write(output, value.Result, limits, depth + 1);
        Write(output, value.Grant, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ScenarioGrantState? ReadCoreScenarioGrantState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ScenarioGrantState(input.U64(),
            Required(ReadText(ref input)),
            Flag(ref input),
            ReadintOptional(ref input, limits, depth + 1),
            ReadCoreResearchGrantState(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGrantState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        output.I32(value.Advance);
        output.I32(value.Source);
        Flag(output, value.SkipPedia);
        Text(output, Required(value.Call));
        Flag(output, value.Retained);
        Write(output, value.Phase, limits, depth + 1);
        Flag(output, value.FirstDiscovery);
        Write(output, value.Emissary, limits, depth + 1);
        Write(output, value.Government, limits, depth + 1);
        Write(output, value.Library, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGrantState? ReadCoreResearchGrantState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchGrantState(input.I32(),
            input.I32(),
            input.I32(),
            Flag(ref input),
            Required(ReadText(ref input)),
            Flag(ref input),
            ReadCoreResearchGrantPhase(ref input, limits, depth + 1),
            Flag(ref input),
            ReadCoreEmissaryReceptionState(ref input, limits, depth + 1),
            ReadCoreResearchGovernmentState(ref input, limits, depth + 1),
            ReadCoreResearchGrantState(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGrantPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGrantPhase ReadCoreResearchGrantPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.ResearchGrantPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EmissaryReceptionState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Counterpart);
        Write(output, value.Focus, limits, depth + 1);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        output.I32(value.Attempt);
        Flag(output, value.Forced);
        Write(output, value.Accepted, limits, depth + 1);
        Write(output, value.Pending, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EmissaryReceptionState? ReadCoreEmissaryReceptionState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EmissaryReceptionState(input.I32(),
            input.I32(),
            ReadContractsMapPointOptional(ref input, limits, depth + 1),
            Required(ReadText(ref input)),
            ReadCoreEmissaryPhase(ref input, limits, depth + 1),
            input.I32(),
            Flag(ref input),
            ReadboolOptional(ref input, limits, depth + 1),
            ReadCoreEmissaryDecision(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.MapPoint? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.MapPoint? ReadContractsMapPointOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return ReadContractsMapPoint(ref input, limits, depth + 1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EmissaryPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.EmissaryPhase ReadCoreEmissaryPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.EmissaryPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EmissaryDecision? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Core.EmissaryDecision.Intelligence item:
                output.U8(1);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.EmissaryDecision.Receive item:
                output.U8(2);
                Write(output, item, limits, depth + 1);
                break;
            default:
                throw new InvalidDataException("Unknown contact checkpoint variant");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Core.EmissaryDecision? ReadCoreEmissaryDecision(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return input.U8() switch
        {
            0 => null,
            1 => Required(ReadCoreEmissaryDecisionIntelligence(ref input, limits, depth + 1)),
            2 => Required(ReadCoreEmissaryDecisionReceive(ref input, limits, depth + 1)),
            _ => throw new InvalidDataException("Unknown contact checkpoint variant")
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EmissaryDecision.Intelligence? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Visit), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EmissaryDecision.Intelligence? ReadCoreEmissaryDecisionIntelligence(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EmissaryDecision.Intelligence(Required(ReadCoreEmissaryIntelligence(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EmissaryIntelligence? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Observer);
        output.I32(value.Counterpart);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EmissaryIntelligence? ReadCoreEmissaryIntelligence(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EmissaryIntelligence(input.I32(),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EmissaryDecision.Receive? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Offer), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EmissaryDecision.Receive? ReadCoreEmissaryDecisionReceive(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EmissaryDecision.Receive(Required(ReadCoreEmissaryOffer(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EmissaryOffer? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Actor), limits, depth + 1);
        Write(output, Required(value.Counterpart), limits, depth + 1);
        output.I32(value.AttitudeCategory);
        Flag(output, value.AllowIntelligence);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EmissaryOffer? ReadCoreEmissaryOffer(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EmissaryOffer(Required(ReadCoreEmissarySpeaker(ref input, limits, depth + 1)),
            Required(ReadCoreEmissarySpeaker(ref input, limits, depth + 1)),
            input.I32(),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EmissarySpeaker? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        Text(output, Required(value.Leader));
        Text(output, Required(value.Title));
        Text(output, Required(value.Plural));
        Text(output, Required(value.Adjective));
        Flag(output, value.Female);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EmissarySpeaker? ReadCoreEmissarySpeaker(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EmissarySpeaker(input.I32(),
            Required(ReadText(ref input)),
            Required(ReadText(ref input)),
            Required(ReadText(ref input)),
            Required(ReadText(ref input)),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGovernmentState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        output.I32(value.Advance);
        Flag(output, value.Completed);
        Write(output, value.Pending, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGovernmentState? ReadCoreResearchGovernmentState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchGovernmentState(input.I32(),
            input.I32(),
            Flag(ref input),
            ReadCoreResearchGovernmentChoice(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGovernmentChoice? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        output.I32(value.Advance);
        Write(output, value.Current, limits, depth + 1);
        Write(output, value.Proposed, limits, depth + 1);
        Flag(output, value.Monarchy);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGovernmentChoice? ReadCoreResearchGovernmentChoice(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchGovernmentChoice(input.I32(),
            input.I32(),
            ReadContractsGovernment(ref input, limits, depth + 1),
            ReadContractsGovernment(ref input, limits, depth + 1),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.Government value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.Government ReadContractsGovernment(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Contracts.Government)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticAudienceState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Other);
        Flag(output, value.PlayerInitiated);
        Write(output, value.Focus, limits, depth + 1);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Progress, limits, depth + 1);
        Flag(output, value.ScenarioDenied);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.ResumePhase, limits, depth + 1);
        Write(output, value.Permission, limits, depth + 1);
        Write(output, value.Emissary, limits, depth + 1);
        Write(output, value.Grant, limits, depth + 1);
        Write(output, value.Offer, limits, depth + 1);
        Write(output, value.Exchange, limits, depth + 1);
        Write(output, value.Opening, limits, depth + 1);
        Write(output, value.Conversation, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticAudienceState? ReadCoreDiplomaticAudienceState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticAudienceState(input.I32(),
            input.I32(),
            Flag(ref input),
            ReadContractsMapPoint(ref input, limits, depth + 1),
            Required(ReadText(ref input)),
            ReadCoreAudiencePhase(ref input, limits, depth + 1),
            ReadCoreAudienceProgress(ref input, limits, depth + 1),
            Flag(ref input),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            ResumePhase = ReadCoreAudiencePhase(ref input, limits, depth + 1),
            Permission = ReadCoreScenarioPermissionState(ref input, limits, depth + 1),
            Emissary = ReadCoreEmissaryReceptionState(ref input, limits, depth + 1),
            Grant = ReadCoreResearchGrantState(ref input, limits, depth + 1),
            Offer = ReadCoreAudienceOffer(ref input, limits, depth + 1),
            Exchange = ReadCoreDiplomaticTechnologyState(ref input, limits, depth + 1),
            Opening = ReadCoreOpeningTreatyState(ref input, limits, depth + 1),
            Conversation = ReadCoreDiplomaticConversationState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AudiencePhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.AudiencePhase ReadCoreAudiencePhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.AudiencePhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AudienceProgress value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value.DeclaredWar);
        Flag(output, value.Paid);
        Flag(output, value.Propose);
        Flag(output, value.Hostile);
        Flag(output, value.TechGap);
        Flag(output, value.NoContact);
        Flag(output, value.EmissarySent);
        Flag(output, value.Ended);
        Flag(output, value.Stop);
        Flag(output, value.Accepted);
        Budget(output);
    }
    private static global::OpenCiv2.Core.AudienceProgress ReadCoreAudienceProgress(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Core.AudienceProgress(Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AudienceOffer? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Kind, limits, depth + 1);
        output.I32(value.Recipient);
        Write(output, Required(value.Partner), limits, depth + 1);
        output.I32(value.Reaction);
        output.I32(value.Variant);
        output.I32(value.Gold);
        Write(output, value.Advance, limits, depth + 1);
        Write(output, value.Target, limits, depth + 1);
        Flag(output, value.Aggressive);
        Flag(output, value.Allied);
        Budget(output);
    }
    private static global::OpenCiv2.Core.AudienceOffer? ReadCoreAudienceOffer(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.AudienceOffer(ReadCoreAudienceOfferKind(ref input, limits, depth + 1),
            input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            input.I32(),
            input.I32(),
            input.I32(),
            ReadCoreResearchOption(ref input, limits, depth + 1),
            ReadCoreDiplomaticParty(ref input, limits, depth + 1),
            Flag(ref input),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AudienceOfferKind value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.AudienceOfferKind ReadCoreAudienceOfferKind(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.AudienceOfferKind)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticParty? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        Text(output, Required(value.Plural));
        Text(output, Required(value.Adjective));
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticParty? ReadCoreDiplomaticParty(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticParty(input.I32(),
            Required(ReadText(ref input)),
            Required(ReadText(ref input)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchOption? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Identity);
        Text(output, Required(value.Name));
        Write(output, value.FutureNumber, limits, depth + 1);
        Write(output, value.Prerequisite, limits, depth + 1);
        Text(output, value.PrerequisiteName);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchOption? ReadCoreResearchOption(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchOption(input.I32(),
            Required(ReadText(ref input)),
            ReadintOptional(ref input, limits, depth + 1),
            ReadintOptional(ref input, limits, depth + 1),
            ReadText(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticTechnologyState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Other);
        output.I32(value.Mode);
        Write(output, value.Focus, limits, depth + 1);
        Text(output, Required(value.Call));
        Flag(output, value.SelectionOnly);
        Flag(output, value.DirectSale);
        Write(output, value.Phase, limits, depth + 1);
        Flag(output, value.Allied);
        output.I32(value.Iteration);
        Write(output, value.Survey, limits, depth + 1);
        output.I32(value.Benefit);
        Write(output, value.Purpose, limits, depth + 1);
        Write(output, value.SaleReason, limits, depth + 1);
        Write(output, value.Result, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Offer, limits, depth + 1);
        Write(output, value.Emissary, limits, depth + 1);
        Write(output, value.Grant, limits, depth + 1);
        Write(output, value.Captured, limits, depth + 1);
        Write(output, value.Sale, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticTechnologyState? ReadCoreDiplomaticTechnologyState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticTechnologyState(input.I32(),
            input.I32(),
            input.I32(),
            ReadContractsMapPoint(ref input, limits, depth + 1),
            Required(ReadText(ref input)),
            Flag(ref input),
            Flag(ref input),
            ReadCoreTechnologyPhase(ref input, limits, depth + 1),
            Flag(ref input),
            input.I32(),
            ReadCoreTechnologySurvey(ref input, limits, depth + 1),
            input.I32(),
            ReadCoreTechnologyGrantPurpose(ref input, limits, depth + 1),
            ReadCoreTechnologySaleReason(ref input, limits, depth + 1),
            ReadintOptional(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Offer = ReadCoreTechnologyNegotiationDecision(ref input, limits, depth + 1),
            Emissary = ReadCoreEmissaryReceptionState(ref input, limits, depth + 1),
            Grant = ReadCoreResearchGrantState(ref input, limits, depth + 1),
            Captured = ReadCoreCapturedTechnologyState(ref input, limits, depth + 1),
            Sale = ReadCoreDiplomaticTechnologyState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologyPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologyPhase ReadCoreTechnologyPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.TechnologyPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologySurvey? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.ActorKnown);
        output.I32(value.OtherKnown);
        output.I32(value.BestScore);
        output.I32(value.SecondScore);
        output.I32(value.WantedScore);
        Write(output, value.FirstKnown, limits, depth + 1);
        Write(output, value.BlockingWonder, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologySurvey? ReadCoreTechnologySurvey(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TechnologySurvey(input.I32(),
            input.I32(),
            input.I32(),
            input.I32(),
            input.I32(),
            ReadintOptional(ref input, limits, depth + 1),
            ReadintOptional(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologyGrantPurpose value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologyGrantPurpose ReadCoreTechnologyGrantPurpose(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.TechnologyGrantPurpose)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologySaleReason value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologySaleReason ReadCoreTechnologySaleReason(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.TechnologySaleReason)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologyNegotiationDecision? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Core.TechnologyNegotiationDecision.Captured item:
                output.U8(1);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.TechnologyNegotiationDecision.Emissary item:
                output.U8(2);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.TechnologyNegotiationDecision.Exchange item:
                output.U8(3);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.TechnologyNegotiationDecision.Grant item:
                output.U8(4);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.TechnologyNegotiationDecision.Sale item:
                output.U8(5);
                Write(output, item, limits, depth + 1);
                break;
            default:
                throw new InvalidDataException("Unknown contact checkpoint variant");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologyNegotiationDecision? ReadCoreTechnologyNegotiationDecision(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return input.U8() switch
        {
            0 => null,
            1 => Required(ReadCoreTechnologyNegotiationDecisionCaptured(ref input, limits, depth + 1)),
            2 => Required(ReadCoreTechnologyNegotiationDecisionEmissary(ref input, limits, depth + 1)),
            3 => Required(ReadCoreTechnologyNegotiationDecisionExchange(ref input, limits, depth + 1)),
            4 => Required(ReadCoreTechnologyNegotiationDecisionGrant(ref input, limits, depth + 1)),
            5 => Required(ReadCoreTechnologyNegotiationDecisionSale(ref input, limits, depth + 1)),
            _ => throw new InvalidDataException("Unknown contact checkpoint variant")
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologyNegotiationDecision.Captured? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologyNegotiationDecision.Captured? ReadCoreTechnologyNegotiationDecisionCaptured(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TechnologyNegotiationDecision.Captured(Required(ReadCoreCapturedTechnologyDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CapturedTechnologyDecision? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Core.CapturedTechnologyChoice item:
                output.U8(1);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.CapturedTechnologyDecision.Goal item:
                output.U8(2);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.CapturedTechnologyDecision.Grant item:
                output.U8(3);
                Write(output, item, limits, depth + 1);
                break;
            default:
                throw new InvalidDataException("Unknown contact checkpoint variant");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Core.CapturedTechnologyDecision? ReadCoreCapturedTechnologyDecision(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return input.U8() switch
        {
            0 => null,
            1 => Required(ReadCoreCapturedTechnologyChoice(ref input, limits, depth + 1)),
            2 => Required(ReadCoreCapturedTechnologyDecisionGoal(ref input, limits, depth + 1)),
            3 => Required(ReadCoreCapturedTechnologyDecisionGrant(ref input, limits, depth + 1)),
            _ => throw new InvalidDataException("Unknown contact checkpoint variant")
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CapturedTechnologyChoice? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        output.I32(value.Victim);
        Flag(output, value.Interactive);
        output.I32(value.Recommendation);
        Write(output, Required(value.Options), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.CapturedTechnologyChoice? ReadCoreCapturedTechnologyChoice(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.CapturedTechnologyChoice(input.I32(),
            input.I32(),
            Flag(ref input),
            input.I32(),
            Required(ReadListCoreResearchOption(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, OwnedList<global::OpenCiv2.Core.ResearchOption>? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Count(output, value?.Count ?? -1);
        if (value is null)
        { return; }
        foreach (var item in value)
        { Write(output, Required(item), limits, depth + 1); }
        Budget(output);
    }
    private static OwnedList<global::OpenCiv2.Core.ResearchOption>? ReadListCoreResearchOption(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var items = new global::OpenCiv2.Core.ResearchOption[count];
        for (int i = 0; i < count; ++i)
        { items[i] = Required(ReadCoreResearchOption(ref input, limits, depth + 1)); }
        return new(items);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CapturedTechnologyDecision.Goal? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.CapturedTechnologyDecision.Goal? ReadCoreCapturedTechnologyDecisionGoal(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.CapturedTechnologyDecision.Goal(Required(ReadCoreResearchGoalDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGoalDecision? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Core.ResearchEncyclopediaNotice item:
                output.U8(1);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.ResearchGoalHelp item:
                output.U8(2);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.ResearchGoalNotice item:
                output.U8(3);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.ResearchPathNotice item:
                output.U8(4);
                Write(output, item, limits, depth + 1);
                break;
            default:
                throw new InvalidDataException("Unknown contact checkpoint variant");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGoalDecision? ReadCoreResearchGoalDecision(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return input.U8() switch
        {
            0 => null,
            1 => Required(ReadCoreResearchEncyclopediaNotice(ref input, limits, depth + 1)),
            2 => Required(ReadCoreResearchGoalHelp(ref input, limits, depth + 1)),
            3 => Required(ReadCoreResearchGoalNotice(ref input, limits, depth + 1)),
            4 => Required(ReadCoreResearchPathNotice(ref input, limits, depth + 1)),
            _ => throw new InvalidDataException("Unknown contact checkpoint variant")
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchEncyclopediaNotice? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        Write(output, value.Topic, limits, depth + 1);
        output.I32(value.Identity);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchEncyclopediaNotice? ReadCoreResearchEncyclopediaNotice(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchEncyclopediaNotice(input.I32(),
            ReadCoreResearchTopic(ref input, limits, depth + 1),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchTopic value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchTopic ReadCoreResearchTopic(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.ResearchTopic)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGoalHelp? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        Write(output, value.Category, limits, depth + 1);
        output.I32(value.Identity);
        Text(output, Required(value.Name));
        output.I32(value.Prerequisite);
        Text(output, Required(value.PrerequisiteName));
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGoalHelp? ReadCoreResearchGoalHelp(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchGoalHelp(input.I32(),
            ReadCoreResearchTopic(ref input, limits, depth + 1),
            input.I32(),
            Required(ReadText(ref input)),
            input.I32(),
            Required(ReadText(ref input)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGoalNotice? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        Write(output, value.Category, limits, depth + 1);
        Flag(output, value.Icons);
        Write(output, Required(value.Options), limits, depth + 1);
        Write(output, Required(value.OtherCategories), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGoalNotice? ReadCoreResearchGoalNotice(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchGoalNotice(input.I32(),
            ReadCoreResearchTopic(ref input, limits, depth + 1),
            Flag(ref input),
            Required(ReadListCoreResearchOption(ref input, limits, depth + 1)),
            Required(ReadListCoreResearchTopic(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, OwnedList<global::OpenCiv2.Core.ResearchTopic>? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Count(output, value?.Count ?? -1);
        if (value is null)
        { return; }
        foreach (var item in value)
        { Write(output, item, limits, depth + 1); }
        Budget(output);
    }
    private static OwnedList<global::OpenCiv2.Core.ResearchTopic>? ReadListCoreResearchTopic(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var items = new global::OpenCiv2.Core.ResearchTopic[count];
        for (int i = 0; i < count; ++i)
        { items[i] = ReadCoreResearchTopic(ref input, limits, depth + 1); }
        return new(items);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchPathNotice? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        output.I32(value.Goal);
        Text(output, Required(value.Name));
        Flag(output, value.Stealing);
        Write(output, Required(value.Path), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchPathNotice? ReadCoreResearchPathNotice(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchPathNotice(input.I32(),
            input.I32(),
            Required(ReadText(ref input)),
            Flag(ref input),
            Required(ReadListCoreResearchOption(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CapturedTechnologyDecision.Grant? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.CapturedTechnologyDecision.Grant? ReadCoreCapturedTechnologyDecisionGrant(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.CapturedTechnologyDecision.Grant(Required(ReadCoreResearchGrantDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGrantDecision? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Core.ResearchGrantDecision.Emissary item:
                output.U8(1);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.ResearchGrantDecision.Government item:
                output.U8(2);
                Write(output, item, limits, depth + 1);
                break;
            default:
                throw new InvalidDataException("Unknown contact checkpoint variant");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGrantDecision? ReadCoreResearchGrantDecision(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return input.U8() switch
        {
            0 => null,
            1 => Required(ReadCoreResearchGrantDecisionEmissary(ref input, limits, depth + 1)),
            2 => Required(ReadCoreResearchGrantDecisionGovernment(ref input, limits, depth + 1)),
            _ => throw new InvalidDataException("Unknown contact checkpoint variant")
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGrantDecision.Emissary? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGrantDecision.Emissary? ReadCoreResearchGrantDecisionEmissary(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchGrantDecision.Emissary(Required(ReadCoreEmissaryDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGrantDecision.Government? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Choice), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGrantDecision.Government? ReadCoreResearchGrantDecisionGovernment(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchGrantDecision.Government(Required(ReadCoreResearchGovernmentChoice(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologyNegotiationDecision.Emissary? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologyNegotiationDecision.Emissary? ReadCoreTechnologyNegotiationDecisionEmissary(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TechnologyNegotiationDecision.Emissary(Required(ReadCoreEmissaryDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologyNegotiationDecision.Exchange? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Offer), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologyNegotiationDecision.Exchange? ReadCoreTechnologyNegotiationDecisionExchange(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TechnologyNegotiationDecision.Exchange(Required(ReadCoreTechnologyExchangeOffer(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologyExchangeOffer? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Counterpart), limits, depth + 1);
        Write(output, Required(value.Wanted), limits, depth + 1);
        Write(output, Required(value.Best), limits, depth + 1);
        Write(output, value.Alternative, limits, depth + 1);
        Flag(output, value.Friendly);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologyExchangeOffer? ReadCoreTechnologyExchangeOffer(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TechnologyExchangeOffer(input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            Required(ReadCoreResearchOption(ref input, limits, depth + 1)),
            Required(ReadCoreResearchOption(ref input, limits, depth + 1)),
            ReadCoreResearchOption(ref input, limits, depth + 1),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologyNegotiationDecision.Grant? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologyNegotiationDecision.Grant? ReadCoreTechnologyNegotiationDecisionGrant(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TechnologyNegotiationDecision.Grant(Required(ReadCoreResearchGrantDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologyNegotiationDecision.Sale? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Offer), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologyNegotiationDecision.Sale? ReadCoreTechnologyNegotiationDecisionSale(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TechnologyNegotiationDecision.Sale(Required(ReadCoreTechnologySaleOffer(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TechnologySaleOffer? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Counterpart), limits, depth + 1);
        Write(output, Required(value.Advance), limits, depth + 1);
        output.I32(value.Price);
        output.I32(value.Mode);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TechnologySaleOffer? ReadCoreTechnologySaleOffer(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TechnologySaleOffer(input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            Required(ReadCoreResearchOption(ref input, limits, depth + 1)),
            input.I32(),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CapturedTechnologyState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        output.I32(value.Victim);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Flag(output, value.Interactive);
        output.I32(value.Best);
        output.I32(value.BestValue);
        Write(output, value.Selected, limits, depth + 1);
        Write(output, value.Result, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Choice, limits, depth + 1);
        Write(output, value.Goal, limits, depth + 1);
        Write(output, value.Grant, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.CapturedTechnologyState? ReadCoreCapturedTechnologyState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.CapturedTechnologyState(input.I32(),
            input.I32(),
            Required(ReadText(ref input)),
            ReadCoreCapturedTechnologyPhase(ref input, limits, depth + 1),
            Flag(ref input),
            input.I32(),
            input.I32(),
            ReadintOptional(ref input, limits, depth + 1),
            ReadintOptional(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Choice = ReadCoreCapturedTechnologyChoice(ref input, limits, depth + 1),
            Goal = ReadCoreResearchGoalState(ref input, limits, depth + 1),
            Grant = ReadCoreResearchGrantState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CapturedTechnologyPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.CapturedTechnologyPhase ReadCoreCapturedTechnologyPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.CapturedTechnologyPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ResearchGoalState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        output.I32(value.ExcludeCurrent);
        output.I32(value.OtherCivilization);
        Write(output, value.Category, limits, depth + 1);
        Flag(output, value.Completed);
        Write(output, value.Pending, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ResearchGoalState? ReadCoreResearchGoalState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.ResearchGoalState(input.I32(),
            input.I32(),
            input.I32(),
            ReadCoreResearchTopic(ref input, limits, depth + 1),
            Flag(ref input),
            ReadCoreResearchGoalDecision(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.OpeningTreatyState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Other);
        Write(output, value.Focus, limits, depth + 1);
        Write(output, Required(value.Inputs), limits, depth + 1);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Write(output, Required(value.Progress), limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.ResumePhase, limits, depth + 1);
        output.I32(value.NextAdvance);
        Write(output, value.Offer, limits, depth + 1);
        Write(output, value.Emissary, limits, depth + 1);
        Write(output, value.Grant, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.OpeningTreatyState? ReadCoreOpeningTreatyState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.OpeningTreatyState(input.I32(),
            input.I32(),
            ReadContractsMapPointOptional(ref input, limits, depth + 1),
            Required(ReadCoreOpeningTreatyInputs(ref input, limits, depth + 1)),
            Required(ReadText(ref input)),
            ReadCoreOpeningTreatyPhase(ref input, limits, depth + 1),
            Required(ReadCoreOpeningTreatyResult(ref input, limits, depth + 1)),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            ResumePhase = ReadCoreOpeningTreatyPhase(ref input, limits, depth + 1),
            NextAdvance = input.I32(),
            Offer = ReadCoreOpeningTreatyOffer(ref input, limits, depth + 1),
            Emissary = ReadCoreEmissaryReceptionState(ref input, limits, depth + 1),
            Grant = ReadCoreResearchGrantState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.OpeningTreatyInputs? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Flag(output, value.DeclaredWar);
        Flag(output, value.Paid);
        Flag(output, value.NoContact);
        Flag(output, value.Hostile);
        Budget(output);
    }
    private static global::OpenCiv2.Core.OpeningTreatyInputs? ReadCoreOpeningTreatyInputs(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.OpeningTreatyInputs(Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.OpeningTreatyPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.OpeningTreatyPhase ReadCoreOpeningTreatyPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.OpeningTreatyPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.OpeningTreatyResult? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Flag(output, value.TreatyMade);
        Flag(output, value.Conceded);
        Flag(output, value.SenateBlocked);
        Flag(output, value.EndsAudience);
        Budget(output);
    }
    private static global::OpenCiv2.Core.OpeningTreatyResult? ReadCoreOpeningTreatyResult(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.OpeningTreatyResult(Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.OpeningTreatyOffer? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Kind, limits, depth + 1);
        output.I32(value.Recipient);
        Write(output, Required(value.Partner), limits, depth + 1);
        output.I32(value.Reaction);
        Write(output, value.Target, limits, depth + 1);
        Write(output, value.Advance, limits, depth + 1);
        output.I32(value.Gold);
        Budget(output);
    }
    private static global::OpenCiv2.Core.OpeningTreatyOffer? ReadCoreOpeningTreatyOffer(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.OpeningTreatyOffer(ReadCoreOpeningTreatyOfferKind(ref input, limits, depth + 1),
            input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            input.I32(),
            ReadCoreDiplomaticParty(ref input, limits, depth + 1),
            ReadCoreResearchOption(ref input, limits, depth + 1),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.OpeningTreatyOfferKind value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.OpeningTreatyOfferKind ReadCoreOpeningTreatyOfferKind(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.OpeningTreatyOfferKind)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticConversationState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Other);
        Flag(output, value.PlayerInitiated);
        Write(output, value.Focus, limits, depth + 1);
        Write(output, Required(value.Opening), limits, depth + 1);
        Text(output, Required(value.Call));
        Flag(output, value.CleanupOnly);
        Write(output, value.Phase, limits, depth + 1);
        output.I32(value.Round);
        Flag(output, value.Ended);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Menu, limits, depth + 1);
        Write(output, value.Emissary, limits, depth + 1);
        Write(output, value.Gift, limits, depth + 1);
        Write(output, value.Favor, limits, depth + 1);
        Write(output, value.Proposal, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticConversationState? ReadCoreDiplomaticConversationState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticConversationState(input.I32(),
            input.I32(),
            Flag(ref input),
            ReadContractsMapPointOptional(ref input, limits, depth + 1),
            Required(ReadCoreAudienceConclusion(ref input, limits, depth + 1)),
            Required(ReadText(ref input)),
            Flag(ref input),
            ReadCoreConversationPhase(ref input, limits, depth + 1),
            input.I32(),
            Flag(ref input),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Menu = ReadCoreDiplomaticConversationDecisionMenu(ref input, limits, depth + 1),
            Emissary = ReadCoreEmissaryReceptionState(ref input, limits, depth + 1),
            Gift = ReadCoreDiplomaticGiftState(ref input, limits, depth + 1),
            Favor = ReadCoreDiplomaticFavorState(ref input, limits, depth + 1),
            Proposal = ReadCoreDiplomaticProposalState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AudienceConclusion? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Flag(output, value.TreatyMade);
        Flag(output, value.Paid);
        Flag(output, value.NoContact);
        Flag(output, value.Conceded);
        Flag(output, value.Hostile);
        Flag(output, value.EmissarySent);
        Flag(output, value.Ended);
        Budget(output);
    }
    private static global::OpenCiv2.Core.AudienceConclusion? ReadCoreAudienceConclusion(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.AudienceConclusion(Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ConversationPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.ConversationPhase ReadCoreConversationPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.ConversationPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticConversationDecision.Menu? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Partner), limits, depth + 1);
        Write(output, Required(value.Options), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticConversationDecision.Menu? ReadCoreDiplomaticConversationDecisionMenu(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticConversationDecision.Menu(input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            Required(ReadListint(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, OwnedList<int>? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Count(output, value?.Count ?? -1);
        if (value is null)
        { return; }
        foreach (var item in value)
        { output.I32(item); }
        Budget(output);
    }
    private static OwnedList<int>? ReadListint(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var items = new int[count];
        for (int i = 0; i < count; ++i)
        { items[i] = input.I32(); }
        return new(items);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticGiftState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Other);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Choice, limits, depth + 1);
        Write(output, value.Source, limits, depth + 1);
        Write(output, value.Target, limits, depth + 1);
        Write(output, value.Purpose, limits, depth + 1);
        output.I32(value.Benefit);
        Write(output, value.Grant, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticGiftState? ReadCoreDiplomaticGiftState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticGiftState(input.I32(),
            input.I32(),
            Required(ReadText(ref input)),
            ReadCoreGiftPhase(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Choice = ReadCoreDiplomaticGiftDecision(ref input, limits, depth + 1),
            Source = ReadContractsCitySlotOptional(ref input, limits, depth + 1),
            Target = ReadContractsCitySlotOptional(ref input, limits, depth + 1),
            Purpose = ReadCoreGiftGrantPurpose(ref input, limits, depth + 1),
            Benefit = input.I32(),
            Grant = ReadCoreResearchGrantState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.GiftPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.GiftPhase ReadCoreGiftPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.GiftPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticGiftDecision? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Core.DiplomaticGiftDecision.City item:
                output.U8(1);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.DiplomaticGiftDecision.Gold item:
                output.U8(2);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.DiplomaticGiftDecision.Grant item:
                output.U8(3);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.DiplomaticGiftDecision.Menu item:
                output.U8(4);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.DiplomaticGiftDecision.Technology item:
                output.U8(5);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.DiplomaticGiftDecision.Unit item:
                output.U8(6);
                Write(output, item, limits, depth + 1);
                break;
            default:
                throw new InvalidDataException("Unknown contact checkpoint variant");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticGiftDecision? ReadCoreDiplomaticGiftDecision(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return input.U8() switch
        {
            0 => null,
            1 => Required(ReadCoreDiplomaticGiftDecisionCity(ref input, limits, depth + 1)),
            2 => Required(ReadCoreDiplomaticGiftDecisionGold(ref input, limits, depth + 1)),
            3 => Required(ReadCoreDiplomaticGiftDecisionGrant(ref input, limits, depth + 1)),
            4 => Required(ReadCoreDiplomaticGiftDecisionMenu(ref input, limits, depth + 1)),
            5 => Required(ReadCoreDiplomaticGiftDecisionTechnology(ref input, limits, depth + 1)),
            6 => Required(ReadCoreDiplomaticGiftDecisionUnit(ref input, limits, depth + 1)),
            _ => throw new InvalidDataException("Unknown contact checkpoint variant")
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticGiftDecision.City? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Options), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticGiftDecision.City? ReadCoreDiplomaticGiftDecisionCity(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticGiftDecision.City(input.I32(),
            Required(ReadListCoreGiftCityOption(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, OwnedList<global::OpenCiv2.Core.GiftCityOption>? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Count(output, value?.Count ?? -1);
        if (value is null)
        { return; }
        foreach (var item in value)
        { Write(output, Required(item), limits, depth + 1); }
        Budget(output);
    }
    private static OwnedList<global::OpenCiv2.Core.GiftCityOption>? ReadListCoreGiftCityOption(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var items = new global::OpenCiv2.Core.GiftCityOption[count];
        for (int i = 0; i < count; ++i)
        { items[i] = Required(ReadCoreGiftCityOption(ref input, limits, depth + 1)); }
        return new(items);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.GiftCityOption? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.City, limits, depth + 1);
        Text(output, Required(value.Name));
        Budget(output);
    }
    private static global::OpenCiv2.Core.GiftCityOption? ReadCoreGiftCityOption(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.GiftCityOption(ReadContractsCitySlot(ref input, limits, depth + 1),
            Required(ReadText(ref input)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CitySlot value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.U16(value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CitySlot ReadContractsCitySlot(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Contracts.CitySlot(input.U16());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticGiftDecision.Gold? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Amounts), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticGiftDecision.Gold? ReadCoreDiplomaticGiftDecisionGold(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticGiftDecision.Gold(input.I32(),
            Required(ReadListint(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticGiftDecision.Grant? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticGiftDecision.Grant? ReadCoreDiplomaticGiftDecisionGrant(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticGiftDecision.Grant(Required(ReadCoreResearchGrantDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticGiftDecision.Menu? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Counterpart), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticGiftDecision.Menu? ReadCoreDiplomaticGiftDecisionMenu(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticGiftDecision.Menu(input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticGiftDecision.Technology? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Best), limits, depth + 1);
        Write(output, value.Second, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticGiftDecision.Technology? ReadCoreDiplomaticGiftDecisionTechnology(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticGiftDecision.Technology(input.I32(),
            Required(ReadCoreResearchOption(ref input, limits, depth + 1)),
            ReadCoreResearchOption(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticGiftDecision.Unit? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Options), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticGiftDecision.Unit? ReadCoreDiplomaticGiftDecisionUnit(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticGiftDecision.Unit(input.I32(),
            Required(ReadListCoreGiftUnitOption(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, OwnedList<global::OpenCiv2.Core.GiftUnitOption>? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Count(output, value?.Count ?? -1);
        if (value is null)
        { return; }
        foreach (var item in value)
        { Write(output, Required(item), limits, depth + 1); }
        Budget(output);
    }
    private static OwnedList<global::OpenCiv2.Core.GiftUnitOption>? ReadListCoreGiftUnitOption(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var items = new global::OpenCiv2.Core.GiftUnitOption[count];
        for (int i = 0; i < count; ++i)
        { items[i] = Required(ReadCoreGiftUnitOption(ref input, limits, depth + 1)); }
        return new(items);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.GiftUnitOption? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Unit, limits, depth + 1);
        Text(output, Required(value.Name));
        Budget(output);
    }
    private static global::OpenCiv2.Core.GiftUnitOption? ReadCoreGiftUnitOption(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.GiftUnitOption(ReadContractsUnitSlot(ref input, limits, depth + 1),
            Required(ReadText(ref input)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CitySlot? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CitySlot? ReadContractsCitySlotOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return ReadContractsCitySlot(ref input, limits, depth + 1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.GiftGrantPurpose value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.GiftGrantPurpose ReadCoreGiftGrantPurpose(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.GiftGrantPurpose)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticFavorState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Other);
        Write(output, value.Focus, limits, depth + 1);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        output.I32(value.Iteration);
        Write(output, value.Target, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Choice, limits, depth + 1);
        Write(output, value.Exchange, limits, depth + 1);
        Write(output, value.Grant, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticFavorState? ReadCoreDiplomaticFavorState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticFavorState(input.I32(),
            input.I32(),
            ReadContractsMapPoint(ref input, limits, depth + 1),
            Required(ReadText(ref input)),
            ReadCoreFavorPhase(ref input, limits, depth + 1),
            input.I32(),
            ReadintOptional(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Choice = ReadCoreDiplomaticFavorDecision(ref input, limits, depth + 1),
            Exchange = ReadCoreDiplomaticTechnologyState(ref input, limits, depth + 1),
            Grant = ReadCoreResearchGrantState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.FavorPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.FavorPhase ReadCoreFavorPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.FavorPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticFavorDecision? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Core.DiplomaticFavorDecision.Grant item:
                output.U8(1);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.DiplomaticFavorDecision.Menu item:
                output.U8(2);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.DiplomaticFavorDecision.Target item:
                output.U8(3);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.DiplomaticFavorDecision.Technology item:
                output.U8(4);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.DiplomaticFavorDecision.War item:
                output.U8(5);
                Write(output, item, limits, depth + 1);
                break;
            default:
                throw new InvalidDataException("Unknown contact checkpoint variant");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticFavorDecision? ReadCoreDiplomaticFavorDecision(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return input.U8() switch
        {
            0 => null,
            1 => Required(ReadCoreDiplomaticFavorDecisionGrant(ref input, limits, depth + 1)),
            2 => Required(ReadCoreDiplomaticFavorDecisionMenu(ref input, limits, depth + 1)),
            3 => Required(ReadCoreDiplomaticFavorDecisionTarget(ref input, limits, depth + 1)),
            4 => Required(ReadCoreDiplomaticFavorDecisionTechnology(ref input, limits, depth + 1)),
            5 => Required(ReadCoreDiplomaticFavorDecisionWar(ref input, limits, depth + 1)),
            _ => throw new InvalidDataException("Unknown contact checkpoint variant")
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticFavorDecision.Grant? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticFavorDecision.Grant? ReadCoreDiplomaticFavorDecisionGrant(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticFavorDecision.Grant(Required(ReadCoreResearchGrantDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticFavorDecision.Menu? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Partner), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticFavorDecision.Menu? ReadCoreDiplomaticFavorDecisionMenu(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticFavorDecision.Menu(input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticFavorDecision.Target? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Options), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticFavorDecision.Target? ReadCoreDiplomaticFavorDecisionTarget(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticFavorDecision.Target(input.I32(),
            Required(ReadListCoreDiplomaticParty(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, OwnedList<global::OpenCiv2.Core.DiplomaticParty>? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Count(output, value?.Count ?? -1);
        if (value is null)
        { return; }
        foreach (var item in value)
        { Write(output, Required(item), limits, depth + 1); }
        Budget(output);
    }
    private static OwnedList<global::OpenCiv2.Core.DiplomaticParty>? ReadListCoreDiplomaticParty(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var items = new global::OpenCiv2.Core.DiplomaticParty[count];
        for (int i = 0; i < count; ++i)
        { items[i] = Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)); }
        return new(items);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticFavorDecision.Technology? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticFavorDecision.Technology? ReadCoreDiplomaticFavorDecisionTechnology(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticFavorDecision.Technology(Required(ReadCoreTechnologyNegotiationDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticFavorDecision.War? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Offer), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticFavorDecision.War? ReadCoreDiplomaticFavorDecisionWar(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticFavorDecision.War(Required(ReadCoreMercenaryOffer(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.MercenaryOffer? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Partner), limits, depth + 1);
        Write(output, Required(value.Target), limits, depth + 1);
        Write(output, value.Gold, limits, depth + 1);
        Write(output, value.First, limits, depth + 1);
        Write(output, value.Second, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.MercenaryOffer? ReadCoreMercenaryOffer(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.MercenaryOffer(input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            ReadintOptional(ref input, limits, depth + 1),
            ReadCoreResearchOption(ref input, limits, depth + 1),
            ReadCoreResearchOption(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticProposalState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Other);
        output.I32(value.Proposal);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Flag(output, value.EndsAudience);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Treaty, limits, depth + 1);
        Write(output, value.Demand, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticProposalState? ReadCoreDiplomaticProposalState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticProposalState(input.I32(),
            input.I32(),
            input.I32(),
            Required(ReadText(ref input)),
            ReadCoreDiplomaticProposalPhase(ref input, limits, depth + 1),
            Flag(ref input),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Treaty = ReadCoreTreatyNegotiationState(ref input, limits, depth + 1),
            Demand = ReadCoreDiplomaticDemandState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticProposalPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticProposalPhase ReadCoreDiplomaticProposalPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.DiplomaticProposalPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TreatyNegotiationState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Other);
        Flag(output, value.Alliance);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.AllianceReasons, limits, depth + 1);
        Write(output, value.PeaceReasons, limits, depth + 1);
        Flag(output, value.Willing);
        Flag(output, value.Paid);
        Flag(output, value.EndsAudience);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Offer, limits, depth + 1);
        Write(output, value.Grant, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TreatyNegotiationState? ReadCoreTreatyNegotiationState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TreatyNegotiationState(input.I32(),
            input.I32(),
            Flag(ref input),
            Required(ReadText(ref input)),
            ReadCoreTreatyNegotiationPhase(ref input, limits, depth + 1),
            ReadCoreAiAllianceReasons(ref input, limits, depth + 1),
            ReadCorePeaceReasons(ref input, limits, depth + 1),
            Flag(ref input),
            Flag(ref input),
            Flag(ref input),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Offer = ReadCoreTreatyNegotiationDecision(ref input, limits, depth + 1),
            Grant = ReadCoreResearchGrantState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TreatyNegotiationPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.TreatyNegotiationPhase ReadCoreTreatyNegotiationPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.TreatyNegotiationPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Ai.AllianceReasons value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.Ai.AllianceReasons ReadCoreAiAllianceReasons(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.Ai.AllianceReasons)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.PeaceReasons value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.PeaceReasons ReadCorePeaceReasons(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.PeaceReasons)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TreatyNegotiationDecision? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Core.TreatyNegotiationDecision.Gold item:
                output.U8(1);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.TreatyNegotiationDecision.Grant item:
                output.U8(2);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.TreatyNegotiationDecision.Solidarity item:
                output.U8(3);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.TreatyNegotiationDecision.Technology item:
                output.U8(4);
                Write(output, item, limits, depth + 1);
                break;
            default:
                throw new InvalidDataException("Unknown contact checkpoint variant");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Core.TreatyNegotiationDecision? ReadCoreTreatyNegotiationDecision(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return input.U8() switch
        {
            0 => null,
            1 => Required(ReadCoreTreatyNegotiationDecisionGold(ref input, limits, depth + 1)),
            2 => Required(ReadCoreTreatyNegotiationDecisionGrant(ref input, limits, depth + 1)),
            3 => Required(ReadCoreTreatyNegotiationDecisionSolidarity(ref input, limits, depth + 1)),
            4 => Required(ReadCoreTreatyNegotiationDecisionTechnology(ref input, limits, depth + 1)),
            _ => throw new InvalidDataException("Unknown contact checkpoint variant")
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TreatyNegotiationDecision.Gold? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Partner), limits, depth + 1);
        Flag(output, value.Alliance);
        output.I32(value.Price);
        output.I32(value.Variant);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TreatyNegotiationDecision.Gold? ReadCoreTreatyNegotiationDecisionGold(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TreatyNegotiationDecision.Gold(input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            Flag(ref input),
            input.I32(),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TreatyNegotiationDecision.Grant? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TreatyNegotiationDecision.Grant? ReadCoreTreatyNegotiationDecisionGrant(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TreatyNegotiationDecision.Grant(Required(ReadCoreResearchGrantDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TreatyNegotiationDecision.Solidarity? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Partner), limits, depth + 1);
        Flag(output, value.Alliance);
        Write(output, Required(value.Target), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TreatyNegotiationDecision.Solidarity? ReadCoreTreatyNegotiationDecisionSolidarity(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TreatyNegotiationDecision.Solidarity(input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            Flag(ref input),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.TreatyNegotiationDecision.Technology? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Partner), limits, depth + 1);
        Flag(output, value.Alliance);
        Write(output, Required(value.Advance), limits, depth + 1);
        output.I32(value.Variant);
        Budget(output);
    }
    private static global::OpenCiv2.Core.TreatyNegotiationDecision.Technology? ReadCoreTreatyNegotiationDecisionTechnology(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.TreatyNegotiationDecision.Technology(input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            Flag(ref input),
            Required(ReadCoreResearchOption(ref input, limits, depth + 1)),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticDemandState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Other);
        output.I32(value.Proposal);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        output.I32(value.Moved);
        Flag(output, value.EndsAudience);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Exchange, limits, depth + 1);
        Write(output, value.Grant, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticDemandState? ReadCoreDiplomaticDemandState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.DiplomaticDemandState(input.I32(),
            input.I32(),
            input.I32(),
            Required(ReadText(ref input)),
            ReadCoreDiplomaticDemandPhase(ref input, limits, depth + 1),
            input.I32(),
            Flag(ref input),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Exchange = ReadCoreDiplomaticTechnologyState(ref input, limits, depth + 1),
            Grant = ReadCoreResearchGrantState(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.DiplomaticDemandPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.DiplomaticDemandPhase ReadCoreDiplomaticDemandPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.DiplomaticDemandPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Ai.AiAdvanceExchangeState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.First);
        output.I32(value.Second);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Selections, limits, depth + 1);
        output.I32(value.Next);
        Write(output, value.Result, limits, depth + 1);
        Write(output, value.Grant, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Ai.AiAdvanceExchangeState? ReadCoreAiAiAdvanceExchangeState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Ai.AiAdvanceExchangeState(input.I32(),
            input.I32(),
            Required(ReadText(ref input)),
            ReadCoreAiAiAdvanceExchangePhase(ref input, limits, depth + 1),
            ReadListCoreAiAiAdvanceTransfer(ref input, limits, depth + 1),
            input.I32(),
            ReadboolOptional(ref input, limits, depth + 1),
            ReadCoreResearchGrantState(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Ai.AiAdvanceExchangePhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.Ai.AiAdvanceExchangePhase ReadCoreAiAiAdvanceExchangePhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.Ai.AiAdvanceExchangePhase)input.I32();
    }
    private static void Write(ByteWriter output, OwnedList<global::OpenCiv2.Core.Ai.AiAdvanceTransfer>? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Count(output, value?.Count ?? -1);
        if (value is null)
        { return; }
        foreach (var item in value)
        { Write(output, Required(item), limits, depth + 1); }
        Budget(output);
    }
    private static OwnedList<global::OpenCiv2.Core.Ai.AiAdvanceTransfer>? ReadListCoreAiAiAdvanceTransfer(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var items = new global::OpenCiv2.Core.Ai.AiAdvanceTransfer[count];
        for (int i = 0; i < count; ++i)
        { items[i] = Required(ReadCoreAiAiAdvanceTransfer(ref input, limits, depth + 1)); }
        return new(items);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Ai.AiAdvanceTransfer? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Owner);
        output.I32(value.Advance);
        output.I32(value.Source);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Ai.AiAdvanceTransfer? ReadCoreAiAiAdvanceTransfer(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Ai.AiAdvanceTransfer(input.I32(),
            input.I32(),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AllyHelpState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Ally);
        output.I32(value.Enemy);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Recipient, limits, depth + 1);
        Flag(output, value.Admitted);
        Flag(output, value.Helped);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Write(output, value.Emissary, limits, depth + 1);
        Write(output, value.Offer, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.AllyHelpState? ReadCoreAllyHelpState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.AllyHelpState(input.I32(),
            input.I32(),
            Required(ReadText(ref input)),
            ReadCoreAllyHelpPhase(ref input, limits, depth + 1),
            ReadintOptional(ref input, limits, depth + 1),
            Flag(ref input),
            Flag(ref input),
            Required(ReadListstring(ref input, limits, depth + 1)))
        {
            Emissary = ReadCoreEmissaryReceptionState(ref input, limits, depth + 1),
            Offer = ReadCoreAllyHelpDecision(ref input, limits, depth + 1),
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AllyHelpPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.AllyHelpPhase ReadCoreAllyHelpPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.AllyHelpPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AllyHelpDecision? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Core.AllyHelpDecision.Bonus item:
                output.U8(1);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.AllyHelpDecision.Demand item:
                output.U8(2);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.AllyHelpDecision.Emissary item:
                output.U8(3);
                Write(output, item, limits, depth + 1);
                break;
            default:
                throw new InvalidDataException("Unknown contact checkpoint variant");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Core.AllyHelpDecision? ReadCoreAllyHelpDecision(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return input.U8() switch
        {
            0 => null,
            1 => Required(ReadCoreAllyHelpDecisionBonus(ref input, limits, depth + 1)),
            2 => Required(ReadCoreAllyHelpDecisionDemand(ref input, limits, depth + 1)),
            3 => Required(ReadCoreAllyHelpDecisionEmissary(ref input, limits, depth + 1)),
            _ => throw new InvalidDataException("Unknown contact checkpoint variant")
        };
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AllyHelpDecision.Bonus? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Request), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.AllyHelpDecision.Bonus? ReadCoreAllyHelpDecisionBonus(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.AllyHelpDecision.Bonus(Required(ReadCoreAllyHelpRequest(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AllyHelpRequest? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Recipient);
        Write(output, Required(value.Ally), limits, depth + 1);
        Write(output, Required(value.Enemy), limits, depth + 1);
        output.I32(value.Payment);
        Budget(output);
    }
    private static global::OpenCiv2.Core.AllyHelpRequest? ReadCoreAllyHelpRequest(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.AllyHelpRequest(input.I32(),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AllyHelpDecision.Demand? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Request), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.AllyHelpDecision.Demand? ReadCoreAllyHelpDecisionDemand(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.AllyHelpDecision.Demand(Required(ReadCoreAllyHelpRequest(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.AllyHelpDecision.Emissary? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Decision), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.AllyHelpDecision.Emissary? ReadCoreAllyHelpDecisionEmissary(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.AllyHelpDecision.Emissary(Required(ReadCoreEmissaryDecision(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CivilizationSlot? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CivilizationSlot? ReadContractsCivilizationSlotOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return ReadContractsCivilizationSlot(ref input, limits, depth + 1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ObjectEditResult? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.ObjectEditResult? ReadCoreObjectEditResultOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return ReadCoreObjectEditResult(ref input, limits, depth + 1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.ObjectEditResult value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.ObjectEditResult ReadCoreObjectEditResult(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.ObjectEditResult)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityToken value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.U32(value.Value);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityToken ReadContractsCityToken(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Contracts.CityToken(input.U32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityTarget value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Write(output, value.Slot, limits, depth + 1);
        Write(output, value.Token, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityTarget ReadContractsCityTarget(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Contracts.CityTarget(ReadContractsCitySlot(ref input, limits, depth + 1),
            ReadContractsCityToken(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.CivilizationCheck value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(value.Owner);
        output.I32(value.Killer);
        output.I32(value.Unit);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.CivilizationCheck ReadCoreUnitsCivilizationCheck(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Core.Units.CivilizationCheck(input.I32(),
            input.I32(),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.UnitDeletionPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.UnitDeletionPhase ReadCoreUnitsUnitDeletionPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.Units.UnitDeletionPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.UnitLossKind value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.UnitLossKind ReadCoreUnitsUnitLossKind(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.Units.UnitLossKind)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.UnitLossPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.UnitLossPhase ReadCoreUnitsUnitLossPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.Units.UnitLossPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.SpyEscapePhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.SpyEscapePhase ReadCoreUnitsSpyEscapePhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.Units.SpyEscapePhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.City.CityRemovalPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.City.CityRemovalPhase ReadCoreCityCityRemovalPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.City.CityRemovalPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.CivilizationCheck? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.CivilizationCheck? ReadCoreUnitsCivilizationCheckOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return ReadCoreUnitsCivilizationCheck(ref input, limits, depth + 1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.UnitDeletionCheckpoint? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Slot);
        Flag(output, value.Notify);
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Position, limits, depth + 1);
        Write(output, value.Home, limits, depth + 1);
        Write(output, value.Check, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.UnitDeletionCheckpoint? ReadCoreUnitsUnitDeletionCheckpoint(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Units.UnitDeletionCheckpoint(input.I32(),
            Flag(ref input),
            ReadCoreUnitsUnitDeletionPhase(ref input, limits, depth + 1),
            ReadContractsMapPoint(ref input, limits, depth + 1),
            ReadContractsCitySlotOptional(ref input, limits, depth + 1),
            ReadCoreUnitsCivilizationCheckOptional(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.UnitLossState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Kind, limits, depth + 1);
        output.I32(value.Slot);
        Flag(output, value.Sync);
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Position, limits, depth + 1);
        output.I32(value.Next);
        Flag(output, value.AtSea);
        Write(output, value.Deletion, limits, depth + 1);
        Write(output, value.Child, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.UnitLossState? ReadCoreUnitsUnitLossState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Units.UnitLossState(ReadCoreUnitsUnitLossKind(ref input, limits, depth + 1),
            input.I32(),
            Flag(ref input),
            ReadCoreUnitsUnitLossPhase(ref input, limits, depth + 1),
            ReadContractsMapPoint(ref input, limits, depth + 1),
            input.I32(),
            Flag(ref input),
            ReadCoreUnitsUnitDeletionCheckpoint(ref input, limits, depth + 1),
            ReadCoreUnitsUnitLossState(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Contracts.CityTarget? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Contracts.CityTarget? ReadContractsCityTargetOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return ReadContractsCityTarget(ref input, limits, depth + 1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.City.CityRemovalState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Slot);
        Flag(output, value.Delete);
        Write(output, value.OldOwner, limits, depth + 1);
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Target, limits, depth + 1);
        Write(output, value.Position, limits, depth + 1);
        output.I32(value.Owner);
        output.I32(value.Unit);
        Write(output, value.Loss, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.City.CityRemovalState? ReadCoreCityCityRemovalState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.City.CityRemovalState(input.I32(),
            Flag(ref input),
            ReadintOptional(ref input, limits, depth + 1),
            ReadCoreCityCityRemovalPhase(ref input, limits, depth + 1),
            ReadContractsCityTargetOptional(ref input, limits, depth + 1),
            ReadContractsMapPoint(ref input, limits, depth + 1),
            input.I32(),
            input.I32(),
            ReadCoreUnitsUnitLossState(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.SpyEscapeIdentity? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Unit, limits, depth + 1);
        Write(output, value.Type, limits, depth + 1);
        output.I32(value.Owner);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.SpyEscapeIdentity? ReadCoreUnitsSpyEscapeIdentity(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Units.SpyEscapeIdentity(ReadContractsUnitTarget(ref input, limits, depth + 1),
            ReadContractsUnitType(ref input, limits, depth + 1),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.SpyIncidentRequest? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Victim);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.SpyIncidentRequest? ReadCoreUnitsSpyIncidentRequest(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Units.SpyIncidentRequest(input.I32(),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.SpyEscapeResult? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Flag(output, value.Lost);
        Write(output, value.Incident, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.SpyEscapeResult? ReadCoreUnitsSpyEscapeResult(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Units.SpyEscapeResult(Flag(ref input),
            ReadCoreUnitsSpyIncidentRequest(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.Units.SpyEscapeState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Slot);
        output.I32(value.Mode);
        output.I32(value.Victim);
        Text(output, Required(value.Call));
        Flag(output, value.Caught);
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Identity, limits, depth + 1);
        Write(output, value.Loss, limits, depth + 1);
        Write(output, value.Result, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.Units.SpyEscapeState? ReadCoreUnitsSpyEscapeState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.Units.SpyEscapeState(input.I32(),
            input.I32(),
            input.I32(),
            Required(ReadText(ref input)),
            Flag(ref input),
            ReadCoreUnitsSpyEscapePhase(ref input, limits, depth + 1),
            ReadCoreUnitsSpyEscapeIdentity(ref input, limits, depth + 1),
            ReadCoreUnitsUnitLossState(ref input, limits, depth + 1),
            ReadCoreUnitsSpyEscapeResult(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EspionageIncidentPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.EspionageIncidentPhase ReadCoreEspionageIncidentPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.EspionageIncidentPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EspionagePretext? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, Required(value.Actor), limits, depth + 1);
        Write(output, Required(value.Victim), limits, depth + 1);
        Flag(output, value.Allied);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EspionagePretext? ReadCoreEspionagePretext(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EspionagePretext(Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            Required(ReadCoreDiplomaticParty(ref input, limits, depth + 1)),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EspionageIncidentState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Actor);
        output.I32(value.Victim);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        Write(output, value.Pretext, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EspionageIncidentState? ReadCoreEspionageIncidentState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EspionageIncidentState(input.I32(),
            input.I32(),
            Required(ReadText(ref input)),
            ReadCoreEspionageIncidentPhase(ref input, limits, depth + 1),
            ReadCoreEspionagePretext(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.StartingSite value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Write(output, value.Position, limits, depth + 1);
        output.I32(value.Attempts);
        Budget(output);
    }
    private static global::OpenCiv2.Core.StartingSite ReadCoreStartingSite(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return new global::OpenCiv2.Core.StartingSite(ReadContractsMapPoint(ref input, limits, depth + 1),
            input.I32());
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.StartingSite? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Value, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.StartingSite? ReadCoreStartingSiteOptional(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return ReadCoreStartingSite(ref input, limits, depth + 1);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.StartingSiteSearchState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        Write(output, Required(value.CityCounts), limits, depth + 1);
        Text(output, Required(value.Call));
        output.I32(value.Attempts);
        output.U32(value.ChoiceEpoch);
        Write(output, value.Result, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.StartingSiteSearchState? ReadCoreStartingSiteSearchState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.StartingSiteSearchState(input.I32(),
            Required(ReadListint(ref input, limits, depth + 1)),
            Required(ReadText(ref input)),
            input.I32(),
            input.U32(),
            ReadCoreStartingSiteOptional(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.State.StartingPositions value, Limits limits, int depth)
    {
        limits.Enter(depth);
        for (int i = 0; i < 21; ++i)
        { Write(output, value.Positions[i], limits, depth + 1); }
        Budget(output);
    }
    private static global::OpenCiv2.Core.State.StartingPositions ReadCoreStateStartingPositions(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        var value = new global::OpenCiv2.Core.State.StartingPositions();
        for (int i = 0; i < 21; ++i)
        { value.Positions[i] = ReadContractsMapPoint(ref input, limits, depth + 1); }
        return value;
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CivilizationCreationPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.CivilizationCreationPhase ReadCoreCivilizationCreationPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.CivilizationCreationPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CivilizationCreationState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        Write(output, value.Hints, limits, depth + 1);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        output.I16(value.OldTribe);
        output.I32(value.Blocked);
        Flag(output, value.RestoreAlive);
        output.I32(value.Advance);
        Write(output, value.RegionalCounts, limits, depth + 1);
        Write(output, value.Search, limits, depth + 1);
        Write(output, value.Site, limits, depth + 1);
        Write(output, value.Grant, limits, depth + 1);
        Write(output, value.Unit, limits, depth + 1);
        Write(output, value.Result, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.CivilizationCreationState? ReadCoreCivilizationCreationState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.CivilizationCreationState(input.I32(),
            ReadCoreStateStartingPositions(ref input, limits, depth + 1),
            Required(ReadText(ref input)),
            ReadCoreCivilizationCreationPhase(ref input, limits, depth + 1),
            input.I16(),
            input.I32(),
            Flag(ref input),
            input.I32(),
            ReadListint(ref input, limits, depth + 1),
            ReadCoreStartingSiteSearchState(ref input, limits, depth + 1),
            ReadCoreStartingSiteOptional(ref input, limits, depth + 1),
            ReadCoreResearchGrantState(ref input, limits, depth + 1),
            ReadCoreUnitsUnitCreationState(ref input, limits, depth + 1),
            ReadintOptional(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EliminationCheckPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.EliminationCheckPhase ReadCoreEliminationCheckPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.EliminationCheckPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EliminationCheckFrame? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.Civilization);
        output.I32(value.Killer);
        Text(output, Required(value.Call));
        Write(output, value.Phase, limits, depth + 1);
        output.I32(value.Next);
        Write(output, value.Result, limits, depth + 1);
        Write(output, value.Creation, limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EliminationCheckFrame? ReadCoreEliminationCheckFrame(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EliminationCheckFrame(input.I32(),
            input.I32(),
            Required(ReadText(ref input)),
            ReadCoreEliminationCheckPhase(ref input, limits, depth + 1),
            input.I32(),
            ReadintOptional(ref input, limits, depth + 1),
            ReadCoreCivilizationCreationState(ref input, limits, depth + 1));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EliminationDeletionFrame? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Text(output, Required(value.Call));
        Write(output, Required(value.Deletion), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EliminationDeletionFrame? ReadCoreEliminationDeletionFrame(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EliminationDeletionFrame(Required(ReadText(ref input)),
            Required(ReadCoreUnitsUnitDeletionCheckpoint(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EliminationLossFrame? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Text(output, Required(value.Call));
        Write(output, Required(value.Loss), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EliminationLossFrame? ReadCoreEliminationLossFrame(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EliminationLossFrame(Required(ReadText(ref input)),
            Required(ReadCoreUnitsUnitLossState(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EliminationCityFrame? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Text(output, Required(value.Call));
        Write(output, Required(value.City), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EliminationCityFrame? ReadCoreEliminationCityFrame(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EliminationCityFrame(Required(ReadText(ref input)),
            Required(ReadCoreCityCityRemovalState(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.EliminationEscapeFrame? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Text(output, Required(value.Call));
        Write(output, Required(value.Escape), limits, depth + 1);
        Write(output, value.Incident, limits, depth + 1);
        Flag(output, value.Completed);
        Budget(output);
    }
    private static global::OpenCiv2.Core.EliminationEscapeFrame? ReadCoreEliminationEscapeFrame(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.EliminationEscapeFrame(Required(ReadText(ref input)),
            Required(ReadCoreUnitsSpyEscapeState(ref input, limits, depth + 1)),
            ReadCoreEspionageIncidentState(ref input, limits, depth + 1),
            Flag(ref input));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CivilizationEliminationFrame? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        switch (value)
        {
            case null:
                output.U8(0);
                break;
            case global::OpenCiv2.Core.EliminationCheckFrame item:
                output.U8(1);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.EliminationDeletionFrame item:
                output.U8(2);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.EliminationLossFrame item:
                output.U8(3);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.EliminationCityFrame item:
                output.U8(4);
                Write(output, item, limits, depth + 1);
                break;
            case global::OpenCiv2.Core.EliminationEscapeFrame item:
                output.U8(5);
                Write(output, item, limits, depth + 1);
                break;
            default:
                throw new InvalidDataException("Unknown contact checkpoint variant");
        }
        Budget(output);
    }
    private static global::OpenCiv2.Core.CivilizationEliminationFrame? ReadCoreCivilizationEliminationFrame(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return input.U8() switch
        {
            0 => null,
            1 => Required(ReadCoreEliminationCheckFrame(ref input, limits, depth + 1)),
            2 => Required(ReadCoreEliminationDeletionFrame(ref input, limits, depth + 1)),
            3 => Required(ReadCoreEliminationLossFrame(ref input, limits, depth + 1)),
            4 => Required(ReadCoreEliminationCityFrame(ref input, limits, depth + 1)),
            5 => Required(ReadCoreEliminationEscapeFrame(ref input, limits, depth + 1)),
            _ => throw new InvalidDataException("Unknown contact checkpoint variant")
        };
    }
    private static void Write(ByteWriter output, OwnedList<global::OpenCiv2.Core.CivilizationEliminationFrame>? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Count(output, value?.Count ?? -1);
        if (value is null)
        { return; }
        foreach (var item in value)
        { Write(output, Required(item), limits, depth + 1); }
        Budget(output);
    }
    private static OwnedList<global::OpenCiv2.Core.CivilizationEliminationFrame>? ReadListCoreCivilizationEliminationFrame(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var items = new global::OpenCiv2.Core.CivilizationEliminationFrame[count];
        for (int i = 0; i < count; ++i)
        { items[i] = Required(ReadCoreCivilizationEliminationFrame(ref input, limits, depth + 1)); }
        return new(items);
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.CivilizationEliminationState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I32(value.CandidateBudget);
        Write(output, Required(value.Frames), limits, depth + 1);
        Write(output, value.Result, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.CivilizationEliminationState? ReadCoreCivilizationEliminationState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.CivilizationEliminationState(input.I32(),
            Required(ReadListCoreCivilizationEliminationFrame(ref input, limits, depth + 1)),
            ReadintOptional(ref input, limits, depth + 1),
            Required(ReadListstring(ref input, limits, depth + 1)));
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.WorldDestructionPhase value, Limits limits, int depth)
    {
        limits.Enter(depth);
        output.I32(unchecked((int)value));
        Budget(output);
    }
    private static global::OpenCiv2.Core.WorldDestructionPhase ReadCoreWorldDestructionPhase(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        return (global::OpenCiv2.Core.WorldDestructionPhase)input.I32();
    }
    private static void Write(ByteWriter output, global::OpenCiv2.Core.WorldDestructionEditState? value, Limits limits, int depth)
    {
        limits.Enter(depth);
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Civilization, limits, depth + 1);
        Write(output, value.Cursor, limits, depth + 1);
        Text(output, Required(value.Call));
        output.I32(value.CandidateBudget);
        Write(output, value.Phase, limits, depth + 1);
        output.I32(value.NextCity);
        Write(output, value.Child, limits, depth + 1);
        Write(output, value.Result, limits, depth + 1);
        Write(output, Required(value.PresentationFailures), limits, depth + 1);
        Budget(output);
    }
    private static global::OpenCiv2.Core.WorldDestructionEditState? ReadCoreWorldDestructionEditState(ref ByteReader input, Limits limits, int depth)
    {
        limits.Enter(depth);
        if (!Flag(ref input))
        { return null; }
        return new global::OpenCiv2.Core.WorldDestructionEditState(ReadContractsCivilizationSlotOptional(ref input, limits, depth + 1),
            ReadContractsMapPoint(ref input, limits, depth + 1),
            Required(ReadText(ref input)),
            input.I32(),
            ReadCoreWorldDestructionPhase(ref input, limits, depth + 1),
            input.I32(),
            ReadCoreCivilizationEliminationState(ref input, limits, depth + 1),
            ReadCoreObjectEditResultOptional(ref input, limits, depth + 1))
        {
            PresentationFailures = Required(ReadListstring(ref input, limits, depth + 1)),
        };
    }
}
