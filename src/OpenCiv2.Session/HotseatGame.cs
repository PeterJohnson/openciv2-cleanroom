using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Required host presentation barriers. Conceal clears every outgoing private view/cache;
/// Apply changes view state after the actual N04 handoff. The owner alone revokes and binds controllers.</summary>
public sealed record HotseatGameEffects(Action Conceal, Action<HotseatHandoffResult> Apply,
    Action StartHumanTimer, Action StopHumanTimer, Action ResetTurnPrompt, Action ResumeHumanTimer)
{
    public Func<bool>? MenuModeOverride { get; init; }
}

public sealed record HotseatPasswordChange(CivilizationSlot Civilization, string Leader, LocalPasswordChangePhase Phase);

public sealed record GeneratedHotseatServices(HotseatWorldEntryServices Setup, GameplayValues Values,
    Func<SessionRuntime, StartingPositions, SinglePlayerGameplayContent> LoadGameplay,
    MovementDispatchInputs Movement, IBarbarianRansomText Ransom,
    Func<SessionRuntime, Func<OperationContext>, Func<int, ParticipantId>, Func<SinglePlayerGameplay>, SinglePlayerSessionPresentation> Present,
    HotseatGameEffects Handoff, HallOfFame Hall, LocalAutosaveTarget Autosave)
{
    public GameplayBundle Bundle { get; init; } = GameplayContent.Builtin;
    public IRuleHookCompiler? RuleHooks { get; init; }
    public NativeScenarioSelection? NativeContent { get; init; }
    public string? HomeDirectory { get; init; }
}

/// <summary>Authentication for a private decision or return to the interrupted player's view.
/// Contains no decision text or gameplay effects. Declining keeps the game concealed and waiting.</summary>
public sealed record HotseatPrivateAccess(CivilizationSlot Civilization, string Leader,
    bool PasswordRequired, bool IncorrectPassword = false);

/// <summary>Trusted local owner of generated, premade and loaded hotseat play. Pumping, private decision access,
/// normal handoffs and controller lifetime share one serialized lane. Controllers receive only Player;
/// none of these host methods or mutable setup services belongs in the script command API.</summary>
public sealed partial class HotseatGame : IDisposable
{
    private readonly SessionRuntime runtime;
    private readonly HotseatSession session;
    private readonly ClassicFileState files;
    private readonly Dictionary<int, ParticipantId> seats;
    private readonly HotseatGameEffects effects;
    private readonly Func<HumanMovementView> view;
    private readonly GameplayBundle bundle;
    private readonly NativeScenarioBinding? nativeScenario;
    public string? NativeScenarioId => nativeScenario?.Profile.Id;
    public int DeclaredScenarioScriptCount => DeclaredScenarioScripts.Count;
    private readonly string call;
    private ClientIdentity? restoredFrontend;
    private PendingPlayerDialog? restoredDialog;
    private bool restoreTimedHuman;
    private readonly List<CommandId> retiredRounds = [];
    private CommandId? round;
    private ParticipantId? normalSeat;
    private bool temporaryAccess, returning, advancing, closed, disposed;
    private InteractionId? accessInteraction;
    private LocalPasswordChange? passwordChange;
    public HotseatPasswordChange? PendingPasswordChange { get; private set; }
    public IPlayerClient? Player { get; private set; }
    public HotseatPrivateAccess? PendingAccess { get; private set; }
    public HotseatRoundHandoff? PendingHandoff { get { CheckAlive(); return closed ? null : session.PendingHandoff; } }
    public GameRuleIdentity RuleIdentity { get; private set; }
    public OwnedList<StartingNotice> StartingNotices { get; }
    public string Failure { get; private set; } = "";
    public bool Ready { get { CheckAlive(); return !closed && session.Initialized; } }
    public bool Busy { get { CheckAlive(); return !closed && (PendingJoin is not null || PendingTimer is not null || passwordChange is not null || round is not null || runtime.HasPendingCommands || PendingHandoff is not null || PendingAccess is not null); } }
    public bool Stopped { get { CheckAlive(); return closed || session.Stopped; } }
    public bool NeedsInput { get { CheckAlive(); return !closed && PendingTimer is null && passwordChange is null && Player is not null && !temporaryAccess && PendingAccess is null && !session.RoundRequested && session.NeedsInput; } }
    public long CompletedRounds { get { CheckAlive(); return session.CompletedRounds; } }
    /// <summary>N04 §§1,7: retained roster membership, independent of the narrowed
    /// active-human mask. Hosts use this to release tasks for departed/dead seats.</summary>
    public bool HasHumanParticipant(ParticipantId participant)
    {
        CheckAlive();
        return !closed && seats.Any(seat => seat.Value == participant
            && runtime.World.Multiplayer.HotseatParticipants.Contains(seat.Key)
            && runtime.World.Globals.CivsAlive.Contains(seat.Key));
    }
    public PreferenceSnapshot Preferences { get { CheckAlive(); return PreferenceFiles.Capture(runtime.Process); } }
    public bool CanSave
    {
        get
        {
            CheckAlive();
            return !closed && PendingTimer is null && passwordChange is null && Player is not null && !temporaryAccess && PendingAccess is null
        && PendingHandoff is null && round is null && !runtime.HasPendingCommands && session.NeedsInput && !session.RoundRequested;
        }
    }

    /// <summary>The bound recipient's filtered decision only; never another actor's effects or hidden prompt.</summary>
    public CommandUpdate? Decision
    {
        get
        {
            CheckAlive();
            return !closed && Player is { } player && runtime.HotseatDecision() is { } pending
                && pending.Interaction.Recipient == player.Identity.Participant ? player.Result(pending.Command) : null;
        }
    }

    private HotseatGame(SessionRuntime runtime, HotseatSession session, ClassicFileState files,
        Dictionary<int, ParticipantId> seats, HotseatGameEffects effects, Func<HumanMovementView> view,
        GameRuleIdentity identity, OwnedList<StartingNotice> notices, GameplayBundle bundle, string call, NativeScenarioBinding? nativeScenario)
    {
        this.runtime = runtime;
        this.session = session;
        this.files = files;
        this.seats = seats;
        this.effects = effects;
        this.view = view;
        RuleIdentity = identity;
        StartingNotices = notices;
        this.bundle = bundle;
        this.nativeScenario = nativeScenario;
        this.call = call;
    }

    public static HotseatGame? StartNew(RuntimeId identity, Seeds seeds, PreferenceSnapshot preferences,
        NewWorldChoice choice, GeneratedHotseatServices services, string call = "hotseat")
    {
        bool selected = false;
        return StartNew(identity, seeds, preferences, _ => { if (selected) { return null; } selected = true; return choice; }, services, call);
    }

    /// <summary>One fresh candidate across the new-world outer menu. A declined child returns to choose;
    /// a null choice cancels this candidate. Each successful path uses actual gameplay children.</summary>
    public static HotseatGame? StartNew(RuntimeId identity, Seeds seeds, PreferenceSnapshot preferences,
        Func<short, NewWorldChoice?> choose, GeneratedHotseatServices services, string call = "hotseat")
    {
        ArgumentNullException.ThrowIfNull(choose);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Setup);
        ArgumentNullException.ThrowIfNull(services.LoadGameplay);
        ArgumentNullException.ThrowIfNull(services.Movement);
        ArgumentNullException.ThrowIfNull(services.Ransom);
        ArgumentNullException.ThrowIfNull(services.Present);
        ArgumentNullException.ThrowIfNull(services.Handoff);
        ArgumentNullException.ThrowIfNull(services.Handoff.Conceal);
        ArgumentNullException.ThrowIfNull(services.Handoff.Apply);
        ArgumentNullException.ThrowIfNull(services.Handoff.StartHumanTimer);
        ArgumentNullException.ThrowIfNull(services.Handoff.StopHumanTimer);
        ArgumentNullException.ThrowIfNull(services.Handoff.ResetTurnPrompt);
        ArgumentNullException.ThrowIfNull(services.Handoff.ResumeHumanTimer);
        ArgumentNullException.ThrowIfNull(services.Hall);
        ArgumentNullException.ThrowIfNull(services.Autosave);
        ArgumentNullException.ThrowIfNull(services.Autosave.Services);
        ArgumentNullException.ThrowIfNull(services.Autosave.Services.Storage);
        ArgumentNullException.ThrowIfNull(services.Autosave.Services.Rename);
        ArgumentNullException.ThrowIfNull(services.Autosave.Services.ChangeDirectory);
        ArgumentNullException.ThrowIfNull(services.Autosave.Services.Label);
        ArgumentException.ThrowIfNullOrEmpty(services.Autosave.Directory);
        ArgumentException.ThrowIfNullOrEmpty(call);
        var native = services.NativeContent is null ? null : new NativeGeneratedContent(services.NativeContent);
        if (native is not null)
        { services = services with { Bundle = native.Bundle, Values = native.Bundle.Values }; }
        SinglePlayerRules.Validate(services.Bundle, services.Values, native is not null);
        string home = services.HomeDirectory ?? services.Autosave.Directory;
        ArgumentException.ThrowIfNullOrEmpty(home);
        if (home.Contains('\0'))
        {
            throw new ArgumentException("Content home cannot contain NUL", nameof(services));
        }

        var process = new ProcessContext { OrdinaryPreferences = preferences.Ordinary, MultiplayerPreferences = preferences.Multiplayer };
        PreferenceFiles.ReplaceImported(process, preferences.ImportedOrdinary);
        var runtime = new SessionRuntime(process, identity);
        bool installed = false;
        try
        {
            var files = new ClassicFileState();
            files.Text.Home = files.Text.Working = files.Text.Search = home;
            var random = new GameplayRandom(seeds.Gameplay, call);
            var selectedSetup = services.Setup with
            {
                LoadContent = () => native?.Load(runtime, services.RuleHooks)
                    ?? SinglePlayerRules.Bind(services.Bundle, services.Setup.LoadContent(), services.RuleHooks),
                Acceleration = native is null ? services.Setup.Acceleration : new(native.Names)
            };
            OwnedList<StartingNotice> notices;
            using (var entry = new ClassicHotseatWorldEntry(runtime, files, random, call + "/setup", services.Values.Calendar, selectedSetup))
            {
                while (!entry.Completed)
                {
                    services.Setup.Cancellation.ThrowIfCancellationRequested();
                    if (choose(process.MultiplayerPreferences.HotseatMenu) is not { } choice)
                    { return null; }
                    _ = entry.TryEnter(choice);
                }
                notices = entry.Notices;
            }
            var humans = runtime.World.Globals.HumanPlayers;
            if (humans.Contains(0) || humans.Count < 2)
            { throw new InvalidOperationException("New hotseat play requires at least two ordinary human civilizations"); }
            var content = services.LoadGameplay(runtime, files.Starts) with { Values = services.Values, Starts = files.Starts };
            files.ScenarioDirectory = home;
            var binding = native?.Bind(runtime);
            var owner = Compose(runtime, files, random, new(seeds.PresentationContent, call), content,
                new(services.Movement, services.Ransom, services.Present, services.Handoff,
                    services.Setup.Parameters.Preferences, services.Hall, services.Autosave, services.Bundle), notices, call, native: binding);
            installed = true;
            return owner;
        }
        finally
        {
            if (!installed)
            {
                runtime.Dispose();
            }
        }
    }

    private sealed record PlayServices(MovementDispatchInputs Movement, IBarbarianRansomText Ransom,
        Func<SessionRuntime, Func<OperationContext>, Func<int, ParticipantId>, Func<SinglePlayerGameplay>, SinglePlayerSessionPresentation> Present,
        HotseatGameEffects Handoff, IPreferenceWriter Preferences, HallOfFame Hall, LocalAutosaveTarget Autosave, GameplayBundle Bundle);

    private static HotseatGame Compose(SessionRuntime runtime, ClassicFileState files, GameplayRandom random,
        PresentationRandom presentationRandom, SinglePlayerGameplayContent content, PlayServices services,
        OwnedList<StartingNotice> notices, string call, Func<SinglePlayerGameplay, IContinuation>? initialize = null,
        bool initializeOnly = false, HotseatInputState? restoredInput = null, HotseatRuntimeState? restoredOwner = null,
        NativeScenarioBinding? native = null, HotseatSessionEventState? restoredEvent = null, GameRuleIdentity? initialRules = null)
    {
        HotseatSession? session = null;
        try
        {
            var schema = runtime.Process.Rules.Definitions.Behaviors.Scenario;
            if (schema is not null)
            {
                if (native is null)
                { throw new NotSupportedException("Scenario variables require a native owner"); }
                if (runtime.World.ScenarioVariables.Schema is null)
                { runtime.World.ScenarioVariables.Initialize(schema); }
                else if (runtime.World.ScenarioVariables.Schema != schema)
                { throw new InvalidDataException("Scenario variable schema changed"); }
            }
            if (native is not null)
            {
                content = native.Gameplay(content, runtime.Process.Rules.Definitions.Snapshot());
                native = native with { InitialCityContent = false };
            }
            LocalAutosaveTarget Autosave(GameRuleIdentity identity) => native is null
                ? SinglePlayerRules.Autosave(services.Bundle, identity, services.Autosave, runtime)
                : native.Autosave(services.Autosave, identity, runtime);
            var humans = runtime.World.Globals.HumanPlayers;
            var seats = new Dictionary<int, ParticipantId>();
            ParticipantId Recipient(int civilization) => seats.TryGetValue(civilization, out var seat)
                ? seat : throw new InvalidOperationException("No hotseat participant owns this recipient");
            HotseatGame? owner = null;
            LocalAutosaveTarget? autosave = null;
            Func<HumanMovementView>? view = null;
            session = new(runtime, random, presentationRandom, content, services.Movement, services.Ransom,
                current =>
                {
                    var presentation = services.Present(runtime, current, Recipient,
                        () => session?.Gameplay ?? throw new InvalidOperationException("Gameplay is available after session construction"));
                    view = presentation.View;
                    return presentation with
                    {
                        Civilization = presentation.Civilization with
                        {
                            Autosave = (context, civilization) =>
                        {
                            if (runtime.World.Globals.GameOptions.Autosave && civilization == runtime.World.Multiplayer.LocalHuman)
                            { files.Cursor = presentation.View().Cursor; }
                            ClassicAutosave.Run(context, files, autosave ?? throw new InvalidOperationException("Autosave is not configured"), civilization);
                        }
                        }
                    };
                }, common => new(common, () => owner!.ConcealTurn(), result => owner!.ApplyTurn(result),
                    services.Handoff.StartHumanTimer, services.Handoff.StopHumanTimer, services.Handoff.ResetTurnPrompt),
                Recipient, services.Preferences, new(), services.Hall, call + "/play", initialize: initialize, initialized: () =>
                {
                    var installed = GameRuleIdentityContent.Create(services.Bundle, runtime.Process.Rules.Definitions);
                    owner!.RuleIdentity = initialRules ?? installed;
                    autosave = Autosave(initialRules ?? installed);
                }, initializeOnly: initializeOnly, restoredInput: restoredInput, restoredEvent: restoredEvent);
            if (restoredOwner is not null)
            {
                runtime.RestoreHotseatParticipants(restoredOwner.Participants);
                foreach (var participant in restoredOwner.Participants)
                { seats.Add(participant.Civilization.Value, participant.Id); }
            }
            else
            {
                for (int civ = 0; civ < EntityLimits.Civilizations; ++civ)
                { if (initializeOnly || humans.Contains(civ)) { seats.Add(civ, runtime.AddParticipant(new((byte)civ))); } }
            }
            var ruleIdentity = initialRules ?? GameRuleIdentityContent.Create(services.Bundle, runtime.Process.Rules.Definitions);
            autosave = Autosave(ruleIdentity);
            owner = new(runtime, session, files, seats, services.Handoff, view!, ruleIdentity, notices, services.Bundle, call, native);
            return owner;
        }
        catch { session?.Dispose(); throw; }
    }

    private void CheckAlive() => ObjectDisposedException.ThrowIf(disposed, this);
    private void RequireRunning()
    {
        CheckAlive();
        if (closed)
        { throw new InvalidOperationException("The hotseat owner is stopped"); }
        if (advancing)
        { throw new InvalidOperationException("Hotseat owner operations cannot reenter the execution lane"); }
    }

    private void Conceal(CommandId? decision = null)
    {
        if (Player is { } outgoing)
        {
            if (decision is { } command)
            { runtime.ConcealHotseatForDecision(outgoing.Identity.Participant, command); }
            else
            { runtime.PrepareHotseatHandoff(outgoing.Identity.Participant); }
            Player = null;
        }
        effects.Conceal();
    }
    private void ConcealTurn()
    { Conceal(); normalSeat = null; temporaryAccess = false; }
    private void ApplyTurn(HotseatHandoffResult result)
    {
        effects.Apply(result);
        if (result.PasswordAccepted && runtime.World.TurnLoopActive)
        {
            normalSeat = seats[result.Civilization];
            Player = runtime.Bind(normalSeat.Value, ControllerKind.Frontend);
        }
    }

    private void Access(ParticipantId seat, InteractionId? interaction, bool restore)
    {
        var civ = runtime.Participant(seat).Civilization;
        returning = restore;
        accessInteraction = interaction;
        PendingAccess = new(civ, CivilizationText.Leader(runtime.World, runtime.Process.Rules, civ.Value),
            runtime.World.Multiplayer.Passwords.Pending[civ.Value]);
    }

    /// <summary>Only the exact currently displayed access prompt can authorize a binding.
    /// This presentation authentication does not change simulation actors, saved views or loop flags.</summary>
    public bool AnswerAccess(HotseatPrivateAccess expected, bool accepted, string? password = null)
        => ReplayOwner(() => AnswerAccessCore(expected, accepted, password),
            result => new SinglePlayerReplayInput.HotseatAccess(accepted, password is not null, result));
    private bool AnswerAccessCore(HotseatPrivateAccess expected, bool accepted, string? password)
    {
        RequireRunning();
        ArgumentNullException.ThrowIfNull(expected);
        if (!ReferenceEquals(expected, PendingAccess))
        { throw new InvalidOperationException("Stale private-access prompt"); }
        if (!accepted)
        { return false; }
        if (!returning && runtime.HotseatDecision()?.Interaction.Id != accessInteraction)
        { throw new InvalidOperationException("The private decision is no longer current"); }
        if (expected.PasswordRequired)
        {
            LocalPasswordCheck.Validate(true, password);
            if (!LocalPasswordCheck.Matches(runtime.World, expected.Civilization.Value, password!))
            { PendingAccess = expected with { IncorrectPassword = true }; return false; }
            if (restoredFrontend is null)
            {
                runtime.World.Multiplayer.Passwords.Pending[expected.Civilization.Value] = false;
                runtime.Publish();
            }
        }
        bool restoring = restoredFrontend is not null;
        if (restoredFrontend is { } frontend)
        {
            advancing = true;
            try
            {
                Player = runtime.ActivateRestoredHotseatFrontend(frontend, restoredDialog, restoredScenarioCommands);
                restoredScenarioCommands = null;
                restoredFrontend = null;
                restoredDialog = null;
                if (restoreTimedHuman && runtime.World.PlayerPhaseActive)
                { effects.ResumeHumanTimer(); }
                restoreTimedHuman = false;
            }
            catch { FailClosed("hotseat_restore_access_failed"); throw; }
            finally { advancing = false; }
        }
        else
        { Player = runtime.Bind(seats[expected.Civilization.Value], ControllerKind.Frontend); }
        temporaryAccess = restoring ? restoredTemporaryAccess : !returning;
        restoredTemporaryAccess = false;
        PendingAccess = null;
        accessInteraction = null;
        returning = false;
        return true;
    }

    public void AnswerHandoff(HotseatRoundHandoff expected, HotseatHandoffReply reply)
        => ReplayOwner(() => { AnswerHandoffCore(expected, reply); return true; },
            _ => new SinglePlayerReplayInput.HotseatHandoff(reply.Accepted, reply.Password is not null));
    private void AnswerHandoffCore(HotseatRoundHandoff expected, HotseatHandoffReply reply)
    {
        RequireRunning();
        ArgumentNullException.ThrowIfNull(expected);
        if (!ReferenceEquals(expected, session.PendingHandoff) || !expected.ReadyForReply)
        { throw new InvalidOperationException("The handoff is not ready or is no longer current"); }
        ArgumentNullException.ThrowIfNull(reply);
        if (expected.Decision?.Phase == HotseatHandoffPhase.Password)
        { LocalPasswordCheck.Validate(reply.Accepted, reply.Password); }
        advancing = true;
        try
        { _ = session.ResumeHandoff(expected, reply); }
        catch { FailClosed("hotseat_handoff_failed"); throw; }
        finally { advancing = false; }
    }

    public bool AdvanceOne() => runtime.SinglePlayerRecorder is { Hotseat: true } recorder
        ? recorder.OwnerInput(AdvanceOneCore, changed => new SinglePlayerReplayInput.HotseatAdvance(changed))
        : AdvanceOneCore();
    private bool AdvanceOneCore()
    {
        CheckAlive();
        if (closed || PendingJoin is not null || PendingTimer is not null || passwordChange is not null)
        { return false; }
        RequireRunning();
        advancing = true;
        try
        {
            retiredRounds.RemoveAll(runtime.RetireCommand);
            if (PendingAccess is not null)
            {
                if (returning || runtime.HotseatDecision()?.Interaction.Id == accessInteraction)
                { return false; }
                PendingAccess = null;
                accessInteraction = null;
                if (normalSeat is { } restore)
                { Access(restore, null, true); }
                return true;
            }
            if (runtime.HotseatDecision() is { } waiting)
            {
                if (Player?.Identity.Participant != waiting.Interaction.Recipient)
                {
                    Conceal(waiting.Command);
                    Access(waiting.Interaction.Recipient, waiting.Interaction.Id, false);
                    return true;
                }
                return AdvanceRuntime();
            }
            if (temporaryAccess)
            {
                // An accepted reply withdraws the prompt before its retained operation runs.
                // Apply that input before revoking its source or attempting a return handoff.
                if (runtime.HasPendingCommands)
                { return AdvanceRuntime(); }
                Conceal();
                temporaryAccess = false;
                if (normalSeat is { } restore)
                { Access(restore, null, true); }
                return true;
            }
            if (round is { } command && session.RoundResult(command) is { } result && result.Status.Terminal())
            {
                round = null;
                if (!runtime.RetireCommand(command))
                { retiredRounds.Add(command); }
                if (result.Status != CommandStatus.Completed)
                { FailClosed(result.Code); }
                return true;
            }
            if (session.PendingHandoff is { } handoff)
            {
                if (handoff.ReadyForReply)
                { return false; }
                _ = session.ResumeHandoff(handoff);
                return true;
            }
            if (runtime.HasPendingCommands)
            { return AdvanceRuntime(); }
            if (!session.Stopped && (session.RoundRequested || !session.NeedsInput))
            {
                int local = runtime.World.Multiplayer.LocalHuman;
                var notice = Player?.Identity.Participant ?? (seats.TryGetValue(local, out var seat) ? seat : seats.OrderBy(p => p.Key).First().Value);
                round = session.SubmitRound(notice).Correlation.Command;
                return true;
            }
            return false;
        }
        catch { FailClosed("hotseat_owner_failed"); throw; }
        finally { advancing = false; }
    }

    private bool AdvanceRuntime()
    {
        bool changed = runtime.AdvanceOne();
        if (round is { } command && session.RoundResult(command) is { Status: CommandStatus.Failed or CommandStatus.Cancelled } result)
        { FailClosed(result.Code); }
        return changed;
    }

    public IPlayerClient Bind(ControllerKind kind)
    {
        RequireRunning();
        if (passwordChange is not null || Player is null || temporaryAccess || PendingAccess is not null || !session.NeedsInput || runtime.HasPendingCommands)
        { throw new InvalidOperationException("Controllers require an authenticated human input phase"); }
        return runtime.Bind(Player.Identity.Participant, kind);
    }
    public void Revoke(ClientIdentity identity)
    {
        RequireRunning();
        if (Player is { } player && identity.Runtime == player.Identity.Runtime && identity.Session == player.Identity.Session
            && identity.Participant == player.Identity.Participant && identity.Controller != player.Identity.Controller)
        { runtime.Revoke(identity.Controller); }
    }
    public bool RetireCommand(CommandId command)
        => ReplayOwner(() => RetireCommandCore(command), retired => new SinglePlayerReplayInput.HotseatRetire(command, retired));
    private bool RetireCommandCore(CommandId command)
    {
        RequireRunning();
        if (command == round || !runtime.RetireCommand(command))
        { return false; }
        retiredRounds.Remove(command);
        return true;
    }
    public int ExpireInteractions(ulong now)
    {
        RequireRunning();
        return restoredFrontend is null ? runtime.ExpireInteractions(now) : 0;
    }
    /// <summary>Release an unanswered council after the human phase ends. Accepted
    /// replies and their effects retain their queue order; authentication is required.</summary>
    public bool CloseExpiredCouncil()
    {
        RequireRunning();
        bool changed = restoredFrontend is null && Player is not null && runtime.CloseExpiredCouncil();
        if (changed)
        { runtime.SinglePlayerRecorder?.Invalidate(); }
        return changed;
    }
    public HotseatPasswordChange BeginPasswordChange()
    {
        runtime.SinglePlayerRecorder?.Invalidate();
        RequireRunning();
        if (!CanSave)
        { throw new InvalidOperationException("Password changes require a settled authenticated human input phase"); }
        advancing = true;
        try
        {
            var civilization = Player!.Identity.Observer;
            session.PasswordChangeActive = true;
            passwordChange = new(runtime.World, civilization.Value, effects.StopHumanTimer, effects.ResumeHumanTimer);
            PendingPasswordChange = new(civilization, CivilizationText.Leader(runtime.World, runtime.Process.Rules, civilization.Value), passwordChange.Phase);
            runtime.Publish();
            return PendingPasswordChange;
        }
        catch { FailClosed("hotseat_password_change_failed"); throw; }
        finally { advancing = false; }
    }

    public void AnswerPasswordChange(HotseatPasswordChange expected, bool accepted, string? password = null)
    {
        runtime.SinglePlayerRecorder?.Invalidate();
        RequireRunning();
        if (passwordChange is null || !ReferenceEquals(expected, PendingPasswordChange))
        { throw new InvalidOperationException("Stale password-change prompt"); }
        if (expected.Phase is LocalPasswordChangePhase.OldPassword or LocalPasswordChangePhase.NewPassword)
        { LocalPasswordCheck.Validate(accepted, password); }
        advancing = true;
        try
        {
            passwordChange.Reply(accepted, password);
            if (passwordChange.Phase == LocalPasswordChangePhase.Completed)
            { passwordChange = null; PendingPasswordChange = null; session.PasswordChangeActive = false; }
            else
            { PendingPasswordChange = expected with { Phase = passwordChange.Phase }; }
            runtime.Publish();
        }
        catch { FailClosed("hotseat_password_change_failed"); throw; }
        finally { advancing = false; }
    }
    public CoreSaveStatus SaveClassic(string path, IFileStorage storage)
    {
        runtime.SinglePlayerRecorder?.Invalidate();
        RequireRunning();
        if (!CanSave)
        { throw new InvalidOperationException("Hotseat saving requires a settled authenticated human input phase"); }
        advancing = true;
        try
        {
            files.Cursor = view().Cursor;
            return ClassicGameFiles.Save(runtime, files, path, false, storage);
        }
        finally { advancing = false; }
    }
    /// <summary>End this owner's execution, including concealed handoffs or private decisions.
    /// Accepted effects remain committed; pending continuations and all controllers are released.</summary>
    public void RequestStop()
    {
        runtime.SinglePlayerRecorder?.Invalidate();
        RequireRunning();
        session.RequestStop();
        Close();
    }
    private void FailClosed(string code)
    {
        Failure = code;
        Close();
    }
    private void Close()
    {
        if (closed)
        { return; }
        closed = true;
        Player = null;
        PendingAccess = null;
        PendingPasswordChange = null;
        PendingJoin = null;
        PendingTimer = null;
        passwordChange = null;
        try
        { runtime.Dispose(); }
        finally { session.Dispose(); }
    }
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        Close();
    }
}
