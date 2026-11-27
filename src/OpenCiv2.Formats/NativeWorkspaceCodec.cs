using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

/// <summary>Owned decoded workspaces; no mutable storage escapes. Apply installs only the
/// declared retained fields, never entities, map, rules, events, RNG or continuation stacks.</summary>
public sealed class NativeWorldWorkspaces
{
    private readonly GameState retained;
    internal NativeWorldWorkspaces(GameState retained) => this.retained = retained;
    public void Apply(GameState target) => NativeWorkspaceCodec.Apply(retained, target);
}

/// <summary>Version 1 native retained-world component. Explicit little-endian fields and
/// canonical optional tags, independent of CLR layout. The enclosing owner must bind this
/// to its exact world/content and restore only between supported continuation steps.</summary>
public static class NativeWorkspaceCodec
{
    public const int MaximumBytes = 64 * 1024;
    private static ReadOnlySpan<byte> Magic => "OC2WRK01"u8;

    public static byte[] Encode(GameState world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var output = new ByteWriter();
        output.Append(Magic);
        Write(output, world);
        WritePath(output, world.Paths.Capture());
        if (output.Count + 32 > MaximumBytes)
        { throw new InvalidDataException("Native workspace budget exceeded"); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static NativeWorldWorkspaces Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 40 or > MaximumBytes || !bytes.StartsWith(Magic))
        { throw new InvalidDataException("Unsupported native workspace component"); }
        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Native workspace integrity failure"); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            var staged = new GameState(new());
            Read(ref input, staged);
            staged.Paths.Restore(ReadPath(ref input));
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing native workspace bytes"); }
            return new(staged);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native workspace component", error); }
    }

    internal static void Apply(GameState source, GameState target)
    {
        ArgumentNullException.ThrowIfNull(target);
        // Allocate the owned path copy before any installation. The remaining copies have fixed backing.
        var path = source.Paths.Capture();
        target.CityDeletionActive = source.CityDeletionActive;
        target.TurnLoopActive = source.TurnLoopActive;
        target.PlayerPhaseActive = source.PlayerPhaseActive;
        target.UnitMovementActive = source.UnitMovementActive;
        target.PendingEndReason = source.PendingEndReason;
        target.SpaceshipWinner = source.SpaceshipWinner;
        target.MovementMode = source.MovementMode;
        for (int c = 0; c < 8; ++c)
        { target.UnitTotals[c] = source.UnitTotals[c]; }
        target.UnitStacks.Suppression = source.UnitStacks.Suppression;
        target.UnitStacks.DetachReply = source.UnitStacks.DetachReply;
        target.UnitStacks.AttachReply = source.UnitStacks.AttachReply;
        target.UnitStacks.RelocateReply = source.UnitStacks.RelocateReply;
        target.UnitStacks.BottomReply = source.UnitStacks.BottomReply;
        target.UnitStacks.AnimationActive = source.UnitStacks.AnimationActive;
        target.UnitStacks.DetachActive = source.UnitStacks.DetachActive;
        target.UnitStacks.AttachActive = source.UnitStacks.AttachActive;
        target.UnitStacks.RelocateActive = source.UnitStacks.RelocateActive;
        target.UnitStacks.BottomActive = source.UnitStacks.BottomActive;
        target.UnitStacks.CargoActive = source.UnitStacks.CargoActive;
        target.UnitStacks.LiftActive = source.UnitStacks.LiftActive;
        target.UnitDeletion.Active = source.UnitDeletion.Active;
        target.UnitDeletion.CargoActive = source.UnitDeletion.CargoActive;
        target.UnitDeletion.DestroyActive = source.UnitDeletion.DestroyActive;
        target.UnitDeletion.Reply = source.UnitDeletion.Reply;
        target.Mood.City = source.Mood.City;
        target.Mood.Happy = source.Mood.Happy;
        target.Mood.Unhappy = source.Mood.Unhappy;
        for (int i = 0; i < 25; ++i)
        { target.Calculation.Availability[i] = source.Calculation.Availability[i]; }
        for (int i = 0; i < 3; ++i)
        { target.Calculation.TileYield[i] = source.Calculation.TileYield[i]; }
        for (int i = 0; i < 3; ++i)
        { target.Calculation.Totals[i] = source.Calculation.Totals[i]; }
        for (int i = 0; i < 3; ++i)
        { target.Calculation.RouteTrade[i] = source.Calculation.RouteTrade[i]; }
        for (int i = 0; i < 5; ++i)
        { target.Calculation.HistoryHappy[i] = source.Calculation.HistoryHappy[i]; }
        for (int i = 0; i < 5; ++i)
        { target.Calculation.HistoryUnhappy[i] = source.Calculation.HistoryUnhappy[i]; }
        for (int i = 0; i < 5; ++i)
        { target.Calculation.HistoryExcess[i] = source.Calculation.HistoryExcess[i]; }
        target.Calculation.Unassigned = source.Calculation.Unassigned;
        target.Calculation.SpecialistCount = source.Calculation.SpecialistCount;
        target.Calculation.SupportedSettlers = source.Calculation.SupportedSettlers;
        target.Calculation.SettlerFood = source.Calculation.SettlerFood;
        target.Calculation.ShieldSupport = source.Calculation.ShieldSupport;
        target.Calculation.JobPriority = source.Calculation.JobPriority;
        target.Calculation.FoodRows = source.Calculation.FoodRows;
        target.Calculation.ShieldRows = source.Calculation.ShieldRows;
        target.Calculation.SupportedUnits = source.Calculation.SupportedUnits;
        target.Calculation.AggressiveUnits = source.Calculation.AggressiveUnits;
        target.Calculation.HomeAttackUnits = source.Calculation.HomeAttackUnits;
        target.Calculation.CapitalDistance = source.Calculation.CapitalDistance;
        target.Calculation.CapitalLink = source.Calculation.CapitalLink;
        target.Calculation.FoodOut = source.Calculation.FoodOut;
        target.Calculation.FoodIn = source.Calculation.FoodIn;
        target.Calculation.PollutionDivisor = source.Calculation.PollutionDivisor;
        target.Calculation.PopulationFactor = source.Calculation.PopulationFactor;
        target.Calculation.Pollution = source.Calculation.Pollution;
        target.Calculation.ShieldWaste = source.Calculation.ShieldWaste;
        target.Calculation.TradeCorruption = source.Calculation.TradeCorruption;
        target.Calculation.Luxury = source.Calculation.Luxury;
        target.Calculation.Science = source.Calculation.Science;
        target.Calculation.Tax = source.Calculation.Tax;
        target.Calculation.BuildingContent = source.Calculation.BuildingContent;
        target.Calculation.ExcessUnhappy = source.Calculation.ExcessUnhappy;
        target.Calculation.MartialLaw = source.Calculation.MartialLaw;
        target.Calculation.WorkersOverflow = source.Calculation.WorkersOverflow;
        target.Calculation.Processing = source.Calculation.Processing;
        target.Calculation.Reallocating = source.Calculation.Reallocating;
        target.Calculation.ApplyYield = source.Calculation.ApplyYield;
        target.Calculation.JobFound = source.Calculation.JobFound;
        target.Calculation.JobPosition = source.Calculation.JobPosition;
        target.Calculation.CapitalCity = source.Calculation.CapitalCity;
        target.Calculation.FoodPartner = source.Calculation.FoodPartner;
        for (int i = 0; i < 4; ++i)
        { target.HumanWonders.Minimum[i] = source.HumanWonders.Minimum[i]; }
        for (int i = 0; i < 4; ++i)
        { target.HumanWonders.Maximum[i] = source.HumanWonders.Maximum[i]; }
        target.Spaceship.Mass = source.Spaceship.Mass;
        target.Spaceship.Support = source.Spaceship.Support;
        target.Spaceship.Energy = source.Spaceship.Energy;
        target.Spaceship.Fuel = source.Spaceship.Fuel;
        target.Spaceship.FlightTime = source.Spaceship.FlightTime;
        target.Spaceship.Success = source.Spaceship.Success;
        target.Spaceship.ProjectedArrival = source.Spaceship.ProjectedArrival;
        target.Score.Citizens = source.Score.Citizens;
        target.Score.Wonders = source.Score.Wonders;
        target.Score.SpaceshipInFlight = source.Score.SpaceshipInFlight;
        target.Score.SpaceshipArrived = source.Score.SpaceshipArrived;
        target.Score.Pollution = source.Score.Pollution;
        target.Score.Peace = source.Score.Peace;
        target.Score.FutureTechs = source.Score.FutureTechs;
        target.Score.BarbarianBonus = source.Score.BarbarianBonus;
        target.Score.Total = source.Score.Total;
        target.Score.ConquestBonus = source.Score.ConquestBonus;
        target.Score.ScenarioPoints = source.Score.ScenarioPoints;
        target.Score.TotalObjectives = source.Score.TotalObjectives;
        target.Score.ObjectiveCivValue = source.Score.ObjectiveCivValue;
        target.Score.CivObjectives = source.Score.CivObjectives;
        target.Score.TitleIndex = source.Score.TitleIndex;
        target.Score.Rating = source.Score.Rating;
        target.Score.ObjectiveOutcome = source.Score.ObjectiveOutcome;
        target.Diplomacy.SelectedPair = source.Diplomacy.SelectedPair;
        target.Diplomacy.Attitude = source.Diplomacy.Attitude;
        target.Diplomacy.EmissaryResponse = source.Diplomacy.EmissaryResponse;
        target.Diplomacy.Fear = source.Diplomacy.Fear;
        target.Diplomacy.Demand = source.Diplomacy.Demand;
        target.Diplomacy.RequestMode = source.Diplomacy.RequestMode;
        target.Diplomacy.PeaceInclination = source.Diplomacy.PeaceInclination;
        target.Diplomacy.LastContact = source.Diplomacy.LastContact;
        target.Diplomacy.NearbyUnits = source.Diplomacy.NearbyUnits;
        target.Diplomacy.CapturedCities = source.Diplomacy.CapturedCities;
        target.Diplomacy.GiftsThisMeeting = source.Diplomacy.GiftsThisMeeting;
        for (int c = 0; c < 8; ++c)
        { target.Diplomacy.RecentPeace[c] = source.Diplomacy.RecentPeace[c]; }
        target.Diplomacy.Intrusions = source.Diplomacy.Intrusions;
        target.Diplomacy.OpeningEvaluationActive = source.Diplomacy.OpeningEvaluationActive;
        target.Diplomacy.InitialEvaluationDone = source.Diplomacy.InitialEvaluationDone;
        target.Diplomacy.MeetingActive = source.Diplomacy.MeetingActive;
        target.Diplomacy.AskedEmissary = source.Diplomacy.AskedEmissary;
        target.Diplomacy.AiMeetingActive = source.Diplomacy.AiMeetingActive;
        target.Diplomacy.RaceThreat = source.Diplomacy.RaceThreat;
        target.Diplomacy.OutranksTarget = source.Diplomacy.OutranksTarget;
        target.Diplomacy.TargetIsLeader = source.Diplomacy.TargetIsLeader;
        target.Diplomacy.Aggressive = source.Diplomacy.Aggressive;
        target.Diplomacy.InitiallyAggressive = source.Diplomacy.InitiallyAggressive;
        target.Diplomacy.SuppressedAggression = source.Diplomacy.SuppressedAggression;
        target.Diplomacy.DeclareWar = source.Diplomacy.DeclareWar;
        target.Diplomacy.HadCeasefire = source.Diplomacy.HadCeasefire;
        target.Diplomacy.WarTarget = source.Diplomacy.WarTarget;
        target.Diplomacy.StrongestEnemy = source.Diplomacy.StrongestEnemy;
        target.Diplomacy.WeakestEnemy = source.Diplomacy.WeakestEnemy;
        target.Diplomacy.BestTechnology = source.Diplomacy.BestTechnology;
        target.Diplomacy.SecondTechnology = source.Diplomacy.SecondTechnology;
        target.Diplomacy.WantedTechnology = source.Diplomacy.WantedTechnology;
        target.Espionage.LastMission = source.Espionage.LastMission;
        target.Production.SavedCategory = source.Production.SavedCategory;
        target.Production.SavedStock = source.Production.SavedStock;
        target.Production.CompletedImprovement = source.Production.CompletedImprovement;
        target.Production.CivilizationTurnInProgress = source.Production.CivilizationTurnInProgress;
        for (int c = 0; c < 8; ++c)
        {
            for (int w = 0; w < 28; ++w)
            { target.Production.WonderNotices[c][w].Started = source.Production.WonderNotices[c][w].Started; }
        }

        for (int c = 0; c < 8; ++c)
        {
            for (int w = 0; w < 28; ++w)
            { target.Production.WonderNotices[c][w].Abandoned = source.Production.WonderNotices[c][w].Abandoned; }
        }

        target.Paths.Restore(path);
    }

    private static void Write(ByteWriter output, GameState world)
    {
        Flag(output, world.CityDeletionActive);
        Flag(output, world.TurnLoopActive);
        Flag(output, world.PlayerPhaseActive);
        Flag(output, world.UnitMovementActive);
        output.I32((int)world.PendingEndReason);
        output.I32(world.SpaceshipWinner);
        output.I32((int)world.MovementMode);
        for (int c = 0; c < 8; ++c)
        { output.I32(world.UnitTotals[c]); }
        output.I32(world.UnitStacks.Suppression);
        output.I32(world.UnitStacks.DetachReply);
        output.I32(world.UnitStacks.AttachReply);
        output.I32(world.UnitStacks.RelocateReply);
        output.I32(world.UnitStacks.BottomReply);
        Flag(output, world.UnitStacks.AnimationActive);
        Flag(output, world.UnitStacks.DetachActive);
        Flag(output, world.UnitStacks.AttachActive);
        Flag(output, world.UnitStacks.RelocateActive);
        Flag(output, world.UnitStacks.BottomActive);
        Flag(output, world.UnitStacks.CargoActive);
        Flag(output, world.UnitStacks.LiftActive);
        Flag(output, world.UnitDeletion.Active);
        Flag(output, world.UnitDeletion.CargoActive);
        Flag(output, world.UnitDeletion.DestroyActive);
        output.I32(world.UnitDeletion.Reply);
        City(output, world.Mood.City);
        output.I32(world.Mood.Happy);
        output.I32(world.Mood.Unhappy);
        for (int i = 0; i < 25; ++i)
        { output.U8((byte)world.Calculation.Availability[i]); }
        for (int i = 0; i < 3; ++i)
        { output.I32(world.Calculation.TileYield[i]); }
        for (int i = 0; i < 3; ++i)
        { output.I32(world.Calculation.Totals[i]); }
        for (int i = 0; i < 3; ++i)
        { output.I32(world.Calculation.RouteTrade[i]); }
        for (int i = 0; i < 5; ++i)
        { output.U8(world.Calculation.HistoryHappy[i]); }
        for (int i = 0; i < 5; ++i)
        { output.U8(world.Calculation.HistoryUnhappy[i]); }
        for (int i = 0; i < 5; ++i)
        { output.U8(world.Calculation.HistoryExcess[i]); }
        output.I32(world.Calculation.Unassigned);
        output.I32(world.Calculation.SpecialistCount);
        output.I32(world.Calculation.SupportedSettlers);
        output.I32(world.Calculation.SettlerFood);
        output.I32(world.Calculation.ShieldSupport);
        output.I32(world.Calculation.JobPriority);
        output.I32(world.Calculation.FoodRows);
        output.I32(world.Calculation.ShieldRows);
        output.I32(world.Calculation.SupportedUnits);
        output.I32(world.Calculation.AggressiveUnits);
        output.I32(world.Calculation.HomeAttackUnits);
        output.I32(world.Calculation.CapitalDistance);
        output.I32(world.Calculation.CapitalLink);
        output.I32(world.Calculation.FoodOut);
        output.I32(world.Calculation.FoodIn);
        output.I32(world.Calculation.PollutionDivisor);
        output.I32(world.Calculation.PopulationFactor);
        output.I32(world.Calculation.Pollution);
        output.I32(world.Calculation.ShieldWaste);
        output.I32(world.Calculation.TradeCorruption);
        output.I32(world.Calculation.Luxury);
        output.I32(world.Calculation.Science);
        output.I32(world.Calculation.Tax);
        output.I32(world.Calculation.BuildingContent);
        output.I32(world.Calculation.ExcessUnhappy);
        output.I32(world.Calculation.MartialLaw);
        Flag(output, world.Calculation.WorkersOverflow);
        Flag(output, world.Calculation.Processing);
        Flag(output, world.Calculation.Reallocating);
        Flag(output, world.Calculation.ApplyYield);
        Flag(output, world.Calculation.JobFound);
        Point(output, world.Calculation.JobPosition);
        City(output, world.Calculation.CapitalCity);
        City(output, world.Calculation.FoodPartner);
        for (int i = 0; i < 4; ++i)
        { output.I32(world.HumanWonders.Minimum[i]); }
        for (int i = 0; i < 4; ++i)
        { output.I32(world.HumanWonders.Maximum[i]); }
        output.I32(world.Spaceship.Mass);
        output.I32(world.Spaceship.Support);
        output.I32(world.Spaceship.Energy);
        output.I32(world.Spaceship.Fuel);
        output.I32(world.Spaceship.FlightTime);
        output.I32(world.Spaceship.Success);
        output.I32(world.Spaceship.ProjectedArrival);
        output.I32(world.Score.Citizens);
        output.I32(world.Score.Wonders);
        output.I32(world.Score.SpaceshipInFlight);
        output.I32(world.Score.SpaceshipArrived);
        output.I32(world.Score.Pollution);
        output.I32(world.Score.Peace);
        output.I32(world.Score.FutureTechs);
        output.I32(world.Score.BarbarianBonus);
        output.I32(world.Score.Total);
        output.I32(world.Score.ConquestBonus);
        output.I32(world.Score.ScenarioPoints);
        output.I32(world.Score.TotalObjectives);
        output.I32(world.Score.ObjectiveCivValue);
        output.I32(world.Score.CivObjectives);
        output.I32(world.Score.TitleIndex);
        output.I32(world.Score.Rating);
        output.I32((int)world.Score.ObjectiveOutcome);
        Pair(output, world.Diplomacy.SelectedPair);
        output.I32(world.Diplomacy.Attitude);
        output.I32(world.Diplomacy.EmissaryResponse);
        output.I32(world.Diplomacy.Fear);
        output.I32(world.Diplomacy.Demand);
        output.I32(world.Diplomacy.RequestMode);
        output.I32(world.Diplomacy.PeaceInclination);
        output.I32(world.Diplomacy.LastContact);
        output.I32(world.Diplomacy.NearbyUnits);
        output.I32(world.Diplomacy.CapturedCities);
        output.I32(world.Diplomacy.GiftsThisMeeting);
        for (int c = 0; c < 8; ++c)
        { Flag(output, world.Diplomacy.RecentPeace[c]); }
        Intrusion(output, world.Diplomacy.Intrusions);
        Flag(output, world.Diplomacy.OpeningEvaluationActive);
        Flag(output, world.Diplomacy.InitialEvaluationDone);
        Flag(output, world.Diplomacy.MeetingActive);
        Flag(output, world.Diplomacy.AskedEmissary);
        Flag(output, world.Diplomacy.AiMeetingActive);
        Flag(output, world.Diplomacy.RaceThreat);
        Flag(output, world.Diplomacy.OutranksTarget);
        Flag(output, world.Diplomacy.TargetIsLeader);
        Flag(output, world.Diplomacy.Aggressive);
        Flag(output, world.Diplomacy.InitiallyAggressive);
        Flag(output, world.Diplomacy.SuppressedAggression);
        Flag(output, world.Diplomacy.DeclareWar);
        Flag(output, world.Diplomacy.HadCeasefire);
        OptionalInt(output, world.Diplomacy.WarTarget);
        OptionalInt(output, world.Diplomacy.StrongestEnemy);
        OptionalInt(output, world.Diplomacy.WeakestEnemy);
        OptionalInt(output, world.Diplomacy.BestTechnology);
        OptionalInt(output, world.Diplomacy.SecondTechnology);
        OptionalInt(output, world.Diplomacy.WantedTechnology);
        OptionalInt(output, world.Espionage.LastMission is { } mission ? (int)mission : null);
        output.I32((int)world.Production.SavedCategory);
        output.I32(world.Production.SavedStock);
        OptionalInt(output, world.Production.CompletedImprovement);
        Flag(output, world.Production.CivilizationTurnInProgress);
        for (int c = 0; c < 8; ++c)
        {
            for (int w = 0; w < 28; ++w)
            { Flag(output, world.Production.WonderNotices[c][w].Started); }
        }

        for (int c = 0; c < 8; ++c)
        {
            for (int w = 0; w < 28; ++w)
            { Flag(output, world.Production.WonderNotices[c][w].Abandoned); }
        }
    }

    private static void Read(ref ByteReader input, GameState world)
    {
        world.CityDeletionActive = Flag(ref input);
        world.TurnLoopActive = Flag(ref input);
        world.PlayerPhaseActive = Flag(ref input);
        world.UnitMovementActive = Flag(ref input);
        world.PendingEndReason = (EndReason)input.I32();
        world.SpaceshipWinner = input.I32();
        world.MovementMode = (MovementMode)input.I32();
        for (int c = 0; c < 8; ++c)
        { world.UnitTotals[c] = input.I32(); }
        world.UnitStacks.Suppression = input.I32();
        world.UnitStacks.DetachReply = input.I32();
        world.UnitStacks.AttachReply = input.I32();
        world.UnitStacks.RelocateReply = input.I32();
        world.UnitStacks.BottomReply = input.I32();
        world.UnitStacks.AnimationActive = Flag(ref input);
        world.UnitStacks.DetachActive = Flag(ref input);
        world.UnitStacks.AttachActive = Flag(ref input);
        world.UnitStacks.RelocateActive = Flag(ref input);
        world.UnitStacks.BottomActive = Flag(ref input);
        world.UnitStacks.CargoActive = Flag(ref input);
        world.UnitStacks.LiftActive = Flag(ref input);
        world.UnitDeletion.Active = Flag(ref input);
        world.UnitDeletion.CargoActive = Flag(ref input);
        world.UnitDeletion.DestroyActive = Flag(ref input);
        world.UnitDeletion.Reply = input.I32();
        world.Mood.City = City(ref input);
        world.Mood.Happy = input.I32();
        world.Mood.Unhappy = input.I32();
        for (int i = 0; i < 25; ++i)
        { world.Calculation.Availability[i] = (TileAvailability)input.U8(); }
        for (int i = 0; i < 3; ++i)
        { world.Calculation.TileYield[i] = input.I32(); }
        for (int i = 0; i < 3; ++i)
        { world.Calculation.Totals[i] = input.I32(); }
        for (int i = 0; i < 3; ++i)
        { world.Calculation.RouteTrade[i] = input.I32(); }
        for (int i = 0; i < 5; ++i)
        { world.Calculation.HistoryHappy[i] = input.U8(); }
        for (int i = 0; i < 5; ++i)
        { world.Calculation.HistoryUnhappy[i] = input.U8(); }
        for (int i = 0; i < 5; ++i)
        { world.Calculation.HistoryExcess[i] = input.U8(); }
        world.Calculation.Unassigned = input.I32();
        world.Calculation.SpecialistCount = input.I32();
        world.Calculation.SupportedSettlers = input.I32();
        world.Calculation.SettlerFood = input.I32();
        world.Calculation.ShieldSupport = input.I32();
        world.Calculation.JobPriority = input.I32();
        world.Calculation.FoodRows = input.I32();
        world.Calculation.ShieldRows = input.I32();
        world.Calculation.SupportedUnits = input.I32();
        world.Calculation.AggressiveUnits = input.I32();
        world.Calculation.HomeAttackUnits = input.I32();
        world.Calculation.CapitalDistance = input.I32();
        world.Calculation.CapitalLink = input.I32();
        world.Calculation.FoodOut = input.I32();
        world.Calculation.FoodIn = input.I32();
        world.Calculation.PollutionDivisor = input.I32();
        world.Calculation.PopulationFactor = input.I32();
        world.Calculation.Pollution = input.I32();
        world.Calculation.ShieldWaste = input.I32();
        world.Calculation.TradeCorruption = input.I32();
        world.Calculation.Luxury = input.I32();
        world.Calculation.Science = input.I32();
        world.Calculation.Tax = input.I32();
        world.Calculation.BuildingContent = input.I32();
        world.Calculation.ExcessUnhappy = input.I32();
        world.Calculation.MartialLaw = input.I32();
        world.Calculation.WorkersOverflow = Flag(ref input);
        world.Calculation.Processing = Flag(ref input);
        world.Calculation.Reallocating = Flag(ref input);
        world.Calculation.ApplyYield = Flag(ref input);
        world.Calculation.JobFound = Flag(ref input);
        world.Calculation.JobPosition = Point(ref input);
        world.Calculation.CapitalCity = City(ref input);
        world.Calculation.FoodPartner = City(ref input);
        for (int i = 0; i < 4; ++i)
        { world.HumanWonders.Minimum[i] = input.I32(); }
        for (int i = 0; i < 4; ++i)
        { world.HumanWonders.Maximum[i] = input.I32(); }
        world.Spaceship.Mass = input.I32();
        world.Spaceship.Support = input.I32();
        world.Spaceship.Energy = input.I32();
        world.Spaceship.Fuel = input.I32();
        world.Spaceship.FlightTime = input.I32();
        world.Spaceship.Success = input.I32();
        world.Spaceship.ProjectedArrival = input.I32();
        world.Score.Citizens = input.I32();
        world.Score.Wonders = input.I32();
        world.Score.SpaceshipInFlight = input.I32();
        world.Score.SpaceshipArrived = input.I32();
        world.Score.Pollution = input.I32();
        world.Score.Peace = input.I32();
        world.Score.FutureTechs = input.I32();
        world.Score.BarbarianBonus = input.I32();
        world.Score.Total = input.I32();
        world.Score.ConquestBonus = input.I32();
        world.Score.ScenarioPoints = input.I32();
        world.Score.TotalObjectives = input.I32();
        world.Score.ObjectiveCivValue = input.I32();
        world.Score.CivObjectives = input.I32();
        world.Score.TitleIndex = input.I32();
        world.Score.Rating = input.I32();
        world.Score.ObjectiveOutcome = (ObjectiveOutcome)input.I32();
        world.Diplomacy.SelectedPair = Pair(ref input);
        world.Diplomacy.Attitude = input.I32();
        world.Diplomacy.EmissaryResponse = input.I32();
        world.Diplomacy.Fear = input.I32();
        world.Diplomacy.Demand = input.I32();
        world.Diplomacy.RequestMode = input.I32();
        world.Diplomacy.PeaceInclination = input.I32();
        world.Diplomacy.LastContact = input.I32();
        world.Diplomacy.NearbyUnits = input.I32();
        world.Diplomacy.CapturedCities = input.I32();
        world.Diplomacy.GiftsThisMeeting = input.I32();
        for (int c = 0; c < 8; ++c)
        { world.Diplomacy.RecentPeace[c] = Flag(ref input); }
        world.Diplomacy.Intrusions = Intrusion(ref input);
        world.Diplomacy.OpeningEvaluationActive = Flag(ref input);
        world.Diplomacy.InitialEvaluationDone = Flag(ref input);
        world.Diplomacy.MeetingActive = Flag(ref input);
        world.Diplomacy.AskedEmissary = Flag(ref input);
        world.Diplomacy.AiMeetingActive = Flag(ref input);
        world.Diplomacy.RaceThreat = Flag(ref input);
        world.Diplomacy.OutranksTarget = Flag(ref input);
        world.Diplomacy.TargetIsLeader = Flag(ref input);
        world.Diplomacy.Aggressive = Flag(ref input);
        world.Diplomacy.InitiallyAggressive = Flag(ref input);
        world.Diplomacy.SuppressedAggression = Flag(ref input);
        world.Diplomacy.DeclareWar = Flag(ref input);
        world.Diplomacy.HadCeasefire = Flag(ref input);
        world.Diplomacy.WarTarget = OptionalInt(ref input);
        world.Diplomacy.StrongestEnemy = OptionalInt(ref input);
        world.Diplomacy.WeakestEnemy = OptionalInt(ref input);
        world.Diplomacy.BestTechnology = OptionalInt(ref input);
        world.Diplomacy.SecondTechnology = OptionalInt(ref input);
        world.Diplomacy.WantedTechnology = OptionalInt(ref input);
        world.Espionage.LastMission = (CityMission?)OptionalInt(ref input);
        world.Production.SavedCategory = (ProductionCategory)input.I32();
        world.Production.SavedStock = input.I32();
        world.Production.CompletedImprovement = OptionalInt(ref input);
        world.Production.CivilizationTurnInProgress = Flag(ref input);
        for (int c = 0; c < 8; ++c)
        {
            for (int w = 0; w < 28; ++w)
            { world.Production.WonderNotices[c][w].Started = Flag(ref input); }
        }

        for (int c = 0; c < 8; ++c)
        {
            for (int w = 0; w < 28; ++w)
            { world.Production.WonderNotices[c][w].Abandoned = Flag(ref input); }
        }
    }

    private static void Flag(ByteWriter output, bool value) => output.U8(value ? (byte)1 : (byte)0);
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Noncanonical workspace flag") };
    private static void Point(ByteWriter output, MapPoint value) { output.I32(value.X); output.I32(value.Y); }
    private static MapPoint Point(ref ByteReader input) => new(input.I32(), input.I32());
    private static void City(ByteWriter output, CitySlot? value)
    { Flag(output, value.HasValue); if (value is { } city) { output.U16(city.Value); } }
    private static CitySlot? City(ref ByteReader input) => Flag(ref input) ? new(input.U16()) : null;
    private static void OptionalInt(ByteWriter output, int? value)
    { Flag(output, value.HasValue); if (value is { } number) { output.I32(number); } }
    private static int? OptionalInt(ref ByteReader input) => Flag(ref input) ? input.I32() : null;
    private static void Pair(ByteWriter output, (int From, int To)? value)
    { Flag(output, value.HasValue); if (value is { } pair) { output.I32(pair.From); output.I32(pair.To); } }
    private static (int From, int To)? Pair(ref ByteReader input) => Flag(ref input) ? (input.I32(), input.I32()) : null;
    private static void Intrusion(ByteWriter output, BorderIntrusionSummary value)
    { City(output, value.SelectedCity); output.I32(value.Cities); output.I32(value.Units); output.I32(value.Weight); output.I32(value.RepeatOffenses); }
    private static BorderIntrusionSummary Intrusion(ref ByteReader input) =>
        new(City(ref input), input.I32(), input.I32(), input.I32(), input.I32());

    private static void WritePath(ByteWriter output, GenerationPathState path)
    {
        foreach (int value in path.Costs)
        { output.I32(value); }
        foreach (var value in path.Queue)
        { Point(output, value); }
        output.I32(path.Head);
        output.I32(path.Tail);
        Flag(output, path.CachedGoal.HasValue);
        if (path.CachedGoal is { } goal)
        { Point(output, goal); }
        Point(output, path.Goal);
        Point(output, path.CoarseStart);
        Point(output, path.GridCenter);
        output.I32(path.SelectedUnitType);
        output.I32(path.ResultCost);
        output.I32(path.Owner);
        Flag(output, path.UniformCost);
        Flag(output, path.RoadsOnly);
    }
    private static GenerationPathState ReadPath(ref ByteReader input)
    {
        var costs = new int[48 * 48];
        var queue = new MapPoint[48 * 48];
        for (int i = 0; i < costs.Length; ++i)
        { costs[i] = input.I32(); }
        for (int i = 0; i < queue.Length; ++i)
        { queue[i] = Point(ref input); }
        int head = input.I32(), tail = input.I32();
        MapPoint? cached = Flag(ref input) ? Point(ref input) : null;
        var goal = Point(ref input);
        var start = Point(ref input);
        var center = Point(ref input);
        int type = input.I32(), cost = input.I32(), owner = input.I32();
        bool uniform = Flag(ref input), roads = Flag(ref input);
        return new(new(costs), new(queue), head, tail, cached, goal, start, center, type, cost, owner, uniform, roads);
    }
}
