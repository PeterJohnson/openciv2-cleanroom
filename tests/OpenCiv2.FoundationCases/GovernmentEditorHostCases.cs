using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §3 / V02 §5: trusted unrestricted selector with actual setter and rate children.
    private static void GovernmentSelectionHostAdmission()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var editor = game.Editor; var human = game.Player.Identity.Observer;
        Equal("editor_busy", editor.SubmitGovernmentSelection(new(0, human)).Code);
        OwnedCommand(game, SinglePlayerSession.Advance);
        Equal("editor_disabled", editor.SubmitGovernmentSelection(new(0, human)).Code);
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var before = NativeWorldRecordCodec.Encode(f.Loaded!.World); var random = f.Loaded.GameplayRandom.Capture();
        var draft = new GovernmentSelectionWorldEdit(editor.InspectCivilizations()!.Revision, human);
        Equal("stale_target", editor.SubmitGovernmentSelection(draft with { Revision = draft.Revision - 1 }).Code);
        Equal("edit_unavailable", editor.SubmitGovernmentSelection(draft with { Civilization = new(0) }).Code);
        Equal("edit_unavailable", editor.SubmitGovernmentSelection(draft with { Civilization = new(255) }).Code);
        Equal(false, game.Player.Commands().Any(c => c.Name == "editor.government-selection"));
        Equal("command_not_available", game.Player.Submit(new("editor.government-selection", new([]))).Code);
        var developer = f.Loaded.Bind(game.Player.Identity.Participant, ControllerKind.Scripted, AccessClass.Developer);
        Equal("command_not_available", developer.Submit(new("editor.government-selection", new([]))).Code);
        f.Loaded.Revoke(developer.Identity.Controller);
        var command = editor.SubmitGovernmentSelection(draft).Correlation.Command;
        Equal("editor_busy", editor.SubmitGovernmentSelection(draft).Code);
        Equal("editor_busy", editor.SubmitTechnology(new(draft.Revision, human, 0)).Code);
        Equal("decision_or_command_pending", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
        Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
        Equal(CommandStatus.Cancelled, game.Player.Result(command)!.Status);
        BytesEqual(before, NativeWorldRecordCodec.Encode(f.Loaded.World)); Equal(random, f.Loaded.GameplayRandom.Capture());
        Equal(true, editor.Status.Available);
        Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, editor.InspectCivilizations()!.Revision, human, 123)).Accepted);
        Equal("stale_target", editor.SubmitGovernmentSelection(draft).Code);
        game.Dispose(); Throws<ObjectDisposedException>(() => editor.SubmitGovernmentSelection(draft));
    }
    public static void WithGovernmentOwner(bool ordinary, bool failPreferences,
        Action<SinglePlayerGame, SessionRuntime, BufferedPreferenceWriter> run, Action<JsonObject>? editText = null)
    {
        using var f = new LoadedOwnerFixture(); PrepareNativeLibraryCity(f);
        var preferences = new BufferedPreferenceWriter();
        f.Services = f.Services with { Preferences = failPreferences ? new FailedRatePreferences() : preferences };
        using var game = ordinary ? f.Load().Game! : StartNativeOwner(f, NativeOwnerSelection(f, [], configure: pack =>
        {
            // The rate continuation can reach V08; its native package must supply
            // the selected ending instead of relying on a missing-content fallback.
            var text = NativeEndingDocument(); editText?.Invoke(text);
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("government.en.json", text.ToJsonString());
        }));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        if (!game.NeedsInput) Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.Editor.Status.Available);
        var runtime = f.Candidate!; int human = game.Player.Identity.Observer.Value;
        runtime.World.Globals.Turn = 12; runtime.World.Multiplayer.Saved.AutoplayActive = false;
        runtime.World.Globals.GameOptions.Tutorial = true; runtime.World.Globals.ShownEventFlags.Government = false;
        runtime.World.Scenario.Flags.GovernmentLock = true;
        runtime.World.Civilizations[human].Government = Government.Fundamentalism;
        runtime.World.Civilizations[human].Advances = default;
        runtime.World.Civilizations[human].TaxRate = 4; runtime.World.Civilizations[human].ScienceRate = 6;
        runtime.Process.Rules.Definitions.Advances[AdvanceIds.Fundamentalism] =
            runtime.Process.Rules.Definitions.Advances[AdvanceIds.Fundamentalism] with { Enabled = false };
        runtime.World.Entities.Cities.At(game.Player.OwnCities().Records.Single().Slot).Production = UnitTypeIds.Fanatics;
        run(game, runtime, preferences);
    }
    private static void GovernmentEditorHostChoices()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool cancelRates in new[] { false, true })
                for (int government = 0; government < 7; ++government)
                    WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                    {
                        var human = game.Player.Identity.Observer;
                        using var recording = ordinary ? null : game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                        var draft = new GovernmentSelectionWorldEdit(game.Editor.InspectCivilizations()!.Revision, human);
                        Equal("edit_unavailable", game.Editor.SubmitGovernmentSelection(draft with { Civilization = new(255) }).Code);
                        var command = game.Editor.SubmitGovernmentSelection(draft).Correlation.Command;
                        Equal(true, game.AdvanceOne()); var pending = game.Player.Result(command)!;
                        Equal(CommandStatus.AwaitingInteraction, pending.Status); Equal(game.Player.Identity.Participant, pending.Interaction!.Recipient);
                        Sequence(Enumerable.Range(0, 7), pending.Interaction.Spec.Choices);
                        Equal("editor_busy", game.Editor.SubmitGovernmentSelection(draft).Code);
                        Equal(false, game.Player.Reply(pending.Interaction.Id, 7).Accepted);
                        var stale = pending.Interaction.Id;
                        Reply(government);
                        Equal((Government)government, runtime.World.Civilizations[human.Value].Government);
                        var city = runtime.World.Entities.Cities.At(game.Player.OwnCities().Records.Single().Slot);
                        Equal(government == 4 ? UnitTypeIds.Fanatics : UnitTypeIds.Riflemen, city.Production);
                        if (government != 0)
                        {
                            Equal(false, game.Player.Reply(stale, 1).Accepted);
                            Equal(false, runtime.World.Globals.ShownEventFlags.Government);
                            if (cancelRates) { Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne()); }
                            else
                            {
                                Reply(5); Reply(3); Reply(2); Reply(6); Reply(3); Reply(4); Reply(4); Reply(0); Reply(1);
                                Equal((byte)6, runtime.World.Civilizations[human.Value].TaxRate);
                                Equal((byte)4, runtime.World.Civilizations[human.Value].ScienceRate);
                            }
                        }
                        var result = game.Player.Result(command)!; Equal(CommandStatus.Completed, result.Status);
                        Equal(new CommandValue.Integer(government), result.Result.Single().Value);
                        Equal(1, result.Committed.Count(e => e.Name == "civilization.government"));
                        Equal(1, result.Committed.Count(e => e.Name == "civilization.government.established"));
                        Equal(government > 4, runtime.World.Globals.ShownEventFlags.Government);
                        Equal(true, game.Editor.Status.Available);
                        if (ordinary)
                        {
                            var saved = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
                            WithRestoredOrdinaryOwner(saved, (restored, target) =>
                            { SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command)); });
                        }
                        else
                        {
                            WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                            { SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command)); });
                            var document = recording!.Capture();
                            WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
                            if (government == 5 && !cancelRates)
                            {
                                int index = Enumerable.Range(0, document.Replay.Tape.Frames.Count).First(i =>
                                    document.Replay.Tape.Frames[i].Input is SinglePlayerReplayInput.GovernmentSelectionEditor { Status: CommandStatus.Pending });
                                var input = (SinglePlayerReplayInput.GovernmentSelectionEditor)document.Replay.Tape.Frames[index].Input;
                                foreach (var changed in new[] { input with { Id = new(input.Id.Value + 1) }, input with { Status = CommandStatus.Rejected },
                                    input with { Code = "changed" }, input with { Edit = input.Edit with { Revision = 0 } } })
                                {
                                    var tampered = document with
                                    {
                                        Replay = document.Replay with
                                        {
                                            Tape = document.Replay.Tape with
                                            { Frames = new(document.Replay.Tape.Frames.Select((frame, i) => i == index ? frame with { Input = changed } : frame)) }
                                        }
                                    };
                                    using var next = new LoadedOwnerFixture();
                                    Throws<InvalidDataException>(() => { using var rejected = RunNativeReplay(tampered, next); });
                                }
                            }
                        }
                        void Reply(int value)
                        { Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, value).Accepted); Equal(true, game.AdvanceOne()); }
                    });
    }
    private static void GovernmentEditorHostCancellationAndAi()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int mode in new[] { 0, 1, 2 })
                WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                {
                    int other = Enumerable.Range(1, 7).First(c => !runtime.World.Globals.HumanPlayers.Contains(c));
                    runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.With(other);
                    var selected = mode == 2 ? new CivilizationSlot((byte)other) : game.Player.Identity.Observer;
                    using var recording = ordinary ? null : game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var gameplay = runtime.GameplayRandom.Capture();
                    var presentation = runtime.PresentationRandom.Capture();
                    var command = game.Editor.SubmitGovernmentSelection(new(game.Editor.InspectCivilizations()!.Revision, selected)).Correlation.Command;
                    if (mode == 0) { Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne()); }
                    else
                    {
                        Equal(true, game.AdvanceOne());
                        if (mode == 1) { Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne()); }
                    }
                    var result = game.Player.Result(command)!; Equal(mode == 2 ? CommandStatus.Completed : CommandStatus.Cancelled, result.Status);
                    Equal(0, result.Committed.Count); BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
                    Equal(gameplay, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
                    Equal(true, game.Editor.Status.Available);
                    if (recording is not null) WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
                });
    }
    private static void GovernmentEditorHostPreferences()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool fail in new[] { false, true })
                WithGovernmentOwner(ordinary, fail, (game, runtime, preferences) =>
                {
                    runtime.World.Globals.Turn = 4; var human = game.Player.Identity.Observer;
                    using var recording = ordinary ? null : game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    var command = game.Editor.SubmitGovernmentSelection(new(game.Editor.InspectCivilizations()!.Revision, human)).Correlation.Command;
                    game.AdvanceOne(); Reply(1); Reply(5); Reply(2); Reply(2); Reply(2); Reply(1);
                    var result = game.Player.Result(command)!; Equal(fail ? CommandStatus.Failed : CommandStatus.Completed, result.Status);
                    Equal(fail ? "preferences_output_failed" : "", result.Code);
                    Equal(Government.Despotism, runtime.World.Civilizations[human.Value].Government);
                    Equal((byte)2, runtime.World.Civilizations[human.Value].TaxRate); Equal((byte)6, runtime.World.Civilizations[human.Value].ScienceRate);
                    Equal((short)2, runtime.Process.OrdinaryPreferences.Tax); Equal((short)6, runtime.Process.OrdinaryPreferences.Science);
                    Equal(1, result.Committed.Count(e => e.Name == "civilization.government.established"));
                    if (!fail) Equal((short)2, ClassicPreferences.DecodeOrdinary(preferences.Capture().AsSpan(0, ClassicPreferences.OrdinarySize)).Tax);
                    if (ordinary)
                    {
                        var saved = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
                        WithRestoredOrdinaryOwner(saved, (restored, target) =>
                        { SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command)); });
                    }
                    else
                    {
                        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                        { SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command)); });
                    }
                    // The editor uses the same hold preferences as the ordinary player's rate action.
                    var rates = game.Player.Submit(new(SinglePlayerSession.EditRates, new([]))).Correlation.Command;
                    Equal(true, game.AdvanceOne()); Equal(true, game.Player.Result(rates)!.Interaction!.Spec.Prompt.Contains("Hold: Science", StringComparison.Ordinal));
                    Equal(true, game.Player.Cancel(rates).Accepted); Equal(true, game.AdvanceOne());
                    if (recording is not null)
                    {
                        using var target = new LoadedOwnerFixture();
                        if (fail) target.Services = target.Services with { Preferences = new FailedRatePreferences() };
                        using var replayed = RunNativeReplay(NativeReplayRoundTrip(recording.Capture()), target);
                        SameNativeReplayWorld(runtime, target.Candidate!);
                    }
                    void Reply(int value)
                    { Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, value).Accepted); Equal(true, game.AdvanceOne()); }
                });
    }
    private static void GovernmentEditorHostRevalidation()
    {
        foreach (bool remove in new[] { false, true })
            WithGovernmentOwner(true, false, (game, runtime, _) =>
            {
                var human = game.Player.Identity.Observer; Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                var command = game.Editor.SubmitGovernmentSelection(new(game.Editor.InspectCivilizations()!.Revision, human)).Correlation.Command;
                if (remove) runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.With(human.Value, false);
                else runtime.World.Globals.GameOptions.CheatMode = false;
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
                Equal(true, game.AdvanceOne()); var result = game.Player.Result(command)!;
                Equal(CommandStatus.Failed, result.Status); Equal(remove ? "edit_unavailable" : "editor_disabled", result.Code);
                BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
            });
    }
    private static void GovernmentSelectionReplayCodec()
    {
        var input = new SinglePlayerReplayInput.GovernmentSelectionEditor(new(ulong.MaxValue, new(255)), new(123), CommandStatus.Rejected, "edit_unavailable");
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(13u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes));
        foreach (uint version in new uint[] { 9, 10, 11, 12 })
        {
            var older = bytes.ToArray(); BinaryPrimitives.WriteUInt32LittleEndian(older.AsSpan(8), version);
            SHA256.HashData(older.AsSpan(0, older.Length - 32)).CopyTo(older, older.Length - 32);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(older));
        }
        var scenario = document.Tape.Initial with { ScenarioSha256 = ReplayScript };
        document = document with { Tape = document.Tape with { Initial = scenario, Frames = new(document.Tape.Frames.Select(frame => frame with { After = scenario })) } };
        Equal(document, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(document)));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Tape = document.Tape with { RulesSha256 = null } }));
        // V13 must retain the optional name-field byte for earlier civilization edits even when none sets names.
        var earlier = new SinglePlayerReplayInput.CivilizationEditor(new(CivilizationWorldEditKind.Treasury, 0, new(1), 123),
            new(true, ""), ReplayScript, ReplayScript);
        document = document with { Tape = document.Tape with { Frames = new(document.Tape.Frames.Append(new(earlier, scenario))) } };
        Equal(document, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(document)));
    }
}
