using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>F06 local content/presentation ports plus required N04 concealment and timer bindings.</summary>
public sealed record LoadedHotseatServices(LoadedSinglePlayerServices Common, HotseatGameEffects Handoff);

public sealed partial class HotseatGame
{
    /// <summary>Read an isolated classic candidate. AdvanceOne completes F06 events and
    /// unit cleanup through private authenticated decisions before Ready permits installation.
    /// The caller supplies fresh F01 streams; a classic HOT file is not a native checkpoint.</summary>
    public static (CoreLoadStatus Status, HotseatGame? Game) LoadClassic(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, string path, LoadedHotseatServices services, string call = "loaded-hotseat")
        => Load(identity, seeds, preferences, path, services, call, null);

    /// <summary>Restore a rule-bound HOT capsule using explicit fresh RNG seeds.
    /// The archive supplies behavior sources; classic content is still supplied by the host.</summary>
    public static (CoreLoadStatus Status, HotseatGame? Game) LoadContinuation(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, string path, ReadOnlySpan<byte> capsule, LoadedHotseatServices services,
        string call = "loaded-hotseat-rules")
    {
        ArgumentNullException.ThrowIfNull(services);
        var selected = RuleContinuationCodec.Decode(capsule);
        var storage = new RuleContinuationInput(path, selected.ClassicSave.ToArray());
        var common = services.Common;
        return Load(identity, seeds, preferences, path, services with
        {
            Common = common with
            {
                Bundle = selected.Bundle,
                Values = selected.Bundle.Values,
                Input = (runtime, files) =>
                {
                    var input = common.Input(runtime, files);
                    return input with { Input = input.Input with { Storage = storage } };
                }
            }
        }, call, selected.LiveIdentity ?? selected.Identity, definitions: selected.Definitions, initialIdentity: selected.Identity, unitFlags: selected.UnitFlags, tribes: selected.Tribes);
    }

    private static (CoreLoadStatus Status, HotseatGame? Game) Load(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, string path, LoadedHotseatServices services, string call, GameRuleIdentity? requiredIdentity, NativeScenarioProfile? native = null, NativeEventSnapshot? savedEvents = null, OpenCiv2.Core.Rules.RuleDefinitions? definitions = null, GameRuleIdentity? initialIdentity = null, OwnedList<uint>? unitFlags = null, OwnedList<TribeRuleParameters>? tribes = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Common);
        ArgumentNullException.ThrowIfNull(services.Handoff);
        ArgumentNullException.ThrowIfNull(services.Handoff.Conceal);
        ArgumentNullException.ThrowIfNull(services.Handoff.Apply);
        ArgumentNullException.ThrowIfNull(services.Handoff.StartHumanTimer);
        ArgumentNullException.ThrowIfNull(services.Handoff.StopHumanTimer);
        ArgumentNullException.ThrowIfNull(services.Handoff.ResetTurnPrompt);
        ArgumentNullException.ThrowIfNull(services.Handoff.ResumeHumanTimer);
        var common = services.Common;
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentException.ThrowIfNullOrEmpty(call);
        ArgumentException.ThrowIfNullOrEmpty(common.HomeDirectory);
        SinglePlayerRules.Validate(common.Bundle, common.Values, native is not null);
        var process = new ProcessContext { OrdinaryPreferences = preferences.Ordinary, MultiplayerPreferences = preferences.Multiplayer };
        PreferenceFiles.ReplaceImported(process, preferences.ImportedOrdinary);
        var runtime = new SessionRuntime(process, identity);
        try
        {
            runtime.World.Globals.Multiplayer = GameMode.Hotseat;
            var files = new ClassicFileState();
            files.Text.Home = files.Text.Working = files.Text.Search = common.HomeDirectory;
            var random = new GameplayRandom(seeds.Gameplay, call);
            var presentationRandom = new PresentationRandom(seeds.PresentationContent, call);
            runtime.BeginClientSession(random, presentationRandom);
            var input = common.Input(runtime, files);
            if (input.NativeEvents is not null)
            { throw new NotSupportedException("Native hotseat events require packaged source/media continuation"); }
            NativeScenarioBinding? binding = native is null ? null : new(native, new(native.Pack, native.PlayWave, native.PlayMusic));
            var original = input.Input;
            input = input with { Input = original with { InstalledDefinitions = definitions, InstalledUnitFlags = unitFlags, InstalledTribes = tribes, LoadContent = () => SinglePlayerRules.Bind(common.Bundle, binding is null ? original.LoadContent() : binding.LoadContent(original.LoadContent), common.RuleHooks, definitions) } };
            input.Validate(selected: true, showTitle: false, retained: true);
            if (requiredIdentity is null)
            { path = ClassicLoadDialog.SelectPath(runtime, path, input, call + "/selection"); }
            else if (path.Contains('\0') || !path.Contains('\\'))
            { throw new ArgumentException("Continuation requires a qualified path without NUL", nameof(path)); }
            var status = ClassicGameFiles.Load(runtime, files, path, input.Input, call + "/read");
            if (status != CoreLoadStatus.Success)
            { runtime.Dispose(); return (status, null); }
            if (definitions is not null)
            { runtime.Process.Rules.DoubleMovementApplied = runtime.World.Multiplayer.Saved.DoubleMovement; }
            var humans = runtime.World.Globals.HumanPlayers;
            if (runtime.World.Globals.Multiplayer != GameMode.Hotseat || humans.Contains(0) || humans.Count == 0)
            { throw new NotSupportedException("Loaded hotseat play requires ordinary human participants"); }
            if (requiredIdentity is not null)
            {
                var rules = runtime.Process.Rules;
                var projected = DoubleMovement.Preview(runtime.World.Globals.Multiplayer, runtime.World.Multiplayer.Saved.DoubleMovement, rules);
                if (GameRuleIdentityContent.Create(common.Bundle, projected, rules.Definitions.Hooks, rules.Definitions.Calculations) != requiredIdentity)
                { throw new InvalidDataException("Continuation selected rules do not match the installed hotseat rules"); }
            }
            if (binding is not null)
            {
                binding.Events.Restore(runtime.World, runtime.Process.Rules.Definitions.Snapshot(),
                    new(Enumerable.Range(0, EntityLimits.Civilizations).Select(c => CivilizationText.Plural(runtime.World, runtime.Process.Rules, c))),
                    savedEvents ?? throw new InvalidDataException("Native continuation has no event state"));
            }
            runtime.EndClientSession();
            var content = common.LoadGameplay(runtime, files) with { Values = common.Values, Starts = files.Starts };
            var game = ComposeClassicLoad(runtime, files, random, presentationRandom, content, services, input, path, call, native: binding, initialRules: initialIdentity);
            return (status, game);
        }
        catch { runtime.Dispose(); throw; }
    }

    private static HotseatGame ComposeClassicLoad(SessionRuntime runtime, ClassicFileState files,
        GameplayRandom random, PresentationRandom presentationRandom, SinglePlayerGameplayContent content,
        LoadedHotseatServices services, LoadDialogServices input, string path, string call,
        bool showTitle = false, bool initializeOnly = false, NativeScenarioBinding? native = null, GameRuleIdentity? initialRules = null)
    {
        var common = services.Common;
        // The shared composition supplies the actual gameplay graph. Its presentation
        // captures intelligence below, without binding any player before authentication.
        Func<EmissaryIntelligence, InteractionSpec>? intelligence = null;
        Func<int, ParticipantId>? recipient = null;
        return Compose(runtime, files, random, presentationRandom, content,
            new(common.Movement, common.Ransom, (session, current, recipients, gameplay) =>
            {
                recipient = recipients;
                var presentation = common.Present(session, current, recipients, gameplay);
                intelligence = presentation.Intelligence;
                return presentation;
            }, services.Handoff, common.Preferences, common.Hall, common.Autosave, common.Bundle),
            OwnedList<StartingNotice>.Empty, call, gameplay =>
            {
                var life = gameplay.Lifecycle;
                return new ClassicLoadCompletionOperation(ClassicLoadDialog.BeginInstalled(runtime, files, new(),
                    path, showTitle, input, new(1_000_000, 64), call + "/finish", () => new(life.Triggers,
                        new(runtime.World, gameplay.Stacks, life.Elimination, life.Incidents))), recipient!, intelligence!);
            }, initializeOnly, native: native, initialRules: initialRules);
    }

}
