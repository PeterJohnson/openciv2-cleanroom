using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public sealed record ScenarioHotseatServices(LoadedHotseatServices Loading, Func<string?> ChooseFile,
    Func<HotseatPrivateAccess, SetupPasswordResponse> LoadAccess,
    Func<Interaction, ScenarioLoadReply> LoadDecision, ScenarioLocalPreparationServices Preparation,
    ScenarioLocalHumanServices Humans, Func<OwnedList<SetupPlayerCountOption>, short, int> ChoosePlayerCount,
    Action ClearWonderSuppression, Func<bool> WonderSuppressed, int MaximumPlayers = 7);

public sealed partial class HotseatGame
{
    /// <summary>S01/N04 classic scenario entry on the host candidate lane. Completes
    /// F06 with authenticated private decisions before preparation/count/human selection.
    /// Retries retain preferences and RNG streams; successful selection gets fresh sessions
    /// and seats. Null status means cancellation; failure status is an F06 read failure.
    /// Selected rules are archived by rule-bound autosaves and native owner saves;
    /// native scenario packages and their session authority remain a separate profile.</summary>
    public static (CoreLoadStatus? Status, HotseatGame? Game) StartScenario(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, ScenarioHotseatServices services,
        CancellationToken cancellation = default, string call = "scenario-hotseat")
        => StartScenarioCore(identity, seeds, preferences, services, cancellation, call, null);

    private static (CoreLoadStatus? Status, HotseatGame? Game) StartScenarioCore(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, ScenarioHotseatServices services, CancellationToken cancellation, string call,
        NativeScenarioProfile? native)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Loading);
        ArgumentNullException.ThrowIfNull(services.Loading.Common);
        ArgumentNullException.ThrowIfNull(services.Loading.Handoff);
        ArgumentNullException.ThrowIfNull(services.Loading.Handoff.Conceal);
        ArgumentNullException.ThrowIfNull(services.Loading.Handoff.Apply);
        ArgumentNullException.ThrowIfNull(services.Loading.Handoff.StartHumanTimer);
        ArgumentNullException.ThrowIfNull(services.Loading.Handoff.StopHumanTimer);
        ArgumentNullException.ThrowIfNull(services.Loading.Handoff.ResetTurnPrompt);
        ArgumentNullException.ThrowIfNull(services.Loading.Handoff.ResumeHumanTimer);
        ArgumentNullException.ThrowIfNull(services.ChooseFile);
        ArgumentNullException.ThrowIfNull(services.LoadAccess);
        ArgumentNullException.ThrowIfNull(services.LoadDecision);
        ArgumentNullException.ThrowIfNull(services.Preparation);
        ArgumentNullException.ThrowIfNull(services.Humans);
        ArgumentNullException.ThrowIfNull(services.ChoosePlayerCount);
        ArgumentNullException.ThrowIfNull(services.ClearWonderSuppression);
        ArgumentNullException.ThrowIfNull(services.WonderSuppressed);
        ArgumentException.ThrowIfNullOrEmpty(call);
        var common = services.Loading.Common;
        ArgumentException.ThrowIfNullOrEmpty(common.HomeDirectory);
        SinglePlayerRules.Validate(common.Bundle, common.Values, native is not null);
        var process = new ProcessContext { OrdinaryPreferences = preferences.Ordinary, MultiplayerPreferences = preferences.Multiplayer };
        PreferenceFiles.ReplaceImported(process, preferences.ImportedOrdinary);
        var runtime = new SessionRuntime(process, identity);
        var files = new ClassicFileState();
        files.Text.Home = files.Text.Working = files.Text.Search = common.HomeDirectory;
        var random = new GameplayRandom(seeds.Gameplay, call);
        var presentationRandom = new PresentationRandom(seeds.PresentationContent, call);
        HotseatGame? candidate = null;
        bool installed = false, restart = true;
        try
        {
            for (ulong attempt = 0; ; attempt = checked(attempt + 1))
            {
                cancellation.ThrowIfCancellationRequested();
                if (restart)
                { services.ClearWonderSuppression(); restart = false; }
                string? path = services.ChooseFile();
                if (path is null)
                { files.ScenarioDirectory = files.Text.Home; return (null, null); }
                string scope = FormattableString.Invariant($"{call}/attempt/{attempt}");
                runtime.World.Globals.Multiplayer = GameMode.Hotseat;
                runtime.BeginClientSession(random, presentationRandom);
                var input = common.Input(runtime, files);
                if (input.NativeEvents is not null)
                { throw new NotSupportedException("Native hotseat scenarios require packaged source/media continuation"); }
                NativeScenarioBinding? binding = native is null ? null : new(native, new(native.Pack, native.PlayWave, native.PlayMusic), InitialCityContent: true);
                if (binding is not null)
                {
                    var world = native!.Pack.Scenarios.Single(s => s.Id == native.Id).World!;
                    input = input with
                    {
                        NativeEvents = binding.Events,
                        Input = input.Input with { Storage = new RuleContinuationInput(path, world.Bytes.ToArray()) }
                    };
                }
                var original = input.Input;
                input = input with { Input = original with { LoadContent = () => SinglePlayerRules.Bind(common.Bundle, binding is null ? original.LoadContent() : binding.LoadContent(original.LoadContent), common.RuleHooks) } };
                input.Validate(selected: true, showTitle: true, retained: true);
                if (native is null)
                { path = ClassicLoadDialog.SelectPath(runtime, path, input, scope + "/selection"); }
                var status = ClassicGameFiles.Load(runtime, files, path, input.Input, scope + "/read");
                if (status != CoreLoadStatus.Success)
                { files.ScenarioDirectory = files.Text.Home; return (status, null); }
                runtime.EndClientSession();
                var content = common.LoadGameplay(runtime, files) with { Values = common.Values, Starts = files.Starts };
                // This temporary graph has no visible game view or turn timer. Its
                // host-owned load operation can address any civilization, including
                // a scenario's initial barbarian/nonhuman observer, without changing
                // the imported human set or granting gameplay admission.
                var temporary = services.Loading with
                { Handoff = new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { }) };
                candidate = ComposeClassicLoad(runtime, files, random, presentationRandom, content,
                    temporary, input, path, scope, showTitle: true, initializeOnly: true, native: binding);
                if (!CompleteScenarioLoad(candidate, services, cancellation))
                { files.ScenarioDirectory = files.Text.Home; return (null, null); }
                candidate.session.Dispose();
                runtime.EndClientSession();
                runtime.ClearCommandDefinitions();
                candidate.disposed = true;
                candidate = null;
                cancellation.ThrowIfCancellationRequested();
                if (!ScenarioLocalSetup.Prepare(runtime, path, files.Text.Extension, common.Values.Calendar,
                    GameMode.Hotseat, services.Preparation))
                { continue; }
                if (services.WonderSuppressed())
                { runtime.World.Globals.GameOptions.WonderMovies = false; }
                runtime.World.Globals.Multiplayer = GameMode.Hotseat;
                int count = HotseatRosterSetup.ChoosePlayerCount(runtime, services.MaximumPlayers, services.ChoosePlayerCount);
                cancellation.ThrowIfCancellationRequested();
                if (count != 0 && count is < 2 or > EntityLimits.PlayerCivilizations)
                { throw new InvalidOperationException("Selected player count exceeds the supported civilization slots"); }
                if (count == 0 || !ScenarioLocalSetup.SelectHumans(runtime, count, services.Humans))
                { files.ScenarioDirectory = files.Text.Home; restart = true; continue; }
                cancellation.ThrowIfCancellationRequested();
                var humans = runtime.World.Globals.HumanPlayers;
                if (humans.Contains(0) || humans.Count == 0)
                { throw new InvalidOperationException("Scenario hotseat play requires ordinary human participants"); }
                _ = common.Preferences.Write(PreferenceFiles.Capture(process));
                candidate = Compose(runtime, files, random, presentationRandom, content,
                    new(common.Movement, common.Ransom, common.Present, services.Loading.Handoff,
                        common.Preferences, common.Hall, common.Autosave, common.Bundle),
                    OwnedList<StartingNotice>.Empty, scope + "/selected", native: binding);
                installed = true;
                return (CoreLoadStatus.Success, candidate);
            }
        }
        finally
        {
            if (!installed)
            {
                if (candidate is not null)
                { candidate.Dispose(); }
                else
                { runtime.Dispose(); }
            }
        }
    }

    private static bool CompleteScenarioLoad(HotseatGame candidate, ScenarioHotseatServices services, CancellationToken cancellation)
    {
        while (!candidate.Ready)
        {
            cancellation.ThrowIfCancellationRequested();
            if (candidate.Stopped)
            { throw new InvalidOperationException("Scenario loading did not complete: " + candidate.Failure); }
            if (candidate.PendingAccess is { } access)
            {
                var answer = services.LoadAccess(access);
                cancellation.ThrowIfCancellationRequested();
                if (!answer.Accepted)
                { return false; }
                _ = candidate.AnswerAccess(access, true, answer.Password);
                continue;
            }
            if (candidate.Decision?.Interaction is { } decision)
            {
                var answer = services.LoadDecision(decision);
                cancellation.ThrowIfCancellationRequested();
                var reply = answer.Text is { } text ? candidate.Player!.Reply(decision.Id, answer.Choice, text)
                    : candidate.Player!.Reply(decision.Id, answer.Choice);
                if (!reply.Accepted)
                { throw new InvalidOperationException("Scenario load decision rejected: " + reply.Code); }
            }
            if (!candidate.AdvanceOne())
            { throw new InvalidOperationException("Scenario load has no ready continuation"); }
        }
        return true;
    }
}
