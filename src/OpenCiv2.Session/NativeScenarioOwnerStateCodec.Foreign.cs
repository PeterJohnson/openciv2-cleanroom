using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    public const int MaximumForeignMinisterBytes = 8 * 1024 * 1024;
    private static ReadOnlySpan<byte> ForeignMinisterMagic => "OC2FOR01"u8;

    /// <summary>Owned P07 presentation and its actual pending Contact child. The enclosing
    /// owner must separately retain world, rules, RNG, command identity and reply authority.</summary>
    public static byte[] EncodeForeignMinister(ForeignMinisterOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        var output = new ByteWriter();
        output.Append(ForeignMinisterMagic);
        output.U8((byte)saved.View);
        Flag(output, saved.Foreign is not null);
        if (saved.Foreign is { } foreign)
        {
            output.I32(foreign.Actor);
            Flag(output, foreign.HasIntelligence);
            ForeignCount(output, Required(foreign.Contacts).Count, 7);
            foreach (var row in foreign.Contacts)
            { WriteForeignContact(output, Required(row).Contact); Write(output, row.Gold); Write(output, row.MilitaryCount); }
        }
        Flag(output, saved.Embassy is not null);
        if (saved.Embassy is { } embassy)
        {
            WriteForeignEmbassy(output, embassy);
        }

        Write(output, saved.Chooser);
        Write(output, saved.Prompt);
        Write(output, saved.EmbassyPrompt);
        Write(output, saved.AdvancesPrompt);
        Write(output, saved.Target);
        output.I32(saved.Preparation);
        Flag(output, saved.Meeting is not null);
        if (saved.Meeting is { } meeting)
        {
            output.I32(meeting.Actor);
            output.I32(meeting.Target);
            Write(output, meeting.Call);
            Flag(output, meeting.Started);
            Flag(output, meeting.PermissionFailed);
            Flag(output, meeting.Permission is not null);
            if (meeting.Permission is { } permission)
            {
                Block(output, NativeContactStateCodec.Encode(permission), NativeContactStateCodec.MaximumBytes);
            }

            Write(output, meeting.Prepared);
            Write(output, meeting.Denied);
            Flag(output, meeting.Audience is not null);
            if (meeting.Audience is { } audience)
            { Block(output, NativeContactStateCodec.Encode(audience.Audience), NativeContactStateCodec.MaximumBytes); Write(output, audience.Prepared); }
        }
        Require(output.Count <= MaximumForeignMinisterBytes - 32, "foreign report byte budget exceeded");
        try
        { ForeignMinisterOperation.ValidateState(saved); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid foreign report state", error); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    public static ForeignMinisterOperationState DecodeForeignMinister(ReadOnlySpan<byte> bytes)
    {
        Require(bytes.Length is >= 42 and <= MaximumForeignMinisterBytes && bytes.StartsWith(ForeignMinisterMagic)
            && SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]), "invalid foreign report envelope");
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            var view = (ForeignMinisterView)input.U8();
            ForeignMinisterReport? foreign = null;
            if (Flag(ref input))
            {
                int actor = input.I32();
                bool intelligence = Flag(ref input);
                var rows = new ForeignMinisterContact[ForeignCount(ref input, 7)];
                for (int i = 0; i < rows.Length; ++i)
                {
                    rows[i] = new(ReadForeignContact(ref input), ReadNullableInt32(ref input), ReadNullableInt32(ref input));
                }

                foreign = new(actor, intelligence, new(rows));
            }
            var embassy = Flag(ref input) ? ReadForeignEmbassy(ref input) : null;
            var chooser = ReadInteractionSpec(ref input);
            var prompt = ReadInteractionSpec(ref input);
            var embassyPrompt = ReadInteractionSpec(ref input);
            var advancesPrompt = ReadInteractionSpec(ref input);
            int? target = ReadNullableInt32(ref input);
            int preparation = input.I32();
            ForeignContactOperationState? meeting = null;
            if (Flag(ref input))
            {
                int actor = input.I32(), other = input.I32();
                string call = Required(ReadString(ref input));
                bool started = Flag(ref input), failed = Flag(ref input);
                var permission = Flag(ref input) ? NativeContactStateCodec.DecodePermission(Block(ref input, NativeContactStateCodec.MaximumBytes)) : null;
                var prepared = ReadInteractionSpec(ref input);
                var denied = ReadInteractionSpec(ref input);
                var audience = Flag(ref input) ? new DiplomaticAudienceOperationState(
                    NativeContactStateCodec.DecodeAudience(Block(ref input, NativeContactStateCodec.MaximumBytes)), ReadInteractionSpec(ref input)) : null;
                meeting = new(actor, other, call, started, failed, permission, prepared, denied, audience);
            }
            Require(input.Remaining.IsEmpty, "trailing foreign report data");
            var saved = new ForeignMinisterOperationState(view, foreign, embassy, chooser, prompt, embassyPrompt, advancesPrompt, target, preparation, meeting);
            ForeignMinisterOperation.ValidateState(saved);
            return saved;
        }
        catch (Exception error) when (error is ArgumentException or DecodeException or OverflowException)
        { throw new InvalidDataException("Invalid foreign report state", error); }
    }
    private static void ForeignCount(ByteWriter output, int count, int maximum)
    { Require(count >= 0 && count <= maximum, "foreign report collection budget exceeded"); output.I32(count); }
    private static int ForeignCount(ref ByteReader input, int maximum)
    { int count = input.I32(); Require(count >= 0 && count <= maximum && count <= input.Remaining.Length, "invalid foreign report collection count"); return count; }
    private static byte ForeignByteEnum(ref ByteReader input)
    { int value = input.I32(); Require(value is >= 0 and <= byte.MaxValue, "invalid foreign report byte enum"); return (byte)value; }
    private static void WriteForeignContact(ByteWriter output, DiplomaticReportContact value)
    {
        value = Required(value);
        output.I32(value.Civilization);
        Write(output, value.Title);
        Write(output, value.Leader);
        Write(output, value.Name);
        output.I32(value.AttitudeCategory);
        Write(output, value.Attitude);
        output.I32((int)value.Treaty);
    }
    private static DiplomaticReportContact ReadForeignContact(ref ByteReader input) => new(input.I32(), Required(ReadString(ref input)),
        Required(ReadString(ref input)), Required(ReadString(ref input)), input.I32(), Required(ReadString(ref input)), (ReportTreaty)input.I32());
    private static void WriteForeignEmbassy(ByteWriter output, EmbassyReport value)
    {
        output.I32(value.Actor);
        WriteForeignContact(output, value.Contact);
        output.I32((int)value.Government);
        Write(output, value.GovernmentName);
        output.U8(unchecked((byte)value.Aggression));
        output.U8(unchecked((byte)value.CivilizationTrait));
        output.U8(unchecked((byte)value.Expansion));
        Write(output, value.Capital);
        output.I32(value.Gold);
        Write(output, value.MilitaryCount);
        Write(output, value.Research);
        Write(output, value.ResearchName);
        ForeignCount(output, Required(value.Relations).Count, 7);
        foreach (var row in value.Relations)
        { output.I32(Required(row).Civilization); Write(output, row.Title); Write(output, row.Leader); Write(output, row.Name); output.I32((int)row.Treaty); }
        ForeignCount(output, Required(value.Advances).Count, RuleLimits.Advances);
        foreach (var row in value.Advances)
        { output.I32(Required(row).Advance); Write(output, row.Name); output.I32((int)row.Category); output.I32((int)row.Epoch); Flag(output, row.UnknownToLocal); }
        ForeignCount(output, Required(value.Cities).Count, EntityLimits.Cities);
        foreach (var row in value.Cities)
        { Write(output, Required(row).City); Write(output, row.Name); Flag(output, row.Capital); Write(output, row.WonderProduction); }
    }
    private static EmbassyReport ReadForeignEmbassy(ref ByteReader input)
    {
        int actor = input.I32();
        var contact = ReadForeignContact(ref input);
        var government = (Government)ForeignByteEnum(ref input);
        string name = Required(ReadString(ref input));
        sbyte aggression = unchecked((sbyte)input.U8()), civilization = unchecked((sbyte)input.U8()), expansion = unchecked((sbyte)input.U8());
        string? capital = ReadString(ref input);
        int gold = input.I32();
        int? military = ReadNullableInt32(ref input), research = ReadNullableInt32(ref input);
        string? researchName = ReadString(ref input);
        var relations = new IntelligenceRelation[ForeignCount(ref input, 7)];
        for (int i = 0; i < relations.Length; ++i)
        {
            relations[i] = new(input.I32(), Required(ReadString(ref input)),
            Required(ReadString(ref input)), Required(ReadString(ref input)), (ReportTreaty)input.I32());
        }

        var advances = new IntelligenceAdvance[ForeignCount(ref input, RuleLimits.Advances)];
        for (int i = 0; i < advances.Length; ++i)
        {
            advances[i] = new(input.I32(), Required(ReadString(ref input)),
            (AdvanceCategory)ForeignByteEnum(ref input), (AdvanceEpoch)ForeignByteEnum(ref input), Flag(ref input));
        }

        var cities = new IntelligenceCity[ForeignCount(ref input, EntityLimits.Cities)];
        for (int i = 0; i < cities.Length; ++i)
        {
            cities[i] = new(ReadCityTarget(ref input), Required(ReadString(ref input)), Flag(ref input), ReadString(ref input));
        }

        return new(actor, contact, government, name, aggression, civilization, expansion, capital, gold, military, research, researchName,
            new(relations), new(advances), new(cities));
    }
}
