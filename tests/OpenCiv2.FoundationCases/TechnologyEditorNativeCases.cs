using System.Buffers.Binary;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §3 / V03 retained grants, with the actual loaded graph and exact native owner.
    private static void WithTechnologyOwner(bool ordinary, bool library, Action<SinglePlayerGame, SessionRuntime, int> run)
    {
        using var fixture = new LoadedOwnerFixture();
        if (library) PrepareNativeLibraryCity(fixture);
        using var game = ordinary ? fixture.Load().Game! : StartNativeOwner(fixture, NativeOwnerSelection(fixture, []));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        if (!game.NeedsInput) Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var runtime = fixture.Candidate!;
        int other = PrepareNativeGrant(runtime, game.Player, library);
        runtime.Process.Rules.Definitions.Advances[AdvanceIds.Monarchy] = runtime.Process.Rules.Definitions.Advances[AdvanceIds.Monarchy] with { Enabled = true };
        Equal(new InputReceipt(true, ""), game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)));
        if (!ordinary) _ = TechnologyClient(game);
        run(game, runtime, other);
    }
    private static void RestoreTechnologyOwner(SinglePlayerGame game, bool ordinary, OwnedList<ClientIdentity> players,
        Action<SinglePlayerGame, SessionRuntime, OwnedList<IPlayerClient>> run)
    {
        // Capture does not drain deliveries, including accepted prompt withdrawals.
        if (ordinary)
        {
            Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            var saved = game.CaptureNativeOwner(players);
            Equal(true, saved.PendingPlayerCommand is not null);
            byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(saved);
            Equal("OC2ONE03", Encoding.ASCII.GetString(bytes, 0, 8));
            var decoded = NativeSinglePlayerOwnerStateCodec.Decode(bytes);
            BytesEqual(bytes, NativeSinglePlayerOwnerStateCodec.Encode(decoded));
            var updates = game.Player.Updates();
            WithRestoredOrdinaryOwner(decoded, (restored, target) =>
            { Equal(updates, restored.Game.Player.Updates()); run(restored.Game, target, restored.Players); });
        }
        else
        {
            Equal(true, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
            var saved = game.CaptureNativeScenarioOwner(players);
            Equal(true, saved.PendingPlayerCommand is not null);
            byte[] bytes = NativeScenarioOwnerStateCodec.Encode(saved);
            Equal("OC2OWN06", Encoding.ASCII.GetString(bytes, 0, 8));
            var decoded = NativeScenarioOwnerStateCodec.Decode(bytes);
            BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(decoded));
            var updates = game.Player.Updates();
            WithRestoredNativeOwnerState(decoded, (restored, target) =>
            { Equal(updates, restored.Game.Player.Updates()); run(restored.Game, target, restored.Players); }, players);
        }
    }
    private static CommandId SubmitTechnology(SinglePlayerGame game, CivilizationSlot civilization, bool all = false)
    {
        var view = game.Editor.InspectTechnologies(civilization)!;
        var update = game.Editor.SubmitTechnology(new(view.Revision, civilization, AdvanceIds.Monarchy, all));
        Equal(CommandStatus.Pending, update.Status);
        return update.Correlation.Command;
    }
    private static void CompleteTechnologyOwners(SinglePlayerGame game, SessionRuntime runtime,
        SinglePlayerGame restored, SessionRuntime target, CommandId command)
    {
        Equal(game.Player.SubmissionCursor, restored.Player.SubmissionCursor);
        Equal(game.Player.Result(command), restored.Player.Result(command));
        SameNativeReplayWorld(runtime, target);
        Equal(game.Player.ObserveNotices(), restored.Player.ObserveNotices());
        for (int i = 0; i < 110 && !game.Player.Result(command)!.Status.Terminal(); ++i)
        {
            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
            Equal(game.Player.Result(command), restored.Player.Result(command));
            SameNativeReplayWorld(runtime, target);
            Equal(game.Player.ObserveNotices(), restored.Player.ObserveNotices());
        }
        Equal(true, game.Player.Result(command)!.Status.Terminal());
        Equal(false, restored.AdvanceOne());
        Equal(true, restored.Editor.Status.Available);
        Equal(false, restored.Player.Commands().Any(c => c.Name == "editor.technology"));
    }

    private static void TechnologyEditorNativeQueued()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool cancel in new[] { false, true })
                foreach (bool automation in new[] { false, true })
                    WithTechnologyOwner(ordinary, false, (game, runtime, _) =>
                    {
                        var task = automation ? game.Bind(ControllerKind.Automation) : null;
                        OwnedList<ClientIdentity> players = task is null ? new([]) : new([task.Identity]);
                        var command = SubmitTechnology(game, game.Player.Identity.Observer);
                        if (cancel) Equal(true, game.Player.Cancel(command).Accepted);
                        RestoreTechnologyOwner(game, ordinary, players, (restored, target, tasks) =>
                        {
                            if (task is not null) Equal(task.Updates(), tasks.Single().Updates());
                            CompleteTechnologyOwners(game, runtime, restored, target, command);
                            Equal(cancel ? CommandStatus.Cancelled : CommandStatus.Completed, restored.Player.Result(command)!.Status);
                        });
                    });
    }
    private static void TechnologyEditorNativeDecisions()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool library in new[] { false, true })
                foreach (bool accepted in new[] { false, true })
                    foreach (int answer in new[] { -1, 0, 1 })
                        WithTechnologyOwner(ordinary, library, (game, runtime, other) =>
                        {
                            var task = game.Bind(ControllerKind.Automation);
                            var command = SubmitTechnology(game, new((byte)other));
                            Equal(true, game.AdvanceOne());
                            var prompt = game.Player.Result(command)!.Interaction!;
                            Equal(true, prompt.Spec.Prompt.StartsWith(library ? "Begin a revolution" : "Receive an emissary", StringComparison.Ordinal));
                            void Answer(IPlayerClient player) => Equal(true, answer < 0 ? player.Cancel(command).Accepted : player.Reply(prompt.Id, answer).Accepted);
                            if (accepted) Answer(task);
                            RestoreTechnologyOwner(game, ordinary, new([task.Identity]), (restored, target, tasks) =>
                            {
                                Equal(task.Updates(), tasks.Single().Updates());
                                if (!accepted)
                                {
                                    Equal(false, restored.AdvanceOne());
                                    Equal(prompt, restored.Player.Result(command)!.Interaction);
                                    Answer(task); Answer(tasks.Single());
                                }
                                CompleteTechnologyOwners(game, runtime, restored, target, command);
                                Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                            });
                        });
    }
    private static void TechnologyEditorNativeBulk()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (var (cursor, turn, foreign) in new[] { (1, 0, false), (54, 0, false), (90, 0, false), (90, 10, true) })
                WithTechnologyOwner(ordinary, foreign, (game, runtime, other) =>
                {
                    runtime.World.Globals.Turn = (short)turn;
                    var selected = foreign ? new CivilizationSlot((byte)other) : game.Player.Identity.Observer;
                    runtime.World.Civilizations[selected.Value].FutureTechs = 0;
                    runtime.World.Civilizations[selected.Value].Treaties[game.Player.Identity.Observer.Value].Contact = false;
                    if (foreign)
                    {
                        var city = game.Player.OwnCities().Records.Single();
                        runtime.World.Globals.WonderCity[WonderIds.GreatLibrary] = -1;
                        runtime.World.Entities.Cities.At(city.Slot).Owner = selected;
                        runtime.World.Entities.Cities.At(city.Slot).Improvements = runtime.World.Entities.Cities.At(city.Slot).Improvements.With(2);
                        --runtime.World.Civilizations[game.Player.Identity.Observer.Value].CityCount;
                        ++runtime.World.Civilizations[selected.Value].CityCount;
                    }
                    var command = SubmitTechnology(game, selected, all: true);
                    for (int i = 0; i < cursor; ++i) Equal(true, game.AdvanceOne());
                    Equal(CommandStatus.Pending, game.Player.Result(command)!.Status);
                    Equal((byte)(cursor > 89 ? 1 : 0), runtime.World.Civilizations[selected.Value].FutureTechs);
                    RestoreTechnologyOwner(game, ordinary, new([]), (restored, target, _) =>
                    {
                        CompleteTechnologyOwners(game, runtime, restored, target, command);
                        Equal((byte)1, target.World.Civilizations[selected.Value].FutureTechs);
                        Equal(99, Enumerable.Range(0, 100).Count(target.World.Civilizations[selected.Value].Advances.Contains));
                    });
                });
    }
    private static void TechnologyEditorNativeCorruption()
    {
        foreach (bool ordinary in new[] { false, true })
            WithTechnologyOwner(ordinary, true, (game, _, other) =>
            {
                var command = SubmitTechnology(game, new((byte)other));
                Equal(true, game.AdvanceOne());
                byte[] image = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner())
                    : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                string call = $"editor-technology/{game.Player.Identity.Session.Value}/{command.Value}";
                int text = image.AsSpan().IndexOf(Encoding.Unicode.GetBytes(call));
                Equal(true, text > 13);
                int phase = text + call.Length * 2;
                foreach (int corruption in Enumerable.Range(0, 5))
                {
                    var bytes = image[..^32].ToArray();
                    if (corruption == 0) bytes[7] = (byte)(ordinary ? '1' : '4');
                    if (corruption == 1) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(text - 13), 0); // civilization
                    if (corruption == 2) bytes[phase] = 255;
                    if (corruption == 3) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(phase + 1), 99);
                    if (corruption == 4) bytes[text] = (byte)'X';
                    var sealedBytes = NativeRecordSeal(bytes);
                    if (ordinary) Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(sealedBytes));
                    else Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(sealedBytes));
                }
                Equal(CommandStatus.AwaitingInteraction, game.Player.Result(command)!.Status);
            });
    }

    private static void TechnologyEditorNativeReplay()
    {
        foreach (string boundary in new[] { "queued", "waiting", "accepted", "bulk" })
            WithTechnologyOwner(false, boundary != "bulk", (game, runtime, other) =>
            {
                bool bulk = boundary == "bulk";
                if (bulk)
                {
                    runtime.World.Globals.Turn = 0;
                    runtime.World.Civilizations[game.Player.Identity.Observer.Value].FutureTechs = 0;
                }
                var command = SubmitTechnology(game, bulk ? game.Player.Identity.Observer : new((byte)other), bulk);
                if (boundary != "queued")
                    for (int i = 0; i < (bulk ? 90 : 1); ++i) Equal(true, game.AdvanceOne());
                if (boundary == "accepted") Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 0).Accepted);
                using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                for (int i = 0; i < 110 && !game.Player.Result(command)!.Status.Terminal(); ++i)
                {
                    if (game.Player.Result(command)!.Interaction is { } interaction)
                    { Equal(true, game.Player.Reply(interaction.Id, 0).Accepted); }
                    Equal(true, game.AdvanceOne());
                }
                Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                var document = recording.Capture();
                Equal("OC2OWN06", Encoding.ASCII.GetString(document.Owner.ToArray(), 0, 8));
                WithReplayedNativeScenario(document, (restored, target) =>
                {
                    SameNativeReplayWorld(runtime, target);
                    Equal(game.Player.Result(command), restored.Player.Result(command));
                    Equal(game.Player.ObserveNotices(), restored.Player.ObserveNotices());
                });
            });
    }

    private static void TechnologyEditorPreparedCheckpoint()
    {
        const string call = "edit/grant/54";
        var f = new RetainedGrantFixture([Choice.Create(new("V03.emissary", call), new SamplingLaw.SecondaryRange(0, 2), ChoiceCode.Secondary(0))]);
        f.G.Rules.Advances[AdvanceIds.Monarchy] = f.G.Rules.Advances[AdvanceIds.Monarchy] with { Enabled = true };
        var editor = new TechnologyEditor(f.World, f.G.Data.Process.Rules, f.Grants, new TechnologyEditorEffects());
        OperationContext Context(RetainedGrantFixture data) => new(data.World, data.G.Data.Process, data.G.Random, new PresentationRandom(1, "editor"),
            new(default, new(1)), default, (_, _) => { }, () => { });
        int prepared = 0;
        using var original = new TechnologyEditorOperation(editor.Begin(new(2), AdvanceIds.Monarchy, false, "edit")!, c => new((ulong)c),
            _ => { ++prepared; return new("Retained intelligence 世界", new(1), null, new([0])); });
        Equal(CommandStatus.AwaitingInteraction, original.Resume(Context(f), new()).Status);
        // Direct retained-operation reply semantics; the command layer separately enforces offered choices.
        var prompt = original.Resume(Context(f), new(OperationInputKind.Choice, 2)).Interaction!;
        Equal(1, prepared);
        var saved = original.Capture(); var g = RestoreGrantFixture(f);
        var next = new TechnologyEditor(g.World, g.G.Data.Process.Rules, g.Grants, new TechnologyEditorEffects());
        using var restored = TechnologyEditorOperation.Restore(next, saved, c => new((ulong)c), _ => throw new InvalidOperationException("Prepared twice"));
        Equal(prompt, restored.Resume(Context(g), new()).Interaction);
        Equal(saved, restored.Capture()); EqualGrantWorld(f, g);
        foreach (var bad in new[] { saved with { Prepared = null }, saved with { Edit = saved.Edit with { NextAdvance = 55 } },
            saved with { Prepared = prompt with { Choices = new([9]) } }, saved with { Prepared = prompt with { Deadline = 1 } } })
            Throws<ArgumentException>(() => TechnologyEditorOperation.ValidateState(bad));
        original.Dispose(); Equal(false, original.CanCapture);
        Throws<InvalidOperationException>(() => original.Capture());
        Throws<ObjectDisposedException>(() => original.Resume(Context(f), new()));
    }
}
