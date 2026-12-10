using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class CityPresentationSession : IDisposable
    {
        public SessionRuntime Runtime { get; } = new(new(), new(321));
        public CityPassFixture F { get; }
        public GameState World => Runtime.World;
        public SinglePlayerCityPresentation Presentation { get; }
        public SinglePlayerCityTurns Turns { get; }
        public IPlayerClient Owner { get; private set; } = null!;
        public IPlayerClient Other { get; private set; } = null!;
        public IPlayerClient Initiator { get; private set; } = null!;
        public CommandId Command { get; private set; }
        public List<CityTarget> Completed { get; } = [];
        public List<int> Movies { get; } = [];
        public List<int> Ships { get; } = [];
        public string? FailText;
        public Func<CityNoticeTextKind, CityNoticeTextValues, string>? CityText;
        public bool Shown { get; set; }
        private OperationContext? current;
        public CityPresentationSession(int[]? maintenance = null)
        {
            OperationContext Context() => current ?? throw new InvalidOperationException("No active presentation scope");
            var gameplay = new SinglePlayerGameplayPresentation(Context, () => World.Multiplayer.LocalHuman,
                _ => 197, _ => throw new InvalidOperationException("Unexpected targeting"), () => { });
            F = new(maintenance: maintenance, data: new(Runtime.Process, World), presentation: gameplay.Effects);
            Presentation = gameplay.Cities(() => Shown,
                (city, _) => Completed.Add(city), Ships.Add, Movies.Add);
            Turns = new(World, Runtime.Process, F.Game.F.Life.Random, F.Game.Services, GameplayContent.Builtin.Values, "Food", Presentation.Effects);
        }
        public void Start(Func<IContinuation>? create = null, int owner = 1)
        {
            IContinuation? child = null;
            Runtime.RegisterCommand(new(new(1, "test.city-presentation", "City turn presentation", AccessClass.Player, new([]), new([])),
                (_, _, _) => new(), _ => new TestContinuation((context, input) =>
                {
                    current = context with
                    {
                        CityNoticeText = CityText is null ? null : (kind, values) => CityText(kind, values),
                        Notify = (recipient, text) =>
                    {
                        context.Notify!(recipient, text);
                        if (FailText is not null && text.Contains(FailText, StringComparison.Ordinal)) { throw new IOException("Notice unavailable"); }
                    }
                    };
                    try
                    {
                        child ??= create?.Invoke() ?? Turns.Begin(owner, c => new((ulong)c),
                            _ => throw new InvalidOperationException("Unexpected intelligence"), "pass");
                        return child.Resume(context, input);
                    }
                    finally { current = null; }
                }, () => child?.Dispose())));
            Runtime.BeginClientSession(F.Game.F.Life.Random, new(3, "city-presentation"));
            Owner = SessionClient(Runtime); Other = SessionClient(Runtime, 2); Initiator = SessionClient(Runtime, 3);
            Command = Initiator.Submit(new("test.city-presentation", new([]))).Correlation.Command; Advance();
        }
        public void Advance()
        {
            Equal(true, Runtime.AdvanceOne());
            for (int i = 0; i < 100 && Result.Status == CommandStatus.Pending; ++i) { Equal(true, Runtime.AdvanceOne()); }
            Equal(false, Result.Status == CommandStatus.Pending);
        }
        public CommandUpdate Result => RequiredResult(Initiator, Command);
        public string[] Notices(IPlayerClient player) => player.ObserveNotices()!.Items.Select(n => n.Text).ToArray();
        public void Done()
        {
            Equal(false, Runtime.AdvanceOne()); Equal(0, Notices(Initiator).Length);
            F.Game.F.Consumed(); Throws<InvalidOperationException>(Presentation.Publish);
        }
        public void Dispose() => Runtime.Dispose();
    }

    // C06/F04: real building/unit production under a different command initiator; no private entity effects escape.
    private static void CityTurnPresentationProductionPrivacy()
    {
        using var s = new CityPresentationSession(); var w = s.World;
        s.Shown = true; Equal(true, s.Presentation.WindowShown);
        s.F.Data.Rules.Improvements[BuildingIds.Temple] = s.F.Data.Rules.Improvements[BuildingIds.Temple] with { Identity = new("temple", "Garden Hall") };
        w.Entities.Cities.Storage[2].Production = -BuildingIds.Temple; w.Entities.Cities.Storage[2].ShieldBox = 20;
        w.Entities.Cities.Storage[0].Production = 4; w.Entities.Cities.Storage[0].ShieldBox = 100;
        s.Start(); Equal(CommandStatus.Completed, s.Result.Status);
        Equal(true, BuildingQueries.HasBuilding(w, new(2), BuildingIds.Temple)); Equal(1, w.Entities.Units.End);
        Equal(true, s.Notices(s.Owner).Any(n => n.Contains("City 2: Completed Garden Hall", StringComparison.Ordinal)));
        Equal(0, s.Notices(s.Other).Length);
        Equal(false, s.Result.Committed.Any(e => e.Name is "unit.produced" or "city.production_spent"));
        Sequence(new[] { 2, 0 }, s.Completed.Select(c => (int)c.Slot.Value));
        Equal(false, w.Production.CivilizationTurnInProgress); s.Done();
    }

    // C05/C08: famine precedes removal; upkeep notice failure preserves loss and credit and the later city tail.
    private static void CityTurnPresentationFamineAndMaintenance()
    {
        foreach (bool fail in new[] { false, true })
        {
            using var s = new CityPresentationSession([0]); var w = s.World;
            w.Entities.Cities.Storage[2].Size = 1; w.Entities.Cities.Storage[2].FoodBox = -1;
            BuildingQueries.SetBuilding(w, new(0), BuildingIds.Temple, true);
            s.F.Data.Rules.Improvements[BuildingIds.Temple] = new() { Identity = new("temple", "Garden Hall"), CostRows = 2, Upkeep = 255 };
            w.Civilizations[1].Gold = 0;
            if (fail) { s.FailText = "Unable to pay upkeep"; }
            s.Start(); Equal(fail ? CommandStatus.Failed : CommandStatus.Completed, s.Result.Status);
            if (fail) { Equal("city_maintenance_presentation_failed", s.Result.Code); }
            Equal(false, w.Entities.Cities.Storage[2].Token.Occupied);
            Equal(false, BuildingQueries.HasBuilding(w, new(0), BuildingIds.Temple)); Equal(20, w.Civilizations[1].Gold);
            var notices = s.Notices(s.Owner);
            Equal(true, notices.Any(n => n.Contains("City 2: Food shortages", StringComparison.Ordinal)));
            Equal(true, notices.Any(n => n.Contains("Garden Hall. It was sold for 20 gold", StringComparison.Ordinal)));
            Equal(0, s.Notices(s.Other).Length); Equal(0, s.Completed.Single().Slot.Value);
            Equal(false, w.Calculation.Processing); s.Done();
        }
    }

    // C06: a foreign wonder has an explicit public announcement, while ordinary foreign city production stays private.
    private static void CityTurnPresentationForeignCompletion()
    {
        foreach (bool wonder in new[] { false, true })
        {
            using var s = new CityPresentationSession([]); var w = s.World;
            int item = wonder ? BuildingIds.Capitalization + 1 + WonderIds.Pyramids : BuildingIds.Temple;
            w.Names[2].Adjective = "River"; w.Entities.Cities.Storage[1].Name = "Hidden Harbor";
            w.Entities.Cities.Storage[1].Production = (sbyte)-item; w.Entities.Cities.Storage[1].ShieldBox = 100;
            s.F.Data.Rules.Improvements[item] = new() { Identity = new("custom", wonder ? "Great Observatory" : "Garden Hall"), CostRows = 2, Prerequisite = AdvanceReference.None };
            w.Civilizations[2].ContinentPolicy[w.Map.TileAt(w.Entities.Cities.Storage[1].Position).Region] = 5;
            s.Start(owner: 2); Equal(CommandStatus.Completed, s.Result.Status);
            if (wonder) { Equal((short)1, w.Globals.WonderCity[WonderIds.Pyramids]); }
            else { Equal(true, BuildingQueries.HasBuilding(w, new(1), BuildingIds.Temple)); }
            Equal(wonder ? 1 : 0, s.Notices(s.Owner).Count(n => n.Contains("completed Great Observatory in Hidden Harbor", StringComparison.Ordinal)));
            Equal(0, s.Completed.Count); Equal(0, s.Notices(s.Other).Length); s.Done();
        }
    }

    // C06/V07: actual structural/component construction retains its private part choice; no synchronous presenter choice.
    private static void CityTurnPresentationSpaceshipChoice()
    {
        using var s = new CityPresentationSession(); var w = s.World;
        w.Entities.Cities.Storage[2].Production = -BuildingIds.Component; w.Entities.Cities.Storage[2].ShieldBox = 20;
        s.F.Data.Rules.Improvements[BuildingIds.Component] = new() { Identity = new("component", "Engine Assembly"), CostRows = 2 };
        s.Start(); Equal(CommandStatus.AwaitingInteraction, s.Result.Status);
        var choice = RequiredInteraction(s.Owner, s.Command); Equal(null, s.Result.Interaction);
        Equal(false, s.Runtime.AdvanceOne()); Equal(choice, RequiredInteraction(s.Owner, s.Command));
        Equal(false, s.Initiator.Reply(choice, 0).Accepted); Equal(true, s.Owner.Reply(choice, 0).Accepted); s.Advance();
        Equal(CommandStatus.Completed, s.Result.Status); Equal((short)1, w.Civilizations[1].SpaceshipParts[1]);
        Equal(true, s.Notices(s.Owner).Any(n => n.Contains("Engine Assembly", StringComparison.Ordinal)));
        Equal(0, s.Notices(s.Other).Length); Equal(0, s.Ships.Count); s.Done();
    }

    // Retained completion data survives the producing city's deletion and later slot reuse.
    private static void CityTurnPresentationRemovedCitySnapshot()
    {
        var f = new UnitProductionFixture(); f.Data.AddCity(1, 1, new(20, 10));
        f.World.Civilizations[1].CityCount = 2; f.Abandon = true;
        f.Data.Rules.Units[4] = f.Data.Rules.Units[4] with { Role = RuleRole.Settle };
        f.City.Name = "Old Town"; f.City.Size = 1; f.City.ShieldBox = 16;
        var target = new CityTarget(new(0), f.City.Token);
        Equal(UnitProductionOutcome.CityDisbanded, f.Run().Outcome);
        var notice = f.BuiltNotices.Single(); Equal(target, notice.City); Equal(1, notice.Owner); Equal("Old Town", notice.CityName);
        f.Lifecycle.Random.RequireChoicesConsumed();
        using var s = new CityPresentationSession([]);
        s.World.Entities.Cities.Storage[0].Owner = new(2); s.World.Entities.Cities.Storage[0].Name = "Replacement City";
        s.F.Data.Rules.Units[4] = s.F.Data.Rules.Units[4] with { Identity = new("settler", "Pioneers") };
        s.Start(() => new TestContinuation((_, _) => { s.Presentation.Built(notice); return new(); }));
        Equal(CommandStatus.Completed, s.Result.Status); Sequence(new[] { "Old Town: Completed Pioneers." }, s.Notices(s.Owner));
        Equal(0, s.Notices(s.Other).Length); s.Done();
    }
}
