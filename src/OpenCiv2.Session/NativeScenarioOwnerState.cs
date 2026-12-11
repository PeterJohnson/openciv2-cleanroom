using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Owned native scenario engine checkpoint at human input or a turn-entry event text
/// acknowledgment, including retained commands. Script task state and external presentation/device state belong to the enclosing host.
/// No runtime, mutable world, controller capability, service callback or VM is retained here.</summary>
public sealed class NativeScenarioOwnerState
{
    internal readonly OwnedList<byte> World, GameplayRandom, PresentationRandom, Content, Commands;
    internal readonly SinglePlayerOwnerState Owner;
    internal readonly ClassicFileSnapshot Files;
    internal readonly SinglePlayerInputState? Input;
    internal readonly PendingRoundCommand? RoundCommand;
    internal readonly NativeEventBindingState Events;
    internal readonly GameRuleIdentity InitialRules, LiveRules;
    internal readonly PreferenceSnapshot Preferences;
    internal readonly string Scenario, Call;
    internal readonly bool ScriptsEnabled;
    internal readonly OwnedList<string> ActivatedScripts;
    public OwnedList<ScenarioAuthorization> Authorizations { get; }
    /// <summary>Task metadata and explicit authority approval are required outside this engine image.</summary>
    public bool RequiresTaskState => ScriptsEnabled || ActivatedScripts.Count != 0 || Authorizations.Count != 0 || PlayerAuthorizations.Count != 0;
    public string ScenarioId => Scenario;
    /// <summary>Suspended local command to follow when installing the restored frontend.</summary>
    public CommandId? PendingPlayerCommand => RoundCommand?.Update.Correlation.Command ?? Owner.Dialog?.Update.Correlation.Command
        ?? Owner.ArrivalMove?.Update.Correlation.Command ?? Owner.Destruction?.Update.Correlation.Command ?? Owner.UnitCreation?.Update.Correlation.Command ?? Owner.Technology?.Update.Correlation.Command ?? Owner.ResearchChoice?.Update.Correlation.Command ?? Owner.ResearchCompletion?.Update.Correlation.Command ?? Owner.GovernmentSelection?.Update.Correlation.Command ?? Owner.RateEdit?.Update.Correlation.Command ?? Owner.Council?.Update.Correlation.Command ?? Owner.Foreign?.Update.Correlation.Command;
    public OwnedList<ClientIdentity> PlayerAuthorizations => new(Owner.Automations.Select(a => a.Identity));
    /// <summary>Inert archived declarations for host admission and binding. Reading never runs scripts.</summary>
    public ContentArchive ReadContent() => ContentArchiveCodec.Decode(Content.ToArray());

    internal NativeScenarioOwnerState(OwnedList<byte> world, OwnedList<byte> gameplayRandom, OwnedList<byte> presentationRandom,
        OwnedList<byte> content, OwnedList<byte> commands, SinglePlayerOwnerState owner, ClassicFileSnapshot files,
        SinglePlayerInputState? input, NativeEventBindingState events, GameRuleIdentity initialRules, GameRuleIdentity liveRules,
        PreferenceSnapshot preferences, string scenario, string call, bool scriptsEnabled, OwnedList<string> activatedScripts,
        OwnedList<ScenarioAuthorization> authorizations, PendingRoundCommand? roundCommand = null)
    {
        World = world;
        GameplayRandom = gameplayRandom;
        PresentationRandom = presentationRandom;
        Content = content;
        Commands = commands;
        Owner = owner;
        Files = files;
        Input = input;
        RoundCommand = roundCommand;
        Events = events;
        InitialRules = initialRules;
        LiveRules = liveRules;
        Preferences = preferences;
        Scenario = scenario;
        Call = call;
        ScriptsEnabled = scriptsEnabled;
        ActivatedScripts = activatedScripts;
        Authorizations = authorizations;
    }
}

public sealed record NativeScenarioOwnerRestoration(SinglePlayerGame Game, OwnedList<IScenarioClient> Scenarios)
{
    public OwnedList<IPlayerClient> Players { get; init; } = OwnedList<IPlayerClient>.Empty;
}

public sealed partial class SinglePlayerGame
{
    public bool CanCaptureUnscriptedNativeScenarioOwner => !ScenarioScriptsEnabled && !runtime.ScenarioAuthorityUsed && CanCaptureNativeScenarioOwner;
    public bool CanCaptureNativeScenarioOwner => nativeScenario is not null && runtime.CanCaptureScenarioArrivalBoundary && Ready && runtime.SinglePlayerRecorder is not { NativeScenario: false } && runtime.CanCaptureSinglePlayerOwner(Player);
    public bool CanCaptureNativeScenarioOwnerWithPlayers(OwnedList<ClientIdentity> players)
    {
        ArgumentNullException.ThrowIfNull(players);
        return nativeScenario is not null && runtime.CanCaptureScenarioArrivalBoundary && Ready && runtime.SinglePlayerRecorder is not { NativeScenario: false }
            && runtime.CanCaptureSinglePlayerOwner(Player, players);
    }
    /// <summary>Capture the complete local owner at human input or a suspended turn-entry event
    /// without advancing commands or consuming an accepted reply. The caller separately checkpoints every scenario task
    /// and supplies external presentation state. Other player bindings must first be detached.</summary>
    public NativeScenarioOwnerState CaptureNativeScenarioOwner(ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
        => CaptureNativeScenarioOwner(OwnedList<ClientIdentity>.Empty, replayLimit);

    /// <summary>Explicit host checkpoint of every active ordinary automation binding. The host
    /// must separately retain task state; this overload never serializes an interpreter.</summary>
    public NativeScenarioOwnerState CaptureNativeScenarioOwner(OwnedList<ClientIdentity> players,
        ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
    {
        ArgumentNullException.ThrowIfNull(players);
        CheckAlive();
        if (nativeScenario is null || continuationCall is null || !Ready)
        { throw new InvalidOperationException("Native owner capture requires an initialized native scenario"); }
        if (!runtime.CanCaptureScenarioArrivalBoundary)
        { throw new InvalidOperationException("Movement is not at a supported native scenario capture boundary"); }
        var owner = runtime.CaptureSinglePlayerOwner(Player, players);
        var round = runtime.CapturePendingRound();
        // CaptureSinglePlayerOwner has already checked the complete owner boundary,
        // including its separately persisted player dialog. The public input-only API
        // intentionally continues to reject pending ordinary commands.
        var input = round is null ? session.CaptureInput() : null;
        var commands = runtime.ScenarioAuthorityUsed ? runtime.CaptureOwnerScenarioCommands() : null;
        return new(new(NativeWorldCodec.Encode(runtime.World, runtime.Process)),
            new(RandomCheckpointCodec.Encode(runtime.GameplayRandom.Capture(), replayLimit)),
            new(RandomCheckpointCodec.Encode(runtime.PresentationRandom.Capture(), replayLimit)),
            new(ContentArchiveCodec.Encode(nativeScenario.Profile.Content)),
            commands is null ? OwnedList<byte>.Empty : new(ScenarioCommandStateCodec.Encode(commands)), owner,
            ClassicFileSnapshot.Capture(files, runtime.World), input, nativeScenario.Events.CaptureBindings(runtime.World),
            RuleIdentity, GameRuleIdentityContent.Create(bundle, runtime.Process.Rules.Definitions), Preferences,
            nativeScenario.Profile.Id, continuationCall, ScenarioScriptsEnabled, new(activatedScenarioScripts.Order(StringComparer.Ordinal)),
            commands?.Authorizations ?? OwnedList<ScenarioAuthorization>.Empty, round);
    }

    /// <summary>Construct a new owner from captured state without F06 loading, S01 setup or a fresh
    /// turn. Pure rule bindings must match saved fingerprints. No scenario task is started here;
    /// the host restores tasks against the returned leases before installing the candidate.</summary>
    public static NativeScenarioOwnerRestoration RestoreNativeScenarioOwner(NativeScenarioOwnerState saved,
        LoadedSinglePlayerServices services, Action<ResolvedResource> playWave, Action<int> playMusic,
        OwnedList<ScenarioAuthorization> authorized, IPlatformClock clock, RuleHookBindings? hooks = null,
        RuleCalculationBindings? calculations = null, ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit,
        OwnedList<ClientIdentity>? authorizedPlayers = null)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(playWave);
        ArgumentNullException.ThrowIfNull(playMusic);
        ArgumentNullException.ThrowIfNull(authorized);
        ArgumentNullException.ThrowIfNull(clock);
        NativeScenarioOwnerStateCodec.Validate(saved);
        if (!saved.PlayerAuthorizations.Equals(authorizedPlayers ?? OwnedList<ClientIdentity>.Empty))
        { throw new InvalidDataException("Saved player task authority was not approved"); }
        if (!saved.Authorizations.Equals(authorized))
        { throw new InvalidDataException("Native scenario authority was not approved"); }
        var archive = ContentArchiveCodec.Decode(saved.Content.ToArray());
        var pack = archive.Load();
        if (!pack.Scenarios.Any(s => s.Id == saved.Scenario))
        { throw new InvalidDataException("Saved scenario is not declared"); }
        var world = NativeWorldCodec.Decode(saved.World.ToArray(), hooks, calculations,
            hooks is null && calculations is null ? rules => new(
                RuleHookContent.Bind(pack.Gameplay.Bundle.Hooks, rules, services.RuleHooks),
                RuleCalculationContent.Bind(pack.Gameplay.Bundle.Calculations, rules, services.RuleHooks as IRuleCalculationCompiler)) : null);
        NativeScenarioOwnerStateCodec.ValidateArrivalWorld(world.World, saved.Owner);
        if (GameRuleIdentityContent.Create(pack.Gameplay.Bundle, world.Process.Rules.Definitions) != saved.LiveRules)
        { throw new InvalidDataException("Restored native rules do not match their saved identity"); }
        var commands = saved.Commands.Count == 0 ? null : ScenarioCommandStateCodec.Decode(saved.Commands.ToArray());
        if (commands is not null && !commands.Authorizations.Equals(authorized))
        { throw new InvalidDataException("Saved native commands do not match their approved authority"); }
        var gameplayState = RandomCheckpointCodec.Decode(saved.GameplayRandom.ToArray(), replayLimit);
        var presentationState = RandomCheckpointCodec.Decode(saved.PresentationRandom.ToArray(), replayLimit);
        var gameplay = new GameplayRandom(0, gameplayState.Context);
        gameplay.Restore(gameplayState, replayLimit);
        var presentation = new PresentationRandom(0, presentationState.Context);
        presentation.Restore(presentationState, replayLimit);
        var runtime = SessionRuntime.StageSinglePlayerOwner(world, saved.Owner);
        SinglePlayerGame? candidate = null;
        try
        {
            PreferenceFiles.ReplaceImported(runtime.Process, saved.Preferences.ImportedOrdinary);
            var files = saved.Files.Restore(runtime.World);
            var profile = new NativeScenarioProfile(archive, pack, saved.Scenario, playWave, playMusic, saved.ScriptsEnabled);
            var binding = new NativeScenarioBinding(profile, new(pack, playWave, playMusic));
            binding.Events.Rebind(runtime.World, saved.Events);
            var configured = services with { Bundle = pack.Gameplay.Bundle, Values = pack.Gameplay.Bundle.Values };
            var content = configured.LoadGameplay(runtime, files) with { Values = configured.Values, Starts = files.Starts };
            bool turnLoopActive = runtime.World.TurnLoopActive;
            candidate = ComposeLoaded(runtime, files, gameplay, presentation, content, configured, saved.InitialRules, saved.Call, native: binding);
            runtime.World.TurnLoopActive = turnLoopActive;
            if (saved.Input is { } input)
            { candidate.session.RestoreInput(input); }
            var clients = commands is null ? OwnedList<IScenarioClient>.Empty : runtime.RestoreScenarioCommands(commands, authorized, clock);
            var players = runtime.RestoreSinglePlayerOwner(saved.Owner, candidate.Player, clock, saved.RoundCommand);
            foreach (var script in saved.ActivatedScripts)
            { candidate.activatedScenarioScripts.Add(script); }
            candidate.ownerWorkStarted = true;
            return new(candidate, clients) { Players = players };
        }
        catch
        {
            if (candidate is not null)
            { candidate.Dispose(); }
            else
            { runtime.Dispose(); }
            throw;
        }
    }
}
