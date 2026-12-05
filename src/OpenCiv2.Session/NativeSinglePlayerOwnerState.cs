using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Exact ordinary single-player owner at human input or a supported pending
/// event/dialog boundary. Script task state and external presentation belong to the host.
/// The inert state retains no runtime, service, controller capability or interpreter.</summary>
public sealed class NativeSinglePlayerOwnerState
{
    internal readonly OwnedList<byte> World, GameplayRandom, PresentationRandom;
    internal readonly GameplayArchive Gameplay;
    internal readonly SinglePlayerOwnerState Owner;
    internal readonly ClassicFileSnapshot Files;
    internal readonly SinglePlayerInputState? Input;
    internal readonly PendingRoundCommand? RoundCommand;
    internal readonly GameRuleIdentity InitialRules, LiveRules;
    internal readonly PreferenceSnapshot Preferences;
    internal readonly string Call;
    public GameplayBundle ReadGameplay() => Gameplay.Load();
    public GameRuleIdentity RuleIdentity => InitialRules;
    public CommandId? PendingPlayerCommand => RoundCommand?.Update.Correlation.Command ?? Owner.Dialog?.Update.Correlation.Command
        ?? Owner.ArrivalMove?.Update.Correlation.Command ?? Owner.Destruction?.Update.Correlation.Command ?? Owner.UnitCreation?.Update.Correlation.Command ?? Owner.Technology?.Update.Correlation.Command ?? Owner.ResearchChoice?.Update.Correlation.Command ?? Owner.ResearchCompletion?.Update.Correlation.Command ?? Owner.GovernmentSelection?.Update.Correlation.Command ?? Owner.RateEdit?.Update.Correlation.Command ?? Owner.Council?.Update.Correlation.Command ?? Owner.Foreign?.Update.Correlation.Command;
    public OwnedList<ClientIdentity> PlayerAuthorizations => new(Owner.Automations.Select(a => a.Identity));

    internal NativeSinglePlayerOwnerState(OwnedList<byte> world, OwnedList<byte> gameplayRandom,
        OwnedList<byte> presentationRandom, GameplayArchive gameplay, SinglePlayerOwnerState owner,
        ClassicFileSnapshot files, SinglePlayerInputState? input, PendingRoundCommand? roundCommand,
        GameRuleIdentity initialRules, GameRuleIdentity liveRules, PreferenceSnapshot preferences, string call)
    {
        World = world;
        GameplayRandom = gameplayRandom;
        PresentationRandom = presentationRandom;
        Gameplay = gameplay;
        Owner = owner;
        Files = files;
        Input = input;
        RoundCommand = roundCommand;
        InitialRules = initialRules;
        LiveRules = liveRules;
        Preferences = preferences;
        Call = call;
    }
}

public sealed record NativeSinglePlayerOwnerRestoration(SinglePlayerGame Game, OwnedList<IPlayerClient> Players);

public sealed partial class SinglePlayerGame
{
    public bool CanCaptureNativeOwner => CanCaptureNativeOwnerWithPlayers(OwnedList<ClientIdentity>.Empty);
    public bool CanCaptureNativeOwnerWithPlayers(OwnedList<ClientIdentity> players)
    {
        ArgumentNullException.ThrowIfNull(players);
        CheckAlive();
        return nativeScenario is null && continuationCall is not null && Ready && runtime.SinglePlayerRecorder is null
            && !runtime.ScenarioAuthorityUsed && runtime.World.ScenarioVariables.Schema is null
            && runtime.World.Globals.Multiplayer == GameMode.SinglePlayer
            && runtime.World.Multiplayer.LocalHuman == Player.Identity.Observer.Value
            && runtime.World.Globals.HumanPlayers.Except(CivilizationSet.Only(Player.Identity.Observer.Value)).Count == 0
            && runtime.CanCaptureSinglePlayerOwner(Player, players);
    }

    public NativeSinglePlayerOwnerState CaptureNativeOwner(ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
        => CaptureNativeOwner(OwnedList<ClientIdentity>.Empty, replayLimit);

    /// <summary>Capture all explicitly listed automation leases without pumping commands or
    /// draining deliveries. The host must separately retain each task's logical state.</summary>
    public NativeSinglePlayerOwnerState CaptureNativeOwner(OwnedList<ClientIdentity> players,
        ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
    {
        if (!CanCaptureNativeOwnerWithPlayers(players))
        { throw new InvalidOperationException("Native single-player capture requires an ordinary owner at a supported boundary"); }
        var owner = runtime.CaptureSinglePlayerOwner(Player, players, exactFrontendCursor: true);
        var round = runtime.CapturePendingRound();
        return new(new(NativeWorldCodec.Encode(runtime.World, runtime.Process)),
            new(RandomCheckpointCodec.Encode(runtime.GameplayRandom.Capture(), replayLimit)),
            new(RandomCheckpointCodec.Encode(runtime.PresentationRandom.Capture(), replayLimit)), bundle.Archive!, owner,
            ClassicFileSnapshot.Capture(files, runtime.World), round is null ? session.CaptureInput() : null, round,
            RuleIdentity, GameRuleIdentityContent.Create(bundle, runtime.Process.Rules.Definitions), Preferences, continuationCall!);
    }

    /// <summary>Stage exact world, RNG and owner state without classic loading, setup or a new
    /// turn. Approve archived rule sources and player authorities before calling this method.
    /// Restore host tasks against the returned leases before installing the candidate.</summary>
    public static NativeSinglePlayerOwnerRestoration RestoreNativeOwner(NativeSinglePlayerOwnerState saved,
        LoadedSinglePlayerServices services, IPlatformClock clock, OwnedList<ClientIdentity>? authorizedPlayers = null,
        RuleHookBindings? hooks = null, RuleCalculationBindings? calculations = null,
        ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(clock);
        NativeScenarioOwnerStateCodec.ValidateSinglePlayer(saved);
        if (!saved.PlayerAuthorizations.Equals(authorizedPlayers ?? OwnedList<ClientIdentity>.Empty))
        { throw new InvalidDataException("Saved player task authority was not approved"); }
        var bundle = saved.Gameplay.Load();
        var world = NativeWorldCodec.Decode(saved.World.ToArray(), hooks, calculations,
            hooks is null && calculations is null ? rules => new(
                RuleHookContent.Bind(bundle.Hooks, rules, services.RuleHooks),
                RuleCalculationContent.Bind(bundle.Calculations, rules, services.RuleHooks as IRuleCalculationCompiler)) : null);
        int human = world.World.Multiplayer.LocalHuman;
        if (world.World.Globals.Multiplayer != GameMode.SinglePlayer || human is < 0 or >= EntityLimits.Civilizations
            || human != saved.Owner.Frontend.Observer.Value
            || world.World.Globals.HumanPlayers.Except(CivilizationSet.Only(human)).Count != 0
            || world.World.ScenarioVariables.Schema is not null)
        { throw new InvalidDataException("Saved world does not match its ordinary single-player owner"); }
        if (saved.Owner.ArrivalMove is { } arrivalMove)
        {
            var finish = arrivalMove.Move.Movement.Finish;
            var target = ((CommandValue.Unit)CommandDescriptor.Value(arrivalMove.Request.Arguments, "unit")).Value;
            if (!world.World.UnitMovementActive || !world.World.PlayerPhaseActive
                || !world.World.Entities.Units.Live(target.Slot)
                || world.World.Entities.Units.At(target.Slot).Token != target.Token
                || world.World.Entities.Units.At(target.Slot).Owner.Value != human
                || world.World.Entities.Units.At(target.Slot).Position != finish.Step.To
                || !world.World.Map.Geometry.InBounds(finish.Step.To))
            { throw new InvalidDataException("Saved movement arrival does not match its committed world"); }
            if (finish.Hut is { } hut && (!world.World.Civilizations[human].Advances.Contains(hut.Grant!.Advance)
                || world.World.Map.Hut(finish.Step.To)))
            { throw new InvalidDataException("Saved hut grant does not match its committed world"); }
            if (finish.Capture?.Production?.Window is { } window && (!world.World.Entities.Cities.Live(window.City.Slot)
                || world.World.Entities.Cities.At(window.City.Slot).Token != window.City.Token
                || world.World.Entities.Cities.At(window.City.Slot).Owner.Value != human
                || world.World.Entities.Cities.At(window.City.Slot).Position != finish.Step.To))
            { throw new InvalidDataException("Saved captured city does not match its committed world"); }
        }
        if (GameRuleIdentityContent.Create(bundle, world.Process.Rules.Definitions) != saved.LiveRules)
        { throw new InvalidDataException("Restored single-player rules do not match their saved identity"); }
        var randomState = RandomCheckpointCodec.Decode(saved.GameplayRandom.ToArray(), replayLimit);
        var presentationState = RandomCheckpointCodec.Decode(saved.PresentationRandom.ToArray(), replayLimit);
        var random = new GameplayRandom(0, randomState.Context);
        random.Restore(randomState, replayLimit);
        var presentation = new PresentationRandom(0, presentationState.Context);
        presentation.Restore(presentationState, replayLimit);
        var runtime = SessionRuntime.StageSinglePlayerOwner(world, saved.Owner);
        SinglePlayerGame? candidate = null;
        try
        {
            PreferenceFiles.ReplaceImported(runtime.Process, saved.Preferences.ImportedOrdinary);
            var files = saved.Files.Restore(runtime.World);
            var configured = services with { Bundle = bundle, Values = bundle.Values };
            var content = configured.LoadGameplay(runtime, files) with { Values = configured.Values, Starts = files.Starts };
            bool turnLoopActive = runtime.World.TurnLoopActive;
            candidate = ComposeLoaded(runtime, files, random, presentation, content, configured, saved.InitialRules, saved.Call);
            runtime.World.TurnLoopActive = turnLoopActive;
            if (saved.Input is { } input)
            { candidate.session.RestoreInput(input); }
            var players = runtime.RestoreSinglePlayerOwner(saved.Owner, candidate.Player, clock, saved.RoundCommand, exactFrontendCursor: true);
            candidate.ownerWorkStarted = true;
            return new(candidate, players);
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
}
