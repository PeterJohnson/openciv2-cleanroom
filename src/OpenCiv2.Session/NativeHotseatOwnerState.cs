using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal sealed record NativeHotseatScenarioState(OwnedList<byte> Content, string Id, NativeEventBindingState Events)
{
    internal NativeHotseatAuthorityState? Authority { get; init; }
}
internal sealed record NativeHotseatAuthorityState(OwnedList<KeyValuePair<string, ScenarioIdentity>> Activated,
    OwnedList<byte> Commands, ParticipantId NormalSeat, bool TemporaryAccess);
internal sealed record NativeHotseatRoundState(PendingHotseatRoundCommand Command, ParticipantId? NormalSeat, bool TemporaryAccess);

/// <summary>Owned native hotseat engine state at human input or a supported player/scenario/round decision.
/// No mutable runtime, service callback or active player capability is retained.
/// External media, desktop presentation, timer deadlines and task state belong to the host.</summary>
public sealed class NativeHotseatOwnerState
{
    internal readonly OwnedList<byte> World, GameplayRandom, PresentationRandom;
    internal readonly GameplayArchive Gameplay;
    internal readonly HotseatRuntimeState Owner;
    internal readonly HotseatInputState? Input;
    internal readonly NativeHotseatRoundState? Round;
    internal readonly ClassicFileSnapshot Files;
    internal readonly GameRuleIdentity InitialRules, LiveRules;
    internal readonly PreferenceSnapshot Preferences;
    internal readonly OwnedList<StartingNotice> Notices;
    internal readonly OwnedList<CommandId> RetiredRounds;
    internal readonly string Call;
    internal readonly NativeHotseatScenarioState? NativeScenario;
    public string? NativeScenarioId => NativeScenario?.Id;
    public bool ScenarioScriptsEnabled => NativeScenario?.Authority is not null;
    public OwnedList<string> ActivatedScenarioScripts => new(NativeScenario?.Authority?.Activated.Select(p => p.Key) ?? []);
    public ScenarioCommandState? ReadScenarioCommands() => NativeScenario?.Authority is { Commands.Count: > 0 } authority
        ? ScenarioCommandStateCodec.Decode(authority.Commands.ToArray()) : null;
    public OwnedList<ScenarioAuthorization> ScenarioAuthorizations => ReadScenarioCommands()?.Authorizations ?? OwnedList<ScenarioAuthorization>.Empty;
    public ContentArchive? ReadScenarioContent() => NativeScenario is { } native ? ContentArchiveCodec.Decode(native.Content.ToArray()) : null;
    public HumanMovementView View { get; }
    public GameplayBundle ReadGameplay() => Gameplay.Load();
    public OwnedList<ClientIdentity> PlayerAuthorizations => new(Owner.Automations.Select(a => a.Identity));
    public CommandId? PendingPlayerCommand => Owner.Dialog?.Update.Correlation.Command ?? Owner.RateEdit?.Update.Correlation.Command ?? Owner.Council?.Update.Correlation.Command ?? Owner.Foreign?.Update.Correlation.Command;
    public bool HasPendingAutomationCommand => Owner.Dialog is not null || Owner.RateEdit is { } rate
        && rate.Actor.Controller != Owner.Frontend.Controller || Owner.Council is { } council && council.Actor.Controller != Owner.Frontend.Controller || Owner.Foreign is { } foreign && foreign.Actor.Controller != Owner.Frontend.Controller;
    public OwnedList<Participant> Participants => new(Owner.Participants);

    /// <summary>Reconcile a declared task's inert checkpoint before approving or restoring it.</summary>
    public void ValidateScenarioTask(string taskId, ScenarioIdentity identity, ulong cursor, OwnedList<CommandId> commands, CommandId? pending)
    {
        ArgumentException.ThrowIfNullOrEmpty(taskId);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(commands);
        var state = ReadScenarioCommands();
        var binding = state?.Bindings.SingleOrDefault(b => b.Authorization.Identity == identity);
        if (NativeScenario?.Authority?.Activated.Any(p => p.Key == taskId && p.Value == identity) != true
            || binding is not { Active: true } || binding.SubmissionCursor != cursor
            || pending is { } waiting && !commands.Contains(waiting) || commands.Distinct().Count() != commands.Count)
        { throw new InvalidDataException("Hotseat scenario task binding does not match its engine"); }
        var owned = state!.Commands.Where(c => c.Controller == identity.Controller).ToArray();
        if (owned.Length != commands.Count || owned.Any(c => !commands.Contains(c.Update.Correlation.Command)
            || c.Update.Correlation.Command != pending && !c.Update.Status.Terminal()))
        { throw new InvalidDataException("Hotseat scenario task history is missing or changed"); }
    }

    /// <summary>Validate a trusted host's explicit task references against this inert owner.
    /// Suspended tasks carry historical identity only; this method grants no player access.</summary>
    public void ValidatePlayerTask(ClientIdentity identity, ulong cursor, ulong inheritedCursor, OwnedList<CommandId> commands,
        CommandId? pending, bool suspended)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(commands);
        var front = Owner.Frontend;
        if (identity.Runtime != front.Runtime || identity.Session != front.Session || identity.Kind != ControllerKind.Automation
            || identity.Access != AccessClass.Player || identity.Controller.Value == 0 || identity.Controller.Value >= Owner.Counters.Controller
            || identity.Controller == front.Controller || cursor >= Owner.Counters.Command || inheritedCursor >= Owner.Counters.Command
            || NativeScenario?.Authority?.Activated.Any(p => p.Value.Controller == identity.Controller) == true
            || suspended && cursor != 0 && !commands.Contains(new(cursor))
            || pending is { } waiting && !commands.Contains(waiting)
            || !Owner.Participants.Any(p => p.Id == identity.Participant && p.Civilization == identity.Observer))
        { throw new InvalidDataException("Hotseat task identity does not match its engine"); }
        var active = Owner.Automations.FirstOrDefault(a => a.Identity.Controller == identity.Controller);
        if (suspended ? active is not null : active is null || active.Identity != identity || active.SubmissionCursor != cursor)
        { throw new InvalidDataException("Hotseat task binding does not match its engine"); }
        var records = Owner.PlayerCommands.AsEnumerable();
        if (Owner.Dialog is { } dialog)
        { records = records.Append(new(dialog.Actor, dialog.Request, dialog.Descriptor, dialog.Update)); }
        if (Owner.RateEdit is { } rate)
        { records = records.Append(new(rate.Actor, rate.Request, rate.Descriptor, rate.Update)); }
        if (Owner.Council is { } council)
        { records = records.Append(new(council.Actor, council.Request, council.Descriptor, council.Update)); }
        if (Owner.Foreign is { } foreign)
        { records = records.Append(new(foreign.Actor, foreign.Request, foreign.Descriptor, foreign.Update)); }
        var history = records.ToDictionary(c => c.Update.Correlation.Command);
        foreach (var command in commands)
        {
            if (!history.TryGetValue(command, out var record) || record.Actor.Participant != identity.Participant
                || record.Actor.Civilization != identity.Observer || record.Actor.Access != identity.Access
                || record.Descriptor.Access != AccessClass.Player || command != pending && !record.Update.Status.Terminal()
                || (record.Actor.Controller == identity.Controller ? command.Value > cursor
                    : record.Actor.Controller is not { } prior || prior.Value >= identity.Controller.Value || command.Value > inheritedCursor)
                || suspended && !record.Update.Status.Terminal())
            { throw new InvalidDataException("Hotseat task command history is missing or belongs to another player"); }
        }
        if (history.Values.Any(c => c.Actor.Controller == identity.Controller
                && (c.Update.Correlation.Command.Value > cursor || !commands.Contains(c.Update.Correlation.Command)))
            || history.TryGetValue(new(cursor), out var last) && last.Actor.Controller != identity.Controller
            || Owner.HostCommands.Any(c => c.Update.Correlation.Command.Value == cursor)
            || ReadScenarioCommands()?.Commands.Any(c => c.Update.Correlation.Command.Value == cursor) == true)
        { throw new InvalidDataException("Hotseat task submission history changed"); }
    }

    internal NativeHotseatOwnerState(OwnedList<byte> world, OwnedList<byte> gameplayRandom, OwnedList<byte> presentationRandom,
        GameplayArchive gameplay, HotseatRuntimeState owner, HotseatInputState? input, ClassicFileSnapshot files,
        GameRuleIdentity initialRules, GameRuleIdentity liveRules, PreferenceSnapshot preferences,
        OwnedList<StartingNotice> notices, OwnedList<CommandId> retiredRounds, string call, HumanMovementView view, NativeHotseatScenarioState? nativeScenario = null,
        NativeHotseatRoundState? round = null)
    {
        World = world;
        GameplayRandom = gameplayRandom;
        PresentationRandom = presentationRandom;
        Gameplay = gameplay;
        Owner = owner;
        Input = input;
        Round = round;
        Files = files;
        InitialRules = initialRules;
        LiveRules = liveRules;
        Preferences = preferences;
        Notices = notices;
        RetiredRounds = retiredRounds;
        Call = call;
        View = view;
        NativeScenario = nativeScenario;
    }
}

public sealed partial class HotseatGame
{
    public bool CanCaptureNativeOwner => CanCaptureNativeOwnerWithPlayers(OwnedList<ClientIdentity>.Empty);
    public bool CanCaptureNativeOwnerWithPlayers(OwnedList<ClientIdentity> players)
        => CanCaptureNativeHotseat(players, scenario: false);
    public bool CanCaptureNativeScenarioOwner => CanCaptureNativeScenarioOwnerWithPlayers(OwnedList<ClientIdentity>.Empty);
    public bool CanCaptureNativeScenarioOwnerWithPlayers(OwnedList<ClientIdentity> players)
        => CanCaptureNativeHotseat(players, scenario: true);
    private bool CanCaptureNativeHotseat(OwnedList<ClientIdentity> players, bool scenario)
    {
        ArgumentNullException.ThrowIfNull(players);
        CheckAlive();
        return !closed && !advancing && Ready && (scenario ? ScenarioScriptsEnabled : !ScenarioScriptsEnabled)
            && passwordChange is null && Player is { } player
            && (round is not null || normalSeat is not null && (scenario || normalSeat == player.Identity.Participant && !temporaryAccess))
            && PendingAccess is null && PendingHandoff is null && runtime.World.Globals.Multiplayer == GameMode.Hotseat
            && (round is null || runtime.OwnsPendingHotseatRound(round.Value))
            && runtime.World.TurnLoopActive
            && runtime.CanCaptureHotseatOwner(player, seats, players, scenario);
    }

    /// <summary>Capture without pumping, draining updates, saving through F06 or consuming input.
    /// Extra controllers require the explicit player overload; scenario authority needs another profile.</summary>
    public NativeHotseatOwnerState CaptureNativeOwner(ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
        => CaptureNativeOwner(OwnedList<ClientIdentity>.Empty, replayLimit);

    public NativeHotseatOwnerState CaptureNativeOwner(OwnedList<ClientIdentity> players,
        ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
        => CaptureNativeHotseat(players, replayLimit, scenario: false);

    /// <summary>Capture enabled scenario authority at authenticated input or a supported private
    /// scenario/round choice, including accepted input. The host separately retains every task checkpoint.</summary>
    public NativeHotseatOwnerState CaptureNativeScenarioOwner(ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
        => CaptureNativeScenarioOwner(OwnedList<ClientIdentity>.Empty, replayLimit);
    public NativeHotseatOwnerState CaptureNativeScenarioOwner(OwnedList<ClientIdentity> players,
        ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
        => CaptureNativeHotseat(players, replayLimit, scenario: true);

    private NativeHotseatOwnerState CaptureNativeHotseat(OwnedList<ClientIdentity> players, ulong replayLimit, bool scenario)
    {
        RequireRunning();
        if (!CanCaptureNativeHotseat(players, scenario))
        { throw new InvalidOperationException("Native hotseat capture requires an authenticated frontend at a supported owner boundary"); }
        advancing = true;
        try
        {
            var capturedView = runtime.CaptureHotseatView(view);
            var commands = scenario && runtime.ScenarioAuthorityUsed ? runtime.CaptureOwnerScenarioCommands() : null;
            var pending = runtime.CapturePendingHotseatRound();
            return new(new(NativeWorldCodec.Encode(runtime.World, runtime.Process)),
                new(RandomCheckpointCodec.Encode(runtime.GameplayRandom.Capture(), replayLimit)),
                new(RandomCheckpointCodec.Encode(runtime.PresentationRandom.Capture(), replayLimit)),
                bundle.Archive!, runtime.CaptureHotseatOwner(Player!, seats, players, scenario), pending is null ? session.CaptureInput() : null,
                ClassicFileSnapshot.Capture(files, runtime.World), RuleIdentity,
                GameRuleIdentityContent.Create(bundle, runtime.Process.Rules.Definitions), Preferences,
                StartingNotices, new(retiredRounds), call, capturedView, nativeScenario is null ? null : new(
                    new(ContentArchiveCodec.Encode(nativeScenario.Profile.Content)), nativeScenario.Profile.Id,
                    nativeScenario.Events.CaptureBindings(runtime.World))
                {
                    Authority = scenario ? new(new(activatedScenarioScripts.OrderBy(p => p.Key, StringComparer.Ordinal)),
                        commands is null ? OwnedList<byte>.Empty : new(ScenarioCommandStateCodec.Encode(commands)), normalSeat ?? Player!.Identity.Participant, temporaryAccess) : null
                }, pending is null ? null : new(pending, normalSeat, temporaryAccess));
        }
        finally { advancing = false; }
    }

    /// <summary>Stage exact world/RNG and owner state without F06/S01/N01 or a new turn.
    /// The returned owner exposes only PendingAccess until the saved player authenticates.
    /// Restore the external view and timer state before answering that access prompt.</summary>
    public static HotseatGame RestoreNativeOwner(NativeHotseatOwnerState saved, LoadedHotseatServices services,
        IPlatformClock clock, RuleHookBindings? hooks = null, RuleCalculationBindings? calculations = null,
        ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit, OwnedList<ClientIdentity>? authorizedPlayers = null,
        Action<ResolvedResource>? playWave = null, Action<int>? playMusic = null,
        OwnedList<ScenarioAuthorization>? authorizedScenarios = null)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Common);
        ArgumentNullException.ThrowIfNull(services.Handoff);
        ArgumentNullException.ThrowIfNull(clock);
        NativeScenarioOwnerStateCodec.ValidateHotseat(saved);
        if (!saved.PlayerAuthorizations.Equals(authorizedPlayers ?? OwnedList<ClientIdentity>.Empty))
        { throw new InvalidDataException("Saved hotseat player task authority was not approved"); }
        if (saved.ScenarioScriptsEnabled && authorizedScenarios is null
            || !saved.ScenarioAuthorizations.Equals(authorizedScenarios ?? OwnedList<ScenarioAuthorization>.Empty))
        { throw new InvalidDataException("Saved hotseat scenario authority was not approved"); }
        var commands = saved.ReadScenarioCommands();
        var bundle = saved.Gameplay.Load();
        SinglePlayerRules.Validate(bundle, bundle.Values, saved.NativeScenario is not null);
        NativeScenarioBinding? native = null;
        if (saved.NativeScenario is { } selected)
        {
            ArgumentNullException.ThrowIfNull(playWave);
            ArgumentNullException.ThrowIfNull(playMusic);
            var content = saved.ReadScenarioContent()!;
            var pack = content.Load();
            native = new(new(content, pack, selected.Id, playWave, playMusic, saved.ScenarioScriptsEnabled), new(pack, playWave, playMusic));
        }
        var world = NativeWorldCodec.Decode(saved.World.ToArray(), hooks, calculations,
            hooks is null && calculations is null ? rules => new(
                RuleHookContent.Bind(bundle.Hooks, rules, services.Common.RuleHooks),
                RuleCalculationContent.Bind(bundle.Calculations, rules, services.Common.RuleHooks as IRuleCalculationCompiler)) : null);
        if (native is not null)
        {
            if (!world.World.Globals.Status.HasScenario || world.World.Globals.Multiplayer != GameMode.Hotseat)
            { throw new InvalidDataException("Native hotseat scenario state requires a hotseat scenario world"); }
            native.Events.Rebind(world.World, saved.NativeScenario!.Events);
        }
        if (GameRuleIdentityContent.Create(bundle, world.Process.Rules.Definitions) != saved.LiveRules)
        { throw new InvalidDataException("Restored hotseat rules do not match their saved identity"); }
        var randomState = RandomCheckpointCodec.Decode(saved.GameplayRandom.ToArray(), replayLimit);
        var presentationState = RandomCheckpointCodec.Decode(saved.PresentationRandom.ToArray(), replayLimit);
        var random = new GameplayRandom(0, randomState.Context);
        random.Restore(randomState, replayLimit);
        var presentation = new PresentationRandom(0, presentationState.Context);
        presentation.Restore(presentationState, replayLimit);
        var runtime = SessionRuntime.StageHotseatOwner(world, saved.Owner);
        HotseatGame? candidate = null;
        try
        {
            PreferenceFiles.ReplaceImported(runtime.Process, saved.Preferences.ImportedOrdinary);
            var files = saved.Files.Restore(runtime.World);
            var common = services.Common with { Bundle = bundle, Values = bundle.Values };
            var content = common.LoadGameplay(runtime, files) with { Values = common.Values, Starts = files.Starts };
            candidate = Compose(runtime, files, random, presentation, content,
                new(common.Movement, common.Ransom, common.Present, services.Handoff, common.Preferences, common.Hall, common.Autosave, bundle),
                saved.Notices, saved.Call, restoredInput: saved.Input, restoredOwner: saved.Owner, native: native,
                restoredEvent: saved.Round?.Command.Session, initialRules: saved.InitialRules);
            if (commands is not null)
            {
                foreach (var client in runtime.RestoreScenarioCommands(commands, authorizedScenarios!, clock))
                { candidate.restoredScenarios.Add(client.Identity, client); }
                candidate.restoredScenarioCommands = commands;
            }
            runtime.RestoreHotseatOwner(saved.Owner, candidate.session.RoundHost, clock, saved.Round?.Command);
            candidate.round = saved.Round?.Command.Update.Correlation.Command;
            candidate.RuleIdentity = saved.InitialRules;
            candidate.retiredRounds.AddRange(saved.RetiredRounds);
            var authority = saved.NativeScenario?.Authority;
            if (authority is not null)
            { foreach (var task in authority.Activated) { candidate.activatedScenarioScripts.Add(task.Key, task.Value); } }
            candidate.normalSeat = saved.Round is { } round ? round.NormalSeat : authority?.NormalSeat ?? saved.Owner.Frontend.Participant;
            candidate.restoredTemporaryAccess = saved.Round?.TemporaryAccess ?? authority?.TemporaryAccess == true;
            candidate.restoredFrontend = saved.Owner.Frontend;
            candidate.restoredDialog = saved.Owner.Dialog;
            candidate.restoreTimedHuman = saved.Input?.Round.TimedHuman == true;
            candidate.returning = true;
            int civilization = saved.Owner.Frontend.Observer.Value;
            candidate.PendingAccess = new(saved.Owner.Frontend.Observer,
                CivilizationText.Leader(runtime.World, runtime.Process.Rules, civilization),
                runtime.World.Multiplayer.Saved.Passwords[civilization].Length != 0);
            return candidate;
        }
        catch
        {
            if (candidate is null)
            { runtime.Dispose(); }
            else
            { candidate.Dispose(); }
            throw;
        }
    }

    /// <summary>Claim one approved saved automation lease after the saved player authenticates.
    /// Reconcile its host task before pumping the owner; a binding can be claimed only once.</summary>
    public IPlayerClient RestorePlayerBinding(ClientIdentity identity)
    {
        RequireRunning();
        if (Player is not { } frontend || PendingAccess is not null || temporaryAccess || advancing)
        { throw new InvalidOperationException("Authenticate the saved seat before restoring player tasks"); }
        return runtime.ActivateRestoredHotseatPlayer(identity, frontend);
    }
}
