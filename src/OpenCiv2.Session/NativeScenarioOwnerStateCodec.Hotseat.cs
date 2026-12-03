using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// Reuse the frozen OC2OWN01 value encodings, not its single-player validation or
// envelope. No existing OC2OWN version changes. See native-hotseat-owner-format.md.
public static partial class NativeScenarioOwnerStateCodec
{
    private static SinglePlayerOwnerState HotseatPlayerState(HotseatRuntimeState owner) => new(owner.Frontend, owner.Counters,
        owner.PlayerCommands, owner.Updates, owner.DeliveredEffects, owner.Notices, owner.CityReports, owner.AdvisorReports)
    {
        FrontendSubmissionCursor = owner.FrontendSubmissionCursor ?? 0,
        Automations = owner.Automations,
        Dialog = owner.Dialog,
        Council = owner.Council,
        Foreign = owner.Foreign,
        RateEdit = owner.RateEdit
    };
    internal static byte[] EncodeGameplayArchive(GameplayArchive archive)
    {
        _ = archive.Load();
        var output = new ByteWriter();
        Block(output, archive.Manifest.ToArray(), GameplayArchive.MaximumBytes);
        Count(output, archive.Resources.Count);
        foreach (var resource in archive.Resources)
        {
            Require(resource.Path.Length <= 4096 && resource.Identity.Length <= 4096, "archive text budget exceeded");
            Write(output, resource.Path);
            Write(output, resource.Identity);
            Block(output, resource.Bytes.ToArray(), GameplayArchive.MaximumBytes);
        }
        return output.ToArray();
    }

    internal static GameplayArchive DecodeGameplayArchive(ReadOnlySpan<byte> bytes)
    {
        var input = new ByteReader(bytes);
        var manifest = new OwnedList<byte>(Block(ref input, GameplayArchive.MaximumBytes).ToArray());
        int count = Count(ref input);
        Require(count is >= 0 and <= GameplayArchive.MaximumResources, "invalid archive resource count");
        var resources = new GameplayResource[count];
        long total = manifest.Count;
        for (int i = 0; i < count; ++i)
        {
            string path = Required(ReadString(ref input)), identity = Required(ReadString(ref input));
            Require(path.Length <= 4096 && identity.Length <= 4096, "archive text budget exceeded");
            var data = Block(ref input, checked((int)(GameplayArchive.MaximumBytes - total)));
            total += data.Length;
            resources[i] = new(path, identity, new(data.ToArray()));
        }
        Require(input.Remaining.IsEmpty, "trailing archive bytes");
        var archive = new GameplayArchive(manifest, new(resources));
        _ = archive.Load();
        return archive;
    }

    internal static byte[] EncodeHotseatMetadata(NativeHotseatOwnerState saved)
    {
        var output = new ByteWriter();
        var owner = saved.Owner;
        Write(output, HotseatPlayerState(owner));
        Count(output, owner.Participants.Count);
        foreach (var seat in owner.Participants)
        { Write(output, seat.Id); Write(output, seat.Civilization); }
        Count(output, owner.HostCommands.Count);
        foreach (var command in owner.HostCommands)
        {
            Write(output, command.NoticeRecipient);
            Write(output, command.Request);
            Write(output, command.Descriptor);
            Write(output, command.Update);
        }
        Write(output, saved.Files);
        if (saved.Round is { } pending)
        { WriteHotseatRound(output, pending); }
        else
        {
            var input = Required(saved.Input);
            Flag(output, input.InputHandled);
            Flag(output, input.AdvanceRequested);
            Write(output, input.AdmittedCivilization);
            var round = input.Round;
            Write(output, round.CompletedRounds);
            Write(output, round.NextCivilization);
            Write(output, round.Civilization);
            Write(output, round.SavedActor);
            Flag(output, round.HumanMoved);
            Flag(output, round.Fallback);
            Flag(output, round.TimedHuman);
            Write(output, round.Failure);
            Write(output, round.Human);
        }
        Write(output, saved.InitialRules);
        Write(output, saved.LiveRules);
        Write(output, saved.Preferences);
        Count(output, saved.Notices.Count);
        foreach (var notice in saved.Notices)
        { output.I32((int)notice); }
        Count(output, saved.RetiredRounds.Count);
        foreach (var command in saved.RetiredRounds)
        { Write(output, command); }
        Write(output, saved.Call);
        Write(output, saved.View);
        if (owner.Automations.Count > 0 || saved.NativeScenario is not null || saved.Round is not null || owner.RateHolds != default || owner.RateEdit is not null || owner.Council is not null || owner.Foreign is not null)
        { WritePlayers(output, HotseatPlayerState(owner)); }
        else if (owner.FrontendSubmissionCursor is { } cursor)
        { output.U64(cursor); }
        if (saved.NativeScenario is { } native)
        { Write(output, native.Id); Write(output, native.Events, native.Events.EditedSounds is not null); }
        if (saved.NativeScenario?.Authority is { } authority)
        { WriteHotseatAuthority(output, authority); }
        if (saved.Round?.Command.Session.Round.Notices is not null || owner.RateHolds != default || owner.RateEdit is not null || owner.Council is not null || owner.Foreign is not null)
        { WriteHolds(output, owner.RateHolds); }
        if (owner.RateEdit is { } rates)
        { WriteRateEditCommand(output, rates); }
        if (owner.Council is { } council)
        { WriteCouncilCommand(output, council); }
        if (owner.Foreign is { } foreign)
        { WriteForeignCommand(output, foreign); }
        Budget(output);
        return output.ToArray();
    }

    internal static NativeHotseatOwnerState DecodeHotseatMetadata(ReadOnlySpan<byte> bytes,
        OwnedList<byte> world, OwnedList<byte> gameplay, OwnedList<byte> presentation, GameplayArchive archive, bool exactCursor, bool players,
        OwnedList<byte>? nativeContent = null, OwnedList<byte>? scenarioCommands = null, bool eventRound = false, bool holds = false, bool rates = false, bool editedEvents = false, bool foreign = false, bool council = false, bool noticeRound = false)
    {
        var input = new ByteReader(bytes);
        var common = Required(ReadSinglePlayerOwnerState(ref input));
        int count = Count(ref input);
        Require(count is >= 1 and <= EntityLimits.Civilizations, "invalid hotseat seat count");
        var seats = new Participant[count];
        for (int i = 0; i < count; ++i)
        { seats[i] = new(ReadParticipantId(ref input), ReadCivilizationSlot(ref input)); }
        count = Count(ref input);
        Require(count >= 0, "missing host command list");
        var commands = new TerminalHotseatCommand[count];
        for (int i = 0; i < count; ++i)
        {
            commands[i] = new(ReadParticipantId(ref input), Required(ReadCommandRequest(ref input)),
                Required(ReadCommandDescriptor(ref input)), Required(ReadCommandUpdate(ref input)));
        }
        var owner = new HotseatRuntimeState(common.Frontend, common.Counters, new(seats), common.PlayerCommands,
            new(commands), common.Updates, common.DeliveredEffects, common.Notices, common.CityReports, common.AdvisorReports);
        var files = Required(ReadClassicFileSnapshot(ref input));
        NativeHotseatRoundState? pending = null;
        HotseatInputState? human = null;
        if (eventRound)
        { pending = ReadHotseatRound(ref input, noticeRound); }
        else
        {
            bool handled = Flag(ref input), advance = Flag(ref input);
            int admitted = ReadInt32(ref input);
            var round = new HotseatRoundInputState(ReadInt64(ref input), ReadInt32(ref input), ReadInt32(ref input),
                ReadNullableByte(ref input), Flag(ref input), Flag(ref input), Flag(ref input),
                Required(ReadString(ref input)), Required(ReadHumanMovementInputState(ref input)));
            human = new(handled, advance, admitted, round);
        }
        var initial = Required(ReadGameRuleIdentity(ref input));
        var live = Required(ReadGameRuleIdentity(ref input));
        var preferences = ReadPreferenceSnapshot(ref input);
        count = Count(ref input);
        Require(count >= 0, "missing starting notice list");
        var notices = new StartingNotice[count];
        for (int i = 0; i < count; ++i)
        { notices[i] = (StartingNotice)input.I32(); }
        count = Count(ref input);
        Require(count >= 0, "missing retired round list");
        var retired = new CommandId[count];
        for (int i = 0; i < count; ++i)
        { retired[i] = ReadCommandId(ref input); }
        string call = Required(ReadString(ref input));
        var view = ReadHumanMovementView(ref input);
        if (players)
        {
            var extended = ReadPlayers(ref input, common, allowEmpty: nativeContent is not null || eventRound || holds);
            owner = owner with
            {
                FrontendSubmissionCursor = extended.FrontendSubmissionCursor,
                Automations = extended.Automations,
                Dialog = extended.Dialog
            };
        }
        else if (exactCursor)
        { owner = owner with { FrontendSubmissionCursor = input.U64() }; }
        var native = nativeContent is null ? null : new NativeHotseatScenarioState(nativeContent,
            Required(ReadString(ref input)), Required(ReadNativeEventBindingState(ref input, editedEvents)));
        if (scenarioCommands is not null)
        {
            Require(native is not null, "scenario authority without content");
            native = native! with { Authority = ReadHotseatAuthority(ref input, scenarioCommands) };
        }
        if (holds)
        {
            owner = owner with { RateHolds = new(input.I32(), input.I32(), input.I32()) };
            Require(noticeRound || council || foreign || rates || owner.RateHolds != default, "empty hotseat holds profile");
        }
        if (rates)
        { owner = owner with { RateEdit = ReadRateEditCommand(ref input) }; }
        if (council)
        { owner = owner with { Council = ReadCouncilCommand(ref input) }; }
        if (foreign)
        { owner = owner with { Foreign = ReadForeignCommand(ref input) }; }
        Require(input.Remaining.IsEmpty, "trailing hotseat metadata bytes");
        return new(world, gameplay, presentation, archive, owner, human, files,
            initial, live, preferences, new(notices), new(retired), call, view, native, pending);
    }
}
