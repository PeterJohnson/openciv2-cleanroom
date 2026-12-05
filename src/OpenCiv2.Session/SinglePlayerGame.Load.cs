using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Selected-file content and native presentation ports for F06 local play.
/// Actual scenario and deletion children are owned by the session; this does not
/// implement S01's separate new-scenario setup/briefing workflow.</summary>
public sealed record LoadedSinglePlayerServices(string HomeDirectory,
    Func<SessionRuntime, ClassicFileState, LoadDialogServices> Input,
    GameplayValues Values, Func<SessionRuntime, ClassicFileState, SinglePlayerGameplayContent> LoadGameplay,
    MovementDispatchInputs Movement, IBarbarianRansomText Ransom,
    Func<SessionRuntime, Func<OperationContext>, Func<int, ParticipantId>, Func<SinglePlayerGameplay>, SinglePlayerSessionPresentation> Present,
    IPreferenceWriter Preferences, HallOfFame Hall, LocalAutosaveTarget Autosave)
{
    public GameplayBundle Bundle { get; init; } = GameplayContent.Builtin;
    public IRuleHookCompiler? RuleHooks { get; init; }
}

public sealed partial class SinglePlayerGame
{
    /// <summary>Read a classic save into a separate candidate and compose its full
    /// gameplay graph. The first turn.advance completes F06 events and unit cleanup
    /// through normal private interactions. Ready then permits installation and F04
    /// resumption. Until then the host must retain its previous game and may dispose
    /// the candidate to cancel. Classic files carry no RNG continuation metadata;
    /// the caller explicitly supplies a fresh reproducible F01 stream.</summary>
    public static (CoreLoadStatus Status, SinglePlayerGame? Game) LoadClassic(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, string path, LoadedSinglePlayerServices services, string call = "loaded-single-player")
        => Load(identity, seeds, preferences, path, services, call, null);

    /// <summary>Load an explicitly selected classic-world rule capsule. Its sources select the
    /// gameplay bundle, while the host supplies matching classic rules/text and fresh RNG seeds.</summary>
    public static (CoreLoadStatus Status, SinglePlayerGame? Game) LoadContinuation(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, string path, ReadOnlySpan<byte> capsule, LoadedSinglePlayerServices services,
        string call = "loaded-rule-continuation")
    {
        ArgumentNullException.ThrowIfNull(services);
        var selected = RuleContinuationCodec.Decode(capsule);
        var input = new RuleContinuationInput(path, selected.ClassicSave.ToArray());
        var original = services.Input;
        var configured = services with
        {
            Bundle = selected.Bundle,
            Values = selected.Bundle.Values,
            Input = (runtime, files) =>
            {
                var load = original(runtime, files);
                return load with { Input = load.Input with { Storage = input } };
            }
        };
        return Load(identity, seeds, preferences, path, configured, call, selected.LiveIdentity ?? selected.Identity, definitions: selected.Definitions, initialIdentity: selected.Identity, unitFlags: selected.UnitFlags, tribes: selected.Tribes);
    }

    private static (CoreLoadStatus Status, SinglePlayerGame? Game) Load(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, string path, LoadedSinglePlayerServices services, string call, GameRuleIdentity? requiredIdentity,
        NativeScenarioProfile? native = null, NativeEventSnapshot? savedEvents = null, OpenCiv2.Core.Rules.RuleDefinitions? definitions = null, GameRuleIdentity? initialIdentity = null, OwnedList<uint>? unitFlags = null, OwnedList<TribeRuleParameters>? tribes = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        SinglePlayerRules.Validate(services.Bundle, services.Values, native is not null);
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentException.ThrowIfNullOrEmpty(call);
        ArgumentException.ThrowIfNullOrEmpty(services.HomeDirectory);
        var process = new ProcessContext
        { OrdinaryPreferences = preferences.Ordinary, MultiplayerPreferences = preferences.Multiplayer };
        PreferenceFiles.ReplaceImported(process, preferences.ImportedOrdinary);
        var runtime = new SessionRuntime(process, identity);
        try
        {
            var files = new ClassicFileState();
            files.Text.Home = files.Text.Working = files.Text.Search = services.HomeDirectory;
            var random = new GameplayRandom(seeds.Gameplay, call);
            var presentationRandom = new PresentationRandom(seeds.PresentationContent, call);
            runtime.BeginClientSession(random, presentationRandom);
            var input = services.Input(runtime, files);
            if (input.NativeEvents is not null)
            { throw new NotSupportedException("Native scenario event sources require packaged source/media continuation"); }
            var selectedInput = input.Input;
            input = input with { Input = selectedInput with { InstalledDefinitions = definitions, InstalledUnitFlags = unitFlags, InstalledTribes = tribes, LoadContent = () => SinglePlayerRules.Bind(services.Bundle, selectedInput.LoadContent(), services.RuleHooks, definitions) } };
            input.Validate(selected: true, showTitle: false, retained: true);
            if (requiredIdentity is null)
            {
                path = ClassicLoadDialog.SelectPath(runtime, path, input, call + "/selection");
            }
            else if (path.Contains('\0') || !path.Contains('\\'))
            {
                throw new ArgumentException("Continuation requires a qualified path without NUL", nameof(path));
            }

            var status = ClassicGameFiles.Load(runtime, files, path, input.Input, call + "/read");
            if (status != CoreLoadStatus.Success)
            { runtime.Dispose(); return (status, null); }
            var ruleIdentity = GameRuleIdentityContent.Create(services.Bundle, runtime.Process.Rules.Definitions);
            if (requiredIdentity is not null && requiredIdentity != ruleIdentity)
            {
                throw new InvalidDataException("Continuation selected rules do not match the installed rules");
            }

            NativeScenarioBinding? binding = null;
            if (native is not null)
            {
                binding = new(native, new(native.Pack, native.PlayWave, native.PlayMusic));
                binding.Events.Restore(runtime.World, runtime.Process.Rules.Definitions.Snapshot(),
                    new(Enumerable.Range(0, EntityLimits.Civilizations).Select(c => CivilizationText.Plural(runtime.World, runtime.Process.Rules, c))),
                    savedEvents ?? throw new InvalidDataException("Native scenario continuation is missing event state"));
            }

            int human = runtime.World.Multiplayer.LocalHuman;
            if (runtime.World.Globals.Multiplayer != GameMode.SinglePlayer || human is < 0 or >= EntityLimits.Civilizations
                || runtime.World.Globals.HumanPlayers.Except(CivilizationSet.Only(human)).Count != 0)
            { throw new NotSupportedException("This desktop host requires a single-player save with one local human seat"); }
            runtime.EndClientSession();
            var content = services.LoadGameplay(runtime, files) with { Values = services.Values, Starts = files.Starts };
            return (status, ComposeLoaded(runtime, files, random, presentationRandom, content, services,
                initialIdentity ?? ruleIdentity, call, path, input, native: binding));
        }
        catch
        {
            runtime.Dispose();
            throw;
        }
    }

    private static SinglePlayerGame ComposeLoaded(SessionRuntime runtime, ClassicFileState files,
        GameplayRandom random, PresentationRandom presentationRandom, SinglePlayerGameplayContent content,
        LoadedSinglePlayerServices services, GameRuleIdentity ruleIdentity, string call,
        string? path = null, LoadDialogServices? completion = null, bool showTitle = false, NativeScenarioBinding? native = null)
    {
        SinglePlayerSession? session = null;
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
            var autosave = native is null ? SinglePlayerRules.Autosave(services.Bundle, ruleIdentity, services.Autosave, runtime)
                : native.Autosave(services.Autosave, ruleIdentity, runtime);
            if (native is not null)
            {
                content = content with
                {
                    Media = native.Events.WithClassicFallback(content.Media),
                    PrepareScenarioText = static lines => lines,
                    Council = () => NativeCouncilContent.Load(native.Profile.Pack),
                    ProductionAdvice = () => new NativeProductionAdviceText(native.Profile.Pack)
                };
            }
            int human = runtime.World.Multiplayer.LocalHuman;
            ParticipantId? participant = null;
            ParticipantId Recipient(int civilization) => participant is { } seat && civilization == runtime.Participant(seat).Civilization.Value
                ? seat : throw new InvalidOperationException("No human participant owns this recipient");
            SinglePlayerSessionPresentation? presentation = null;
            runtime.World.TurnLoopActive = true;
            session = new(runtime, random, presentationRandom, content, services.Movement, services.Ransom,
                current =>
                {
                    presentation = services.Present(runtime, current, Recipient,
                        () => session?.Gameplay ?? throw new InvalidOperationException("Gameplay is available only after session construction"));
                    return presentation with
                    {
                        Civilization = presentation.Civilization with
                        { Autosave = (context, civilization) => ClassicAutosave.Run(context, files, autosave, civilization) }
                    };
                }, Recipient, services.Preferences, new(), services.Hall,
                runtime.Process.OrdinaryPreferences.AcceleratedStart, call + "/play", completion is null ? null : gameplay =>
                {
                    var life = gameplay.Lifecycle;
                    return new ClassicLoadCompletionOperation(ClassicLoadDialog.BeginInstalled(runtime, files, new(),
                        path!, showTitle, completion, new(1_000_000, 64), call + "/finish", () => new(life.Triggers,
                            new(runtime.World, gameplay.Stacks, life.Elimination, life.Incidents))), Recipient, presentation!.Intelligence);
                });
            participant = runtime.AddParticipant(new((byte)human));
            var player = runtime.Bind(participant.Value, ControllerKind.Frontend);
            return new(runtime, session, files, participant.Value, player, services.Bundle, ruleIdentity, native, call);
        }
        catch
        {
            session?.Dispose();
            throw;
        }
    }
}
