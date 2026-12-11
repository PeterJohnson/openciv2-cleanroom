using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Trusted host view state, captured without effects and restored only on the serialized
/// replay lane. This port is not available to player or automation controllers.</summary>
public sealed record SinglePlayerReplayViewHost(Func<SinglePlayerReplayView> Capture, Action<SinglePlayerReplayView> Restore);

/// <summary>Replays an already reconstructed generated/loaded game. The caller verifies and
/// supplies the complete initialization manifest, isolated external services and storage.
/// No script executes; deadlines use recorded decisions. The caller owns the game lifetime.</summary>
public static class SinglePlayerReplay
{
    /// <param name="unitSoundPublished">Updates isolated in-memory media at each successful
    /// recorded sound replacement. This callback must not write external files.</param>
    public static void Run(SinglePlayerReplayTape tape, SinglePlayerGame game, string initializationSha256,
        Func<string, IFileStorage> saveStorage, SinglePlayerReplayViewHost? viewHost = null, Action<UnitSoundPublication>? unitSoundPublished = null, Action<UnitAssetPublication>? unitAssetPublished = null, Action<AssetArchivePublication>? ruleAssetPublished = null)
        => RunCore(tape, game, initializationSha256, saveStorage, viewHost, null, unitSoundPublished, unitAssetPublished, ruleAssetPublished);

    internal static void RunCore(SinglePlayerReplayTape tape, SinglePlayerGame game, string initializationSha256,
        Func<string, IFileStorage> saveStorage, SinglePlayerReplayViewHost? viewHost, OwnedList<IScenarioClient>? initialScenarios, Action<UnitSoundPublication>? unitSoundPublished = null, Action<UnitAssetPublication>? unitAssetPublished = null, Action<AssetArchivePublication>? ruleAssetPublished = null)
    {
        ArgumentNullException.ThrowIfNull(tape);
        if ((tape.Initial.ScenarioSha256 is not null) != (initialScenarios is not null))
        { throw new InvalidDataException("Replay profile does not match its owner"); }
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(saveStorage);
        if (tape.Frames.Count > 65536)
        {
            throw new InvalidDataException("Replay frame limit exceeded.");
        }

        if (tape.InitializationSha256 != initializationSha256)
        {
            throw new InvalidDataException("Replay initialization identity does not match.");
        }

        if (tape.RulesSha256 != GameRuleIdentityContent.Fingerprint(game.RuleIdentity))
        {
            throw new InvalidDataException("Replay effective rule identity is missing or does not match.");
        }

        bool hasView = tape.Frames.Any(frame => frame.View is not null);
        var runs = tape.Frames.Select(frame => frame.Input).OfType<SinglePlayerReplayInput.AdvanceRun>().ToArray();
        if (runs.Any(run => run.Count is < 1 or > SinglePlayerReplayCodec.MaximumFrames)
            || runs.Sum(run => (long)run.Count) > SinglePlayerReplayCodec.MaximumAdvanceSteps)
        { throw new InvalidDataException("Replay advance-run limit exceeded."); }
        if (hasView && (viewHost is null || tape.Frames.Any(frame => frame.View is null)))
        {
            throw new InvalidDataException("Replay requires its complete host view context.");
        }

        if (viewHost is not null)
        {
            ArgumentNullException.ThrowIfNull(viewHost.Capture);
            ArgumentNullException.ThrowIfNull(viewHost.Restore);
        }

        var observed = initialScenarios is null
            ? game.BeginReplayRecording(initializationSha256, tape.ScriptSha256,
                new ManualPlatformClock(DateTimeOffset.UnixEpoch), captureView: hasView ? viewHost!.Capture : null,
                compactAdvances: runs.Length != 0)
            : game.BeginNativeReplayJournal(initializationSha256, tape.ScriptSha256,
                hasView ? viewHost!.Capture : null, runs.Length != 0);
        if (observed.Initial != tape.Initial)
        {
            throw new InvalidDataException("Replay initial execution boundary does not match.");
        }

        var eventEditor = new EventEditorReplay(game);
        var advanceRules = new AdvanceRuleEditorReplay(game);
        var improvementRules = new ImprovementRuleEditorReplay(game);
        var unitRules = new UnitRuleEditorReplay(game);
        var terrainRules = new TerrainRuleEditorReplay(game);
        var tribeRules = new TribeRuleEditorReplay(game);
        var cosmicRules = new CosmicRuleEditorReplay(game);
        var unitSounds = new UnitSoundEditorReplay(game, unitSoundPublished);
        var unitAssets = new UnitAssetImportReplay(game, unitAssetPublished);
        var ruleAssets = new RuleAssetImportReplay(game, ruleAssetPublished);
        var assetExports = new RuleAssetExportReplay(game);
        var pixels = new PixelAssetReplay(game, ruleAssetPublished);
        var clients = new Dictionary<ControllerId, IPlayerClient> { [game.Player.Identity.Controller] = game.Player };
        IPlayerClient Client(ControllerId? id) => id is { } controller && clients.TryGetValue(controller, out var client)
            ? client : throw new InvalidDataException("Replay controller is unavailable.");
        var scenarios = (initialScenarios ?? OwnedList<IScenarioClient>.Empty).ToDictionary(s => s.Identity.Controller);
        IScenarioClient Scenario(ControllerId id) => scenarios.GetValueOrDefault(id)
            ?? throw new InvalidDataException("Replay scenario controller is unavailable");
        for (int i = 0; i < tape.Frames.Count; ++i)
        {
            var expected = tape.Frames[i];
            if (expected.View is { } view)
            {
                viewHost!.Restore(view);
                if (viewHost.Capture() != view)
                {
                    throw new InvalidDataException($"Replay host view diverged before frame {i + 1}.");
                }
            }
            switch (expected.Input)
            {
                case SinglePlayerReplayInput.AdvanceRun run:
                    for (int step = 0; step < run.Count; ++step)
                    {
                        // Presentation may change the view inside an advance. Capture grouped
                        // only calls with this same pre-input context; restore it on every call.
                        if (step > 0 && expected.View is { } repeated)
                        {
                            viewHost!.Restore(repeated);
                            if (viewHost.Capture() != repeated)
                            { throw new InvalidDataException("Replay advance-run view diverged."); }
                        }
                        if (!game.AdvanceOne())
                        { throw new InvalidDataException("Replay advance run stopped before its recorded boundary."); }
                        foreach (var bound in clients.Values)
                        { bound.Updates(); }
                    }
                    break;
                case SinglePlayerReplayInput.ScenarioBind bind:
                    var scenario = bind.TaskId is { } task ? game.BindDeclaredScenarioScript(task)
                        : game.BindScenario(bind.ScriptSha256, bind.ApiVersion, bind.Grant);
                    if (scenario.Identity.Controller != bind.Controller || !scenarios.TryAdd(bind.Controller, scenario))
                    { throw new InvalidDataException("Replay scenario binding diverged"); }
                    break;
                case SinglePlayerReplayInput.ScenarioSubmit submit:
                    Scenario(submit.Controller).Submit(submit.Request);
                    break;
                case SinglePlayerReplayInput.ScenarioCancel cancel:
                    Scenario(cancel.Controller).Cancel(cancel.Id);
                    break;
                case SinglePlayerReplayInput.ScenarioRevoke revoke:
                    game.Revoke(Scenario(revoke.Controller).Identity);
                    scenarios.Remove(revoke.Controller);
                    break;
                case SinglePlayerReplayInput.Bind bind:
                    var client = game.Bind(bind.Kind);
                    if (client.Identity.Controller != bind.Controller || !clients.TryAdd(bind.Controller, client))
                    {
                        throw new InvalidDataException("Replay binding diverged.");
                    }

                    break;
                case SinglePlayerReplayInput.Revoke revoke:
                    game.Revoke(Client(revoke.Controller).Identity);
                    clients.Remove(revoke.Controller);
                    break;
                case SinglePlayerReplayInput.Save save:
                    if (save.MapExport)
                    {
                        if (save.RuleContinuation || save.ScenarioExport)
                        { throw new InvalidDataException("A map export cannot also be a game save"); }
                        game.ExportMap(save.Path, saveStorage(save.Path));
                    }
                    else if (save.ScenarioExport)
                    {
                        if (save.RuleContinuation)
                        {
                            throw new InvalidDataException("A scenario export cannot be a rule continuation");
                        }

                        game.ExportScenario(save.Path, saveStorage(save.Path));
                    }
                    else if (save.RuleContinuation)
                    {
                        game.SaveContinuation(save.Path, saveStorage(save.Path));
                    }
                    else
                    {
                        game.SaveClassic(save.Path, saveStorage(save.Path));
                    }

                    break;
                case SinglePlayerReplayInput.Stop:
                    game.RequestStop();
                    break;
                case SinglePlayerReplayInput.AdvanceRules rulesEdit:
                    advanceRules.Apply(rulesEdit);
                    break;
                case SinglePlayerReplayInput.ImprovementRules improvements:
                    improvementRules.Apply(improvements);
                    break;
                case SinglePlayerReplayInput.PixelAsset pixel:
                    pixels.Apply(pixel);
                    break;
                case SinglePlayerReplayInput.RuleAssetExport export:
                    assetExports.Apply(export);
                    break;
                case SinglePlayerReplayInput.RuleAssetImport asset:
                    ruleAssets.Apply(asset);
                    break;
                case SinglePlayerReplayInput.UnitAssetImport asset:
                    unitAssets.Apply(asset);
                    break;
                case SinglePlayerReplayInput.UnitSound sound:
                    unitSounds.Apply(sound);
                    break;
                case SinglePlayerReplayInput.CosmicRules cosmicRulesEdit:
                    cosmicRules.Apply(cosmicRulesEdit);
                    break;
                case SinglePlayerReplayInput.TribeRules tribeRulesEdit:
                    tribeRules.Apply(tribeRulesEdit);
                    break;
                case SinglePlayerReplayInput.TerrainRules terrainRulesEdit:
                    terrainRules.Apply(terrainRulesEdit);
                    break;
                case SinglePlayerReplayInput.UnitRules units:
                    unitRules.Apply(units);
                    break;
                case SinglePlayerReplayInput.EventEditor events:
                    eventEditor.Apply(events);
                    break;
                case SinglePlayerReplayInput.ScenarioMode mode:
                    game.ScenarioModeEditor(ScenarioModeReplay.Services(mode)).Apply(mode.Edit);
                    break;
                case SinglePlayerReplayInput.TerrainEditor terrainEdit:
                    game.Editor.ApplyTerrain(terrainEdit.Edit);
                    break;
                case SinglePlayerReplayInput.ScenarioEditor scenarioEdit:
                    game.Editor.ApplyScenario(scenarioEdit.Edit);
                    break;
                case SinglePlayerReplayInput.ControlEditor control:
                    var outgoing = game.Player.Identity.Controller;
                    game.Editor.ApplyControl(control.Edit);
                    if (game.Player.Identity.Controller != outgoing)
                    {
                        clients.Clear();
                        clients.Add(game.Player.Identity.Controller, game.Player);
                    }
                    break;
                case SinglePlayerReplayInput.CivilizationEditor civilization:
                    game.Editor.ApplyCivilization(civilization.Edit);
                    break;
                case SinglePlayerReplayInput.GovernmentSelectionEditor government:
                    game.Editor.SubmitGovernmentSelection(government.Edit);
                    break;
                case SinglePlayerReplayInput.ResearchCompletionEditor research:
                    game.Editor.SubmitResearchCompletion(research.Edit);
                    break;
                case SinglePlayerReplayInput.ResearchChoiceEditor research:
                    game.Editor.SubmitResearchChoice(research.Edit);
                    break;
                case SinglePlayerReplayInput.UnitCreationEditor creation:
                    game.Editor.SubmitUnitCreation(creation.Edit);
                    break;
                case SinglePlayerReplayInput.DestructionEditor destruction:
                    game.Editor.SubmitDestruction(destruction.Edit);
                    break;
                case SinglePlayerReplayInput.TechnologyEditor technology:
                    game.Editor.SubmitTechnology(technology.Edit);
                    break;
                case SinglePlayerReplayInput.Editor edit:
                    game.Editor.Apply(edit.Edit);
                    break;
                case SinglePlayerReplayInput.Command input:
                    switch (input.Step)
                    {
                        case LocalReplayStep.Submit submit:
                            Client(input.Controller).Submit(submit.Request);
                            break;
                        case LocalReplayStep.Reply reply:
                            Client(input.Controller).Reply(reply.Interaction, reply.Choice);
                            break;
                        case LocalReplayStep.TextReply reply:
                            Client(input.Controller).Reply(reply.Interaction, reply.Choice, reply.Text);
                            break;
                        case LocalReplayStep.Cancel cancel:
                            Client(input.Controller).Cancel(cancel.Command);
                            break;
                        case LocalReplayStep.Advance:
                            game.AdvanceOne();
                            break;
                        case LocalReplayStep.Timeout timeout:
                            game.ReplayTimeout(timeout.Interaction);
                            break;
                        case LocalReplayStep.Retire retire:
                            foreach (var bound in clients.Values)
                            {
                                bound.Updates();
                            }

                            game.RetireCommand(retire.Command);
                            break;
                        default:
                            throw new InvalidDataException("Unsupported full-session replay input.");
                    }
                    break;
                default:
                    throw new InvalidDataException("Unknown full-session replay input.");
            }
            if (observed.Count != i + 1 || observed.Last != expected)
            {
                throw new InvalidDataException($"Replay diverged at frame {i + 1} ({expected.Input.GetType().Name}).");
            }

            foreach (var bound in clients.Values)
            {
                bound.Updates();
            }
        }
        _ = observed.Capture(); // Enforce profile capture guards, overflow and trailing mutation checks.
    }
}
