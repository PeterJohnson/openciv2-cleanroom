using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class TurnPresentationSession : IDisposable
    {
        public SessionRuntime Runtime { get; } = new(new(), new(322));
        public RevelationFixture Data { get; }
        public SinglePlayerTurnPresentation Presentation { get; }
        public IPlayerClient Owner { get; private set; } = null!;
        public IPlayerClient Viewer { get; private set; } = null!;
        public IPlayerClient Initiator { get; private set; } = null!;
        public CommandUpdate Result => RequiredResult(Initiator, command);
        public bool FailNotice;
        public Func<TurnNoticeTextKind, TurnNoticeTextValues, string>? TurnText;
        private OperationContext? current;
        private CommandId command;
        public TurnPresentationSession()
        {
            Data = new(Runtime.Process, Runtime.World);
            Presentation = new SinglePlayerGameplayPresentation(
                () => current ?? throw new InvalidOperationException("No turn presentation scope"),
                () => 2, _ => 1, _ => { }, () => { }).Turns;
        }
        public void Run(GameplayRandom random, Func<IContinuation> create, OwnedList<ValueSchema>? result = null)
        {
            Runtime.RegisterCommand(new(new(1, "test.turn-presentation", "Present turn", AccessClass.Player, new([]), result ?? new([])),
                (_, _, _) => new(), _ =>
                {
                    var child = create();
                    return new TestContinuation((context, input) =>
                    {
                        current = context with
                        {
                            TurnNoticeText = TurnText,
                            Notify = (recipient, text) =>
                        {
                            context.Notify!(recipient, text);
                            if (FailNotice) { throw new IOException("Notice unavailable"); }
                        }
                        };
                        try { return child.Resume(context, input); }
                        finally { current = null; }
                    }, child.Dispose);
                }));
            Runtime.BeginClientSession(random, new(3, "turn-presentation"));
            Owner = SessionClient(Runtime); Viewer = SessionClient(Runtime, 2); Initiator = SessionClient(Runtime, 3);
            command = Initiator.Submit(new("test.turn-presentation", new([]))).Correlation.Command;
            for (int i = 0; i < 100 && !Result.Status.Terminal(); ++i) { Equal(true, Runtime.AdvanceOne()); }
            Equal(true, Result.Status.Terminal()); Equal(false, Runtime.AdvanceOne());
            Equal(0, Notices(Initiator).Length); Throws<InvalidOperationException>(Presentation.Publish);
        }
        public static string[] Notices(IPlayerClient client) => client.ObserveNotices()!.Items.Select(n => n.Text).ToArray();
        public void Dispose() => Runtime.Dispose();
    }

    // W05: a notice failure still completes the actual terrain pass and pressure reset.
    private static void TurnPresentationWarming()
    {
        foreach (int variant in new[] { 0, 1, 2, 3 })
        {
            using var s = new TurnPresentationSession(); var w = s.Data.World;
            var f = new ReviewFixture(data: s.Data); // Supplies a controlled, unused gameplay RNG.
            w.Globals.PollutedTiles = 20; w.Globals.WarmingCounter = (sbyte)(variant == 0 ? 11 : 16);
            w.Multiplayer.Saved.AutoplayActive = variant == 3; s.FailNotice = variant == 2;
            var point = new MapPoint(8, 8); w.Map.TileAt(point).Terrain = Terrain.Grassland;
            var warming = new GlobalWarming(w, s.Presentation.Notice, s.Presentation.Redraw);
            int failures = -1;
            s.Run(f.Aid.Random, () => new TestContinuation((_, _) =>
            {
                failures = warming.Update().Count;
                return new(failures == 0 ? CommandStatus.Completed : CommandStatus.Failed);
            }));
            Equal(variant == 2 ? 1 : 0, failures);
            Equal(variant == 2 ? CommandStatus.Failed : CommandStatus.Completed, s.Result.Status);
            Equal((sbyte)(variant == 0 ? 12 : 0), w.Globals.WarmingCounter);
            Equal((sbyte)(variant == 0 ? 0 : 1), w.Globals.GlobalWarmings);
            Equal(variant == 0 ? Terrain.Grassland : Terrain.Plains, w.Map.TileAt(point).Terrain);
            Equal(0, TurnPresentationSession.Notices(s.Owner).Length);
            var notices = TurnPresentationSession.Notices(s.Viewer); Equal(variant == 3 ? 0 : 1, notices.Length);
            if (notices.Length != 0) { Equal(true, notices[0].Contains(variant == 0 ? "Scientists warn" : "Global warming", StringComparison.Ordinal)); }
            f.Aid.Random.RequireChoicesConsumed();
        }
    }

    // W06: actual creation and revelation gates, explicit recipient distinct from viewer and initiator.
    private static void TurnPresentationUprising()
    {
        foreach (int variant in new[] { 0, 1, 2 })
        {
            using var s = new TurnPresentationSession();
            var f = new SpawnFixture(UprisingChoices(count: 2), data: s.Data, presentation: s.Presentation); f.City();
            f.World.Entities.Cities.Storage[0].Name = "Cedar Haven";
            if (variant == 1) { f.World.Map.TileAt(new(20, 10)).RevealedTo = default; }
            s.FailNotice = variant == 2;
            int failures = -1;
            s.Run(f.Random, () => new TestContinuation((_, _) =>
            {
                using var operation = f.Begin(); f.Complete(operation); failures = operation.PresentationFailures.Count;
                return new(failures == 0 ? CommandStatus.Completed : CommandStatus.Failed);
            }));
            Equal(3, f.Types().Length); Equal(variant == 2 ? 1 : 0, failures);
            Equal(variant == 2 ? CommandStatus.Failed : CommandStatus.Completed, s.Result.Status);
            var notices = TurnPresentationSession.Notices(s.Owner); Equal(variant == 1 ? 0 : 1, notices.Length);
            if (notices.Length != 0) { Equal(true, notices[0].Contains("near Cedar Haven at (20, 10)", StringComparison.Ordinal)); }
            Equal(0, TurnPresentationSession.Notices(s.Viewer).Length);
        }
    }

    // A08: actual withdrawal precedes the required notice; failure retains relocation and marker clearing.
    private static void TurnPresentationBorderWithdrawal()
    {
        foreach (bool fail in new[] { false, true })
        {
            using var s = new TurnPresentationSession();
            var f = new ReviewFixture(data: s.Data, presentation: s.Presentation); f.Intruder(true);
            f.World.Names[2].Adjective = "River"; f.Data.AddCity(1, 1, new(20, 8)); s.FailNotice = fail;
            CustomCivilizationNames(f.World, s.Data.Process.Rules, 2);
            s.Run(f.Aid.Random, () => new TestContinuation((_, _) =>
            {
                using var operation = f.Begin(); Equal(true, operation.Resume() is RelationReviewDecision.Border);
                operation.Resume(0); Equal(true, operation.Completed); return new();
            }));
            Equal(fail ? CommandStatus.Failed : CommandStatus.Completed, s.Result.Status);
            Equal(new MapPoint(20, 8), f.Data.Unit(0).Position); Equal(false, f.Data.Unit(0).Flags.BorderIntruder);
            Equal("Your unit has withdrawn from River territory.", TurnPresentationSession.Notices(s.Owner).Single());
            Equal(0, TurnPresentationSession.Notices(s.Viewer).Length); f.Aid.Random.RequireChoicesConsumed();
        }
    }

    // V04: actual AI stale-contact admission owns visibility/autoplay gates; names come from installed world state.
    private static void TurnPresentationWarEnded() => TurnPresentationWarEnded(false);
    private static void TurnPresentationWarEnded(bool native)
    {
        foreach (bool autoplay in new[] { false, true })
        {
            using var s = new TurnPresentationSession();
            if (native)
            {
                var pack = TurnNoticePack();
                s.TurnText = (kind, values) => NativeTurnNoticeText.Read(pack, kind, values);
            }
            var f = new ContactTurnFixture(data: s.Data, warEnded: s.Presentation.WarEnded); var w = f.World;
            w.Civilizations[2].Treaties[6] = w.Civilizations[6].Treaties[2] = new() { Contact = true, War = true };
            w.Globals.RevealMap = 1; w.Multiplayer.Saved.AutoplayActive = autoplay;
            w.Names[2].Tribe = "Riverfolk"; w.Names[6].Tribe = "Hillfolk";
            CustomCivilizationNames(w, s.Data.Process.Rules, 2);
            CustomCivilizationNames(w, s.Data.Process.Rules, 6);
            s.Run(f.F.F.T.T.Random, () => new DiplomacyTurnOperation(f.Begin(), c => new((ulong)c),
                _ => throw new InvalidOperationException("Unexpected intelligence")), new([new("completed", ValueKind.Boolean)]));
            Equal(CommandStatus.Completed, s.Result.Status); Equal(autoplay ? 0 : 1, f.WarEnds);
            var notices = TurnPresentationSession.Notices(s.Viewer); Equal(autoplay ? 0 : 1, notices.Length);
            if (!autoplay)
            {
                Equal(native ? "Turn authored war-ended café %STRING0 ^ | first=Riverfolk | second=Hillfolk"
                : "The war between the Riverfolk and the Hillfolk has ended.", notices.Single());
            }
            Equal(0, TurnPresentationSession.Notices(s.Owner).Length); f.F.F.T.T.Random.RequireChoicesConsumed();
        }
    }

    // F04: real scheduler reports local casualties before AI upkeep, preserving its tail after history failure.
    private static void TurnPresentationRoundCasualties()
    {
        foreach (bool fail in new[] { false, true })
        {
            using var f = new RoundFixture(commands: true, presentation: true); var w = f.World;
            var owner = SessionClient(f.Runtime); var other = SessionClient(f.Runtime, 2); var initiator = SessionClient(f.Runtime, 3);
            CommandUpdate Drive()
            {
                var id = initiator.Submit(new("test.round", new([]))).Correlation.Command;
                for (int i = 0; i < 100 && !RequiredResult(initiator, id).Status.Terminal(); ++i) { Equal(true, f.Runtime.AdvanceOne()); }
                return RequiredResult(initiator, id);
            }
            Equal(CommandStatus.Completed, Drive().Status); Equal(true, f.Host.NeedsInput);
            var log = w.Casualties[1]; log.Count = 2; log.Next = 2; log.Reported = 0;
            log.At(0) = new() { OpponentName = "First" }; log.At(1) = new() { OpponentName = "Second" };
            f.FailCasualties = fail; f.EndPhase(); f.InputHandled = true;
            var done = Drive(); Equal(fail ? CommandStatus.Failed : CommandStatus.Completed, done.Status);
            if (fail) { Equal("round_presentation_failed", done.Code); }
            Equal(2, log.Reported); Equal("2 new casualties have been recorded.", TurnPresentationSession.Notices(owner).Single());
            Equal(0, TurnPresentationSession.Notices(other).Length); Equal(0, TurnPresentationSession.Notices(initiator).Length);
            Sequence(new[] { "First", "Second" }, f.Casualties.Single().History.Select(c => c.OpponentName));
            Sequence(new[] { 2 }, f.Saves); Equal(1L, f.Host.CompletedRounds); f.Consumed();
        }
    }
}
