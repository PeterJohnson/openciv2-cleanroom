using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P09 and V05: restoration rebinds already selected content; it never makes
    // another presentation choice or runs the gameplay appraisal again.
    private static void CouncilSelectionCheckpoint()
    {
        foreach (int tenths in new[] { 0, 5, 10 })
        {
            var input = CouncilChanceInput(tenths, 10); var dialogue = input.Load().Dialogues[0];
            for (int draw = 1; draw <= 10; ++draw)
            {
                var random = new PresentationRandom(new ControlledChoices(new([CouncilChoice("saved", draw)])), "council");
                var selection = dialogue.SelectRetained(CouncilAdviceFixture, random, "saved");
                Equal(selection, dialogue.RestoreSelection(CouncilAdviceFixture, selection.Responses));
                random.RequireChoicesConsumed();
            }
            Throws<InvalidDataException>(() => dialogue.RestoreSelection(CouncilAdviceFixture, new([])));
            foreach (string id in new[] { "missing", "gate", "end" })
                Throws<InvalidDataException>(() => dialogue.RestoreSelection(CouncilAdviceFixture, new([id])));
            if (tenths == 0) Throws<InvalidDataException>(() => dialogue.RestoreSelection(CouncilAdviceFixture, new(["yes"])));
            if (tenths == 10) Throws<InvalidDataException>(() => dialogue.RestoreSelection(CouncilAdviceFixture, new(["no"])));
        }
        var graph = new CouncilInput();
        graph.Graph("""
            {"first":{"kind":"response","advisor":"science","opinion":null,"caption":"first","whenIncluded":"repeat","whenSkipped":"end"},
             "repeat":{"kind":"response","advisor":"science","opinion":null,"caption":"must skip","whenIncluded":"end","whenSkipped":"conditional"},
             "conditional":{"kind":"response","advisor":"economic","opinion":"healthy-surplus","caption":"conditional","whenIncluded":"third","whenSkipped":"end"},
             "third":{"kind":"response","advisor":"domestic","opinion":null,"caption":"beyond cap","whenIncluded":"end","whenSkipped":"end"},
             "end":{"kind":"end"}}
            """, "first");
        var d = graph.Load().Dialogues[0];
        Equal(2, d.RestoreSelection(CouncilAdviceFixture, new(["first"])).Chapters.Count);
        Throws<InvalidDataException>(() => d.RestoreSelection(CouncilAdviceFixture, new(["first", "repeat"])));
        Throws<InvalidDataException>(() => d.RestoreSelection(CouncilAdviceFixture, new(["first", "conditional"])));
        var advice = CouncilAdviceFixture with { Economic = 7 };
        Equal(3, d.RestoreSelection(advice, new(["first", "conditional"])).Chapters.Count);
        Throws<InvalidDataException>(() => d.RestoreSelection(advice, new(["first"])));
        Throws<InvalidDataException>(() => d.RestoreSelection(advice, new(["conditional", "first"])));
    }
    private static void CouncilOperationCheckpoint()
    {
        foreach (int profile in new[] { 0, 1, 2 })
        {
            var f = CouncilFixture(); var context = CouncilContext(f);
            var catalog = profile == 0 ? null : RandomCouncilInput().Load();
            if (profile == 2) f.World.Civilizations[1].Government = Government.Anarchy;
            using var operation = new CouncilOperation(1, new(1), Council(f), () => catalog);
            Equal(false, operation.CanCapture); Throws<InvalidOperationException>(() => operation.Capture());
            var first = operation.Resume(context, new());
            if (profile == 1) operation.Resume(context, new(OperationInputKind.Choice, 1));
            var saved = operation.Capture(); byte[] bytes = NativeScenarioOwnerStateCodec.EncodeCouncil(saved);
            Equal(saved, NativeScenarioOwnerStateCodec.DecodeCouncil(bytes));
            BytesEqual(bytes, NativeScenarioOwnerStateCodec.EncodeCouncil(NativeScenarioOwnerStateCodec.DecodeCouncil(bytes)));
            var world = NativeWorldCodec.Encode(f.World, f.Process); var random = context.Presentation.Capture();
            using var restored = CouncilOperation.Restore(f.World, Council(f), () => catalog, saved);
            Equal(saved, restored.Capture()); Equal(operation.Chapters, restored.Chapters);
            Equal(saved.Prompt, restored.Resume(context, new(OperationInputKind.Proceed)).Interaction);
            BytesEqual(world, NativeWorldCodec.Encode(f.World, f.Process)); Equal(random, context.Presentation.Capture());
            if (profile == 1)
            {
                operation.Resume(context, new(OperationInputKind.Choice, 0)); restored.Resume(context, new(OperationInputKind.Choice, 0));
                Equal(operation.Chapters, restored.Chapters); Equal(random, context.Presentation.Capture());
                foreach (var invalid in new[] { saved with { SourceSha256 = new string('0', 64) }, saved with { Locale = "fr" },
                    saved with { Prompt = saved.Prompt with { Prompt = "forged caption" } },
                    saved with { Selected = new([new(CouncilAdvisor.Military, new(["missing"])), saved.Selected[1]]) } })
                    Throws<InvalidDataException>(() => CouncilOperation.Restore(f.World, Council(f), () => catalog, invalid));
                Throws<InvalidDataException>(() => CouncilOperation.Restore(f.World, Council(f), () => null, saved));
            }
            foreach (var invalid in new[] { saved with { Actor = -1 }, saved with { Recipient = new(0) }, saved with { Prompt = saved.Prompt with { Recipient = new(2) } } })
                Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.EncodeCouncil(invalid));
            foreach (int length in new[] { 0, 8, bytes.Length - 1 })
                Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.DecodeCouncil(bytes.AsSpan(0, length)));
            bytes[^1] ^= 1; Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.DecodeCouncil(bytes));
            restored.Resume(context, new(OperationInputKind.Cancel)); Equal(false, restored.CanCapture);
        }
    }
    public static void RestoreCouncilOwner(SinglePlayerGame game, bool ordinary, OwnedList<ClientIdentity> players,
        Action<SinglePlayerGame, SessionRuntime, OwnedList<IPlayerClient>> run)
    {
        using var fixture = new LoadedOwnerFixture(); var services = NativeOwnerRestoreServices(fixture);
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        if (ordinary)
        {
            Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            var bytes = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner(players));
            Equal("OC2ONE12", System.Text.Encoding.ASCII.GetString(bytes, 0, 8));
            var saved = NativeSinglePlayerOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeSinglePlayerOwnerStateCodec.Encode(saved));
            Equal(true, saved.PendingPlayerCommand is not null);
            var restored = SinglePlayerGame.RestoreNativeOwner(saved, services, clock, players);
            using var candidate = restored.Game; run(candidate, fixture.Candidate!, restored.Players);
        }
        else
        {
            Equal(true, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
            var bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner(players));
            Equal("OC2OWN16", System.Text.Encoding.ASCII.GetString(bytes, 0, 8));
            var saved = NativeScenarioOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(saved));
            Equal(true, saved.PendingPlayerCommand is not null);
            var restored = SinglePlayerGame.RestoreNativeScenarioOwner(saved, services, _ => { }, _ => { }, saved.Authorizations, clock, authorizedPlayers: players);
            using var candidate = restored.Game; run(candidate, fixture.Candidate!, restored.Players);
        }
    }
    private static void CouncilOwnerNavigation()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool automation in new[] { false, true })
                foreach (bool accepted in new[] { false, true })
                {
                    void Run(SinglePlayerGame game, SessionRuntime runtime)
                    {
                        if (!game.NeedsInput) OwnedCommand(game, LocalGameplaySession.Advance);
                        runtime.World.Civilizations[game.Player.Identity.Observer.Value].Government = Government.Monarchy;
                        var task = automation ? game.Bind(ControllerKind.Automation) : null; var client = task ?? game.Player;
                        OwnedList<ClientIdentity> players = new(task is null ? [] : [task.Identity]);
                        var id = client.Submit(new(LocalGameplaySession.Council, new([]))).Correlation.Command;
                        Equal(true, game.AdvanceOne());
                        foreach (int choice in ordinary ? new[] { 0 } : new[] { 1, 0, 2, 3, 4, 1, 5 })
                        {
                            var prompt = game.Player.Result(id)!.Interaction!;
                            if (accepted) Equal(true, client.Reply(prompt.Id, choice).Accepted);
                            RestoreCouncilOwner(game, ordinary, players, (restored, target, tasks) =>
                            {
                                SameGovernmentOwners(game, runtime, restored, target, id);
                                Equal(game.Player.Updates(), restored.Player.Updates());
                                if (task is not null) Equal(task.Updates(), tasks.Single().Updates());
                                if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                                else
                                {
                                    Equal(false, restored.AdvanceOne()); Equal(prompt, restored.Player.Result(id)!.Interaction);
                                    ForeignReply(game, id, choice); ForeignReply(restored, id, choice);
                                }
                                SameGovernmentOwners(game, runtime, restored, target, id);
                                Equal(false, restored.Player.Reply(prompt.Id, 5).Accepted);
                            });
                        }
                        Equal(CommandStatus.Completed, game.Player.Result(id)!.Status);
                        Equal(ordinary ? 0 : 1, game.Player.Result(id)!.Committed.Count(e => e.Name == "council.prepared"));
                    }
                    if (ordinary) WithOrdinaryOwner(Run); else WithNativeCouncilOwner(Run);
                }
    }
    private static void CouncilOwnerQueuedCancel()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool started in new[] { false, true })
                foreach (bool cancel in new[] { false, true })
                {
                    void Run(SinglePlayerGame game, SessionRuntime runtime)
                    {
                        if (!game.NeedsInput) OwnedCommand(game, LocalGameplaySession.Advance);
                        var id = game.Player.Submit(new(LocalGameplaySession.Council, new([]))).Correlation.Command;
                        if (started) Equal(true, game.AdvanceOne());
                        if (cancel) Equal(true, game.Player.Cancel(id).Accepted);
                        RestoreCouncilOwner(game, ordinary, new([]), (restored, target, _) =>
                        {
                            SameGovernmentOwners(game, runtime, restored, target, id);
                            if (!started || cancel) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                            if (!cancel) { ForeignReply(game, id, ordinary ? 0 : 5); ForeignReply(restored, id, ordinary ? 0 : 5); }
                            Equal(cancel ? CommandStatus.Cancelled : CommandStatus.Completed, restored.Player.Result(id)!.Status);
                            SameGovernmentOwners(game, runtime, restored, target, id);
                        });
                    }
                    if (ordinary) WithOrdinaryOwner(Run); else WithNativeCouncilOwner(Run);
                }
    }
}
