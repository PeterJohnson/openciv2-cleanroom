using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Durable native owner at human input or supported pending turn-entry choices. Decode is inert and grants
/// no authority. Task and external presentation state belong to the enclosing desktop save.</summary>
public static partial class NativeScenarioOwnerStateCodec
{
    public const int MaximumMetadataBytes = 64 * 1024 * 1024, MaximumTextUnits = 65536, MaximumListItems = 1048576;
    public const int MaximumBytes = NativeWorldCodec.MaximumBytes + ContentArchiveCodec.MaximumBytes
        + ScenarioCommandStateCodec.MaximumBytes + MaximumMetadataBytes + 2 * ContentJson.MaximumBytes + 80;
    private static ReadOnlySpan<byte> EditedEventsMagic => "OC2OWN14"u8;
    private static ReadOnlySpan<byte> ControlMagic => "OC2OWN13"u8;
    private static ReadOnlySpan<byte> Magic => "OC2OWN01"u8;
    private static ReadOnlySpan<byte> EventMagic => "OC2OWN02"u8;
    private static ReadOnlySpan<byte> GrantMagic => "OC2OWN03"u8;
    private static ReadOnlySpan<byte> PlayerMagic => "OC2OWN04"u8;
    private static ReadOnlySpan<byte> CreationMagic => "OC2OWN05"u8;
    private static ReadOnlySpan<byte> TechnologyMagic => "OC2OWN06"u8;
    private static ReadOnlySpan<byte> DestructionMagic => "OC2OWN12"u8;
    private static ReadOnlySpan<byte> UnitEditorMagic => "OC2OWN11"u8;
    private static ReadOnlySpan<byte> CaptureArrivalMagic => "OC2OWN19"u8;
    private static ReadOnlySpan<byte> ThroneMagic => "OC2OWN18"u8;
    private static ReadOnlySpan<byte> NoticeMagic => "OC2OWN17"u8;
    private static ReadOnlySpan<byte> CouncilMagic => "OC2OWN16"u8;
    private static ReadOnlySpan<byte> ForeignMagic => "OC2OWN15"u8;
    private static ReadOnlySpan<byte> RateMagic => "OC2OWN10"u8;
    private static ReadOnlySpan<byte> GovernmentMagic => "OC2OWN09"u8;
    private static ReadOnlySpan<byte> CompletionMagic => "OC2OWN08"u8;
    private static ReadOnlySpan<byte> ResearchMagic => "OC2OWN07"u8;
    private static bool HasGrant(PendingRoundCommand? pending) => pending?.Round.Entry?.Trigger?.Trigger.Dispatch?.Phase == ScenarioDispatchPhase.Technology;
    private static bool HasCreation(PendingRoundCommand? pending) => pending?.Round.Entry?.Trigger?.Trigger.Dispatch?.Phase == ScenarioDispatchPhase.Creation;
    private static T Required<T>(T? value) where T : class => value ?? throw new InvalidDataException("Missing native owner field");
    private static void Require(bool valid, string message)
    { if (!valid) { throw new InvalidDataException("Native owner: " + message); } }
    private static void Budget(ByteWriter output) => Require(output.Count <= MaximumMetadataBytes, "metadata byte budget exceeded");
    private static void Flag(ByteWriter output, bool value) => output.U8(value ? (byte)1 : (byte)0);
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid native owner flag") };
    private static void Count(ByteWriter output, int count)
    { Require(count is >= -1 and <= MaximumListItems, "collection budget exceeded"); output.I32(count); Budget(output); }
    private static int Count(ref ByteReader input)
    {
        int count = input.I32();
        Require(count is >= -1 and <= MaximumListItems && count <= input.Remaining.Length, "invalid collection length");
        return count;
    }
    private static void Write(ByteWriter output, string? value)
    {
        Require(value is null || value.Length <= MaximumTextUnits, "text budget exceeded");
        output.I32(value?.Length ?? -1);
        if (value is not null)
        { foreach (char unit in value) { output.U16(unit); } }
        Budget(output);
    }
    private static string ReadString(ref ByteReader input)
    {
        int count = input.I32();
        Require(count is >= -1 and <= MaximumTextUnits, "invalid text length");
        if (count == -1)
        { return null!; }
        var data = new ByteReader(input.Take(count * 2));
        var chars = new char[count];
        for (int i = 0; i < count; ++i)
        { chars[i] = (char)data.U16(); }
        return new(chars);
    }
    private static void Write(ByteWriter output, RuleDefinitions? value)
    { Flag(output, value is not null); if (value is not null) { Block(output, NativeProcessCodec.EncodeDefinitions(value), MaximumMetadataBytes); } Budget(output); }
    private static RuleDefinitions ReadRuleDefinitions(ref ByteReader input)
        => Flag(ref input) ? NativeProcessCodec.DecodeDefinitions(Block(ref input, MaximumMetadataBytes)) : null!;
    private static void Block(ByteWriter output, ReadOnlySpan<byte> bytes, int maximum)
    {
        Require(bytes.Length <= maximum && (long)output.Count + bytes.Length + 4 + 32 <= MaximumBytes, "component byte budget exceeded");
        output.I32(bytes.Length);
        output.Append(bytes);
    }
    private static ReadOnlySpan<byte> Block(ref ByteReader input, int maximum)
    { int length = input.I32(); Require(length >= 0 && length <= maximum, "invalid component length"); return input.Take(length); }

    public static byte[] Encode(NativeScenarioOwnerState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        Validate(saved);
        var metadata = new ByteWriter();
        Write(metadata, saved.Owner);
        Write(metadata, saved.Files);
        Write(metadata, saved.Input);
        bool editedEvents = saved.Events.EditedSounds is not null;
        Write(metadata, saved.Events, editedEvents);
        Write(metadata, saved.InitialRules);
        Write(metadata, saved.LiveRules);
        Write(metadata, saved.Preferences);
        Write(metadata, saved.Scenario);
        Write(metadata, saved.Call);
        Flag(metadata, saved.ScriptsEnabled);
        Write(metadata, saved.ActivatedScripts);
        bool captureArrival = saved.Owner.ArrivalMove is not null;
        bool players = saved.Owner.Automations.Count > 0;
        bool creation = HasCreation(saved.RoundCommand);
        bool technology = saved.Owner.Technology is not null;
        bool research = saved.Owner.ResearchChoice is not null;
        bool completion = saved.Owner.ResearchCompletion is not null;
        bool government = HasGovernmentState(saved.Owner);
        bool throne = saved.RoundCommand?.Round.Entry?.Global is not null;
        bool notices = saved.RoundCommand?.Round.Notices is not null;
        bool council = saved.Owner.Council is not null;
        bool foreign = saved.Owner.Foreign is not null;
        bool rates = saved.Owner.RateEdit is not null;
        bool unitEditor = saved.Owner.UnitCreation is not null;
        bool destruction = saved.Owner.Destruction is not null;
        if (throne)
        {
            WriteThroneRound(metadata, saved.RoundCommand!);
            WritePlayers(metadata, saved.Owner);
            WriteHolds(metadata, saved.Owner.RateHolds);
        }
        else if (notices)
        {
            WriteNoticeRound(metadata, saved.RoundCommand);
            WritePlayers(metadata, saved.Owner);
            WriteHolds(metadata, saved.Owner.RateHolds);
        }
        else if (captureArrival)
        {
            WritePlayers(metadata, saved.Owner);
            WriteArrivalMoveExtension(metadata, saved.Owner);
        }
        else if (council)
        {
            WritePlayers(metadata, saved.Owner);
            WriteCouncilExtension(metadata, saved.Owner);
        }
        else if (foreign)
        {
            WritePlayers(metadata, saved.Owner);
            WriteForeignExtension(metadata, saved.Owner);
        }
        else if (destruction)
        {
            WritePlayers(metadata, saved.Owner);
            WriteDestructionExtension(metadata, saved.Owner);
        }
        else if (unitEditor)
        {
            WritePlayers(metadata, saved.Owner);
            WriteUnitCreationExtension(metadata, saved.Owner);
        }
        else if (rates)
        {
            WritePlayers(metadata, saved.Owner);
            WriteRateEditExtension(metadata, saved.Owner);
        }
        else if (government)
        {
            Write(metadata, saved.RoundCommand);
            WritePlayers(metadata, saved.Owner);
            WriteGovernmentExtension(metadata, saved.Owner);
        }
        else if (completion)
        {
            WritePlayers(metadata, saved.Owner);
            WriteResearchCompletionCommand(metadata, saved.Owner.ResearchCompletion!);
        }
        else if (research)
        {
            WritePlayers(metadata, saved.Owner);
            WriteResearchChoiceCommand(metadata, saved.Owner.ResearchChoice!);
        }
        else if (technology)
        {
            WritePlayers(metadata, saved.Owner);
            WriteTechnologyCommand(metadata, saved.Owner.Technology!);
        }
        else if (creation)
        {
            Write(metadata, saved.RoundCommand);
            Flag(metadata, players);
            if (players)
            { WritePlayers(metadata, saved.Owner); }
        }
        else if (players)
        {
            Write(metadata, saved.RoundCommand);
            WritePlayers(metadata, saved.Owner);
        }
        else if (saved.RoundCommand is { } pending)
        { Write(metadata, pending); }
        Budget(metadata);
        var output = new ByteWriter();
        if (editedEvents)
        { output.Append(EditedEventsMagic); }
        if (HasControlState(saved.Owner, saved.Input))
        { output.Append(ControlMagic); }
        output.Append(captureArrival ? CaptureArrivalMagic : throne ? ThroneMagic : notices ? NoticeMagic : council ? CouncilMagic : foreign ? ForeignMagic : destruction ? DestructionMagic : unitEditor ? UnitEditorMagic : rates ? RateMagic : government ? GovernmentMagic : completion ? CompletionMagic : research ? ResearchMagic : technology ? TechnologyMagic : creation ? CreationMagic : players ? PlayerMagic : saved.RoundCommand is null ? Magic : HasGrant(saved.RoundCommand) ? GrantMagic : EventMagic);
        Block(output, saved.World.ToArray(), NativeWorldCodec.MaximumBytes);
        Block(output, saved.GameplayRandom.ToArray(), ContentJson.MaximumBytes);
        Block(output, saved.PresentationRandom.ToArray(), ContentJson.MaximumBytes);
        Block(output, saved.Content.ToArray(), ContentArchiveCodec.MaximumBytes);
        Block(output, saved.Commands.ToArray(), ScenarioCommandStateCodec.MaximumBytes);
        Block(output, metadata.ToArray(), MaximumMetadataBytes);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    public static NativeScenarioOwnerState Decode(ReadOnlySpan<byte> bytes, ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
    {
        Require(bytes.Length is >= 64 and <= MaximumBytes, "unsupported envelope");
        bool editedEvents = bytes.StartsWith(EditedEventsMagic);
        var layout = editedEvents ? bytes[8..] : bytes;
        bool control = layout.StartsWith(ControlMagic);
        if (control)
        { layout = layout[8..]; }
        Require(layout.StartsWith(Magic) || layout.StartsWith(EventMagic)
            || layout.StartsWith(GrantMagic) || layout.StartsWith(PlayerMagic) || layout.StartsWith(CreationMagic) || layout.StartsWith(TechnologyMagic) || layout.StartsWith(ResearchMagic) || layout.StartsWith(CompletionMagic) || layout.StartsWith(GovernmentMagic) || layout.StartsWith(RateMagic) || layout.StartsWith(UnitEditorMagic) || layout.StartsWith(DestructionMagic) || layout.StartsWith(ForeignMagic) || layout.StartsWith(CouncilMagic) || layout.StartsWith(NoticeMagic) || layout.StartsWith(ThroneMagic) || layout.StartsWith(CaptureArrivalMagic), "unsupported envelope");
        Require(SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]), "integrity failure");
        bool captureArrivalCheckpoint = layout.StartsWith(CaptureArrivalMagic);
        bool throneCheckpoint = layout.StartsWith(ThroneMagic);
        bool noticeCheckpoint = layout.StartsWith(NoticeMagic);
        bool councilCheckpoint = layout.StartsWith(CouncilMagic);
        bool foreignCheckpoint = layout.StartsWith(ForeignMagic);
        bool destructionCheckpoint = layout.StartsWith(DestructionMagic);
        bool unitEditorCheckpoint = layout.StartsWith(UnitEditorMagic);
        bool rateCheckpoint = layout.StartsWith(RateMagic);
        bool governmentCheckpoint = layout.StartsWith(GovernmentMagic);
        bool playerCheckpoint = layout.StartsWith(PlayerMagic);
        bool grantCheckpoint = layout.StartsWith(GrantMagic);
        bool creationCheckpoint = layout.StartsWith(CreationMagic);
        bool technologyCheckpoint = layout.StartsWith(TechnologyMagic);
        bool researchCheckpoint = layout.StartsWith(ResearchMagic);
        bool completionCheckpoint = layout.StartsWith(CompletionMagic);
        bool eventCheckpoint = throneCheckpoint || noticeCheckpoint || layout.StartsWith(EventMagic) || grantCheckpoint || creationCheckpoint;
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8 + (control ? 8 : 0) + (editedEvents ? 8 : 0));
            var world = new OwnedList<byte>(Block(ref input, NativeWorldCodec.MaximumBytes).ToArray());
            var gameplay = new OwnedList<byte>(Block(ref input, ContentJson.MaximumBytes).ToArray());
            var presentation = new OwnedList<byte>(Block(ref input, ContentJson.MaximumBytes).ToArray());
            var content = new OwnedList<byte>(Block(ref input, ContentArchiveCodec.MaximumBytes).ToArray());
            var commands = new OwnedList<byte>(Block(ref input, ScenarioCommandStateCodec.MaximumBytes).ToArray());
            var metadata = new ByteReader(Block(ref input, MaximumMetadataBytes));
            Require(input.Remaining.IsEmpty, "trailing envelope bytes");
            var owner = Required(ReadSinglePlayerOwnerState(ref metadata));
            var files = Required(ReadClassicFileSnapshot(ref metadata));
            var round = ReadSinglePlayerInputState(ref metadata);
            Require(governmentCheckpoint || playerCheckpoint || (eventCheckpoint ? round is null : round is not null), "invalid owner input boundary");
            var events = Required(ReadNativeEventBindingState(ref metadata, editedEvents));
            var initial = Required(ReadGameRuleIdentity(ref metadata));
            var live = Required(ReadGameRuleIdentity(ref metadata));
            var preferences = ReadPreferenceSnapshot(ref metadata);
            string scenario = Required(ReadString(ref metadata)), call = Required(ReadString(ref metadata));
            bool scriptsEnabled = Flag(ref metadata);
            var activated = Required(ReadOwnedListString(ref metadata));
            var pending = throneCheckpoint ? ReadThroneRound(ref metadata) : noticeCheckpoint ? Required(ReadNoticeRound(ref metadata)) : governmentCheckpoint || playerCheckpoint ? ReadPendingRoundCommand(ref metadata) : eventCheckpoint ? Required(ReadPendingRoundCommand(ref metadata)) : null;
            if (noticeCheckpoint || throneCheckpoint)
            {
                owner = ReadPlayers(ref metadata, owner, allowEmpty: true);
                owner = owner with { RateHolds = ReadHolds(ref metadata) };
            }
            if (captureArrivalCheckpoint)
            {
                owner = ReadPlayers(ref metadata, owner, allowEmpty: true);
                owner = ReadArrivalMoveExtension(ref metadata, owner, captureMove: true);
            }
            if (councilCheckpoint)
            {
                owner = ReadPlayers(ref metadata, owner, allowEmpty: true);
                owner = ReadCouncilExtension(ref metadata, owner);
            }
            if (foreignCheckpoint)
            {
                owner = ReadPlayers(ref metadata, owner, allowEmpty: true);
                owner = ReadForeignExtension(ref metadata, owner);
            }
            if (destructionCheckpoint)
            {
                owner = ReadPlayers(ref metadata, owner, allowEmpty: true);
                owner = ReadDestructionExtension(ref metadata, owner);
            }
            if (unitEditorCheckpoint)
            {
                owner = ReadPlayers(ref metadata, owner, allowEmpty: true);
                owner = ReadUnitCreationExtension(ref metadata, owner);
            }
            if (rateCheckpoint)
            {
                owner = ReadPlayers(ref metadata, owner, allowEmpty: true);
                owner = ReadRateEditExtension(ref metadata, owner);
            }
            if (governmentCheckpoint)
            {
                owner = ReadPlayers(ref metadata, owner, allowEmpty: true);
                owner = ReadGovernmentExtension(ref metadata, owner);
            }
            if (playerCheckpoint || creationCheckpoint && Flag(ref metadata))
            { owner = ReadPlayers(ref metadata, owner); }
            if (technologyCheckpoint || researchCheckpoint || completionCheckpoint)
            {
                owner = ReadPlayers(ref metadata, owner, allowEmpty: true);
                owner = completionCheckpoint ? owner with { ResearchCompletion = ReadResearchCompletionCommand(ref metadata) }
                    : researchCheckpoint ? owner with { ResearchChoice = ReadResearchChoiceCommand(ref metadata) }
                    : owner with { Technology = ReadTechnologyCommand(ref metadata) };
            }
            Require(governmentCheckpoint || creationCheckpoint == HasCreation(pending) && (playerCheckpoint || grantCheckpoint == HasGrant(pending)),
                "owner version does not match nested mechanic state");
            Require(metadata.Remaining.IsEmpty, "trailing metadata bytes");
            // Full world schema and executable binding checks run when staging the candidate.
            // The inert envelope still validates component integrity and independently readable inputs.
            byte[] worldBytes = world.ToArray();
            Require(worldBytes.Length >= 64 && (worldBytes.AsSpan().StartsWith("OC2WLD01"u8) || worldBytes.AsSpan().StartsWith("OC2WLD02"u8))
                && SHA256.HashData(worldBytes.AsSpan(0, worldBytes.Length - 32)).AsSpan().SequenceEqual(worldBytes.AsSpan(worldBytes.Length - 32)), "world component integrity failure");
            _ = ContentArchiveCodec.Decode(content.ToArray());
            _ = RandomCheckpointCodec.Decode(gameplay.ToArray(), replayLimit);
            _ = RandomCheckpointCodec.Decode(presentation.ToArray(), replayLimit);
            var authorizations = commands.Count == 0 ? OwnedList<ScenarioAuthorization>.Empty
                : ScenarioCommandStateCodec.Decode(commands.ToArray()).Authorizations;
            var saved = new NativeScenarioOwnerState(world, gameplay, presentation, content, commands, owner, files, round,
                events, initial, live, preferences, scenario, call, scriptsEnabled, activated, authorizations, pending);
            Require(control == HasControlState(saved.Owner, saved.Input), "owner control version mismatch");
            Validate(saved);
            return saved;
        }
        catch (ContentException error) { throw new InvalidDataException("Invalid native owner component", error); }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native owner state", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid native owner metadata", error); }
    }
}
