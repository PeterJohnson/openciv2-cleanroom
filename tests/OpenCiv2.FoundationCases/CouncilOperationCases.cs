using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static OperationContext CouncilContext(RevelationFixture f, PresentationRandom? random = null, Action<string>? effect = null)
    {
        f.World.Globals.HumanPlayers = CivilizationSet.Only(1); f.World.Multiplayer.LocalHuman = 1;
        return new(f.World, f.Process, new(1, "council-gameplay"), random ?? new(2, "council-content"),
            new(new(1), new(1)), default, (name, _) => effect?.Invoke(name), () => { });
    }
    private static CouncilInput RandomCouncilInput()
    {
        var input = new CouncilInput();
        input.Graph("""{"chance":{"kind":"chance","probability":{"numerator":1,"denominator":1},"onSuccess":"response","onFailure":"end"},"response":{"kind":"response","advisor":"science","opinion":null,"caption":"Authored response","whenIncluded":"end","whenSkipped":"end"},"end":{"kind":"end"}}""", "chance");
        input.First["opening"]!["clip"] = JsonNode.Parse("""{"resource":"video.council","startFrame":9,"endFrame":-2}""");
        return input;
    }
    private static void CouncilOperationSelectionRetention()
    {
        var f = CouncilFixture(); int loads = 0; List<string> effects = [];
        var context = CouncilContext(f, effect: effects.Add); var catalog = RandomCouncilInput().Load();
        f.World.Globals.TransientFlags.AttitudeDirty = true;
        using var operation = new CouncilOperation(1, new(1), Council(f), () => { ++loads; return catalog; });
        var opened = operation.Resume(context, new()); Equal(CommandStatus.AwaitingInteraction, opened.Status);
        Equal(false, f.World.Globals.TransientFlags.AttitudeDirty); Equal(1, loads); Sequence(new[] { "council.prepared" }, effects);
        Equal(2, operation.Chapters.Count); Equal("Authored response", operation.Chapters[1].Caption);
        Equal(9, operation.Chapters[0].Clip!.StartFrame); Equal(-2, operation.Chapters[0].Clip!.EndFrame);
        var prepared = operation.Advice!; var chapters = operation.Chapters;
        var random = context.Presentation.Capture(); var gameplay = context.Gameplay.Capture();
        var state = NativeWorldCodec.Encode(f.World, f.Process);
        for (int i = 0; i < 10; ++i) Equal(opened, operation.Resume(context, new(OperationInputKind.Proceed)));
        BytesEqual(state, NativeWorldCodec.Encode(f.World, f.Process)); Equal(random, context.Presentation.Capture());
        f.World.Globals.TransientFlags.AttitudeDirty = true; CouncilKnow(f, AdvanceIds.Philosophy); CouncilKnow(f, AdvanceIds.Invention);
        for (int advisor = 1; advisor < 5; ++advisor)
        {
            var next = operation.Resume(context, new(OperationInputKind.Choice, advisor));
            Equal(CommandStatus.AwaitingInteraction, next.Status); Equal(new ParticipantId(1), next.Interaction!.Recipient!.Value);
        }
        operation.Resume(context, new(OperationInputKind.Choice, 0)); Equal(chapters, operation.Chapters);
        Equal(prepared, operation.Advice); Equal(true, f.World.Globals.TransientFlags.AttitudeDirty);
        Equal(random, context.Presentation.Capture()); Equal(gameplay, context.Gameplay.Capture()); Equal(1, loads);
        var closed = operation.Resume(context, new(OperationInputKind.Choice, 5)); Equal(CommandStatus.Completed, closed.Status);
        Equal(closed, operation.Resume(context, new(OperationInputKind.Choice, 0)));
    }
    private static void CouncilOperationAnarchyCancellation()
    {
        foreach (var reason in new[] { OperationInputKind.Cancel, OperationInputKind.Timeout })
        {
            var f = CouncilFixture(); var context = CouncilContext(f); int loads = 0;
            using var before = new CouncilOperation(1, new(1), Council(f), () => { ++loads; return new CouncilInput().Load(); });
            Equal(CommandStatus.Cancelled, before.Resume(context, new(reason)).Status); Equal(0, loads);
            f.World.Civilizations[1].Government = Government.Anarchy; f.World.Globals.TransientFlags.AttitudeDirty = true;
            using var after = new CouncilOperation(1, new(1), Council(f), () => new CouncilInput().Load());
            var opened = after.Resume(context, new()); Sequence(new[] { 5 }, opened.Interaction!.Choices);
            Equal(true, opened.Interaction.Prompt.Contains("Anarchy 世界", StringComparison.Ordinal));
            Equal(false, f.World.Globals.TransientFlags.AttitudeDirty); Equal(1, after.Chapters.Count);
            Equal(opened, after.Resume(context, new(OperationInputKind.Choice, 0)));
            Equal(CommandStatus.Cancelled, after.Resume(context, new(reason)).Status);
            Equal(false, f.World.Globals.TransientFlags.AttitudeDirty);
        }
        var changed = CouncilFixture(); var c = CouncilContext(changed);
        using var op = new CouncilOperation(1, new(1), Council(changed), () => new CouncilInput().Load());
        op.Resume(c, new()); changed.World.Multiplayer.LocalHuman = 2;
        Equal("council_actor_changed", op.Resume(c, new(OperationInputKind.Choice, 1)).Code);
        op.Dispose(); Equal(null, op.Advice); Equal(0, op.Chapters.Count);
        Throws<ObjectDisposedException>(() => op.Resume(c, new()));
    }
    private static void CouncilOperationFailureAndStock()
    {
        var f = CouncilFixture(); List<string> effects = [];
        var context = CouncilContext(f, new(new ControlledChoices(new([])), "missing-content-draw"), effects.Add);
        f.World.Globals.TransientFlags.AttitudeDirty = true;
        using var op = new CouncilOperation(1, new(1), Council(f), () => RandomCouncilInput().Load());
        Throws<ChoiceException>(() => op.Resume(context, new())); Equal(false, f.World.Globals.TransientFlags.AttitudeDirty);
        Sequence(new[] { "council.prepared" }, effects); Throws<InvalidOperationException>(() => op.Resume(context, new()));
        using var bad = new CouncilOperation(1, new(1), Council(f), () => throw new IOException("content unavailable"));
        f.World.Globals.TransientFlags.AttitudeDirty = true; Throws<IOException>(() => bad.Resume(context, new()));
        Equal(true, f.World.Globals.TransientFlags.AttitudeDirty);
        using var stock = new CouncilOperation(1, new(1), Council(f), () => null);
        byte[] before = NativeWorldCodec.Encode(f.World, f.Process);
        var shown = stock.Resume(context, new()); Equal(true, shown.Interaction!.Prompt.Contains("Treasury:", StringComparison.Ordinal));
        Equal(CommandStatus.Completed, stock.Resume(context, new(OperationInputKind.Choice, 0)).Status);
        BytesEqual(before, NativeWorldCodec.Encode(f.World, f.Process)); Equal(null, stock.Advice);
    }
    private static void CouncilSessionCommandPrivacy()
    {
        using var f = new PlaySessionFixture([], councilContent: () => new CouncilInput().Load());
        Equal("player_input_required", f.Run(LocalGameplaySession.Council).Code);
        Equal(CommandStatus.Completed, f.Run(LocalGameplaySession.Advance).Status);
        var pending = f.Run(LocalGameplaySession.Council); Equal(CommandStatus.AwaitingInteraction, pending.Status);
        var id = pending.Correlation.Command; var first = pending.Interaction!;
        Equal(null, f.Other.Result(id)?.Interaction); Equal(false, f.Other.Reply(first.Id, 1).Accepted);
        Equal(true, f.Player.Reply(first.Id, 1).Accepted); var science = f.Drive(id);
        Equal(true, science.Interaction!.Spec.Prompt.Contains("Science", StringComparison.Ordinal));
        Equal(false, f.Player.Reply(first.Id, 5).Accepted); Equal(true, f.Player.Reply(science.Interaction.Id, 5).Accepted);
        Equal(CommandStatus.Completed, f.Drive(id).Status); f.Done();
    }
    private static void CouncilHotseatCommandPrivacy()
    {
        using var f = new HotseatPlayFixture([], councilContent: () => new CouncilInput().Load()); f.Begin();
        var s = f.Shared; var first = s.Player;
        var pending = s.Run(LocalGameplaySession.Council); Equal(CommandStatus.AwaitingInteraction, pending.Status);
        var other = s.Runtime.Bind(s.SecondSeat, ControllerKind.Automation);
        Equal(null, other.Result(pending.Correlation.Command)?.Interaction);
        Equal(false, other.Reply(pending.Interaction!.Id, 5).Accepted);
        Equal(true, first.Reply(pending.Interaction.Id, 5).Accepted); Equal(CommandStatus.Completed, s.Drive(pending.Correlation.Command).Status);
        s.Done();
    }
    private static void CouncilTurnInvitationComposition()
    {
        foreach (bool accept in new[] { false, true })
        {
            var f = new TurnNoticeFixture(); f.City(0, 1); int opened = 0;
            var context = CouncilContext(f.Data);
            using var notices = new HumanTurnNoticesOperation(f.Begin(), _ => new(1), actor =>
            { ++opened; return new CouncilOperation(actor, new(1), Council(f.Data), () => new CouncilInput().Load()); });
            Equal(CommandStatus.AwaitingInteraction, notices.Resume(context, new()).Status);
            var next = notices.Resume(context, new(OperationInputKind.Choice, accept ? 0 : 1));
            if (accept)
            {
                Equal(CommandStatus.AwaitingInteraction, next.Status); Equal(1, opened);
                next = notices.Resume(context, new(OperationInputKind.Cancel));
            }
            else Equal(0, opened);
            Equal(CommandStatus.Completed, next.Status); f.Random.RequireChoicesConsumed();
        }
        var failed = new TurnNoticeFixture(); failed.City(0, 1);
        var failedContext = CouncilContext(failed.Data);
        using var adapter = new HumanTurnNoticesOperation(failed.Begin(), _ => new(1),
            _ => new TestContinuation((_, _) => new(CommandStatus.Failed)));
        adapter.Resume(failedContext, new());
        var failure = adapter.Resume(failedContext, new(OperationInputKind.Choice, 0));
        Equal(CommandStatus.Failed, failure.Status); Equal("council_failed", failure.Code);
        Equal(failure, adapter.Resume(failedContext, new())); failed.Random.RequireChoicesConsumed();
    }
    public static void WithNativeCouncilOwner(Action<SinglePlayerGame, SessionRuntime> action, byte[]? video = null)
    {
        using var f = new LoadedOwnerFixture(); var input = new CouncilInput();
        var selection = NativeOwnerSelection(f, [], configure: pack =>
        {
            if (video is not null) AttachCouncilVideo(pack, input, video);
            pack.Manifest["files"]!["council"]!["en"] = pack.Source("council.en.json", input.Document.ToJsonString());
        });
        using var game = StartNativeOwner(f, selection);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        action(game, f.Candidate!);
    }
    private static void AttachCouncilVideo(PackInput pack, CouncilInput input, byte[] video)
    {
        foreach (var era in input.Document["eras"]!.AsArray())
            foreach (var opinion in era!["opinions"]!.AsArray())
                opinion!["opening"]!["clip"] = JsonNode.Parse("""{"resource":"video.council","startFrame":0,"endFrame":3}""");
        pack.Manifest["resources"] ??= new JsonArray();
        pack.Manifest["resources"]!.AsArray().Add((JsonNode)new JsonObject
        { ["id"] = "video.council", ["kind"] = "video", ["path"] = "council.avi", ["sha256"] = ContentIdentity.Sha256(video) });
        pack.Files["council.avi"] = video;
    }
    private static void CouncilNativeOwnerRestoration() => WithNativeCouncilOwner((game, runtime) =>
    {
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        var first = DriveOwnedGame(game, game.Player, new(LocalGameplaySession.Council, new([])), true);
        Equal(CommandStatus.AwaitingInteraction, first.Status);
        Equal(true, first.Interaction!.Spec.Prompt.Contains("Literal ^ %STRING0 世界", StringComparison.Ordinal));
        WithRestoredNativeOwnerState(saved, (restored, target) =>
        {
            var next = DriveOwnedGame(restored.Game, restored.Game.Player, new(LocalGameplaySession.Council, new([])), true);
            Equal(CommandStatus.AwaitingInteraction, next.Status); Equal(first.Interaction.Spec.Prompt, next.Interaction!.Spec.Prompt);
            Equal(1, next.Committed.Count(e => e.Name == "council.prepared"));
        });
    });
}
