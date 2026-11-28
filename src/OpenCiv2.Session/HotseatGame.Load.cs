using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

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
        SinglePlayerRules.Validate(common.Bundle, common.Values);
        if (common.Bundle.CustomMode)
        { throw new NotSupportedException("Custom hotseat rules require native continuation metadata"); }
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
            var original = input.Input;
            input = input with { Input = original with { LoadContent = () => SinglePlayerRules.Bind(common.Bundle, original.LoadContent(), common.RuleHooks) } };
            input.Validate(selected: true, showTitle: false, retained: true);
            path = ClassicLoadDialog.SelectPath(runtime, path, input, call + "/selection");
            var status = ClassicGameFiles.Load(runtime, files, path, input.Input, call + "/read");
            if (status != CoreLoadStatus.Success)
            { runtime.Dispose(); return (status, null); }
            var humans = runtime.World.Globals.HumanPlayers;
            if (runtime.World.Globals.Multiplayer != GameMode.Hotseat || humans.Contains(0) || humans.Count == 0)
            { throw new NotSupportedException("Loaded hotseat play requires ordinary human participants"); }
            runtime.EndClientSession();
            var content = common.LoadGameplay(runtime, files) with { Values = common.Values, Starts = files.Starts };
            var game = ComposeClassicLoad(runtime, files, random, presentationRandom, content, services, input, path, call);
            return (status, game);
        }
        catch { runtime.Dispose(); throw; }
    }

    private static HotseatGame ComposeClassicLoad(SessionRuntime runtime, ClassicFileState files,
        GameplayRandom random, PresentationRandom presentationRandom, SinglePlayerGameplayContent content,
        LoadedHotseatServices services, LoadDialogServices input, string path, string call,
        bool showTitle = false, bool initializeOnly = false)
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
            }, initializeOnly);
    }

}
