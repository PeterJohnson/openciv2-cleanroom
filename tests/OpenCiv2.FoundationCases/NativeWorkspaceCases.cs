using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Native v1 format; authored retained values deliberately include dead slots, signed
    // arithmetic edges and data left by completed operations. This is not original-game evidence.
    private static void NativeWorkspaceOwnedRoundTrip()
    {
        var source = new GameState(new());
        source.CityDeletionActive = source.TurnLoopActive = source.UnitMovementActive = true;
        source.PendingEndReason = EndReason.Retirement; source.SpaceshipWinner = int.MinValue;
        source.MovementMode = MovementMode.MoveUnits; source.UnitTotals[7] = int.MaxValue;
        source.UnitStacks.Suppression = -23; source.UnitStacks.BottomReply = int.MinValue;
        source.UnitStacks.AttachActive = source.UnitStacks.LiftActive = true;
        source.UnitDeletion.DestroyActive = true; source.UnitDeletion.Reply = 913;
        source.Mood.City = new(ushort.MaxValue); source.Mood.Happy = int.MaxValue; source.Mood.Unhappy = -51;
        var city = source.Calculation;
        for (int i = 0; i < 25; ++i) { city.Availability[i] = (TileAvailability)(255 - i); }
        for (int i = 0; i < 3; ++i) { city.TileYield[i] = i - 31; city.Totals[i] = i + 41; city.RouteTrade[i] = i + 67; }
        for (int i = 0; i < 5; ++i) { city.HistoryHappy[i] = (byte)(23 + i); city.HistoryUnhappy[i] = (byte)(34 + i); city.HistoryExcess[i] = (byte)(45 + i); }
        city.Processing = city.ApplyYield = city.WorkersOverflow = city.JobFound = true;
        city.CapitalCity = new(65534); city.FoodPartner = null; city.JobPosition = new(int.MinValue, int.MaxValue);
        city.CapitalDistance = -937; city.BuildingContent = int.MinValue; city.Tax = 83;
        for (int i = 0; i < 4; ++i) { source.HumanWonders.Minimum[i] = i - 5; source.HumanWonders.Maximum[i] = i + 99; }
        source.Spaceship.Mass = 81; source.Spaceship.ProjectedArrival = -2000;
        source.Score.ScenarioPoints = -123; source.Score.Rating = int.MaxValue; source.Score.ObjectiveOutcome = ObjectiveOutcome.MarginalDefeat;
        var dip = source.Diplomacy;
        dip.SelectedPair = (-3, 15); dip.Attitude = -71; dip.InitialEvaluationDone = dip.AskedEmissary = true;
        dip.Intrusions = new(new(42), -4, 17, 190, -991); dip.WarTarget = 0; dip.WantedTechnology = int.MinValue;
        dip.GiftsThisMeeting = 918; dip.HadCeasefire = true;
        for (int i = 0; i < 8; ++i) { dip.RecentPeace[i] = i % 2 == 0; }
        source.Espionage.LastMission = CityMission.Incite;
        source.Production.SavedCategory = ProductionCategory.Buildings; source.Production.SavedStock = 1234;
        source.Production.CompletedImprovement = -1; source.Production.CivilizationTurnInProgress = true;
        for (int c = 0; c < 8; ++c) for (int w = 0; w < 28; ++w)
        { source.Production.WonderNotices[c][w] = new() { Started = (c + w) % 2 == 0, Abandoned = w % 3 == 0 }; }
        var bytes = NativeWorkspaceCodec.Encode(source);
        Sequence("OC2WRK01"u8.ToArray(), bytes[..8]);
        Sequence(new byte[] { 1, 1, 0, 1, 5, 0, 0, 0, 0, 0, 0, 128, 1, 0, 0, 0 }, bytes[8..24]);
        var decoded = NativeWorkspaceCodec.Decode(bytes); var first = new GameState(new()); var second = new GameState(new());
        first.Globals.Turn = 99; first.Scenario.Name = "世界";
        decoded.Apply(first); decoded.Apply(second);
        Sequence(bytes, NativeWorkspaceCodec.Encode(first)); Sequence(bytes, NativeWorkspaceCodec.Encode(second));
        Equal((short)99, first.Globals.Turn); Equal("世界", first.Scenario.Name); Equal(false, first.Map.Allocated);
        first.Calculation.Totals[0] = -1; first.Production.WonderNotices[7][27] = default;
        first.Paths.Goal = new(2, 3); source.Calculation.Tax = 0; Array.Clear(bytes);
        Equal(41, second.Calculation.Food); Equal(83, second.Calculation.Tax);
        decoded.Apply(first); Sequence(NativeWorkspaceCodec.Encode(second), NativeWorkspaceCodec.Encode(first));
        var empty = new GameState(new()); NativeWorkspaceCodec.Decode(NativeWorkspaceCodec.Encode(empty)).Apply(first);
        Equal(null, first.Mood.City); Equal(null, first.Diplomacy.SelectedPair); Equal(null, first.Espionage.LastMission);
        Sequence(NativeWorkspaceCodec.Encode(empty), NativeWorkspaceCodec.Encode(first));
    }

    // Actual U03 stale-goal cache reuse must survive a native component round trip.
    private static void NativeWorkspacePathContinuation()
    {
        var source = new PathFixture(); Equal(-1, source.Run(25)); Equal(25, source.State.ResultCost);
        var state = source.State.Capture(); var bytes = NativeWorkspaceCodec.Encode(source.Data.World);
        var target = new PathFixture(); NativeWorkspaceCodec.Decode(bytes).Apply(target.Data.World);
        Equal(state, target.State.Capture());
        foreach (var f in new[] { source, target })
        {
            f.Data.Rules.Terrain[(int)Terrain.Grassland] = new() { MovementCost = 7 };
            Equal(1, f.Run(1)); Equal(0, f.State.ResultCost); Equal(state.Head, f.State.Head); Equal(state.Tail, f.State.Tail);
            f.State.Goal = f.Middle; Equal(1, f.Run()); Equal(85, f.State.ResultCost);
        }
        Equal(source.State.Capture(), target.State.Capture());
        var before = target.State.Capture();
        Throws<ArgumentException>(() => target.State.Restore(before with { Costs = new([]) }));
        Equal(before, target.State.Capture());
        target.State.Restore(state); Equal(state, target.State.Capture());
        source.State.Costs[0] = int.MinValue; source.State.Queue[0] = new(int.MaxValue, -999);
        Equal(false, source.State.Capture() == state); Equal(state, target.State.Capture());
    }

    private static void NativeWorkspaceCodecAdmission()
    {
        var source = new GameState(new()); source.Calculation.Tax = 73;
        byte[] valid = NativeWorkspaceCodec.Encode(source);
        static byte[] Seal(byte[] body) => [.. body, .. SHA256.HashData(body)];
        foreach (int length in new[] { 0, 8, 39, valid.Length - 1 })
        { var truncated = valid[..length]; Throws<InvalidDataException>(() => NativeWorkspaceCodec.Decode(truncated)); }
        var corrupt = valid.ToArray(); corrupt[17] ^= 1;
        Throws<InvalidDataException>(() => NativeWorkspaceCodec.Decode(corrupt));
        var body = valid[..^32]; body[8] = 2;
        Throws<InvalidDataException>(() => NativeWorkspaceCodec.Decode(Seal(body)));
        body = valid[..^32]; body[7] = (byte)'2';
        Throws<InvalidDataException>(() => NativeWorkspaceCodec.Decode(Seal(body)));
        Throws<InvalidDataException>(() => NativeWorkspaceCodec.Decode(Seal([.. valid[..^32], 0])));
        Throws<InvalidDataException>(() => NativeWorkspaceCodec.Decode(Seal(valid[..^33])));
        Throws<InvalidDataException>(() => NativeWorkspaceCodec.Decode(new byte[NativeWorkspaceCodec.MaximumBytes + 1]));
        Equal(73, source.Calculation.Tax); Sequence(valid, NativeWorkspaceCodec.Encode(source));
    }
}
