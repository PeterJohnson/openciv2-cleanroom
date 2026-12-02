using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §7 / F06 §5: actual export writer, retained preparation and truthful failures.
    private static void ScenarioExportOwner()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int failure in Enumerable.Range(0, 4))
                WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                {
                    int opens = 0, closes = 0; var bytes = new List<byte>(); string? path = null;
                    var storage = new CallbackStorage
                    {
                        ReplaceFile = name =>
                    {
                        ++opens; path = name;
                        return failure == 1 ? null : new CallbackOutput(data => { bytes.AddRange(data.ToArray()); return failure != 2; },
                            () => { ++closes; return failure != 3; });
                    }
                    };
                    byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    Throws<InvalidOperationException>(() => game.ExportScenario("Export", storage));
                    Equal(0, opens); BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    var world = runtime.World;
                    for (int c = 0; c < 8; ++c)
                    {
                        world.Civilizations[c].Advances = default;
                        world.Civilizations[c].Flags.Revolution = true;
                        world.Civilizations[c].Flags.GovernmentChanged = true;
                        world.Civilizations[c].Flags.PendingFreeAdvance = true;
                    }
                    world.Civilizations[1].Advances = default(AdvanceSet).With(5).With(6);
                    world.Civilizations[2].Advances = default(AdvanceSet).With(6);
                    world.Civilizations[0].Advances = default(AdvanceSet).With(7);
                    world.Globals.FirstDiscoverer[7] = 4;
                    world.Globals.AdvanceKnownBy[7] = CivilizationSet.Only(0);
                    bool eventsLoaded = world.Events.Loaded, scenario = world.Globals.Status.Scenario;
                    int events = world.Events.Collection.Count;
                    var gameplay = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
                    Equal(failure == 0 ? CoreSaveStatus.Success : CoreSaveStatus.Output, game.ExportScenario("Export", storage));
                    Equal("Export.SCN", path); Equal(1, opens); Equal(failure == 1 ? 0 : 1, closes);
                    Equal(true, world.Globals.Status.ScenarioExport); Equal(scenario, world.Globals.Status.Scenario);
                    Equal(CivilizationSet.Only(1), world.Globals.AdvanceKnownBy[5]);
                    Equal(CivilizationSet.Only(1).With(2), world.Globals.AdvanceKnownBy[6]);
                    Equal(default(CivilizationSet), world.Globals.AdvanceKnownBy[7]);
                    Equal((byte)1, world.Globals.FirstDiscoverer[5]); Equal((byte)8, world.Globals.FirstDiscoverer[6]); Equal((byte)4, world.Globals.FirstDiscoverer[7]);
                    for (int c = 0; c < 8; ++c)
                    {
                        Equal(c == 0, world.Civilizations[c].Flags.Revolution);
                        Equal(c == 0, world.Civilizations[c].Flags.GovernmentChanged);
                        Equal(c == 0, world.Civilizations[c].Flags.PendingFreeAdvance);
                    }
                    Equal(eventsLoaded, world.Events.Loaded); Equal(events, world.Events.Collection.Count);
                    Equal(gameplay, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
                    if (failure == 0)
                    {
                        var saved = ClassicFiles.DecodeStoredSave(bytes.ToArray());
                        Equal(null, saved.Events); Equal(StateConversion.ToStored(world.Scenario), saved.Scenario);
                        BytesEqual(bytes.ToArray(), ClassicFiles.EncodeStoredSave(saved));
                        if (ordinary)
                        {
                            var checkpoint = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
                            WithRestoredOrdinaryOwner(checkpoint, (_, restored) => SameNativeReplayWorld(runtime, restored));
                        }
                        else
                        {
                            var checkpoint = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                            WithRestoredNativeOwnerState(checkpoint, (_, restored) => SameNativeReplayWorld(runtime, restored));
                        }
                    }
                    var pending = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                    Throws<InvalidOperationException>(() => game.ExportScenario("busy.SCN", storage)); Equal(1, opens);
                    Equal(true, game.Player.Cancel(pending).Accepted); Equal(true, game.AdvanceOne());
                    Equal(false, game.Player.Commands().Any(c => c.Name.Contains("export-scenario", StringComparison.Ordinal)));
                });
    }
    private static void ScenarioExportReplay()
    {
        foreach (int failure in Enumerable.Range(0, 4))
            WithGovernmentOwner(false, false, (game, runtime, _) =>
            {
                using var recorder = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                Equal(true, game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer, 111)).Accepted);
                var output = new List<byte>();
                CallbackStorage Storage(List<byte> bytes) => new()
                {
                    ReplaceFile = _ => failure == 1 ? null
                    : new CallbackOutput(data => { bytes.AddRange(data.ToArray()); return failure != 2; }, () => failure != 3)
                };
                Equal(failure == 0 ? CoreSaveStatus.Success : CoreSaveStatus.Output, game.ExportScenario("Replay.SCN", Storage(output)));
                var document = NativeReplayRoundTrip(recorder.Capture());
                var input = document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.Save>().Single();
                Equal(true, input.ScenarioExport); Equal(false, input.RuleContinuation);
                Equal(failure == 1, input.AttemptedSha256 is null);
                using var next = new LoadedOwnerFixture(); var replayOutput = new List<byte>();
                using var replayed = NativeScenarioReplay.Run(document, ReplayInitialization, ReplayScript, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                    NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray()).Authorizations, ReplayBindings(document), saveStorage: _ => Storage(replayOutput));
                SameNativeReplayWorld(runtime, next.Candidate!); BytesEqual(output.ToArray(), replayOutput.ToArray());
                using var missing = new LoadedOwnerFixture();
                Throws<InvalidDataException>(() => RunNativeReplay(document, missing));
            });
    }
    private static void ScenarioExportRuleContinuation()
    {
        var bundle = CustomFortressBundle();
        using var source = new GeneratedOwnerFixture(4);
        source.Services = source.Services with { Bundle = bundle };
        using var game = source.Start()!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        Equal(CoreSaveStatus.Success, game.ExportScenario("custom.SCN", source.Storage));
        Equal(true, source.Loaded!.World.Globals.Status.ScenarioExport);
        Equal(false, source.Loaded.World.Globals.Status.Scenario);
        Equal(CoreSaveStatus.Success, game.SaveContinuation("after-export.oc2save", source.Storage));
        Equal(false, source.Loaded.World.Globals.Status.ScenarioExport);
        var saved = RuleContinuationCodec.Decode(source.Files["after-export.oc2save"]);
        Equal(bundle, saved.Bundle); Equal(game.RuleIdentity, saved.Identity);
        using var target = new LoadedOwnerFixture();
        using var restored = LoadRuleCandidate(target, source.Files["after-export.oc2save"]);
        Equal(CommandStatus.Completed, OwnedCommand(restored, SinglePlayerSession.Advance).Status);
        Equal(game.RuleIdentity, restored.RuleIdentity);
        Equal(false, target.Candidate!.World.Globals.Status.HasScenario);
        source.Loaded.World.Globals.Status.Scenario = true;
        Equal(CoreSaveStatus.Success, game.SaveContinuation("active-scenario.oc2save", source.Storage));
        using var scenarioTarget = new LoadedOwnerFixture();
        using var scenario = LoadRuleCandidate(scenarioTarget, source.Files["active-scenario.oc2save"]);
        Equal(CommandStatus.Completed, OwnedCommand(scenario, SinglePlayerSession.Advance).Status);
        Equal(game.RuleIdentity, scenario.RuleIdentity);
        Equal(true, scenarioTarget.Candidate!.World.Globals.Status.Scenario);
    }
    private static void ScenarioExportCodec()
    {
        var export = new SinglePlayerReplayInput.Save("opaque.SCN", ReplaySaveStatus.Success, ReplayScript) { ScenarioExport = true };
        var doc = CodecDocument(export);
        var frame = doc.Tape.Frames[0];
        doc = doc with
        {
            Tape = doc.Tape with
            {
                RulesSha256 = ReplayScript,
                Frames = new([frame,
            frame with { Input = new SinglePlayerReplayInput.Save("ordinary.SAV", ReplaySaveStatus.Output, null) },
            frame with { Input = new SinglePlayerReplayInput.Save("rules.oc2save", ReplaySaveStatus.Success, ReplayScript) { RuleContinuation = true } },
            frame with { Input = new SinglePlayerReplayInput.CivilizationEditor(new(CivilizationWorldEditKind.Treasury, 0, new(1), 3), new(true, ""), ReplayScript, ReplayScript) }])
            }
        };
        byte[] bytes = SinglePlayerReplayCodec.Encode(doc);
        Equal(15u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8))); Equal(doc, SinglePlayerReplayCodec.Decode(bytes));
        foreach (uint version in Enumerable.Range(7, 8).Select(v => (uint)v))
        {
            var damaged = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(damaged.AsSpan(8), version);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(damaged)));
        }
        var invalid = doc with { Tape = doc.Tape with { Frames = new([frame with { Input = export with { RuleContinuation = true } }]) } };
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(invalid));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(doc with { Tape = doc.Tape with { RulesSha256 = null } }));
    }
}
