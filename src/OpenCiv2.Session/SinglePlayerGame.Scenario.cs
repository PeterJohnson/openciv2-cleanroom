using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed record ScenarioLoadReply(int Choice, string? Text = null);
public sealed record ScenarioSinglePlayerServices(LoadedSinglePlayerServices Loading,
    Func<string?> ChooseFile, Func<Interaction, ScenarioLoadReply> LoadDecision,
    ScenarioPlayerSetupServices Setup);

public sealed partial class SinglePlayerGame
{
    /// <summary>S01 single-player classic scenario entry. Runs complete F06 loading and
    /// its real private decisions before briefing/player setup, on a serialized candidate lane.
    /// Reloads retain the RNG streams and preferences. Successful setup rebuilds the gameplay
    /// graph and issues a fresh client for the selected human; no round has run yet.
    /// Null status means file selection was cancelled. A non-success status is an F06 failure.
    /// Native package continuation and custom scenario rule bundles are separate profiles.</summary>
    public static (CoreLoadStatus? Status, SinglePlayerGame? Game) StartScenario(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, ScenarioSinglePlayerServices services,
        CancellationToken cancellation = default, string call = "scenario-single-player")
        => StartScenarioCore(identity, seeds, preferences, services, cancellation, call, null);

    private static (CoreLoadStatus? Status, SinglePlayerGame? Game) StartScenarioCore(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, ScenarioSinglePlayerServices services, CancellationToken cancellation,
        string call, NativeScenarioProfile? native)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Loading);
        ArgumentNullException.ThrowIfNull(services.ChooseFile);
        ArgumentNullException.ThrowIfNull(services.LoadDecision);
        ArgumentNullException.ThrowIfNull(services.Setup);
        services.Setup.Validate();
        ArgumentException.ThrowIfNullOrEmpty(call);
        var loading = services.Loading;
        ArgumentException.ThrowIfNullOrEmpty(loading.HomeDirectory);
        SinglePlayerRules.Validate(loading.Bundle, loading.Values, native is not null);
        if (loading.Bundle.CustomMode && native is null)
        { throw new NotSupportedException("Scenario rule bundles require the scenario continuation profile"); }
        var process = new ProcessContext
        { OrdinaryPreferences = preferences.Ordinary, MultiplayerPreferences = preferences.Multiplayer };
        PreferenceFiles.ReplaceImported(process, preferences.ImportedOrdinary);
        var runtime = new SessionRuntime(process, identity);
        var files = new ClassicFileState();
        files.Text.Home = files.Text.Working = files.Text.Search = loading.HomeDirectory;
        var random = new GameplayRandom(seeds.Gameplay, call);
        var presentationRandom = new PresentationRandom(seeds.PresentationContent, call);
        SinglePlayerGame? candidate = null;
        try
        {
            for (ulong attempt = 0; ; attempt = checked(attempt + 1))
            {
                cancellation.ThrowIfCancellationRequested();
                string? path = services.ChooseFile();
                if (path is null)
                { runtime.Dispose(); return (null, null); }
                string scope = FormattableString.Invariant($"{call}/attempt/{attempt}");
                runtime.BeginClientSession(random, presentationRandom);
                var input = loading.Input(runtime, files);
                if (input.NativeEvents is not null)
                { throw new NotSupportedException("Native scenario event sources require packaged source/media continuation"); }
                NativeScenarioBinding? binding = native is null ? null : new(native, new(native.Pack, native.PlayWave, native.PlayMusic));
                if (binding is not null)
                {
                    var world = native!.Pack.Scenarios.Single(s => s.Id == native.Id).World!;
                    input = input with
                    {
                        NativeEvents = binding.Events,
                        Input = input.Input with { Storage = new RuleContinuationInput(path, world.Bytes.ToArray()) }
                    };
                }
                var core = input.Input;
                input = input with { Input = core with { LoadContent = () => SinglePlayerRules.Bind(loading.Bundle, core.LoadContent(), loading.RuleHooks) } };
                input.Validate(selected: true, showTitle: true, retained: true);
                if (native is null)
                { path = ClassicLoadDialog.SelectPath(runtime, path, input, scope + "/selection"); }
                var status = ClassicGameFiles.Load(runtime, files, path, input.Input, scope + "/read");
                if (status != CoreLoadStatus.Success)
                { runtime.Dispose(); return (status, null); }
                int loadedHuman = runtime.World.Multiplayer.LocalHuman;
                if (runtime.World.Globals.Multiplayer != GameMode.SinglePlayer || loadedHuman is < 0 or >= EntityLimits.Civilizations)
                { throw new NotSupportedException("Scenario entry requires a local single-player world with an established load observer"); }
                var ruleIdentity = GameRuleIdentityContent.Create(loading.Bundle, process.Rules.Definitions);
                runtime.EndClientSession();
                var content = loading.LoadGameplay(runtime, files) with { Values = loading.Values, Starts = files.Starts };
                candidate = ComposeLoaded(runtime, files, random, presentationRandom, content, loading, ruleIdentity,
                    scope, path, input, showTitle: true, native: binding);
                CompleteScenarioLoad(candidate, services.LoadDecision, cancellation);
                // End the temporary load observer before S01 can select another civilization.
                candidate.session.Dispose();
                runtime.EndClientSession();
                runtime.ClearCommandDefinitions();
                candidate.disposed = true;
                candidate = null;
                cancellation.ThrowIfCancellationRequested();
                if (!ScenarioPlayerSetup.Select(runtime, path, files.Text.Extension, loading.Values.Calendar, services.Setup))
                { continue; }
                cancellation.ThrowIfCancellationRequested();
                candidate = ComposeLoaded(runtime, files, random, presentationRandom, content, loading, ruleIdentity, scope + "/selected", native: binding);
                return (CoreLoadStatus.Success, candidate);
            }
        }
        catch
        {
            if (candidate is not null)
            {
                candidate.Dispose();
            }
            else
            {
                runtime.Dispose();
            }

            throw;
        }
    }

    private static void CompleteScenarioLoad(SinglePlayerGame candidate,
        Func<Interaction, ScenarioLoadReply> decide, CancellationToken cancellation)
    {
        var player = candidate.Player;
        var update = player.Submit(new(SinglePlayerSession.Advance, new([])));
        while (!update.Status.Terminal())
        {
            cancellation.ThrowIfCancellationRequested();
            if (update.Interaction is { } interaction)
            {
                var response = decide(interaction);
                cancellation.ThrowIfCancellationRequested();
                var receipt = response.Text is { } text ? player.Reply(interaction.Id, response.Choice, text)
                    : player.Reply(interaction.Id, response.Choice);
                if (!receipt.Accepted)
                { throw new InvalidOperationException("Scenario load decision rejected: " + receipt.Code); }
            }
            if (!candidate.AdvanceOne())
            { throw new InvalidOperationException("Scenario load has no ready continuation"); }
            update = player.Result(update.Correlation.Command)
                ?? throw new InvalidOperationException("Scenario load command disappeared");
        }
        if (update.Status != CommandStatus.Completed || !candidate.Ready)
        { throw new InvalidOperationException("Scenario loading did not complete: " + update.Code); }
        player.Updates();
        candidate.RetireCommand(update.Correlation.Command);
    }
}
