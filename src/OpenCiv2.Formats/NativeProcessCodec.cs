using System.Security.Cryptography;
using System.Text.Json;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

public sealed record NativeRuleBindings(RuleHookBindings? Hooks, RuleCalculationBindings? Calculations);

/// <summary>Native process state, including mutable installed rules and naming cursors.
/// Decode creates a fresh process; the owner must construct its world against that fallback
/// and bind all remaining components before installation. Executable rules are never invoked.</summary>
public static partial class NativeProcessCodec
{
    public const int MaximumBytes = 64 * 1024 * 1024, MaximumTextUnits = 65536, MaximumListItems = 65536;
    public const int MaximumConditionNodes = 65536, MaximumConditionDepth = 64;
    private static ReadOnlySpan<byte> Magic => "OC2PRC01"u8;

    public static byte[] Encode(ProcessContext process)
    {
        ArgumentNullException.ThrowIfNull(process);
        var output = new ByteWriter();
        var scenario = process.Rules.Definitions.Behaviors?.Scenario;
        var unitFlags = RuleCompatibility.CaptureUnitFlags(process.Rules.Definitions);
        output.Append(unitFlags is null ? scenario is null ? Magic : "OC2PRC02"u8 : scenario is null ? "OC2PRC03"u8 : "OC2PRC04"u8);
        Binding(output, HookFingerprint(process.Rules.Definitions.Hooks));
        Binding(output, CalculationFingerprint(process.Rules.Definitions.Calculations));
        output.U32(process.Tokens.NextUnit);
        output.U32(process.Tokens.NextCity);
        Write(output, process.OrdinaryPreferences);
        Write(output, process.MultiplayerPreferences);
        for (int i = 0; i < 6; ++i)
        { output.I32(process.TextParameters.Numbers[i]); }
        foreach (var value in process.TextParameters.Strings)
        { Text(output, value); }
        Text(output, process.TextParameters.Line);
        Write(output, process.Fallback.Value);
        var rules = process.Rules;
        Flag(output, rules.IsLoaded);
        Flag(output, rules.DoubleMovementApplied);
        output.I32(rules.Labels.StatusLanguage);
        output.I32(rules.Labels.DeclaredCount);
        Count(output, rules.Labels.Entries.Count);
        foreach (var value in rules.Labels.Entries)
        { Text(output, value); }
        foreach (var value in rules.Labels.Popups)
        { Text(output, value); }
        foreach (var leader in rules.Leaders)
        { WriteLeader(output, leader); }
        var tables = rules.Definitions;
        Write(output, tables.Cosmic);
        output.U16(tables.EnabledAdvanceCount);
        foreach (var value in tables.Advances)
        { Write(output, value); }
        foreach (var value in tables.Improvements)
        { Write(output, value); }
        foreach (var value in tables.WonderObsolescence)
        { output.I16((short)value); }
        foreach (var value in tables.Units)
        { Write(output, value); }
        foreach (var value in tables.Terrain)
        { Write(output, value); }
        foreach (var value in tables.Governments)
        { Write(output, value); }
        foreach (var value in tables.Tribes)
        { Write(output, value); }
        foreach (var value in tables.Commodities)
        { Write(output, value); }
        foreach (var value in tables.Orders)
        { Write(output, value); }
        foreach (var value in tables.Difficulties)
        { Write(output, value); }
        foreach (var value in tables.DiplomaticAttitudes)
        { Write(output, value); }
        WriteBehaviors(output, tables.Behaviors);
        if (scenario is not null)
        {
            byte[] declaration = NativeScenarioVariableCodec.Encode(new(scenario, 0, new(scenario.Definitions.Select(d => d.Initial))));
            output.I32(declaration.Length);
            output.Append(declaration);
        }
        if (unitFlags is not null)
        { foreach (uint value in unitFlags) { output.U32(value); } }
        Budget(output, 32);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static ProcessContext Decode(ReadOnlySpan<byte> bytes, RuleHookBindings? hooks = null,
        RuleCalculationBindings? calculations = null, Func<RuleDefinitions, NativeRuleBindings>? bind = null)
    {
        if (bind is not null && (hooks is not null || calculations is not null))
        { throw new ArgumentException("Supply either existing bindings or a binding factory"); }
        bool compatibility = bytes.StartsWith("OC2PRC03"u8) || bytes.StartsWith("OC2PRC04"u8);
        bool extended = bytes.StartsWith("OC2PRC02"u8) || bytes.StartsWith("OC2PRC04"u8);
        if (bytes.Length is < 42 or > MaximumBytes || !(bytes.StartsWith(Magic) || extended || compatibility))
        { throw new InvalidDataException("Unsupported native process component"); }
        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Native process integrity failure"); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            byte[]? savedHooks = Flag(ref input) ? input.Take(32).ToArray() : null;
            byte[]? savedCalculations = Flag(ref input) ? input.Take(32).ToArray() : null;
            var process = new ProcessContext();
            process.Tokens.NextUnit = input.U32();
            process.Tokens.NextCity = input.U32();
            process.OrdinaryPreferences = ReadOrdinaryPreferences(ref input);
            process.MultiplayerPreferences = ReadMultiplayerPreferences(ref input);
            for (int i = 0; i < 6; ++i)
            { process.TextParameters.Numbers[i] = input.I32(); }
            for (int i = 0; i < 11; ++i)
            { process.TextParameters.Strings[i] = Text(ref input)!; }
            process.TextParameters.Line = Text(ref input)!;
            process.Fallback.Value = ReadTile(ref input);
            var rules = process.Rules;
            rules.IsLoaded = Flag(ref input);
            rules.DoubleMovementApplied = Flag(ref input);
            rules.Labels.StatusLanguage = input.I32();
            rules.Labels.DeclaredCount = input.I32();
            int labels = Count(ref input);
            if (labels < 0)
            { throw new InvalidDataException("Native labels require list backing"); }
            for (int i = 0; i < labels; ++i)
            { rules.Labels.Entries.Add(Text(ref input)); }
            for (int i = 0; i < 3; ++i)
            { rules.Labels.Popups[i] = Text(ref input); }
            for (int i = 0; i < 21; ++i)
            { ReadLeader(ref input, rules.Leaders[i]); }
            var tables = rules.Definitions;
            tables.Cosmic = ReadCosmicRules(ref input);
            tables.EnabledAdvanceCount = input.U16();
            for (int i = 0; i < 100; ++i)
            { tables.Advances[i] = ReadAdvanceRule(ref input); }
            for (int i = 0; i < 67; ++i)
            { tables.Improvements[i] = ReadImprovementRule(ref input); }
            for (int i = 0; i < 28; ++i)
            { tables.WonderObsolescence[i] = (AdvanceReference)input.I16(); }
            for (int i = 0; i < 62; ++i)
            { tables.Units[i] = ReadUnitRule(ref input); }
            for (int i = 0; i < 33; ++i)
            { tables.Terrain[i] = ReadTerrainRule(ref input); }
            for (int i = 0; i < 7; ++i)
            { tables.Governments[i] = ReadGovernmentRule(ref input); }
            for (int i = 0; i < 21; ++i)
            { tables.Tribes[i] = ReadTribeRule(ref input); }
            for (int i = 0; i < 16; ++i)
            { tables.Commodities[i] = ReadRuleName(ref input); }
            for (int i = 0; i < 12; ++i)
            { tables.Orders[i] = ReadOrderRule(ref input); }
            for (int i = 0; i < 6; ++i)
            { tables.Difficulties[i] = ReadRuleName(ref input); }
            for (int i = 0; i < 9; ++i)
            { tables.DiplomaticAttitudes[i] = ReadRuleName(ref input); }
            tables.Behaviors = ReadBehaviors(ref input, extended);
            if (extended)
            {
                int length = input.I32();
                if (length is < 1 or > NativeScenarioVariableCodec.MaximumBytes)
                { throw new InvalidDataException("Invalid scenario declaration length"); }
                var declaration = NativeScenarioVariableCodec.Decode(input.Take(length));
                if (declaration.Revision != 0 || !declaration.Values.SequenceEqual(declaration.Schema.Definitions.Select(d => d.Initial)) || tables.Behaviors is null)
                { throw new InvalidDataException("Native process declarations contain mutable scenario values"); }
                tables.Behaviors = tables.Behaviors with { Scenario = declaration.Schema };
            }
            if (compatibility)
            {
                var flags = new uint[RuleLimits.UnitTypes];
                for (int i = 0; i < flags.Length; ++i)
                {
                    flags[i] = input.U32();
                    if ((flags[i] & StateConversion.UnitAbilitiesMask) != 0)
                    { throw new InvalidDataException("Native unit metadata overlaps named abilities"); }
                }
                RuleCompatibility.RestoreUnitFlags(tables, new(flags));
            }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing native process bytes"); }
            if (bind is not null)
            {
                var bound = bind(tables.Snapshot());
                hooks = bound.Hooks;
                calculations = bound.Calculations;
            }
            MatchBinding(savedHooks, HookFingerprint(hooks));
            MatchBinding(savedCalculations, CalculationFingerprint(calculations));
            tables.Hooks = hooks;
            tables.Calculations = calculations;
            return process;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native process component", error); }
    }

    private static byte[]? HookFingerprint(RuleHookBindings? value)
    {
        if (value is null)
        { return null; }
        var output = new ByteWriter();
        Text(output, value.ProviderIdentity);
        output.Append(JsonSerializer.SerializeToUtf8Bytes(value.Definitions.ToArray(), GameRuleIdentityJson.Default.BoundRuleHookDefinitionArray));
        Budget(output, 0);
        return SHA256.HashData(output.ToArray());
    }
    private static byte[]? CalculationFingerprint(RuleCalculationBindings? value)
    {
        if (value is null)
        { return null; }
        var output = new ByteWriter();
        Text(output, value.ProviderIdentity);
        output.Append(JsonSerializer.SerializeToUtf8Bytes(value.Definitions.ToArray(), GameRuleIdentityJson.Default.BoundRuleCalculationDefinitionArray));
        Budget(output, 0);
        return SHA256.HashData(output.ToArray());
    }
    private static void Binding(ByteWriter output, byte[]? fingerprint)
    { Flag(output, fingerprint is not null); if (fingerprint is not null) { output.Append(fingerprint); } }
    private static void MatchBinding(byte[]? saved, byte[]? fingerprint)
    {
        if ((saved is null) != (fingerprint is null) || saved is not null && !saved.AsSpan().SequenceEqual(fingerprint))
        { throw new InvalidDataException("Native process executable binding mismatch"); }
    }
    private static void WriteLeader(ByteWriter output, Leader leader)
    {
        if (leader is null || leader.Titles.Any(row => row is null || row.Length != 2))
        { throw new InvalidDataException("Native leader requires complete naming backing"); }
        output.I8(leader.Attack);
        output.I8(leader.Expand);
        output.I8(leader.Civilize);
        output.U8(leader.TimesUsed);
        output.U8(leader.CityNameIndex);
        Flag(output, leader.Female);
        output.I16(leader.Color);
        output.I16(leader.CityStyle);
        Write(output, leader.LeaderName);
        Write(output, leader.Plural);
        Write(output, leader.Adjective);
        foreach (var name in leader.Names)
        { Write(output, name); }
        foreach (var row in leader.Titles)
        { foreach (var title in row) { Write(output, title); } }
    }
    private static void ReadLeader(ref ByteReader input, Leader leader)
    {
        leader.Attack = input.I8();
        leader.Expand = input.I8();
        leader.Civilize = input.I8();
        leader.TimesUsed = input.U8();
        leader.CityNameIndex = input.U8();
        leader.Female = Flag(ref input);
        leader.Color = input.I16();
        leader.CityStyle = input.I16();
        leader.LeaderName = ReadLeaderText(ref input);
        leader.Plural = ReadLeaderText(ref input);
        leader.Adjective = ReadLeaderText(ref input);
        for (int i = 0; i < 2; ++i)
        { leader.Names[i] = ReadLeaderText(ref input); }
        for (int g = 0; g < 7; ++g)
        { for (int i = 0; i < 2; ++i) { leader.Titles[g][i] = ReadLeaderText(ref input); } }
    }
    private static void Flag(ByteWriter output, bool value) => output.U8(value ? (byte)1 : (byte)0);
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Noncanonical native process flag") };
    private static void Optional(ByteWriter output, byte? value)
    { Flag(output, value.HasValue); if (value is { } item) { output.U8(item); } }
    private static byte? Optional(ref ByteReader input) => Flag(ref input) ? input.U8() : null;
    private static void Budget(ByteWriter output, int addition)
    { if (output.Count > MaximumBytes - addition) { throw new InvalidDataException("Native process byte budget exceeded"); } }
    private static void Text(ByteWriter output, string? value)
    {
        int count = value?.Length ?? -1;
        if (count > MaximumTextUnits)
        { throw new InvalidDataException("Native process text exceeds budget"); }
        Budget(output, 36 + Math.Max(0, count) * 2);
        output.I32(count);
        if (value is not null)
        { foreach (char unit in value) { output.U16(unit); } }
    }
    private static string? Text(ref ByteReader input)
    {
        int count = input.I32();
        if (count == -1)
        { return null; }
        if (count is < 0 or > MaximumTextUnits)
        { throw new InvalidDataException("Invalid native process text length"); }
        var reader = new ByteReader(input.Take(count * 2));
        var chars = new char[count];
        for (int i = 0; i < count; ++i)
        { chars[i] = (char)reader.U16(); }
        return new(chars);
    }
    private static void Count(ByteWriter output, int count)
    {
        if (count is < -1 or > MaximumListItems)
        { throw new InvalidDataException("Native process list exceeds budget"); }
        Budget(output, 36);
        output.I32(count);
    }
    private static int Count(ref ByteReader input)
    {
        int count = input.I32();
        if (count is < -1 or > MaximumListItems || count > input.Remaining.Length)
        { throw new InvalidDataException("Invalid native process list length"); }
        return count;
    }
}
