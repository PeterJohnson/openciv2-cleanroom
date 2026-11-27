using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void SetModifier(JsonNode document, RuleModifierSite site, int then, int otherwise = 0, JsonNode? when = null) =>
        document["modifiers"]![RuleBehaviorSites.Modifiers[(int)site]] = new JsonObject
        { ["when"] = when ?? JsonValue.Create(true), ["then"] = then, ["otherwise"] = otherwise };

    // C03/C04 share operands, not a precomputed subtotal or a normalization stage.
    private static void ModifierBehaviorCityContent()
    {
        foreach (var (building, site, value, expected) in new[] {
            (BuildingIds.Colosseum, RuleModifierSite.ColosseumTechnologyContent, 4, 7),
            (BuildingIds.Temple, RuleModifierSite.TempleMysticismContent, 4, 4),
            (BuildingIds.Temple, RuleModifierSite.TempleBurialContent, 5, 5),
            (BuildingIds.Temple, RuleModifierSite.TempleOracleFactor, 3, 6),
            (BuildingIds.Cathedral, RuleModifierSite.CathedralCommunismContent, 4, 6),
            (BuildingIds.Cathedral, RuleModifierSite.CathedralTheologyContent, 5, 6) })
        {
            var f = WorkingFixture(); var document = BehaviorDocument();
            SetModifier(document, site, value);
            document["requirements"]!["building.cathedral.technology"] = true;
            if (site == RuleModifierSite.TempleOracleFactor)
                f.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Mysticism).With(AdvanceIds.CeremonialBurial);
            BindBuildingBehavior(f.Rules, document); BuildingQueries.SetBuilding(f.World, new(0), building, true);
            f.World.Entities.Cities.Storage[0].Size = 30; f.World.Civilizations[1].CityCount = 1;
            f.World.Globals.HumanPlayers = CivilizationSet.Only(1); f.World.Globals.Difficulty = Difficulty.King;
            f.Rules.Cosmic = f.Rules.Cosmic with { UnhappinessCitySize = 7, UnhappinessEmpireSize = 14 };
            Economy(f).Distribute(new(0), 0); Equal(expected, f.World.Calculation.BuildingContent);
            new CityHappiness(f.World, f.Rules, f.Stacks).Calculate(new(0), 1);
            Equal(expected, f.World.Calculation.HistoryUnhappy[1] - f.World.Calculation.HistoryUnhappy[2]);
            f.World.Civilizations[1].Government = Government.Fundamentalism;
            Economy(f).Distribute(new(0), 0); Equal(expected, f.World.Calculation.Tax);
        }
        var live = WorkingFixture(); var changed = BehaviorDocument();
        SetModifier(changed, RuleModifierSite.TempleMysticismContent, 6, -2, RadioGate());
        changed["requirements"]!["building.cathedral.technology"] = RadioGate();
        BindBuildingBehavior(live.Rules, changed);
        BuildingQueries.SetBuilding(live.World, new(0), BuildingIds.Temple, true);
        BuildingQueries.SetBuilding(live.World, new(0), BuildingIds.Cathedral, true);
        Economy(live).Distribute(new(0), 0); Equal(-2, live.World.Calculation.BuildingContent);
        live.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        Economy(live).Distribute(new(0), 0); Equal(9, live.World.Calculation.BuildingContent);
        live.World.Civilizations[1].Advances = default;
        Economy(live).Distribute(new(0), 0); Equal(-2, live.World.Calculation.BuildingContent);
    }

    // Reached errors preserve incremental writes; signed operands wrap before normalization.
    private static void ModifierBehaviorCityFailurePrefixes()
    {
        var f = WorkingFixture(); var document = BehaviorDocument();
        SetModifier(document, RuleModifierSite.TempleMysticismContent, 2);
        SetModifier(document, RuleModifierSite.TempleBurialContent, 3, when: new JsonObject { ["hasActiveWonder"] = "wonder.oracle" });
        BindBuildingBehavior(f.Rules, document); BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Temple, true);
        f.World.Globals.WonderCity[WonderIds.Oracle] = short.MaxValue;
        Throws<ArgumentOutOfRangeException>(() => Economy(f).Distribute(new(0), 0));
        Equal(2, f.World.Calculation.BuildingContent);
        document = BehaviorDocument(); SetModifier(document, RuleModifierSite.ColosseumTechnologyContent, 1, when: new JsonObject { ["hasActiveWonder"] = "wonder.oracle" });
        BindBuildingBehavior(f.Rules, document); BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Colosseum, true);
        f.World.Entities.Cities.Storage[0].Size = 20;
        Throws<ArgumentOutOfRangeException>(() => new CityHappiness(f.World, f.Rules, f.Stacks).Calculate(new(0), 1));
        Equal(f.World.Calculation.HistoryUnhappy[1] - 3, f.World.Mood.Unhappy);
        document = BehaviorDocument(); SetModifier(document, RuleModifierSite.TempleMysticismContent, int.MaxValue);
        SetModifier(document, RuleModifierSite.TempleBurialContent, 1); SetModifier(document, RuleModifierSite.TempleOracleFactor, -1);
        BindBuildingBehavior(f.Rules, document); BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Colosseum, false);
        Economy(f).Distribute(new(0), 0); Equal(int.MinValue, f.World.Calculation.BuildingContent);
    }

    // C08 applies custom signed increments before Adam Smith, and leaves loss/payment ordering intact.
    private static void ModifierBehaviorUpkeep()
    {
        var f = new BuildingEffectsFixture(); var document = BehaviorDocument();
        SetModifier(document, RuleModifierSite.BarracksGunpowderUpkeep, 4, -1, RadioGate());
        SetModifier(document, RuleModifierSite.BarracksMobileWarfareUpkeep, 2, 0,
            new JsonObject { ["knowsEnabledAdvance"] = "advance.mobile-warfare" });
        BindBuildingBehavior(f.Rules, document); f.Rules.Improvements[2] = f.Rules.Improvements[2] with { Upkeep = 3 };
        f.World.Globals.Difficulty = Difficulty.Chieftain; Equal(1, f.Maintenance.Quote(1, 2));
        f.Own(WonderIds.AdamSmith); Equal(0, f.Maintenance.Quote(1, 2));
        f.Know(AdvanceIds.Radio); Equal(6, f.Maintenance.Quote(1, 2));
        f.Rules.Advances[AdvanceIds.MobileWarfare] = new() { Prerequisites = new([AdvanceReference.None, AdvanceReference.Never]) };
        Equal(8, f.Maintenance.Quote(1, 2));
        f.Rules.Advances[AdvanceIds.MobileWarfare] = new() { Prerequisites = new([AdvanceReference.Never, AdvanceReference.None]) };
        Equal(6, f.Maintenance.Quote(1, 2));
        f.Facilities(1, 2); f.World.Civilizations[1].Gold = 2; f.World.Globals.WonderCity[WonderIds.AdamSmith] = -1;
        f.Rules.Advances[AdvanceIds.MobileWarfare] = new() { Prerequisites = new([(AdvanceReference)AdvanceIds.MobileWarfare, AdvanceReference.None]) };
        Throws<InvalidOperationException>(() => f.Maintenance.Run(new(0))); Equal(1, f.World.Civilizations[1].Gold); Equal(0, f.Losses.Count);
        f.Rules.Advances[AdvanceIds.MobileWarfare] = new() { Enabled = true };
        Equal(0, f.Maintenance.Run(new(0)).Count); Equal(false, f.City.Improvements.Contains(2)); Equal(20, f.World.Civilizations[1].Gold);
        Equal(2, f.Losses.Single().Building);
        document = BehaviorDocument(); SetModifier(document, RuleModifierSite.BarracksGunpowderUpkeep, int.MaxValue);
        SetModifier(document, RuleModifierSite.BarracksMobileWarfareUpkeep, 0); BindBuildingBehavior(f.Rules, document);
        Equal(unchecked(int.MaxValue + 2), f.Maintenance.Quote(1, 2));
    }

    // U02 queries admit a detached unit's actual type/role, preserving zero/domain short circuits and wrapping.
    private static void ModifierBehaviorNavalMovement()
    {
        var (world, rules) = ActivationWorld(); var document = BehaviorDocument();
        rules.Units[1] = rules.Units[1] with { Identity = new("authored.ship", "Custom Ship"), Role = RuleRole.SeaTransport };
        SetModifier(document, RuleModifierSite.NavalNuclearMovement, 2, -1, new JsonObject { ["unitType"] = "authored.ship" });
        BindBuildingBehavior(rules, document); var unit = new Unit { Owner = new(1), Type = new(1) };
        world.Globals.Rules.NormalCombat = true; Equal(12, UnitMovement.Allowance(world, rules, unit));
        world.Globals.WonderCity[WonderIds.Magellan] = world.Globals.WonderCity[WonderIds.Lighthouse] = 0;
        world.Entities.Cities.Storage[0].Owner = new(1); Equal(21, UnitMovement.Allowance(world, rules, unit));
        unit.Damage = 5; Equal(12, UnitMovement.Allowance(world, rules, unit)); Equal((byte)5, unit.Damage);
        UnitMovement.Exhaust(world, rules, ref unit); Equal((byte)12, unit.MovesUsed);
        unit.Damage = 0; unit.Type = new(0); Equal(6, UnitMovement.Allowance(world, rules, unit));
        rules.Units[0] = rules.Units[0] with { Domain = RuleDomain.Sea }; Equal(12, UnitMovement.Allowance(world, rules, unit)); // 6 - 3 + 9.
        SetModifier(document, RuleModifierSite.NavalNuclearMovement, int.MaxValue); BindBuildingBehavior(rules, document);
        Equal(unchecked(6 + 3 * int.MaxValue + 9), UnitMovement.Allowance(world, rules, unit));
        rules.Units[0] = rules.Units[0] with { Movement = 0 }; unit.Owner = new(255);
        Equal(0, UnitMovement.Allowance(world, rules, unit));
    }

    // Corresponding A02 economy and A05 full movement consumers use the actual modifiers.
    private static void ModifierBehaviorAiCallers()
    {
        var ai = new AiProductionFixture(); ai.Ai(); ai.Garrison(); var document = BehaviorDocument();
        SetModifier(document, RuleModifierSite.TempleMysticismContent, 4); BindBuildingBehavior(ai.Rules, document);
        BuildingQueries.SetBuilding(ai.World, new(0), BuildingIds.Temple, true);
        ai.World.Calculation.Reallocating = ai.World.Calculation.Processing = true;
        for (int terrain = 0; terrain < 11; ++terrain)
            ai.Rules.Terrain[terrain] = ai.Rules.Terrain[terrain] with
            {
                Food = 2,
                Shields = 1,
                Trade = 1,
                Work = new(new(TerrainResult.ImproveInPlace, 1), new(TerrainResult.ImproveInPlace, 1))
            };
        new CityEconomy(ai.World, ai.Data.Process.Rules, ai.Data.Stacks).Calculate(new(0));
        ai.Choose(); Equal(4, ai.World.Calculation.BuildingContent); ai.Random.RequireChoicesConsumed();
        var f = new CombatFixture(); var city = f.City(); f.Attacker.Owner = new(3);
        f.Data.Rules.Units[10] = f.Data.Rules.Units[10] with { Domain = RuleDomain.Sea, Capacity = 1, Movement = 3 };
        f.Data.Stacks.Relocate(3, new(4, 8), false); f.Data.AddUnit(4, 3, 0, new(4, 8)); f.World.Map.TileAt(new(4, 8)).Terrain = Terrain.Ocean;
        document = BehaviorDocument(); SetModifier(document, RuleModifierSite.NavalNuclearMovement, 1, 0, RadioGate());
        BindBuildingBehavior(f.Data.Rules, document);
        var transports = new ExposedCityTransports(f.World, f.Data.Rules, f.Data.Stacks);
        transports.Retask(city); Equal(UnitOrder.None, f.Attacker.Orders);
        f.World.Civilizations[3].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        transports.Retask(city); Equal(UnitOrder.GoTo, f.Attacker.Orders);
    }
    private sealed class ModifierCreationEffects : IUnitCreationEffects
    {
        public void RevealSurroundings(int slot, bool allowContact) { }
        public void Notice(UnitCreationNotice notice) { }
        public void SynchronizeCreation() { }
    }

    // An authored ordinary save supplies facilities and a ship; real F06/F04 owners run
    // the selected rules, save/reload and replay. Setup edits are initial fixture data.
    private static void ModifierBehaviorOwnerTurns()
    {
        byte[] initial;
        using (var template = new LoadedOwnerFixture())
        {
            var settler = template.Active.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
            Equal(CommandStatus.Completed, DriveOwnedGame(template.Active, template.Active.Player, new(SinglePlayerSession.Found,
                new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))]))).Status);
            var runtime = template.Source.Loaded!; var world = runtime.World;
            var city = template.Active.Player.OwnCities().Records.Single();
            foreach (int building in new[] { BuildingIds.Temple, BuildingIds.Colosseum, BuildingIds.Cathedral, BuildingIds.Barracks })
                BuildingQueries.SetBuilding(world, city.Slot, building, true);
            world.Civilizations[world.Entities.Cities.At(city.Slot).Owner.Value].Gold = 1000;
            world.Civilizations[world.Entities.Cities.At(city.Slot).Owner.Value].Government = Government.Fundamentalism;
            world.Globals.Difficulty = Difficulty.Prince;
            var create = new UnitCreation(world, runtime.Process, new(world, new(5_000_000, 64)), new ModifierCreationEffects());
            Equal(true, create.Create(new(33), world.Entities.Cities.At(city.Slot).Owner, city.Position) is not null);
            Equal(CoreSaveStatus.Success, template.Active.SaveClassic("modifier-source.SAV", template.Source.Storage));
            initial = template.Source.Files["modifier-source.SAV"];
        }
        var document = BehaviorDocument();
        SetModifier(document, RuleModifierSite.TempleMysticismContent, 2);
        SetModifier(document, RuleModifierSite.TempleBurialContent, 1);
        SetModifier(document, RuleModifierSite.TempleOracleFactor, 3);
        SetModifier(document, RuleModifierSite.ColosseumTechnologyContent, 2);
        document["requirements"]!["building.cathedral.technology"] = true;
        SetModifier(document, RuleModifierSite.CathedralCommunismContent, 1);
        SetModifier(document, RuleModifierSite.CathedralTheologyContent, 2);
        SetModifier(document, RuleModifierSite.BarracksGunpowderUpkeep, 2);
        SetModifier(document, RuleModifierSite.BarracksMobileWarfareUpkeep, 0);
        SetModifier(document, RuleModifierSite.NavalNuclearMovement, 2);
        var input = BehaviorBundle(document); input.Custom(); var bundle = input.Load();
        LoadedOwnerFixture Fixture(GameplayBundle selected)
        {
            var f = new LoadedOwnerFixture(); f.Bytes = initial; f.Services = f.Services with { Bundle = selected };
            var rules = f.Source.Entry.Input.Definitions; var units = rules.Units.ToArray(); var buildings = rules.Improvements.ToArray();
            var movement = f.Source.Entry.Input.MovementPoints.ToArray(); movement[33] = 2;
            units[33] = units[33] with { Movement = 6 }; buildings[BuildingIds.Barracks] = buildings[BuildingIds.Barracks] with { Upkeep = 4 };
            f.Source.Entry.Input = f.Source.Entry.Input with { MovementPoints = new(movement), Definitions = rules with { Units = new(units), Improvements = new(buildings) } };
            return f;
        }
        using var source = Fixture(bundle); using var owner = source.Load().Game!;
        var recording = owner.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
        void Inspect()
        {
            var city = owner.Player.OwnCities().Records.Single();
            Equal(CommandStatus.Completed, DriveOwnedGame(owner, owner.Player, new(SinglePlayerSession.PrepareCity,
                new([new("city", new CommandValue.City(new(city.Slot, city.Token)))]))).Status);
            Equal(17, source.Candidate!.World.Calculation.BuildingContent);
            var ship = owner.Player.ObserveSinglePlayer()!.Units.Single(u => u.Unit.Type.Value == 33);
            Equal(12, ship.MovementAllowance);
            Equal(6, new BuildingMaintenance(source.Candidate.World, source.Candidate.Process.Rules.Definitions, _ => { }).Quote(source.Candidate.World.Entities.Cities.At(city.Slot).Owner.Value, BuildingIds.Barracks));
        }
        Inspect();
        for (int turn = 0; turn < 2; ++turn)
        {
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.EndTurn).Status);
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
            Inspect();
        }
        Equal(CoreSaveStatus.Success, owner.SaveContinuation("modifiers.oc2save", source.Source.Storage));
        using var target = Fixture(bundle); using var replayed = target.Load().Game!;
        SinglePlayerReplay.Run(RoundTripOwnerTape(recording.Capture()), replayed, ReplayOwnerInitialization, _ => target.Source.Storage);
        BytesEqual(source.Source.Files["modifiers.oc2save"], target.Source.Files["modifiers.oc2save"]);
        Equal(SinglePlayerSnapshot.Capture(owner.Player), SinglePlayerSnapshot.Capture(replayed.Player));
        Equal(source.Candidate!.GameplayRandom.Capture(), target.Candidate!.GameplayRandom.Capture());
        using var continuation = Fixture(bundle); using var resumed = LoadRuleCandidate(continuation, source.Source.Files["modifiers.oc2save"]);
        Equal(CommandStatus.Completed, OwnedCommand(resumed, SinglePlayerSession.Advance).Status);
        Equal(12, resumed.Player.ObserveSinglePlayer()!.Units.Single(u => u.Unit.Type.Value == 33).MovementAllowance);
        using var classic = Fixture(GameplayContent.Builtin); using var defaultOwner = classic.Load().Game!;
        Equal(CommandStatus.Completed, OwnedCommand(defaultOwner, SinglePlayerSession.Advance).Status);
        Equal(6, defaultOwner.Player.ObserveSinglePlayer()!.Units.Single(u => u.Unit.Type.Value == 33).MovementAllowance);
    }

}
