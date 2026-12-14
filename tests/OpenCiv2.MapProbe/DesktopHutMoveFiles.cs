using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopHutMoveFiles
{
    internal static void CreateScenario(string path, bool nativeText = false)
    {
        string root = Path.Combine(Path.GetTempPath(), "oc2-scenario-capture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            void Write(SinglePlayerGame game, SessionRuntime runtime, OpenCiv2.Contracts.UnitTarget unit)
            {
                var resources = ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root);
                File.WriteAllBytes(path, NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                File.WriteAllBytes(path + ".resources", ClassicGameplayResourcesCodec.Encode(resources));
                var position = runtime.World.Entities.Units.At(unit.Slot).Position;
                File.WriteAllText(path + ".view.json", System.Text.Json.JsonSerializer.Serialize(new { position.X, position.Y, Slot = unit.Slot.Value, Token = unit.Token.Value }));
                File.WriteAllText(path + ".identity.json", ApplicationIdentity.Read(typeof(DesktopHutMoveFiles).Assembly,
                    typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
            }
            if (nativeText) FoundationSuite.WithDesktopNativeCaptureText((game, runtime, unit, _) => Write(game, runtime, unit));
            else FoundationSuite.WithDesktopScenarioCaptureMove((game, runtime, unit, _) => Write(game, runtime, unit));
        }
        finally { Directory.Delete(root, true); }
    }

    internal static void CompareScenario(string first, string second)
    {
        FoundationSuite.CompareScenarioCaptureOwners(NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(first)),
            NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(second)));
        Console.WriteLine("Scenario world, gameplay/presentation RNG, private notices and command state agree.");
    }

    private sealed class StackEffects : IUnitCreationEffects
    {
        public void RevealSurroundings(int slot, bool allowContact) { }
        public void Notice(UnitCreationNotice notice) { }
        public void SynchronizeCreation() { }
    }

    private static bool UnitTargetFixture(string? name) => name is
        "bribeback" or "bribeno" or "bribeimmune" or "bribepoor" or "bribeone" or "bribetwo" or "hitunit";

    internal static bool CityMissionFixture(string? name) => UnitTargetFixture(name) || name is
        "pretext" or "pardon" or "disavow" or "forgive" or
        "clemency" or "scandal" or "terror" or "rupture" or
        "freight" or "donate" or "shipfood" or "continue" or "domestic" or "export" or "hometown" or
        "revolt" or "newrule" or "republic" or "monarch" or "statusquo" or "emptyvault" or "randomtech" or "failedtheft" or "canceltheft" or "repeattheft" or "stealgoal"
        or "targetworks" or "targetbuilding" or "randomdamage" or "protect" or "hardback" or "backtarget"
        or "majorback" or "exposed" or "unknownagent" or "intercepted"
        or "established" or "spyback" or "embassyvisit" or "investigate" or "quote" or "broke"
        or "incite" or "immune" or "doublepay" or "theft" or "sabotage" or "poison";

    internal static void Create(string path, bool capture = false, bool stack = false, string? drop = null, string? turn = null, string? throne = null, string? ship = null, string? cargo = null, bool science = false, bool future = false, string? defense = null, string? foreignReport = null, string? order = null)
    {
        string root = Path.Combine(Path.GetTempPath(), "oc2-hut-content-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            void Write(SinglePlayerGame game, SessionRuntime runtime, OpenCiv2.Contracts.UnitTarget? unit)
            {
                bool authored = order is "customsound" or "badwave";
                if (authored)
                {
                    var w = new OpenCiv2.IO.ByteWriter();
                    w.Append("RIFF"u8); w.I32(38); w.Append("WAVEfmt "u8);
                    w.I32(16); w.U16(1); w.U16(1); w.I32(8000); w.I32(8000); w.U16(1); w.U16(8);
                    w.Append("data"u8); w.I32(2); w.Append([128, 128]);
                    Directory.CreateDirectory(Path.Combine(root, "SOUND"));
                    File.WriteAllBytes(Path.Combine(root, "SOUND", "SWORDFGT.WAV"), order == "badwave" ? [1, 2] : w.ToArray());
                }
                if (order == "translated")
                {
                    // Authored translations exercise P04 line lengths and the P05 mnemonic channel.
                    var french = FoundationSuite.ClassicMenuFixture()
                        .Replace("_GAME café", "&Jeu")
                        .Replace("GAME row 3\tCtrl+Q", "&Préférences des rapports|Ctrl+E")
                        .Replace("GAME row 2\tCtrl+Q", "&Préférences graphiques pour les écrans, les animations et les messages de votre civilisation|Ctrl+P");
                    File.WriteAllText(Path.Combine(root, "MENU.TXT"), french, System.Text.Encoding.Latin1);
                    File.WriteAllText(Path.Combine(root, "HERALD.TXT"), "@HERALDWARNING\r\nAvis personnalisé pour les rencontres avec les émissaires des autres civilisations\r\n\r\n" +
                        "Afficher seulement le portrait de votre interlocuteur\r\nAfficher toute la séquence animée lors de chaque visite\r\n\r\n", System.Text.Encoding.Latin1);
                }
                if (cargo == "monument") DesktopStockMedia.Configure(Path.Combine(AppContext.BaseDirectory, "content/media"), null);
                var resources = authored || cargo == "monument" ? DesktopStockMedia.Capture(new(root), new(root, root, root), "GAME", new(), root, root) :
                    ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root);
                var view = new SinglePlayerDesktopPresentation { Cursor = unit is { } active ? runtime.World.Entities.Units.At(active.Slot).Position : game.Player.OwnCities().Records.First().Position }.Capture() with { SelectedUnit = unit };
                if (ship == "pending") view = view with { PendingShip = -Enumerable.Range(1, 7).First(i => i != runtime.World.Multiplayer.LocalHuman) };
                File.WriteAllBytes(path, foreignReport is not null ? DesktopNativeContentSaveCodec.Encode(new(game.CaptureNativeScenarioOwner(), view, resources)) : DesktopSinglePlayerSaveCodec.Encode(new(game.CaptureNativeOwner(), view, resources, false, OwnedList<byte>.Empty)));
                File.WriteAllText(path + ".identity.json", ApplicationIdentity.Read(typeof(DesktopHutMoveFiles).Assembly,
                    typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
            }
            if (CityMissionFixture(foreignReport))
            {
                FoundationSuite.WithNativeEspionageOwner((game, runtime, unit, city) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    int actor = game.Player.Identity.Observer.Value;
                    ref var target = ref world.Entities.Cities.At(city.Slot);
                    int other = target.Owner.Value;
                    ref var us = ref world.Civilizations[actor];
                    ref var them = ref world.Civilizations[other];
                    target.Name = "Hilltop";
                    world.Names[actor].Tribe = "River League";
                    world.Names[actor].Adjective = "River";
                    world.Names[other].Tribe = "Cedar Union";
                    world.Names[other].Adjective = "Cedar";
                    world.Names[other].Leader = "Morgan";
                    us.Treaties[other].Contact = them.Treaties[actor].Contact = true;
                    us.LastContactTurn[other] = them.LastContactTurn[actor] = world.Globals.Turn;
                    if (foreignReport == "established") us.Treaties[other].Embassy = true;
                    if (foreignReport == "broke") us.Gold = 1;
                    if (foreignReport == "immune") them.Government = Government.Democracy;
                    us.Advances = default;
                    us.NumAdvances = 0;
                    them.Advances = default(AdvanceSet).With(12).With(13);
                    them.NumAdvances = 2;
                    if (foreignReport is "freight" or "donate" or "shipfood" or "continue" or "domestic" or "export" or "hometown")
                    {
                        ref var caravan = ref world.Entities.Units.At(unit.Slot);
                        var rules = runtime.Process.Rules.Definitions;
                        rules.Units[UnitTypeIds.Freight] = rules.Units[UnitTypeIds.Spy] with
                        { Identity = rules.Units[UnitTypeIds.Freight].Identity, Role = RuleRole.Trade };
                        us.UnitsActive[UnitTypeIds.Spy] = 0;
                        us.UnitsActive[UnitTypeIds.Freight] = 1;
                        caravan.Type = new(UnitTypeIds.Freight);
                        var home = game.Player.OwnCities().Records.First().Slot;
                        caravan.Home = foreignReport == "hometown" ? city.Slot : home;
                        caravan.Counter = foreignReport == "shipfood" ? byte.MaxValue : (byte)1;
                        target.Demands[0] = 1;
                        target.Production = -40;
                        target.BaseTrade = 8;
                        world.Entities.Cities.At(home).BaseTrade = 6;
                        if (foreignReport != "export") target.Owner = caravan.Owner;
                        if (foreignReport == "continue")
                        {
                            var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                            for (int i = 0; i < 2; ++i)
                            {
                                var escort = create.Create(new(UnitTypeIds.Warriors), caravan.Owner, caravan.Position) ?? throw new InvalidOperationException("No escort");
                                world.Entities.Units.At(escort).Orders = UnitOrder.Fortified;
                            }
                        }
                    }
                    if (foreignReport is "revolt" or "newrule" or "republic" or "monarch" or "statusquo")
                    {
                        us.Government = Government.Despotism;
                        if (foreignReport == "revolt") world.Globals.Turn = 99;
                        us.Flags.GovernmentChanged = foreignReport is "newrule" or "republic";
                        if (us.Flags.GovernmentChanged)
                        {
                            if (foreignReport == "republic")
                            {
                                world.Globals.GameOptions.Tutorial = true;
                                world.Globals.ShownEventFlags.Government = false;
                                us.TaxRate = 9;
                                us.ScienceRate = 1;
                            }
                            us.Advances = default(AdvanceSet).With(foreignReport == "republic" ? AdvanceIds.Republic : AdvanceIds.Monarchy);
                            us.NumAdvances = 1;
                        }
                        them.Advances = default(AdvanceSet).With(AdvanceIds.Monarchy);
                        them.NumAdvances = 1;
                    }
                    if (foreignReport is "pretext" or "pardon" or "disavow" or "forgive")
                    {
                        var origin = new MapPoint(12, 18);
                        world.Map.TileAt(origin).Terrain = Terrain.Grassland;
                        var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                        var rival = create.Create(new(UnitTypeIds.Spy), new((byte)other), origin) ?? throw new InvalidOperationException("No rival agent");
                        ref var agent = ref world.Entities.Units.At(rival);
                        agent.Orders = UnitOrder.GoTo;
                        agent.Destination = new MapPoint(12, 16);
                        us.Advances = default(AdvanceSet).With(12);
                        us.NumAdvances = 1;
                        them.Advances = default;
                        them.NumAdvances = 0;
                        if (foreignReport is "disavow" or "forgive")
                        {
                            us.Treaties[other].Alliance = them.Treaties[actor].Alliance = true;
                            us.Treaties[other].Peace = them.Treaties[actor].Peace = false;
                        }
                    }
                    if (UnitTargetFixture(foreignReport))
                    {
                        var position = new MapPoint(14, 18);
                        world.Map.TileAt(position).Terrain = Terrain.Grassland;
                        var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                        var type = foreignReport == "bribetwo" ? UnitTypeIds.Settlers : UnitTypeIds.Warriors;
                        _ = create.Create(new((byte)type), new((byte)other), position) ?? throw new InvalidOperationException("No neighboring unit");
                        if (foreignReport == "bribepoor") us.Gold = 1;
                        if (foreignReport == "bribeimmune") them.Government = Government.Democracy;
                    }
                    if (foreignReport is "clemency" or "rupture")
                    {
                        us.Treaties[other].Alliance = them.Treaties[actor].Alliance = true;
                        us.Treaties[other].Peace = them.Treaties[actor].Peace = false;
                        if (foreignReport == "rupture")
                        {
                            them.Advances = default(AdvanceSet).With(12);
                            them.NumAdvances = 1;
                        }
                    }
                    if (foreignReport == "scandal") us.Government = Government.Democracy;
                    if (foreignReport == "terror") us.Government = Government.Fundamentalism;
                    if (foreignReport == "emptyvault")
                    {
                        them.Advances = default;
                        them.NumAdvances = 0;
                    }
                    if (foreignReport == "repeattheft") target.Flags.TechnologyStolen = true;
                    if (foreignReport is "targetworks" or "targetbuilding" or "randomdamage" or "protect" or "hardback" or "backtarget")
                    {
                        BuildingQueries.SetBuilding(world, city.Slot, BuildingIds.Temple, true);
                        if (foreignReport == "protect") BuildingQueries.SetBuilding(world, city.Slot, BuildingIds.SdiDefense, true);
                        if (foreignReport == "hardback") BuildingQueries.SetBuilding(world, city.Slot, BuildingIds.CityWalls, true);
                    }
                    if (foreignReport is "majorback" or "exposed" or "unknownagent" or "intercepted")
                    {
                        us.Advances = us.Advances.With(AdvanceIds.Rocketry).With(AdvanceIds.NuclearFission);
                        us.NumAdvances = 2;
                        world.Globals.WonderCity[WonderIds.Manhattan] = BuildingQueries.Destroyed;
                        if (foreignReport == "unknownagent") us.Government = Government.Fundamentalism;
                    }
                    // Select deterministic pre-move positions without altering gameplay rolls or live commands.
                    if (foreignReport is "failedtheft" or "intercepted")
                    {
                        for (int draw = 0; draw < 3; draw++)
                            runtime.GameplayRandom.PrimaryModulo(new OpenCiv2.Base.Randomness.ChoiceKey("fixture", draw.ToString()), 100);
                    }
                    for (int i = 0; i < RuleLimits.Advances; i++)
                    {
                        world.Globals.AdvanceKnownBy[i] = world.Globals.AdvanceKnownBy[i].With(actor, us.Advances.Contains(i)).With(other, them.Advances.Contains(i));
                    }
                    world.Globals.ActiveUnit = unit.Slot;
                    world.MovementMode = MovementMode.MoveUnits;
                    Write(game, runtime, unit);
                });
                return;
            }
            if (foreignReport is "warning" or "withdraw" or "violate" or "democracy" or "demand")
            {
                FoundationSuite.WithNativeDiplomacyTextOwner((game, runtime, other) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    int actor = game.Player.Identity.Observer.Value;
                    ref var us = ref world.Civilizations[actor];
                    ref var them = ref world.Civilizations[other];
                    us.Treaties[other] = them.Treaties[actor] = new() { Contact = true, Peace = true, Embassy = true };
                    us.LastContactTurn[other] = them.LastContactTurn[actor] = -1;
                    world.Globals.Turn = 12;
                    us.Researching = 10;
                    var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                    var pos = new MapPoint(12, 8);
                    world.Map.TileAt(pos).Terrain = Terrain.Grassland;
                    var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create, () => throw new InvalidOperationException("No town slot"));
                    var home = towns.Create(new((byte)actor), pos) ?? throw new InvalidOperationException("No player town");
                    world.Entities.Cities.At(home).Name = "Woodbridge";
                    var target = world.Entities.Cities.Scanned.ToArray().First(c => c.Token.Occupied && c.Owner.Value == other).Position;
                    var near = foreignReport == "demand" ? pos : target;
                    var intruder = new MapPoint(near.X + 2, near.Y);
                    world.Map.TileAt(intruder).Terrain = Terrain.Grassland;
                    var unit = create.Create(new(UnitTypeIds.Warriors), new((byte)(foreignReport == "demand" ? other : actor)), intruder) ?? throw new InvalidOperationException("No border unit");
                    world.Entities.Units.At(unit).Flags.BorderWarned = foreignReport != "warning";
                    if (foreignReport == "democracy") us.Government = Government.Democracy;
                    var active = game.Player.OwnUnits().Records.First();
                    Write(game, runtime, new(active.Slot, active.Token));
                });
                return;
            }
            if (foreignReport is "assist" or "declinehelp" or "compulsory")
            {
                FoundationSuite.WithNativeDiplomacyTextOwner((game, runtime, ally) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    int actor = game.Player.Identity.Observer.Value;
                    const int enemy = 3;
                    // V04 reviews stale relations on turn 16. The active space race
                    // enables AI coordination and slots 1 and 3 meet the contact interval.
                    world.Globals.Turn = 15;
                    world.Globals.CivsAlive = CivilizationSet.Only(actor).With(ally).With(enemy);
                    world.Globals.Difficulty = Difficulty.Emperor;
                    ref var us = ref world.Civilizations[actor];
                    ref var friend = ref world.Civilizations[ally];
                    ref var rival = ref world.Civilizations[enemy];
                    us.SpaceshipFlags.Exists = true;
                    us.SpaceshipFlags.Launched = true;
                    us.SpaceshipArrivalYear = 2050;
                    us.SpaceshipParts[0] = 10;
                    us.Treaties[ally] = friend.Treaties[actor] = new() { Alliance = true, Peace = true };
                    friend.Treaties[enemy] = rival.Treaties[ally] = new() { Contact = true, Peace = true };
                    friend.Government = rival.Government = Government.Despotism;
                    rival.UnitsActive[UnitTypeIds.NuclearMissile] = 2;
                    rival.Treaties[ally].Vendetta = true;
                    if (foreignReport == "compulsory") friend.UnitsActive[UnitTypeIds.NuclearMissile] = 1;
                    world.Diplomacy.EmissaryResponse = 0;
                    var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                    var pos = new MapPoint(12, 8);
                    world.Map.TileAt(pos).Terrain = Terrain.Grassland;
                    create.Create(new(UnitTypeIds.Warriors), new((byte)enemy), pos);
                    var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create, () => throw new InvalidOperationException("No city slot"));
                    var home = towns.Create(new((byte)enemy), pos) ?? throw new InvalidOperationException("No rival town");
                    world.Entities.Cities.At(home).Name = "Shore";
                    world.Names[enemy].Tribe = "Silver Coast";
                    rival.MilitaryStrength = 500;
                    friend.MilitaryStrength = 5;
                    world.Globals.PowerRank[enemy] = 7;
                    world.Globals.PowerRank[ally] = 1;
                    var active = game.Player.OwnUnits().Records.First();
                    Write(game, runtime, new(active.Slot, active.Token));
                });
                return;
            }
            if (foreignReport is "news" or "receive" or "rebuff" or "consult" or "nuclear")
            {
                FoundationSuite.WithNativeDiplomacyTextOwner((game, runtime, other) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    world.Globals.Turn = 100;
                    int actor = game.Player.Identity.Observer.Value;
                    ref var us = ref world.Civilizations[actor];
                    ref var them = ref world.Civilizations[other];
                    us.Treaties[other] = them.Treaties[actor] = new() { Embassy = foreignReport == "consult" };
                    us.LastContactTurn[other] = them.LastContactTurn[actor] = -1;
                    if (foreignReport == "news")
                    {
                        us.Treaties[other] = them.Treaties[actor] = new() { Contact = true, Ceasefire = true };
                        world.Globals.Difficulty = Difficulty.Chieftain;
                        if (!them.Advances.Contains(AdvanceIds.Writing))
                        {
                            them.Advances = them.Advances.With(AdvanceIds.Writing);
                            them.NumAdvances++;
                            world.Globals.AdvanceKnownBy[AdvanceIds.Writing] = world.Globals.AdvanceKnownBy[AdvanceIds.Writing].With(other);
                        }
                    }
                    if (foreignReport == "nuclear")
                    {
                        them.UnitsActive[UnitTypeIds.NuclearMissile] = 1;
                        us.UnitsActive[UnitTypeIds.NuclearMissile] = 1;
                    }
                    var active = game.Player.OwnUnits().Records.First();
                    var origin = world.Entities.Units.At(active.Slot).Position;
                    var position = new MapPoint(origin.X + 2, origin.Y);
                    world.Map.TileAt(position).Terrain = Terrain.Grassland;
                    var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                    _ = create.Create(new(UnitTypeIds.Warriors), new((byte)other), position) ?? throw new InvalidOperationException("Missing adjacent envoy");
                    Write(game, runtime, new(active.Slot, active.Token));
                });
                return;
            }
            if (foreignReport is "peace" or "cease" or "senate" or "pact" or "cancelpact" or "price" or "declineprice" or "tribute" or "resist" or "cede" or "withhold")
            {
                FoundationSuite.WithNativeDiplomacyTextOwner((game, runtime, other) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    int actor = game.Player.Identity.Observer.Value;
                    ref var us = ref world.Civilizations[actor];
                    ref var them = ref world.Civilizations[other];
                    bool war = foreignReport is "peace" or "cease" or "senate";
                    bool demand = foreignReport is "tribute" or "resist" or "cede" or "withhold";
                    us.Treaties[other] = them.Treaties[actor] = new() { Embassy = true, Peace = !war, War = war };
                    them.Attitude[actor] = (byte)(demand || foreignReport is "price" or "declineprice" ? 50 : 0);
                    us.Gold = 1200;
                    us.Advances = them.Advances = default;
                    us.NumAdvances = them.NumAdvances = 0;
                    for (int advance = 0; advance < RuleLimits.Advances; advance++)
                        world.Globals.AdvanceKnownBy[advance] = world.Globals.AdvanceKnownBy[advance].With(actor, false).With(other, false);
                    us.Reputation = (byte)(demand ? 6 : 0);
                    world.Globals.PowerRank[actor] = (byte)(war ? 6 : demand ? 1 : 3);
                    world.Globals.PowerRank[other] = (byte)(war ? 1 : demand ? 7 : 2);
                    if (foreignReport == "senate")
                    {
                        us.Government = Government.Democracy;
                        us.DiploRandom = 90;
                        world.Scenario.Flags.RevolutionRestriction = false;
                    }
                    if (!war)
                    {
                        world.Globals.Difficulty = demand ? Difficulty.Prince : Difficulty.Chieftain;
                        world.Globals.Turn = 100;
                    }
                    if (demand)
                    {
                        if (foreignReport is "cede" or "withhold")
                        {
                            us.Gold = 0;
                            us.Advances = us.Advances.With(12);
                            us.NumAdvances = 1;
                            world.Globals.AdvanceKnownBy[12] = world.Globals.AdvanceKnownBy[12].With(actor);
                        }
                        them.UnitsActive[UnitTypeIds.NuclearMissile] = 1;
                        them.MilitaryStrength = 120;
                        us.MilitaryStrength = 10;
                    }
                    var active = game.Player.OwnUnits().Records.First();
                    Write(game, runtime, new(active.Slot, active.Token));
                });
                return;
            }
            if (foreignReport is "unit" or "rejected" or "vacant" or "share" or "exchange" or "decline" or "sale" or "nosale" or "known" or "grant")
            {
                FoundationSuite.WithNativeDiplomacyTextOwner((game, runtime, other) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    int actor = game.Player.Identity.Observer.Value;
                    ref var us = ref world.Civilizations[actor];
                    ref var them = ref world.Civilizations[other];
                    us.Gold = 1200;
                    us.Researching = them.Researching = -1;
                    us.Advances = them.Advances = default;
                    us.NumAdvances = them.NumAdvances = 0;
                    for (int advance = 0; advance < RuleLimits.Advances; advance++)
                    {
                        var known = world.Globals.AdvanceKnownBy[advance].With(actor, false).With(other, false);
                        if (advance == 8 || (advance == 12 && foreignReport is "unit" or "rejected" or "vacant" or "exchange" or "decline" or "share"))
                        {
                            known = known.With(actor);
                            us.Advances = us.Advances.With(advance);
                            us.NumAdvances++;
                        }
                        if (advance == 8 || advance == 13 && foreignReport != "known" || (advance >= 15 && advance <= 23 && foreignReport == "grant"))
                        {
                            known = known.With(other);
                            them.Advances = them.Advances.With(advance);
                            them.NumAdvances++;
                        }
                        world.Globals.AdvanceKnownBy[advance] = known;
                    }
                    if (foreignReport is "unit" or "rejected" or "vacant")
                    {
                        var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                        var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create, () => throw new InvalidOperationException("City fixture full"));
                        var position = new MapPoint(10, 6);
                        world.Map.TileAt(position).Terrain = Terrain.Grassland;
                        var home = towns.Create(new((byte)actor), position) ?? throw new InvalidOperationException("No home");
                        world.Entities.Cities.At(home).Name = "Woodbridge";
                        if (foreignReport != "vacant")
                        {
                            var reserve = create.Create(new(UnitTypeIds.Warriors), new((byte)actor), position) ?? throw new InvalidOperationException("No reserve");
                            world.Entities.Units.At(reserve).Home = home;
                        }
                        world.Globals.PowerRank[actor] = 6;
                        world.Globals.PowerRank[other] = 2;
                        us.MilitaryStrength = (ushort)(foreignReport == "rejected" ? 1 : 40);
                        them.MilitaryStrength = 20;
                    }
                    var active = game.Player.OwnUnits().Records.First();
                    Write(game, runtime, new(active.Slot, active.Token));
                });
                return;
            }
            if (foreignReport is "allies" or "intervene" or "refuse")
            {
                FoundationSuite.WithNativeDiplomacyTextOwner((game, runtime, other) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    int actor = game.Player.Identity.Observer.Value;
                    int target = Enumerable.Range(1, 7).First(i => i != actor && i != other && world.Globals.CivsAlive.Contains(i));
                    world.Names[target].Tribe = "Silver Coast";
                    world.Civilizations[actor].Gold = 1000;
                    world.Civilizations[actor].Treaties[target].Contact = true;
                    world.Civilizations[other].Treaties[target] = world.Civilizations[target].Treaties[other] = new() { Contact = true, Alliance = foreignReport == "allies", Peace = foreignReport == "allies" };
                    var active = game.Player.OwnUnits().Records.First();
                    Write(game, runtime, new(active.Slot, active.Token));
                });
                return;
            }
            if (foreignReport is "audience" or "patience")
            {
                FoundationSuite.WithNativeAudienceTextOwner((game, runtime, other) =>
                {
                    runtime.World.Globals.GameOptions.Wait = true;
                    var active = game.Player.OwnUnits().Records.First();
                    Write(game, runtime, new(active.Slot, active.Token));
                });
                return;
            }
            if (foreignReport is not null)
            {
                FoundationSuite.WithNativeForeignTextOwner((game, runtime, other) =>
                {
                    var world = runtime.World;
                    int actor = game.Player.Identity.Observer.Value;
                    world.Globals.GameOptions.Wait = true;
                    world.Globals.Status.Scored = false;
                    world.Globals.WonderCity[WonderIds.MarcoPolo] = BuildingQueries.Destroyed;
                    if (foreignReport == "empty")
                    {
                        world.Globals.WonderCity[WonderIds.UnitedNations] = BuildingQueries.Unbuilt;
                        world.Globals.Difficulty = Difficulty.Prince;
                        world.Multiplayer.Saved.ShowHumanStarts = 0;
                        for (int i = 1; i < 8; i++) world.Civilizations[actor].Treaties[i] = default;
                    }
                    if (foreignReport == "denied")
                    {
                        world.Civilizations[actor].Treaties[other].Embassy = false;
                        world.Civilizations[other].Gold = 19753;
                    }
                    if (foreignReport == "embassy")
                    {
                        var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                        var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create, () => throw new InvalidOperationException("City fixture full"));
                        var home = new MapPoint(6, 6);
                        for (int i = 1; i <= 2; i++)
                        {
                            var target = new MapPoint(home.X + 4 * i, home.Y);
                            ref var site = ref world.Map.TileAt(target);
                            site.Terrain = Terrain.Grassland;
                            site.Region = world.Map.TileAt(home).Region;
                            var slot = towns.Create(new((byte)other), target) ?? throw new InvalidOperationException("No embassy city");
                            ref var city = ref world.Entities.Cities.At(slot);
                            city.Name = i == 1 ? "Vale" : "Pine Hill";
                            city.Production = -39;
                        }
                    }
                    var active = game.Player.OwnUnits().Records.First(); Write(game, runtime, new(active.Slot, active.Token));
                }, negotiationVeto: foreignReport == "veto");
                return;
            }
            if (defense is "spoils" or "recapture" or "partisans" or "palaceai" or "schism" or "evacuate" or "stay" or "friend" or "partner")
            {
                FoundationSuite.WithDesktopCaptureMove((game, runtime, unit, city) =>
                {
                    var world = runtime.World;
                    var rules = runtime.Process.Rules.Definitions;
                    ref var target = ref world.Entities.Cities.At(city.Slot);
                    var enemy = target.Owner.Value;
                    ref var rival = ref world.Civilizations[enemy];
                    var observer = game.Player.Identity.Observer;
                    target.Size = 8;
                    target.Name = "Ashford";
                    target.Founder = defense == "recapture" ? observer : target.Owner;
                    world.Globals.GameOptions.Wait = true;
                    rival.Gold = 500;
                    world.Globals.Difficulty = Difficulty.King;
                    target.Production = -41;
                    for (int i = 0; i < 2; i++)
                    {
                        world.Globals.WonderCity[i] = (short)city.Slot.Value;
                        rules.WonderObsolescence[i] = AdvanceReference.Never;
                    }
                    if (defense == "schism")
                    {
                        world.Globals.PowerRank[enemy] = 7;
                        world.Globals.PowerRank[observer.Value] = 1;
                        BuildingQueries.SetBuilding(world, city.Slot, BuildingIds.Palace, true);
                        var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                        var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create,
                            () => throw new InvalidOperationException("City fixture full"));
                        var geometry = world.Map.Geometry;
                        for (int i = 0; i < geometry.Area && world.Entities.Cities.End < 7; i++)
                        {
                            var site = geometry.Coordinates(i);
                            if (site.Y < 2 || site.Y >= geometry.Height - 2 || world.Map.TileAt(site).Ocean || world.Map.CityOrUnitOwner(site) != null) continue;
                            var slot = towns.Create(target.Owner, site) ?? throw new InvalidOperationException("No schism city");
                            world.Entities.Cities.At(slot).Name = "Province " + i;
                            world.Entities.Cities.At(slot).Size = 4;
                        }
                        rival.CityCount = 6;
                        rival.TotalCitySize = 27;
                    }
                    if (defense == "palaceai")
                    {
                        rival.Gold = 4000;
                        BuildingQueries.SetBuilding(world, city.Slot, BuildingIds.Palace, true);
                        world.Entities.Cities.Storage[2].Size = 10;
                    }
                    world.Globals.ActiveUnit = unit.Slot;
                    world.MovementMode = MovementMode.MoveUnits;
                    if (defense is "spoils" or "partisans")
                    {
                        int[] knowledge = defense == "spoils" ? [AdvanceIds.Trade, AdvanceIds.Radio] : [AdvanceIds.GuerrillaWarfare, AdvanceIds.Conscription];
                        foreach (var advance in knowledge)
                        {
                            rival.Advances = rival.Advances.With(advance);
                            ++rival.NumAdvances;
                            world.Globals.AdvanceKnownBy[advance] = CivilizationSet.Only(enemy);
                        }
                        if (defense == "partisans")
                        {
                            rival.Government = Government.Democracy;
                            rules.Terrain[(int)Terrain.Grassland] = rules.Terrain[(int)Terrain.Grassland] with { DefenseFactor = 2 };
                            world.Globals.PowerRank[enemy] = 7;
                            world.Globals.PowerRank[observer.Value] = 1;
                            world.Civilizations[observer.Value].Government = Government.Despotism;
                            world.Civilizations[observer.Value].Reputation = 10;
                        }
                    }
                    if (defense is "evacuate" or "stay" or "friend" or "partner")
                    {
                        ref var player = ref world.Civilizations[observer.Value];
                        ref var armor = ref world.Entities.Units.At(unit.Slot);
                        ref var other = ref world.Entities.Cities.Storage[2];
                        other.Size = 10;
                        ref var home = ref world.Entities.Cities.Storage[0];
                        home.Owner = home.Founder = armor.Owner = target.Owner;
                        target.Owner = target.Founder = other.Owner = other.Founder = observer;
                        target.Production = other.Production = UnitTypeIds.Warriors;
                        world.Map.TileAt(home.Position).Owner = world.Map.TileAt(armor.Position).Owner = enemy;
                        world.Map.TileAt(target.Position).Owner = world.Map.TileAt(other.Position).Owner = observer.Value;
                        rival.CityCount = 1;
                        player.CityCount = 2;
                        rival.TotalCitySize = home.Size;
                        player.TotalCitySize = 18;
                        player.Gold = 4000;
                        rival.UnitsActive[UnitTypeIds.Armor] = 1;
                        player.UnitsActive[UnitTypeIds.Armor] = 0;
                        rival.MilitaryCount = 1;
                        player.MilitaryCount = 0;
                        rival.Treaties[observer.Value].Contact = player.Treaties[enemy].Contact = true;
                        rival.Treaties[observer.Value].War = player.Treaties[enemy].War = true;
                        BuildingQueries.SetBuilding(world, city.Slot, BuildingIds.Palace, true);
                        if (defense is "friend" or "partner")
                        {
                            byte third = (byte)Enumerable.Range(1, 7).First(i => i != enemy && i != observer.Value);
                            world.Globals.CivsAlive = world.Globals.CivsAlive.With(third);
                            ref var victim = ref world.Civilizations[third];
                            victim.CityCount = player.CityCount = 1;
                            victim.TotalCitySize = 8;
                            player.TotalCitySize = 10;
                            victim.Gold = 500;
                            target.Owner = target.Founder = new(third);
                            world.Map.TileAt(target.Position).Owner = third;
                            rival.Treaties[observer.Value] = player.Treaties[enemy] = default;
                            rival.Treaties[third] = victim.Treaties[enemy] = new() { Contact = true, War = true };
                            int ally = defense == "friend" ? enemy : third;
                            player.Treaties[ally] = world.Civilizations[ally].Treaties[observer.Value] = new() { Contact = true, Alliance = true, Peace = true };
                        }
                        Write(game, runtime, null);
                        return;
                    }
                    Write(game, runtime, unit);
                });
                return;
            }
            if (defense == "battle")
            {
                FoundationSuite.WithDesktopCaptureMove((game, runtime, unit, city) =>
                {
                    var world = runtime.World;
                    var target = world.Entities.Cities.At(city.Slot);
                    var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                    var defender = create.Create(new(UnitTypeIds.Warriors), target.Owner, target.Position)
                        ?? throw new InvalidOperationException("No defender");
                    MapKnowledge.MarkUnitSeen(world, defender, game.Player.Identity.Observer.Value);
                    var rules = runtime.Process.Rules.Definitions.Units;
                    rules[UnitTypeIds.Warriors] = rules[UnitTypeIds.Warriors] with { Defense = 30, Firepower = 8, HitPoints = 40 };
                    rules[UnitTypeIds.Armor] = rules[UnitTypeIds.Armor] with { Attack = 1, HitPoints = 10 };
                    world.Globals.GameOptions.Wait = true;
                    world.Globals.ActiveUnit = unit.Slot;
                    world.MovementMode = MovementMode.MoveUnits;
                    Write(game, runtime, unit);
                });
                return;
            }
            if (defense is not null)
            {
                FoundationSuite.WithLaunchMovieOwner(false, null, (game, runtime) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    var actor = world.Multiplayer.LocalHuman;
                    ref var civ = ref world.Civilizations[actor];
                    int rival = Enumerable.Range(1, 7).First(i => i != actor);
                    civ.Treaties[rival].Embassy = true;
                    civ.UnitsActive[1] = 3;
                    civ.UnitsActive[2] = 1;
                    civ.UnitsInProduction[2] = 2;
                    var log = world.Casualties[actor];
                    log.First = 0;
                    log.Count = log.Next = defense == "log" ? 24 : 0;
                    for (int i = 0; i < log.Count; i++)
                    {
                        int type = 1 + i % 2;
                        civ.UnitsLost[type]++;
                        log.At(i) = new() { Type = (short)type, Year = (short)(-4000 + i * 4), Position = new(6, 6), OpponentColor = 3, OpponentName = "Highlanders" };
                    }
                    world.Civilizations[rival].UnitsLost[1] = 7;
                    Write(game, runtime, null);
                });
                return;
            }
            if (science)
            {
                FoundationSuite.WithLaunchMovieOwner(false, null, (game, runtime) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    world.Globals.GameOptions.Advice = true;
                    var actor = world.Multiplayer.LocalHuman;
                    ref var civ = ref world.Civilizations[actor];
                    civ.Researching = -1;
                    civ.ResearchProgress = 0;
                    var rules = runtime.Process.Rules.Definitions;
                    for (int i = 0; i < 12; i++)
                    {
                        civ.Advances = civ.Advances.With(i);
                        world.Globals.FirstDiscoverer[i] = (byte)(i % 3 == 0 ? actor : 0);
                        rules.Advances[i] = rules.Advances[i] with { Category = (AdvanceCategory)(i % 5), Epoch = (AdvanceEpoch)(i % 4) };
                    }
                    rules.Units[0] = rules.Units[0] with { Prerequisite = (AdvanceReference)12 };
                    rules.Improvements[1] = rules.Improvements[1] with { Prerequisite = (AdvanceReference)12 };
                    rules.Advances[12] = rules.Advances[12] with { Enabled = true, Prerequisites = new([AdvanceReference.None, AdvanceReference.None]) };
                    rules.Advances[13] = rules.Advances[13] with { Enabled = true, Prerequisites = new([(AdvanceReference)12, AdvanceReference.None]) };
                    rules.Units[1] = rules.Units[1] with { Prerequisite = (AdvanceReference)47 };
                    if (future)
                    {
                        for (int i = 0; i < 100; i++) if (i != CivilizationKnowledge.FutureTechnology) civ.Advances = civ.Advances.With(i);
                        civ.FutureTechs = 3;
                        rules.Advances[89] = rules.Advances[89] with { Enabled = true, Prerequisites = new([AdvanceReference.None, AdvanceReference.None]) };
                    }
                    Write(game, runtime, null);
                });
                return;
            }
            if (cargo is not null)
            {
                string review = cargo;
                if (review is "teach" or "persistent" or "king") { cargo = "riot"; }
                FoundationSuite.WithLaunchMovieOwner(false, null, (game, runtime) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    world.Globals.MessageOptions.ZoomToCity = cargo == "disabled";
                    ref var city = ref world.Entities.Cities.At(game.Player.OwnCities().Records.Single().Slot);
                    city.Name = "Juniper";
                    city.ShieldBox = 2000;
                    city.Production = 2;
                    var units = runtime.Process.Rules.Definitions.Units;
                    units[2] = units[2] with { Role = OpenCiv2.Core.Rules.RuleRole.Trade, Prerequisite = (OpenCiv2.Core.Rules.AdvanceReference)(-1) };
                    city.Supplies[0] = (sbyte)(cargo == "empty" ? -1 : 1);
                    city.Supplies[1] = -2;
                    city.Supplies[2] = -3;
                    if (cargo is "withdraw" or "rival" or "near" or "monument" or "expired" or "lostwonder" or "diplomat" or "build" or "automatic" or "repeat" or "obsolete" or "abandon" or "lasttown")
                    {
                        var rules = runtime.Process.Rules.Definitions;
                        var slot = game.Player.OwnCities().Records.Single().Slot;
                        world.Globals.MessageOptions.UnitBuilt = world.Globals.MessageOptions.ImprovementBuilt = false;
                        BuildingQueries.SetBuilding(world, slot, BuildingIds.Temple, cargo == "repeat");
                        rules.Improvements[BuildingIds.Temple] = rules.Improvements[BuildingIds.Temple] with { Prerequisite = AdvanceReference.None, CostRows = 4 };
                        city.Production = -BuildingIds.Temple;
                        city.Flags.Autobuild = cargo == "automatic";
                        city.Flags.UnitsOnlyAutomation = city.Flags.Autobuild;
                        units[2] = units[2] with { Role = RuleRole.Defend, ObsoleteBy = AdvanceReference.Never };
                    }
                    if (cargo is "withdraw" or "rival" or "near" or "monument" or "expired" or "lostwonder")
                    {
                        var rules = runtime.Process.Rules.Definitions;
                        city.Production = -39;
                        world.Globals.GameOptions.WonderMovies = true;
                        world.Globals.MessageOptions.InvalidBuild = false;
                        world.Globals.WonderCity[0] = (short)(cargo == "lostwonder" ? BuildingQueries.Destroyed : BuildingQueries.Unbuilt);
                        rules.Improvements[39] = rules.Improvements[39] with { Prerequisite = AdvanceReference.None, CostRows = 10 };
                        rules.WonderObsolescence[0] = cargo == "expired" ? (AdvanceReference)AdvanceIds.Trade : AdvanceReference.Never;
                        ref var civ = ref world.Civilizations[world.Multiplayer.LocalHuman];
                        civ.Advances = civ.Advances.With(AdvanceIds.Trade);
                    }
                    if (cargo is "withdraw" or "rival" or "near")
                    {
                        var rules = runtime.Process.Rules.Definitions;
                        int enemy = Enumerable.Range(1, 7).First(i => i != world.Multiplayer.LocalHuman && world.Globals.CivsAlive.Contains(i));
                        world.Globals.Difficulty = Difficulty.King;
                        city.ShieldBox = 5;
                        var stacks = new StackOperations(world, new(100000, 128));
                        var create = new UnitCreation(world, runtime.Process, stacks, new StackEffects());
                        var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create,
                            () => throw new InvalidOperationException("No rival town"));
                        MapPoint site = new(12, 8);
                        world.Map.TileAt(site).Terrain = Terrain.Grassland;
                        rules.Terrain[(int)Terrain.Grassland] = rules.Terrain[(int)Terrain.Grassland] with { Food = 2, Shields = 2 };
                        create.Create(new(2), new((byte)enemy), site);
                        var other = towns.Create(new((byte)enemy), site) ?? throw new InvalidOperationException("No town");
                        ref var rival = ref world.Entities.Cities.At(other);
                        rival.Production = -39;
                        rival.Name = "Shore";
                        rival.ShieldBox = (short)(cargo == "rival" ? 200 : 97);
                        if (cargo == "near")
                        {
                            world.Map.TileAt(site).Owner = (byte)enemy;
                            rival.Flags.DefenderLost = false;
                            create.Create(new(2), new((byte)enemy), site);
                            world.Map.TileAt(site).Features |= MapFeatures.Unit;
                            rival.ShieldBox = 98;
                            rival.Flags.Autobuild = false;
                        }
                        world.Civilizations[enemy].Gold = 0;
                        var leader = runtime.Process.Rules.Leaders[world.Civilizations[enemy].Tribe];
                        leader.Plural = new("Coastlanders");
                        leader.Adjective = new("Coastal");
                    }
                    if (cargo == "diplomat")
                    {
                        city.Production = 2;
                        units[2] = units[2] with { Role = RuleRole.Diplomacy };
                    }
                    if (cargo == "obsolete")
                    {
                        city.Production = 2;
                        ref var civ = ref world.Civilizations[world.Multiplayer.LocalHuman];
                        civ.Advances = civ.Advances.With(AdvanceIds.Trade);
                        units[2] = units[2] with { ObsoleteBy = (AdvanceReference)AdvanceIds.Trade };
                        units[3] = units[3] with { Role = RuleRole.Defend, Prerequisite = (AdvanceReference)AdvanceIds.Trade, CostRows = 3 };
                    }
                    if (cargo is "lasttown" or "abandon")
                    {
                        world.Globals.Difficulty = Difficulty.Prince;
                        city.Production = 2;
                        city.Size = 1;
                        city.FoodBox = 5;
                        units[2] = units[2] with { Role = RuleRole.Settle };
                        var stacks = new StackOperations(world, new(100000, 128));
                        var create = new UnitCreation(world, runtime.Process, stacks, new StackEffects());
                        var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create,
                            () => throw new InvalidOperationException("No spare town"));
                        MapPoint site = new(city.Position.X == 0 ? 6 : 0, 4);
                        world.Map.TileAt(site).Terrain = Terrain.Grassland;
                        var other = towns.Create(game.Player.Identity.Observer, site) ?? throw new InvalidOperationException("No town");
                        world.Entities.Cities.At(other).Name = "Grove";
                    }
                    if (cargo is "heat" or "climate" or "smog" or "disaster" or "shortage" or "famine" or "limit" or "upkeep" or "riot" or "calm" or "revolt" or "festival" or "ended")
                    {
                        ref var civ = ref world.Civilizations[world.Multiplayer.LocalHuman];
                        var rules = runtime.Process.Rules.Definitions;
                        var slot = game.Player.OwnCities().Records.Single().Slot;
                        world.Globals.Difficulty = Difficulty.Prince;
                        world.Globals.MessageOptions.Disorder = world.Globals.MessageOptions.OrderRestored = world.Globals.MessageOptions.Celebration = false;
                        civ.Government = cargo == "revolt" ? Government.Democracy : Government.Monarchy;
                        civ.Gold = cargo == "upkeep" ? 0 : 500;
                        civ.ScienceRate = 7;
                        civ.TaxRate = 3;
                        city.Flags.Celebrating = cargo == "ended";
                        city.Flags.Disorder = cargo is "calm" or "revolt";
                        if (cargo == "riot")
                        {
                            world.Globals.GameOptions.Tutorial = review == "teach";
                            city.Flags.SecondDisorderTurn = city.Flags.Disorder = review is "persistent" or "king";
                            if (review == "king") { world.Globals.Difficulty = Difficulty.King; }
                        }
                        city.FoodBox = (short)(cargo == "limit" ? 500 : cargo == "famine" ? -1 : 12);
                        city.Size = (sbyte)(cargo switch { "smog" or "disaster" or "riot" or "revolt" => 12, "limit" => 6, "festival" => 4, "famine" => 3, _ => 2 });
                        city.WorkedTiles = new CityWorkSet().With(20, true);
                        city.SpecialistCount = (byte)city.Size;
                        for (int i = 0; i < city.Size; ++i)
                            city.Specialists[i] = cargo == "festival" ? SpecialistKind.Entertainer : SpecialistKind.Scientist;
                        city.ShieldBox = 0;
                        city.Production = -BuildingIds.Capitalization;
                        if (cargo is "smog" or "disaster" or "festival" or "riot" or "revolt")
                        {
                            var working = new CityWorking(world, rules, new StackOperations(world, new(100000, 128)));
                            rules.Terrain[(int)Terrain.Grassland] = rules.Terrain[(int)Terrain.Grassland] with { Trade = 5, Food = 3, Shields = 2 };
                            city.SpecialistCount = 0;
                            city.Specialists = default;
                            if (cargo == "festival")
                            { civ.ScienceRate = 3; civ.TaxRate = 0; }
                            for (int i = 0; i <= 20; i++)
                            {
                                var point = working.TilePosition(slot, i);
                                if (!world.Map.Geometry.InBounds(point)) continue;
                                world.Map.TileAt(point).Terrain = Terrain.Grassland;
                                MapKnowledge.Explore(world, world.Multiplayer.LocalHuman, point);
                                MapKnowledge.Remember(world, world.Multiplayer.LocalHuman, point);
                                if (i < city.Size) city.WorkedTiles = city.WorkedTiles.With(i, true);
                            }
                        }
                        if (cargo is "heat" or "climate")
                        {
                            // W05 increments the pressure once before testing for warning or transformation.
                            world.Globals.PollutedTiles = 20;
                            world.Globals.WarmingPollution = 0;
                            world.Globals.WarmingCounter = (sbyte)(cargo == "heat" ? 11 : 16);
                            var geometry = world.Map.Geometry;
                            for (int i = 0; i < geometry.Area; i++)
                            {
                                var point = geometry.Coordinates(i);
                                MapKnowledge.Explore(world, world.Multiplayer.LocalHuman, point);
                                MapKnowledge.Remember(world, world.Multiplayer.LocalHuman, point);
                            }
                        }
                        if (cargo is "disaster" or "smog")
                        {
                            world.Globals.Difficulty = Difficulty.Deity;
                            world.Globals.MessageOptions.Pollution = false;
                            if (cargo == "disaster")
                            {
                                BuildingQueries.SetBuilding(world, slot, BuildingIds.NuclearPlant, true);
                                city.Flags.Disorder = true;
                            }
                            else
                            {
                                BuildingQueries.SetBuilding(world, slot, BuildingIds.Factory, true);
                                rules.Terrain[(int)Terrain.Grassland] = rules.Terrain[(int)Terrain.Grassland] with { Shields = 19 };
                            }
                        }
                        if (cargo == "shortage")
                        {
                            var stacks = new StackOperations(world, new(100000, 128));
                            var create = new UnitCreation(world, runtime.Process, stacks, new StackEffects());
                            units[2] = units[2] with { Role = RuleRole.Defend };
                            rules.Cosmic = rules.Cosmic with { MonarchyFreeSupport = 0 };
                            for (int i = 0; i < 4; ++i)
                            {
                                var guard = create.Create(new(2), game.Player.Identity.Observer, city.Position) ?? throw new InvalidOperationException("No guard");
                                world.Entities.Units.At(guard).Home = slot;
                            }
                        }
                        rules.Cosmic = rules.Cosmic with { AqueductSize = 6 };
                        BuildingQueries.SetBuilding(world, slot, BuildingIds.Aqueduct, false);
                        BuildingQueries.SetBuilding(world, slot, BuildingIds.Temple, cargo == "upkeep");
                        rules.Improvements[BuildingIds.Temple] = rules.Improvements[BuildingIds.Temple] with { Upkeep = 20, CostRows = 4 };
                    }
                    if (cargo is "mining" or "military" or "caravan" or "fullarmy")
                    {
                        world.Globals.GameOptions.Throne = false;
                        world.Globals.GameOptions.Tutorial = true;
                        ref var civ = ref world.Civilizations[world.Multiplayer.LocalHuman];
                        civ.LastCityTurn = world.Globals.Turn;
                        if (cargo == "fullarmy")
                        {
                            // F02 reuses holes first. The turn recounts the actual roster before production.
                            world.Globals.GameOptions.Tutorial = false;
                            units[2] = units[2] with { Role = RuleRole.Defend };
                            var create = new UnitCreation(world, runtime.Process, new StackOperations(world, new(10000000, 128)), new StackEffects());
                            var geometry = world.Map.Geometry;
                            civ.MilitaryCount = 0;
                            for (int i = 0; i < 1949; ++i)
                            {
                                var point = geometry.Coordinates(i % geometry.Area);
                                world.Map.TileAt(point).Terrain = Terrain.Grassland;
                                var guard = create.Create(new(2), game.Player.Identity.Observer, point)
                                    ?? throw new InvalidOperationException("Cannot fill the production fixture");
                                ref var defender = ref world.Entities.Units.At(guard);
                                defender.Orders = UnitOrder.Fortified;
                                defender.Home = null;
                            }
                        }
                        if (cargo == "military")
                        {
                            units[2] = units[2] with { Role = RuleRole.Defend };
                        }
                        if (cargo == "mining")
                        {
                            city.ShieldBox = 0;
                            var point = new MapPoint(city.Position.X + 2, city.Position.Y);
                            ref var tile = ref world.Map.TileAt(point);
                            tile.Terrain = Terrain.Hills;
                            tile.River = false;
                            tile.Features = default;
                            tile.Fertility = 0;
                            tile.Claimant = 0;
                            var rules = runtime.Process.Rules.Definitions;
                            rules.Terrain[(int)Terrain.Hills] = rules.Terrain[(int)Terrain.Grassland] with { MovementCost = 1 };
                            units[0] = units[0] with { Role = RuleRole.Settle };
                            var create = new UnitCreation(world, runtime.Process, new StackOperations(world, new(100000, 128)), new StackEffects());
                            var worker = create.Create(new(0), game.Player.Identity.Observer, point) ?? throw new InvalidOperationException("No worker");
                            world.Entities.Units.At(worker).Orders = UnitOrder.None;
                            MapKnowledge.Explore(world, world.Multiplayer.LocalHuman, point);
                            MapKnowledge.Remember(world, world.Multiplayer.LocalHuman, point);
                        }
                    }
                    if (cargo == "trade")
                    {
                        ref var civ = ref world.Civilizations[world.Multiplayer.LocalHuman];
                        civ.Advances = civ.Advances.With(OpenCiv2.Core.Rules.AdvanceIds.Trade);
                        city.Demands[0] = 1;
                        city.Flags.Disorder = true;
                        city.Size = 5;
                        city.Unhappy = 2;
                    }
                    Write(game, runtime, null);
                });
                return;
            }
            if (ship is "recall" or "destroy")
            {
                FoundationSuite.WithDesktopCaptureMove((game, runtime, unit, target) =>
                {
                    var world = runtime.World;
                    int rival = world.Entities.Cities.At(target.Slot).Owner.Value;
                    world.Globals.GameOptions.Wait = true;
                    world.Globals.Rules.Bloodlust = false;
                    for (int i = 1; i < 8; ++i) world.Civilizations[i].SpaceshipFlags = default;
                    BuildingQueries.SetBuilding(world, target.Slot, 1, true);
                    ref var owner = ref world.Civilizations[rival];
                    owner.Gold = 0;
                    owner.SpaceshipFlags.Exists = true;
                    owner.SpaceshipFlags.Launched = ship == "recall";
                    owner.SpaceshipArrivalYear = 2050;
                    owner.SpaceshipParts[0] = 10;
                    Write(game, runtime, unit);
                });
                return;
            }
            if (ship is not null)
            {
                FoundationSuite.WithLaunchMovieOwner(false, null, (game, runtime) =>
                {
                    var world = runtime.World;
                    world.Globals.GameOptions.Wait = true;
                    world.Globals.Rules.Bloodlust = ship == "disabled";
                    if (ship is "solo" or "fleet")
                    {
                        // Exercise travel and the success penalty at the stock V07
                        // paradigm. The minimal movie fixture uses zero.
                        var rules = runtime.Process.Rules.Definitions;
                        rules.Cosmic = rules.Cosmic with { SpaceshipMassThrustParadigm = 75 };
                    }
                    int actor = world.Multiplayer.LocalHuman;
                    int subtype = Array.IndexOf(new[] { "first", "engine", "fuel", "habitat", "life", "solar", "maxed" }, ship);
                    if (subtype >= 0)
                    {
                        ref var owner = ref world.Civilizations[actor];
                        ref var city = ref world.Entities.Cities.At(game.Player.OwnCities().Records.Single().Slot);
                        city.Name = "Juniper";
                        city.ShieldBox = 2000;
                        city.Production = subtype switch { 0 => -35, 1 or 2 => -36, _ => -37 };
                        if (subtype == 0)
                        {
                            owner.SpaceshipFlags = default;
                            for (int i = 0; i < 6; i++) owner.SpaceshipParts[i] = 0;
                        }
                        else if (subtype < 6) owner.SpaceshipParts[subtype]--;
                    }
                    if (ship is "score" or "locked" or "retire" or "quit" or "low"
                        or "scheduled" or "warning" or "limit" or "victory" or "loss" or "chronicle")
                    {
                        string Names(string heading, string prefix) => "@" + heading + "\n" + string.Join("\n", Enumerable.Range(1, 24).Select(i => $"%STRING0 the {prefix} {i}")) + "\n@END\n";
                        File.WriteAllText(Path.Combine(root, "GAME.TXT"), Names("MALEFAME", "Explorer") + Names("FEMALEFAME", "Navigator"));
                        world.Globals.Status.Scored = ship is "locked" or "low";
                        world.Globals.Turn = 60;
                        if (ship == "chronicle")
                        {
                            world.Globals.NextHistoryTurn = 0;
                            world.Globals.WonderCity[7] = -2;
                            File.AppendAllText(Path.Combine(root, "GAME.TXT"), "@WONDERS\nDawn era\nSunrise era\nNoon era\nDusk era\n@END\n");
                            File.AppendAllText(Path.Combine(root, "GAME.TXT"), "@HISTORIANS\n1\nReed\n@END\n@HISTORIES\nTreasury\nForces\nInventions\nContentment\nCitizens\n@END\n");
                        }
                        if (ship is "scheduled" or "warning" or "limit" or "victory" or "loss")
                        {
                            var calendar = GameplayContent.Builtin.Values.Calendar;
                            world.Globals.Status.Scenario = true;
                            world.Scenario.YearIncrement = 1;
                            world.Scenario.StartYear = (short)((ship == "warning" ? calendar.WarningYear : ship == "scheduled" ? calendar.EndYear : 1900) - 60);
                            world.Globals.Year = (short)(world.Scenario.StartYear + 59);
                            world.Scenario.MaximumTurns = (short)(ship switch
                            {
                                "victory" or "loss" => 61,
                                "limit" => 61 + calendar.ScenarioWarningLeadTurns,
                                _ => 0
                            });
                            if (ship is "victory" or "loss")
                            {
                                world.Globals.Status.Cheated = ship == "loss";
                                world.Scenario.Flags.ObjectiveVictory = true;
                                world.Scenario.ObjectiveCiv = (short)actor;
                                world.Entities.Cities.At(game.Player.OwnCities().Records.Single().Slot).Flags.Objective = true;
                                for (int i = 0; i < 4; i++)
                                    world.Scenario.VictoryThresholds[i] = (short)((ship == "loss" ? 4 : 1) - i);
                            }
                        }
                        world.Score.Total = ship == "low" ? 0 : 10000;
                        world.Score.ConquestBonus = 0;
                        world.Civilizations[actor].Flags.FemaleLeader = ship == "locked";
                        int extinct = Enumerable.Range(1, 7).First(i => !world.Globals.CivsAlive.Contains(i));
                        world.Globals.CivsAtStart = world.Globals.CivsAtStart.With(extinct);
                        for (int i = 0; i < 15; i++)
                        {
                            for (int civ = 1; civ <= 7; civ++)
                            {
                                world.PowerHistory[i][civ] = (byte)(civ == extinct ? Math.Max(0, 150 - 15 * i) : i * (civ + 2) + civ * 8 + i * i % 17);
                            }
                        }
                    }
                    if (ship is "arrival" or "rival" or "defeat" or "conquest")
                    {
                        world.Globals.Status.Scored = true;
                        world.Globals.Status.Won = false;
                        if (ship is "conquest" or "defeat")
                        {
                            world.PendingEndReason = ship == "defeat" ? EndReason.Defeat : EndReason.Conquest;
                            world.Eliminations.Count = 3;
                            world.Eliminations.Names = new(Enumerable.Range(0, EliminationHistory.Capacity)
                                .Select(i => i switch { 0 => "North Coast", 1 => "Island League", 2 => "Hill Kingdom", _ => "" }));
                            for (int i = 0; i < 3; i++)
                            {
                                world.Eliminations.Killers[i] = (byte)actor;
                                world.Eliminations.Turns[i] = (short)i;
                                world.Eliminations.Portraits[i] = (byte)(i + 1);
                            }
                        }
                        else
                        {
                            int winner = ship == "arrival" ? actor : Enumerable.Range(1, 7).First(i => i != actor && world.Globals.CivsAlive.Contains(i));
                            ref var owner = ref world.Civilizations[winner];
                            owner.SpaceshipFlags.Exists = owner.SpaceshipFlags.Launched = true;
                            owner.SpaceshipLaunchYear = -3950;
                            owner.SpaceshipArrivalYear = -3900;
                            owner.SpaceshipPopulation = 3;
                        }
                    }
                    if (ship == "pending")
                    {
                        int rival = Enumerable.Range(1, 7).First(i => i != actor);
                        ref var owner = ref world.Civilizations[rival];
                        owner.SpaceshipFlags.Exists = owner.SpaceshipFlags.Launched = true;
                        owner.SpaceshipArrivalYear = checked((short)(world.Globals.Year + 20));
                        for (int i = 0; i < 6; i++) owner.SpaceshipParts[i] = i < 3 ? world.Civilizations[actor].SpaceshipParts[i] : (short)1;
                    }
                    if (ship == "automatic")
                    {
                        int rival = Enumerable.Range(1, 7).First(i => i != actor && world.Globals.CivsAlive.Contains(i));
                        var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                        var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create,
                            () => throw new InvalidOperationException("City fixture full"));
                        var home = game.Player.OwnCities().Records.Single().Position;
                        var target = new MapPoint(home.X + 6, home.Y);
                        ref var site = ref world.Map.TileAt(target);
                        site.Terrain = Terrain.Grassland;
                        site.Region = world.Map.TileAt(home).Region;
                        var slot = towns.Create(new((byte)rival), target) ?? throw new InvalidOperationException("No rival city");
                        ref var city = ref world.Entities.Cities.At(slot);
                        city.Name = "Orchard";
                        city.ShieldBox = 2000;
                        city.Production = -37;
                        ref var owner = ref world.Civilizations[rival];
                        owner.SpaceshipFlags.Exists = true;
                        for (int i = 0; i < 6; i++) owner.SpaceshipParts[i] = world.Civilizations[actor].SpaceshipParts[i];
                        owner.SpaceshipParts[3] = owner.SpaceshipParts[4] = 1;
                        owner.SpaceshipParts[5] = 0;
                        var rules = runtime.Process.Rules.Definitions;
                        rules.Improvements[37] = rules.Improvements[37] with { Prerequisite = (OpenCiv2.Core.Rules.AdvanceReference)(-1) };
                    }
                    if (ship == "empty") world.Civilizations[actor].SpaceshipFlags = default;
                    if (ship == "fleet")
                    {
                        var rivals = Enumerable.Range(1, 7).Where(i => i != actor).ToArray();
                        for (int i = 0; i < rivals.Length; i++)
                        {
                            ref var civ = ref world.Civilizations[rivals[i]];
                            civ.SpaceshipFlags = default;
                            civ.SpaceshipFlags.Exists = true;
                            civ.SpaceshipFlags.FusionAtLaunch = i == 4;
                            for (int part = 0; part < 6; part++) civ.SpaceshipParts[part] = part == i ? (short)0 : world.Civilizations[actor].SpaceshipParts[part];
                        }
                    }
                    Write(game, runtime, null);
                });
                return;
            }
            if (throne is not null)
            {
                FoundationSuite.WithThroneReadyOwner((game, runtime) =>
                {
                    runtime.World.Globals.GameOptions.Wait = true;
                    if (throne == "decorations")
                    {
                        ref var civ = ref runtime.World.Civilizations[game.Player.Identity.Observer.Value];
                        for (int i = 0; i < 8; i++) civ.ThroneRoom[i] = 4;
                        civ.ThroneRoom[8] = 0b1111100;
                    }
                    Write(game, runtime, null);
                });
                return;
            }
            if (order is "tribe" or "mercenaries" or "metals" or "deserted" or "hostile" or "scrolls" or "nomads")
            {
                FoundationSuite.WithDesktopHutMove((game, runtime, unit) =>
                {
                    var world = runtime.World;
                    MapPoint point = new(20, 12);
                    var observer = game.Player.Identity.Observer;
                    world.Globals.GameOptions.Wait = true;
                    world.Globals.GameOptions.Tutorial = false;
                    world.Globals.Turn = order == "deserted" ? (short)12 : (short)80;
                    if (order is "deserted" or "nomads")
                    {
                        world.Globals.BarbarianActivity = 1;
                        var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                        var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create,
                            () => throw new InvalidOperationException("City fixture full"));
                        MapPoint other = new(30, 12);
                        world.Map.TileAt(other).Terrain = Terrain.Grassland;
                        world.Map.TileAt(other).Region = world.Map.TileAt(point).Region;
                        var city = towns.Create(observer, other) ?? throw new InvalidOperationException("No home city");
                        world.Entities.Cities.At(city).Name = "Pine";
                        world.Civilizations[observer.Value].ContinentCities[world.Map.TileAt(point).Region] = 1;
                        world.Entities.Units.At(unit.Slot).Home = city;
                    }
                    world.Map.TileAt(point).Claimant = 0;
                    world.Map.TileAt(point).Fertility = order == "tribe" ? (byte)14 : (byte)0;
                    int outcome = order switch
                    {
                        "tribe" or "nomads" => 0,
                        "mercenaries" => 1,
                        "metals" => 2,
                        "deserted" or "hostile" => 3,
                        _ => 4
                    };
                    for (ulong seed = 0; ; ++seed)
                    {
                        var random = new GameplayRandom(seed, runtime.GameplayRandom.Context);
                        if (random.PrimaryModulo(new ChoiceKey("fixture", "hut"), 5) != outcome ||
                            random.PrimaryModulo(new ChoiceKey("fixture", "override"), 3) == 0) continue;
                        runtime.GameplayRandom.Restore(new GameplayRandom(seed, runtime.GameplayRandom.Context).Capture(), 0);
                        break;
                    }
                    Write(game, runtime, unit);
                });
                return;
            }
            if (order is "race" or "advice" or "poor" or "purchase" or "disorder" or "sell" or "industry" or "garrison" or "workers" or "flatborder" or "wrapborder" or "tiny" or "crowded")
            {
                FoundationSuite.WithOrdinaryOwner((game, runtime) =>
                {
                    var observer = game.Player.Identity.Observer;
                    var world = runtime.World;
                    var rules = runtime.Process.Rules.Definitions;
                    var actor = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
                    var stacks = new StackOperations(world, new(100000, 128));
                    var create = new UnitCreation(world, runtime.Process, stacks, new StackEffects());
                    var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create,
                        () => throw new InvalidOperationException("City fixture full"));
                    world.Globals.GameOptions.Wait = true;
                    world.Globals.GameOptions.EnterClosesCity = true;
                    world.Globals.Rules.FlatWorld = order == "flatborder";
                    world.Map.StoredTopology = (ushort)(world.Globals.Rules.FlatWorld ? 0x8000 : 0);
                    MapPoint center = new(order is "flatborder" or "wrapborder" ? 0 : 18, 20);
                    MapPoint other = new(center.X + 4, center.Y);
                    world.Map.TileAt(center).Terrain = world.Map.TileAt(other).Terrain = Terrain.Grassland;
                    stacks.Relocate(actor.Slot.Value, other, false);
                    var slot = towns.Create(observer, center) ?? throw new InvalidOperationException("No target city");
                    var next = towns.Create(observer, other) ?? throw new InvalidOperationException("No neighbor");
                    ref var city = ref world.Entities.Cities.At(slot);
                    ref var neighbor = ref world.Entities.Cities.At(next);
                    city.Name = "Hazel";
                    neighbor.Name = "Pine";
                    city.Size = order switch { "tiny" => 1, "crowded" => 24, _ => 5 };
                    city.ShieldBox = 2;
                    city.FoodBox = 7;
                    city.Production = 2;
                    rules.Units[2] = rules.Units[2] with { CostRows = 5 };
                    if (order == "crowded")
                    {
                        city.Flags.Disorder = true;
                        world.Globals.WonderCity[WonderIds.SunTzu] = (short)slot.Value;
                        for (int i = 1; i <= 20; ++i) city.Improvements = city.Improvements.With(i);
                    }
                    rules.Terrain[(int)Terrain.Grassland] = rules.Terrain[(int)Terrain.Grassland] with { Food = 2, Shields = 1, Trade = 1 };
                    rules.Terrain[(int)Terrain.Forest] = rules.Terrain[(int)Terrain.Forest] with { Food = 1, Shields = 2, Trade = 0 };
                    var working = new CityWorking(world, rules, stacks);
                    for (int i = 0; i <= 20; ++i)
                    {
                        var point = working.TilePosition(slot, i);
                        if (!world.Map.Geometry.InBounds(point)) continue;
                        ref var tile = ref world.Map.TileAt(point);
                        tile.Terrain = i % 2 == 1 ? Terrain.Forest : Terrain.Grassland;
                        if (i != 20) tile.Features = default;
                        if (i == 12) tile.RevealedTo = tile.RevealedTo.With(observer.Value, false);
                        else
                        {
                            MapKnowledge.Explore(world, observer.Value, point);
                            MapKnowledge.Remember(world, observer.Value, point);
                        }
                    }
                    neighbor.WorkedTiles = new CityWorkSet().With(20, true).With(5, true);
                    city.WorkedTiles = new CityWorkSet().With(20, true);
                    if (order is "industry" or "race" or "advice" or "poor" or "purchase" or "disorder" or "sell")
                    {
                        world.Globals.Difficulty = Difficulty.Prince;
                        world.Globals.MessageOptions.ProductionPenalty = false;
                        world.Globals.GameOptions.Advice = false;
                        world.Globals.WonderCity[0] = BuildingQueries.Unbuilt;
                        rules.Cosmic = rules.Cosmic with { ProductionSwitchLossPercent = 50 };
                        for (int i = 0; i < rules.Units.Length; i++)
                            rules.Units[i] = rules.Units[i] with
                            {
                                Prerequisite = i is 2 or 4 ? AdvanceReference.None : AdvanceReference.Never,
                                ObsoleteBy = AdvanceReference.Never
                            };
                        for (int i = 1; i < rules.Improvements.Length; i++)
                            rules.Improvements[i] = rules.Improvements[i] with { Prerequisite = i is 1 or 4 or 38 or 39 || order == "advice" && i == BuildingIds.Granary ? AdvanceReference.None : AdvanceReference.Never };
                        rules.Units[4] = rules.Units[4] with { CostRows = 7 };
                        rules.Improvements[4] = rules.Improvements[4] with { CostRows = 8 };
                        rules.Improvements[39] = rules.Improvements[39] with { CostRows = 20 };
                        if (order == "race")
                        {
                            world.Globals.WonderCity[1] = BuildingQueries.Unbuilt;
                            rules.WonderObsolescence[0] = AdvanceReference.Never;
                            rules.WonderObsolescence[1] = (AdvanceReference)AdvanceIds.Trade;
                            world.Civilizations[observer.Value].Advances = world.Civilizations[observer.Value].Advances.With(AdvanceIds.Trade);
                            rules.Improvements[40] = rules.Improvements[40] with { Prerequisite = AdvanceReference.None, CostRows = 20 };
                            rules.Improvements[38] = rules.Improvements[38] with { Prerequisite = AdvanceReference.Never };
                        }
                        city.ShieldBox = 36;
                        world.Civilizations[observer.Value].Gold = order == "poor" ? 1 : 300;
                        city.Flags.Disorder = order == "disorder";
                        if (order == "sell")
                        {
                            BuildingQueries.SetBuilding(world, slot, 4, true);
                            BuildingQueries.SetBuilding(world, slot, 6, true);
                        }
                        city.Flags.Autobuild = false;
                    }
                    if (order == "garrison")
                    {
                        world.Map.TileAt(center).Owner = world.Map.TileAt(other).Owner = observer.Value;
                        world.Entities.Units.At(actor.Slot).Home = slot;
                        var post = create.Create(new(2), observer, center) ?? throw new InvalidOperationException("No garrison");
                        ref var guard = ref world.Entities.Units.At(post);
                        guard.Home = next;
                        guard.MovesUsed = 0;
                        guard.Orders = UnitOrder.None;
                        guard.Damage = 1;
                        MapKnowledge.Remember(world, observer.Value, center);
                        MapKnowledge.Remember(world, observer.Value, other);
                    }
                    Write(game, runtime, new(actor.Slot, actor.Token));
                });
                return;
            }
            if (stack || drop is not null || turn is not null)
            {
                FoundationSuite.WithOrdinaryOwner((game, runtime) =>
                {
                    var settler = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
                    var world = runtime.World;
                    var create = new UnitCreation(world, runtime.Process, new(world, new(100000, 128)), new StackEffects());
                    if (drop is not null)
                    {
                        var definitions = runtime.Process.Rules.Definitions;
                        definitions.Units[0] = definitions.Units[0] with { Abilities = new() { Paradrop = true } };
                        if (drop == "trooper")
                            definitions.Units[0] = definitions.Units[0] with { Role = OpenCiv2.Core.Rules.RuleRole.Attack, Attack = 4, Capacity = 0 };
                        definitions.Cosmic = definitions.Cosmic with { ParadropRange = 2 };
                        if (drop == "moved") world.Entities.Units.At(settler.Slot).MovesUsed = 1;
                        if (drop == "field") world.Map.TileAt(settler.Position).Features &= ~MapFeatures.CitySite;
                        else world.Map.TileAt(settler.Position).Features |= MapFeatures.CitySite | MapFeatures.Fortification;
                        foreach (int offset in new[] { -4, -2, 0, 2, 4, 6 })
                        {
                            MapPoint tile = new(settler.Position.X + offset, settler.Position.Y);
                            world.Map.TileAt(tile).Terrain = offset == -2 ? Terrain.Ocean : Terrain.Grassland;
                            MapKnowledge.Explore(world, game.Player.Identity.Observer.Value, tile);
                            MapKnowledge.Remember(world, game.Player.Identity.Observer.Value, tile);
                        }
                        var other = Enumerable.Range(1, 7).First(i => i != game.Player.Identity.Observer.Value && world.Globals.CivsAlive.Contains(i));
                        var foreign = create.Create(settler.Type, new((byte)other), new(settler.Position.X - 4, settler.Position.Y))
                            ?? throw new InvalidOperationException("Missing observed foreign unit");
                        MapKnowledge.MarkUnitSeen(world, foreign, game.Player.Identity.Observer.Value);
                        world.Globals.ActiveUnit = settler.Slot;
                        world.MovementMode = MovementMode.MoveUnits;
                        Write(game, runtime, new(settler.Slot, settler.Token));
                        return;
                    }
                    if (turn is not null)
                    {
                        world.Globals.GameOptions.Wait = turn is "wait" or "pair";
                        world.Globals.ActiveUnit = settler.Slot;
                        world.MovementMode = MovementMode.MoveUnits;
                        if (turn is "opponent" or "noslide" or "unseen" or "nohold")
                        {
                            int viewer = game.Player.Identity.Observer.Value;
                            int other = Enumerable.Range(1, 7).First(i => i != viewer && world.Globals.CivsAlive.Contains(i));
                            world.Globals.GameOptions.EnemyMoves = turn != "noslide";
                            world.Globals.Rules.FlatWorld = turn == "noslide";
                            world.Map.StoredTopology = (ushort)(world.Globals.Rules.FlatWorld ? 0x8000 : 0);
                            world.Globals.GameOptions.SkipEnemyPauses = turn == "nohold";
                            world.Civilizations[viewer].Treaties[other].Contact = world.Civilizations[other].Treaties[viewer].Contact = true;
                            world.Civilizations[viewer].Treaties[other].Peace = world.Civilizations[other].Treaties[viewer].Peace = true;
                            int dx = turn == "unseen" ? 10 : 4;
                            var origin = new MapPoint(settler.Position.X + dx, settler.Position.Y);
                            var goal = new MapPoint(origin.X - 2, origin.Y);
                            foreach (var p in new[] { origin, goal })
                            {
                                world.Map.TileAt(p).Terrain = Terrain.Grassland;
                                world.Map.TileAt(p).Region = world.Map.TileAt(settler.Position).Region;
                                MapKnowledge.Explore(world, other, p);
                                if (turn != "unseen") { MapKnowledge.Explore(world, viewer, p); }
                            }
                            var slot = create.Create(new(2), new((byte)other), origin) ?? throw new InvalidOperationException("Missing opponent");
                            ref var rival = ref world.Entities.Units.At(slot);
                            rival.Visibility = CivilizationSet.Only(other);
                            if (turn != "unseen") { rival.Visibility = rival.Visibility.With(viewer); }
                            rival.Orders = UnitOrder.GoTo;
                            rival.Destination = goal;
                        }
                        if (turn == "pair")
                        {
                            var neighbor = new MapPoint(settler.Position.X + 2, settler.Position.Y);
                            world.Map.TileAt(neighbor).Terrain = Terrain.Grassland;
                            if (create.Create(settler.Type, game.Player.Identity.Observer, neighbor) is null)
                                throw new InvalidOperationException("Missing second actor");
                            MapKnowledge.Explore(world, game.Player.Identity.Observer.Value, neighbor);
                        }
                        if (turn != "city")
                        {
                            Write(game, runtime, new(settler.Slot, settler.Token));
                            return;
                        }
                    }
                    if (order != "last")
                    {
                        var second = create.Create(settler.Type, game.Player.Identity.Observer,
                            order == "wreck" ? new MapPoint(settler.Position.X + 4, settler.Position.Y) : settler.Position)
                            ?? throw new InvalidOperationException("A second settler is required");
                        ref var added = ref world.Entities.Units.At(second);
                        added.Flags.Veteran = true;
                        added.Orders = order is null ? UnitOrder.Fortified : UnitOrder.None;
                    }
                    var towns = new CityCreation(world, runtime.Process, new([], StringComparer.OrdinalIgnoreCase.Equals), create,
                        () => throw new InvalidOperationException("City fixture full"));
                    var observer = game.Player.Identity.Observer;
                    var from = settler.Position;
                    int x = from.X > world.Map.Geometry.Width / 2 ? -4 : 4;
                    if (order == "adjacent") x /= 2;
                    var destination = new MapPoint(from.X + x, from.Y);
                    ref var site = ref world.Map.TileAt(destination);
                    site.Terrain = Terrain.Grassland;
                    site.Region = world.Map.TileAt(from).Region;
                    var city = towns.Create(observer, destination) ?? throw new InvalidOperationException("No test city");
                    world.Entities.Cities.At(city).Name = "Juniper";
                    if (order == "compass")
                    {
                        for (int dx = -2; dx <= 2; ++dx)
                        {
                            int dy = 2 - Math.Abs(dx);
                            foreach (var y in new[] { from.Y + dy, from.Y - dy })
                            {
                                var neighbor = new MapPoint(from.X + dx, y);
                                ref var cell = ref world.Map.TileAt(neighbor);
                                cell.Terrain = Terrain.Grassland;
                                cell.Features = default;
                                cell.Region = site.Region;
                                MapKnowledge.Explore(world, observer.Value, neighbor);
                            }
                        }
                    }
                    if (order == "empire")
                    {
                        var west = new MapPoint(from.X - 2, from.Y);
                        world.Map.TileAt(west).Terrain = Terrain.Grassland;
                        world.Map.TileAt(west).Region = site.Region;
                        world.Map.TileAt(west).Features = default;
                        MapKnowledge.Explore(world, observer.Value, west);
                        var empireStacks = new StackOperations(world, new(100000, 128));
                        var working = new CityWorking(world, runtime.Process.Rules.Definitions, empireStacks);
                        var economy = new CityEconomy(world, runtime.Process.Rules, empireStacks);
                        int count = 1;
                        for (int y = 4; y < world.Map.Geometry.Height - 3 && count < 18; y += 6)
                        {
                            for (int xCity = 4; xCity < world.Map.Geometry.Width - 3 && count < 18; xCity += 8)
                            {
                                var p = new MapPoint(xCity, y);
                                if (Math.Abs(p.X - from.X) < 10 && Math.Abs(p.Y - from.Y) < 6 ||
                                    world.Map.CityOwner(p) != null || world.Entities.Units.Scanned.ToArray().Any(u => u.Token.Occupied && u.Position == p))
                                { continue; }
                                ref var tile = ref world.Map.TileAt(p);
                                tile.Terrain = Terrain.Grassland;
                                tile.Region = site.Region;
                                tile.Owner = observer.Value;
                                MapKnowledge.Explore(world, observer.Value, p);
                                var town = towns.Create(observer, p) ?? throw new InvalidOperationException("No empire city");
                                ref var entry = ref world.Entities.Cities.At(town);
                                entry.Name = ++count == 18 ? "Juniper" : $"Hill {count:D2}";
                                entry.Size = (sbyte)(count == 18 ? 6 : 2);
                                entry.FoodBox = 7;
                                entry.Flags.Disorder = count == 18;
                                entry.WorkedTiles = new CityWorkSet().With(20, true);
                                for (int index = 0; index < entry.Size; ++index)
                                {
                                    var worked = working.TilePosition(town, index);
                                    world.Map.TileAt(worked).Terrain = Terrain.Grassland;
                                    MapKnowledge.Explore(world, observer.Value, worked);
                                    entry.WorkedTiles = entry.WorkedTiles.With(index, true);
                                }
                                var guard = create.Create(new(2), observer, p) ?? throw new InvalidOperationException("No guard");
                                world.Entities.Units.At(guard).Orders = UnitOrder.Fortified;
                                world.Entities.Units.At(guard).Home = town;
                                var worker = create.Create(settler.Type, observer, p) ?? throw new InvalidOperationException("No worker");
                                world.Entities.Units.At(worker).Orders = UnitOrder.Sleeping;
                                world.Entities.Units.At(worker).Home = town;
                                economy.Calculate(town);
                            }
                        }
                        if (count != 18) { throw new InvalidOperationException("Insufficient sites for empire review."); }
                    }
                    if (order is not null)
                    {
                        var definitions = runtime.Process.Rules.Definitions;
                        definitions.Cosmic = definitions.Cosmic with { ShieldBoxRows = 10 };
                        definitions.Units[0] = definitions.Units[0] with { CostRows = 4, Role = RuleRole.Settle };
                        if (order is "lift" or "intercept" or "alone" or "used" or "busy" or "nofield" or "aircraft" or "ship")
                        {
                            world.Civilizations[observer.Value].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
                            world.Civilizations[observer.Value].NumAdvances = 1;
                            site.Owner = observer.Value;
                            var port = towns.Create(observer, from) ?? throw new InvalidOperationException("No departure city");
                            world.Entities.Cities.At(port).Name = "Harbor";
                            if (order != "nofield") BuildingQueries.SetBuilding(world, port, BuildingIds.Airport, true);
                            if (order != "alone") BuildingQueries.SetBuilding(world, city, BuildingIds.Airport, true);
                            world.Entities.Cities.At(city).Flags.Airlifted = order == "busy";
                            world.Entities.Cities.At(port).Flags.Airlifted = order == "used";
                            if (order is "ship" or "aircraft")
                                definitions.Units[0] = definitions.Units[0] with { Domain = order == "ship" ? RuleDomain.Sea : RuleDomain.Air };
                            if (order == "intercept")
                            {
                                int rival = Enumerable.Range(1, 7).First(i => i != observer.Value && world.Globals.CivsAlive.Contains(i));
                                world.Civilizations[observer.Value].Treaties[rival].War = true;
                                definitions.Units[UnitTypeIds.Fighter] = definitions.Units[0] with
                                { Domain = RuleDomain.Air, Movement = 15, Role = RuleRole.AirSuperiority };
                                var station = new MapPoint(from.X - x, from.Y);
                                world.Map.TileAt(station).Terrain = Terrain.Plains;
                                for (int i = 0; i < 16; i++)
                                {
                                    var fighter = create.Create(new(UnitTypeIds.Fighter), new((byte)rival), station)
                                        ?? throw new InvalidOperationException("No fighter");
                                    world.Entities.Units.At(fighter).Flags.Veteran = true;
                                }
                            }
                        }
                        if (order is "coast" or "port" or "unload" or "stranded")
                        {
                            var carrier = settler.Slot;
                            var soldier = game.Player.OwnUnits().Records.Single(u => u.Slot != carrier && u.Position == from);
                            var landing = new MapPoint(from.X + 2, from.Y);
                            world.Map.TileAt(from).Terrain = Terrain.Ocean;
                            world.Map.TileAt(landing).Terrain = Terrain.Grassland;
                            definitions.Units[UnitTypeIds.Transport] = definitions.Units[0] with
                            {
                                Identity = definitions.Units[UnitTypeIds.Transport].Identity,
                                Capacity = 3,
                                Role = RuleRole.SeaTransport,
                                Domain = RuleDomain.Sea,
                                Movement = 6
                            };
                            world.Civilizations[observer.Value].UnitsActive[0]--;
                            world.Civilizations[observer.Value].UnitsActive[UnitTypeIds.Transport]++;
                            world.Entities.Units.At(carrier).Type = new(UnitTypeIds.Transport);
                            ref var passenger = ref world.Entities.Units.At(soldier.Slot);
                            passenger.Orders = UnitOrder.Sleeping;
                            passenger.Carrier = carrier;
                            if (order == "stranded") UnitMovement.Exhaust(world, definitions, ref passenger);
                            if (order == "port")
                            {
                                var destinationPort = towns.Create(observer, landing) ?? throw new InvalidOperationException("No port");
                                world.Entities.Cities.At(destinationPort).Name = "Bay";
                                world.Map.TileAt(landing).Owner = observer.Value;
                            }
                            MapKnowledge.Explore(world, observer.Value, landing);
                            MapKnowledge.Remember(world, observer.Value, landing);
                            MapKnowledge.Remember(world, observer.Value, from);
                        }
                        if (order is "zone" or "ford" or "fuel" or "wreck" or "partial" or "fighter" or "amphibious" or "pacifist" or "tired" or "keepgoing" or "halt")
                        {
                            var to = new MapPoint(from.X + (order == "wreck" ? -2 : 2), from.Y);
                            ref var actor = ref world.Entities.Units.At(settler.Slot);
                            world.Map.TileAt(to).Terrain = order == "ford" ? Terrain.Ocean : Terrain.Grassland;
                            world.Map.TileAt(to).Region = site.Region;
                            world.Map.TileAt(to).Features = default;
                            definitions.Terrain[(int)Terrain.Grassland] = definitions.Terrain[(int)Terrain.Grassland] with
                            { MovementCost = (byte)(order == "partial" ? 10 : 1) };
                            world.Globals.GameOptions.Tutorial = false;
                            world.Globals.GameOptions.MouseGoTo = true;
                            if (order is "keepgoing" or "halt")
                            {
                                actor.AuxiliaryTimer = 47;
                                definitions.Units[0] = definitions.Units[0] with { Movement = 6 };
                                MapKnowledge.Explore(world, observer.Value, destination);
                                MapKnowledge.Remember(world, observer.Value, destination);
                            }
                            if (order is "partial" or "tired") actor.MovesUsed = 2;
                            if (order is "zone" or "fighter" or "amphibious" or "pacifist" or "tired")
                            {
                                int rival = Enumerable.Range(1, 7).First(i => i != observer.Value && world.Globals.CivsAlive.Contains(i));
                                var post = order == "zone" ? new MapPoint(from.X + 1, from.Y - 1) : to;
                                world.Map.TileAt(post).Terrain = Terrain.Grassland;
                                definitions.Units[2] = definitions.Units[0] with
                                { Identity = definitions.Units[2].Identity, Role = RuleRole.Attack, Attack = 2, Defense = 1, Firepower = 1 };
                                if (order == "fighter") definitions.Units[2] = definitions.Units[2] with { Domain = RuleDomain.Air, Range = 2 };
                                if (order == "amphibious") world.Map.TileAt(from).Terrain = Terrain.Ocean;
                                if (order is "tired" or "fighter" or "amphibious") definitions.Units[0] = definitions.Units[0] with { Role = RuleRole.Attack, Attack = 8, Firepower = 1 };
                                world.Civilizations[observer.Value].Treaties[rival] = world.Civilizations[rival].Treaties[observer.Value] =
                                    new() { Contact = true, War = true };
                                var guard = create.Create(new(2), new((byte)rival), post) ?? throw new InvalidOperationException("No guard");
                                MapKnowledge.Explore(world, observer.Value, post);
                                MapKnowledge.MarkUnitSeen(world, guard, observer.Value);
                            }
                            if (order is "fuel" or "wreck")
                            {
                                bool shipLoss = order == "wreck";
                                int type = shipLoss ? 32 : 27;
                                definitions.Units[type] = definitions.Units[0] with
                                {
                                    Identity = definitions.Units[type].Identity,
                                    Movement = 3,
                                    Range = (byte)(shipLoss ? 0 : 1),
                                    Domain = shipLoss ? RuleDomain.Sea : RuleDomain.Air,
                                    Role = RuleRole.Attack,
                                    Attack = 1,
                                    Abilities = new() { CoastBound = shipLoss }
                                };
                                world.Civilizations[observer.Value].UnitsActive[0]--;
                                world.Civilizations[observer.Value].UnitsActive[type]++;
                                actor.Type = new((byte)type);
                                if (shipLoss)
                                {
                                    definitions.Cosmic = definitions.Cosmic with { TriremeLossDenominator = 1 };
                                    world.Civilizations[observer.Value].Advances = default;
                                    world.Civilizations[observer.Value].NumAdvances = 0;
                                    for (int dx = -2; dx <= 2; dx++)
                                        for (int dy = -2; dy <= 2; dy++)
                                            if ((dx + dy) % 2 == 0) world.Map.TileAt(new(to.X + dx, to.Y + dy)).Terrain = Terrain.Ocean;
                                    MapKnowledge.Remember(world, observer.Value, from);
                                }
                            }
                            MapKnowledge.Explore(world, observer.Value, to);
                            MapKnowledge.Remember(world, observer.Value, to);
                        }
                        if (order is "expel" or "unnamed" or "standdown" or "challenge" or "outside" or "overrule" or "reprisal" or "truce" or "stackwin" or "lostattack" or "chieftain" or "swift" or "customsound" or "badwave" or "obscured" or "reduced" or "declinespecial" or "shield" or "special")
                        {
                            int rival = Enumerable.Range(1, 7).First(i => i != observer.Value && world.Globals.CivsAlive.Contains(i));
                            var other = new CivilizationSlot((byte)rival);
                            definitions.Units[2] = definitions.Units[0] with
                            { Identity = definitions.Units[2].Identity, Attack = 4, Role = RuleRole.Attack };
                            definitions.Units[46] = definitions.Units[0] with
                            { Identity = definitions.Units[46].Identity, Attack = 0, Role = RuleRole.Diplomacy };
                            ref var us = ref world.Civilizations[observer.Value];
                            us.UnitsActive[0]--;
                            us.UnitsActive[2]++;
                            world.Entities.Units.At(settler.Slot).Type = new(2);
                            us.Treaties[rival] = world.Civilizations[rival].Treaties[observer.Value] =
                                new() { Contact = true, Peace = true };
                            if (order is "overrule" or "reprisal")
                            {
                                us.Government = Government.Democracy;
                                us.DiploRandom = (byte)(order == "overrule" ? 90 : 0);
                                world.Civilizations[rival].Treaties[observer.Value].SneakAttack = order == "reprisal";
                            }
                            if (order == "truce")
                                us.Treaties[rival] = world.Civilizations[rival].Treaties[observer.Value] =
                                    new() { Contact = true, Ceasefire = true, Tribute = true };
                            var position = new MapPoint(from.X + (order == "outside" ? -2 : 2), from.Y);
                            var home = new MapPoint(from.X - 4, from.Y);
                            foreach (var point in new[] { position, home })
                            {
                                world.Map.TileAt(point).Terrain = Terrain.Grassland;
                                world.Map.TileAt(point).Region = site.Region;
                            }
                            var refuge = towns.Create(other, home) ?? throw new InvalidOperationException("Missing refuge");
                            world.Entities.Cities.At(refuge).Name = order == "unnamed" ? "" : "Hillside";
                            world.Entities.Cities.At(refuge).Size = 6;
                            BuildingQueries.SetBuilding(world, refuge, BuildingIds.Palace, true);
                            us.LastContactTurn[rival] = world.Civilizations[rival].LastContactTurn[observer.Value] = world.Globals.Turn;
                            if (order is "stackwin" or "lostattack" or "chieftain" or "swift" or "customsound" or "badwave" or "obscured" or "reduced")
                            {
                                if (order == "chieftain")
                                {
                                    other = new(0);
                                    rival = 0;
                                    world.Globals.BarbarianActivity = 2;
                                    us.Gold = 30;
                                }
                                us.Treaties[rival] = world.Civilizations[rival].Treaties[observer.Value] =
                                    new() { Contact = true, War = true };
                                world.Globals.Rules.NormalCombat = true;
                                world.Globals.GameOptions.FastSlide = order == "swift";
                                world.Globals.GameOptions.Sound = true;
                                definitions.Terrain[(int)Terrain.Grassland] = definitions.Terrain[(int)Terrain.Grassland] with { DefenseFactor = 2 };
                                bool lost = order == "lostattack";
                                definitions.Units[2] = definitions.Units[2] with { Attack = (byte)(lost ? 1 : 18), Firepower = 2 };
                                definitions.Units[46] = definitions.Units[46] with
                                {
                                    Defense = (byte)(lost ? 20 : 1),
                                    Firepower = 2,
                                    Role = order == "chieftain" ? RuleRole.Diplomacy : RuleRole.Defend
                                };
                                if (order is "stackwin" or "obscured")
                                {
                                    world.Globals.WonderCity[WonderIds.SunTzu] = (short)city.Value;
                                    definitions.WonderObsolescence[WonderIds.SunTzu] = AdvanceReference.Never;
                                    var guard = create.Create(new(46), other, position) ?? throw new InvalidOperationException("Missing second defender");
                                    if (order == "stackwin") MapKnowledge.MarkUnitSeen(world, guard, observer.Value);
                                }
                            }
                            if (order is "declinespecial" or "shield" or "special")
                            {
                                world.Globals.GameOptions.Sound = true;
                                definitions.Units[2] = definitions.Units[2] with { Attack = 99 };
                                definitions.Units[46] = definitions.Units[46] with { Attack = 1, Role = RuleRole.Defend };
                                if (order == "shield") BuildingQueries.SetBuilding(world, refuge, BuildingIds.SdiDefense, true);
                                var reserve = new MapPoint(from.X - 2, from.Y);
                                world.Map.TileAt(reserve).Terrain = Terrain.Grassland;
                                _ = create.Create(new(0), observer, reserve) ?? throw new InvalidOperationException("Missing reserve");
                            }
                            var intruder = create.Create(new(46), other, position) ?? throw new InvalidOperationException("Missing intruder");
                            MapKnowledge.Explore(world, observer.Value, position);
                            MapKnowledge.Remember(world, observer.Value, position);
                            MapKnowledge.MarkUnitSeen(world, intruder, observer.Value);
                        }
                        if (order is "market" or "unseen" or "notrade" or "investigated" or "ownvisit")
                        {
                            int rival = Enumerable.Range(1, 7).First(i => i != observer.Value && world.Globals.CivsAlive.Contains(i));
                            var cityOwner = order == "ownvisit" ? observer : new CivilizationSlot((byte)rival);
                            var position = new MapPoint(from.X - x, from.Y);
                            ref var land = ref world.Map.TileAt(position);
                            land.Terrain = Terrain.Grassland;
                            land.Owner = cityOwner.Value;
                            // Deliberate overlap to exercise the P01 early return over an
                            // otherwise selectable local unit in a loaded position.
                            if (order is "notrade" or "unseen")
                            {
                                _ = create.Create(settler.Type, observer, position) ?? throw new InvalidOperationException("No underlying unit");
                                land.Owner = cityOwner.Value;
                            }
                            var port = towns.Create(cityOwner, position) ?? throw new InvalidOperationException("No trade city");
                            ref var visited = ref world.Entities.Cities.At(port);
                            visited.Name = "Hillside";
                            visited.Flags.Investigated = order == "investigated";
                            visited.Demands[0] = 1;
                            visited.Demands[1] = -2;
                            visited.Demands[2] = 3;
                            definitions.Commodities[1] = new("commodity.1", "Apples");
                            definitions.Commodities[2] = new("commodity.2", "Pears");
                            definitions.Commodities[3] = new("commodity.3", "Melons");
                            bool trade = order is "market" or "unseen";
                            world.Civilizations[observer.Value].Advances = trade ? default(AdvanceSet).With(AdvanceIds.Trade) : default;
                            world.Civilizations[observer.Value].NumAdvances = (byte)(trade ? 1 : 0);
                            MapKnowledge.Explore(world, observer.Value, position);
                            MapKnowledge.Remember(world, observer.Value, position);
                            if (order != "unseen") MapKnowledge.RevealCity(world, observer.Value, port);
                        }
                        if (order is "settle" or "last" or "join" or "crowded" or "adjacent" or "sea" or "capacity")
                        {
                            // CityCreation sets the site flag. Populate the W01 owner that
                            // ordinary founding inherits from the settler on that tile.
                            site.Owner = observer.Value;
                            definitions.Cosmic = definitions.Cosmic with { AqueductSize = 8 };
                            ref var ground = ref world.Map.TileAt(from);
                            ground.Terrain = order == "sea" ? Terrain.Ocean : Terrain.Plains;
                            if (order is "join" or "crowded")
                            {
                                var port = towns.Create(observer, from) ?? throw new InvalidOperationException("No test city");
                                ref var village = ref world.Entities.Cities.At(port);
                                village.Name = "Bay";
                                village.Size = (sbyte)(order == "join" ? 2 : 8);
                            }
                            else if (order == "capacity")
                            {
                                for (int y = 0; y < world.Map.Geometry.Height && world.Entities.Cities.End < EntityLimits.CreatableCities; y++)
                                {
                                    for (int column = y % 2; column < world.Map.Geometry.Width && world.Entities.Cities.End < EntityLimits.CreatableCities; column += 2)
                                    {
                                        var p = new MapPoint(column, y);
                                        if (Math.Abs(column - from.X) <= 6 && Math.Abs(y - from.Y) <= 4 || world.Map.CityOwner(p) != null) continue;
                                        world.Map.TileAt(p).Terrain = Terrain.Plains;
                                        world.Map.TileAt(p).Owner = observer.Value;
                                        var slot = towns.Create(observer, p) ?? throw new InvalidOperationException("Could not populate cities");
                                        world.Entities.Cities.At(slot).Name = "City " + slot.Value;
                                    }
                                }
                                if (world.Entities.Cities.End != EntityLimits.CreatableCities)
                                    throw new InvalidOperationException("Insufficient tiles for city limit.");
                            }
                            MapKnowledge.Explore(world, observer.Value, from);
                        }
                        if (order is "worker" or "engineer" or "pillage" or "blocked")
                        {
                            var terrain = (int)Terrain.Plains;
                            ref var land = ref world.Map.TileAt(from);
                            land.Terrain = Terrain.Plains;
                            land.Features = MapFeatures.Unit | (order switch
                            {
                                "pillage" => MapFeatures.Road | MapFeatures.Irrigation,
                                "blocked" => MapFeatures.Road | MapFeatures.Railroad,
                                _ => MapFeatures.Pollution
                            });
                            definitions.Cosmic = definitions.Cosmic with { TransformationWork = 6 };
                            definitions.Terrain[terrain] = definitions.Terrain[terrain] with
                            {
                                MovementCost = 2,
                                Work = new(new((TerrainResult)Terrain.Grassland, WorkTurns: 6),
                                    new((TerrainResult)Terrain.Hills, WorkTurns: 6), (TerrainResult)Terrain.Forest)
                            };
                            ref var workforce = ref world.Civilizations[observer.Value];
                            workforce.Advances = default(AdvanceSet).With(AdvanceIds.Radio).With(AdvanceIds.Construction);
                            workforce.NumAdvances = 2;
                            int type = order switch { "engineer" => UnitTypeIds.Engineers, "pillage" => UnitTypeIds.Warriors, _ => UnitTypeIds.Settlers };
                            definitions.Units[type] = definitions.Units[0] with
                            {
                                Identity = definitions.Units[type].Identity,
                                Role = order == "pillage" ? RuleRole.Attack : RuleRole.Settle,
                                Attack = (byte)(order == "pillage" ? 2 : 0),
                                Prerequisite = AdvanceReference.None,
                                ObsoleteBy = AdvanceReference.Never
                            };
                            workforce.UnitsActive[0]--;
                            workforce.UnitsActive[type]++;
                            world.Entities.Units.At(settler.Slot).Type = new((byte)type);
                            MapKnowledge.Explore(world, observer.Value, from);
                        }
                        if (order == "tradehome")
                        {
                            const int caravan = 48;
                            definitions.Units[caravan] = definitions.Units[0] with
                            { Identity = definitions.Units[caravan].Identity, Role = RuleRole.Trade };
                            world.Civilizations[observer.Value].UnitsActive[0]--;
                            world.Civilizations[observer.Value].UnitsActive[caravan]++;
                            world.Entities.Units.At(settler.Slot).Type = new(caravan);
                        }
                        world.Globals.GameOptions.Wait = true;
                        world.Entities.Units.At(settler.Slot).Home = city;
                        if (order is "links" or "gap" or "tradehome" or "rehome" or "credit")
                        {
                            var port = towns.Create(observer, from) ?? throw new InvalidOperationException("No home city");
                            world.Entities.Cities.At(port).Name = "Harbor";
                            world.Entities.Cities.At(port).ShieldBox = 3;
                            if (order is "links" or "gap")
                            {
                                ref var harbor = ref world.Entities.Cities.At(port);
                                harbor.RouteCount = 1;
                                harbor.RoutePartners[0] = city;
                                harbor.RouteGoods[0] = 0;
                                var middle = new MapPoint(from.X + x / 2, from.Y);
                                world.Map.TileAt(middle).Terrain = Terrain.Grassland;
                                world.Map.TileAt(middle).Region = site.Region;
                                foreach (var point in new[] { from, middle, destination })
                                { MapKnowledge.Explore(world, observer.Value, point); }
                                world.Map.TileAt(middle).Features = MapFeatures.Road;
                                world.Map.RememberedLayer(observer.Value)[world.Map.Geometry.TileIndex(middle)!.Value] =
                                    order == "links" ? MapFeatures.Road : MapFeatures.None;
                                var stale = game.Player.ObserveTradePaths(new(port, harbor.Token), ulong.MaxValue);
                                if (stale.Count != 0) { throw new InvalidDataException("Stale map returned trade links"); }
                            }
                        }
                    }
                    if (order is null) world.Map.TileAt(new(from.X + x / 2, from.Y)).Features |= MapFeatures.Pollution;
                    world.Globals.ActiveUnit = settler.Slot;
                    world.MovementMode = MovementMode.MoveUnits;
                    Write(game, runtime, new(settler.Slot, settler.Token));
                });
            }
            else if (capture) FoundationSuite.WithDesktopCaptureMove((game, runtime, unit, _) => Write(game, runtime, unit));
            else FoundationSuite.WithDesktopHutMove((game, runtime, unit) => Write(game, runtime, unit));
        }
        finally { Directory.Delete(root, true); }
    }
    internal static void CheckArrival(string path, int year)
    {
        var saved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(path));
        FoundationSuite.WithRestoredOrdinaryOwner(saved.Engine, (owner, runtime) =>
        {
            ref var civ = ref runtime.World.Civilizations[owner.Game.Player.Identity.Observer.Value];
            if (!civ.SpaceshipFlags.Launched || civ.SpaceshipArrivalYear != year)
                throw new InvalidDataException("Restored launch or arrival differs from the displayed report.");
        });
    }

    internal static void ReadThrone(string path)
    {
        var saved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(path));
        FoundationSuite.WithRestoredOrdinaryOwner(saved.Engine, (owner, _) =>
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(owner.Game.ReadThrone()!.Room)));
    }

    internal static void CheckCaravanStack(string before, string after)
    {
        static int[] Escorts(string path, bool arrived)
        {
            var saved = DesktopNativeContentSaveCodec.Decode(File.ReadAllBytes(path));
            int[] order = [];
            FoundationSuite.WithRestoredNativeOwnerState(saved.Engine, (owner, runtime) =>
            {
                var units = owner.Game.Player.OwnUnits().Records;
                var freight = units.Single(u => u.Type.Value == UnitTypeIds.Freight);
                var origin = new MapPoint(14, 16);
                if (freight.Position != (arrived ? new MapPoint(16, 16) : origin)) throw new InvalidDataException("Freight position");
                var stacks = new StackOperations(runtime.World, new(100000, 128));
                var first = stacks.First(units.First(u => u.Position == origin).Slot.Value);
                var slots = new List<int>();
                for (int slot = first; slot >= 0; slot = stacks.Next(slot))
                {
                    if (slots.Contains(slot) || !units.Any(u => u.Slot.Value == slot && u.Position == origin))
                        throw new InvalidDataException("Invalid stack link");
                    slots.Add(slot);
                }
                if (slots.Count != (arrived ? 2 : 3)) throw new InvalidDataException("Incomplete stack");
                order = slots.Where(s => s != freight.Slot.Value).ToArray();
            });
            return order;
        }
        if (!Escorts(before, false).SequenceEqual(Escorts(after, true))) throw new InvalidDataException("Escort order changed");
    }
    // Compare restored simulation state independently of desktop viewport, content paths
    // and the two deliberately varied F03 settings. No graphics-only mock owner.
    internal static void CompareMotion(params string[] paths)
    {
        foreach (string leaf in new[] { "order.oc2save", "Single-Loaded.oc2save" })
        {
            (string World, Pcg32Position Gameplay, Pcg32Position Presentation)? reference = null;
            foreach (string path in paths)
            {
                var saved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(Path.Combine(path, leaf)));
                FoundationSuite.WithRestoredOrdinaryOwner(saved.Engine, (owner, runtime) =>
                {
                    var world = runtime.World;
                    if (!owner.Game.NeedsInput || world.Globals.GameOptions.FastSlide != (path == paths[1])
                        || world.Globals.GameOptions.Sound != (path != paths[1] || leaf == "order.oc2save"))
                    { throw new InvalidDataException("Unexpected input boundary, sound or speed in " + path); }
                    world.Globals.GameOptions.FastSlide = false;
                    world.Globals.GameOptions.Sound = true;
                    var bytes = OpenCiv2.Formats.NativeWorldRecordCodec.Encode(world);
                    var digest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
                    var result = (digest, runtime.GameplayRandom.Capture().Position, runtime.PresentationRandom.Capture().Position);
                    reference ??= result;
                    if (reference.Value != result)
                    { throw new InvalidDataException($"World or RNG mismatch for {leaf} in {path}: {reference} / {result}"); }
                });
            }
            Console.WriteLine($"{leaf} {reference}");
        }
    }

    internal static void CheckOpponent(string original, string next)
    {
        UnitToken token = default;
        MapPoint goal = default;
        FoundationSuite.WithRestoredOrdinaryOwner(DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(original)).Engine, (_, runtime) =>
        {
            var rival = runtime.World.Entities.Units.Scanned.ToArray().Single(u =>
                u.Token.Occupied && u.Type.Value == 2 && u.Orders == UnitOrder.GoTo);
            token = rival.Token;
            goal = rival.Destination;
            if (rival.Position == goal) { throw new InvalidDataException("Expected a pending rival move."); }
        });
        FoundationSuite.WithRestoredOrdinaryOwner(DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(next)).Engine, (_, runtime) =>
        {
            var rival = runtime.World.Entities.Units.Scanned.ToArray().Single(u => u.Token == token);
            if (rival.Position != goal) { throw new InvalidDataException($"Rival at {rival.Position}, expected {goal}."); }
        });
    }

    internal static void CheckEncounter(string path, string outcome)
    {
        var saved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(path));
        FoundationSuite.WithRestoredOrdinaryOwner(saved.Engine, (owner, runtime) =>
        {
            var world = runtime.World;
            if (outcome is "declinespecial" or "shield" or "special")
            {
                bool retained = owner.Game.Player.OwnUnits().Records.Any(u => u.Type.Value == 2);
                bool present = world.Entities.Units.Scanned.ToArray().Any(u => u.Token.Occupied && u.Type.Value == 46);
                if (retained != (outcome == "declinespecial") || present != (outcome != "special"))
                    throw new InvalidDataException("Special attack result differs from the saved position.");
                return;
            }
            if (outcome is "stackwin" or "lostattack" or "chieftain" or "swift" or "customsound" or "badwave" or "obscured" or "reduced")
            {
                var roster = owner.Game.Player.OwnUnits().Records;
                if (outcome == "chieftain" && world.Civilizations[owner.Game.Player.Identity.Observer.Value].Gold != 130)
                    throw new InvalidDataException("Missing ransom.");
                bool lost = outcome == "lostattack";
                var visitor = world.Entities.Units.Scanned.ToArray().Count(u => u.Token.Occupied && u.Type.Value == 46);
                if (visitor != (lost ? 1 : 0) || roster.Any(u => u.Type.Value == 2) == lost ||
                    outcome == "stackwin" && !world.Entities.Units.At(roster.Single(u => u.Type.Value == 2).Slot).Flags.Veteran)
                    throw new InvalidDataException("Incorrect battle casualties or promotion.");
                return;
            }
            if (outcome == "reprisal")
            {
                int local = owner.Game.Player.Identity.Observer.Value;
                int rival = Enumerable.Range(1, 7).First(i => i != local && world.Globals.CivsAlive.Contains(i));
                if (!world.Civilizations[local].Treaties[rival].War || !world.Civilizations[rival].Treaties[local].War)
                    throw new InvalidDataException("The attack did not produce war.");
                return;
            }
            var actor = owner.Game.Player.OwnUnits().Records.Single(u => u.Type.Value == 2);
            int us = owner.Game.Player.Identity.Observer.Value;
            bool charged = outcome is not ("standdown" or "expel" or "unnamed");
            if (actor.Position != new MapPoint(22, 20) || world.Globals.ActiveUnit is null ||
                (world.Globals.ActiveUnit != actor.Slot) != charged || (world.Entities.Units.At(actor.Slot).MovesUsed != 0) != charged)
                throw new InvalidDataException("Wrong position or focus after the encounter.");
            var expected = new MapPoint(outcome is "expel" or "unnamed" ? 18 : outcome == "outside" ? 20 : 24, 20);
            for (int i = 0; i < world.Entities.Units.End; ++i)
            {
                ref var unit = ref world.Entities.Units.Storage[i];
                if (!unit.Token.Occupied || unit.Type.Value != 46) continue;
                int them = unit.Owner.Value;
                if (outcome == "truce" && unit.Position == expected && world.Civilizations[us].Treaties[them].Ceasefire &&
                    world.Civilizations[them].Treaties[us].Ceasefire) return;
                if (unit.Position != expected || them == us || !world.Civilizations[us].Treaties[them].Peace ||
                    !world.Civilizations[them].Treaties[us].Peace)
                    throw new InvalidDataException("Wrong return or treaty after the encounter.");
                return;
            }
            throw new InvalidDataException("Missing visitor after the encounter.");
        });
    }

    internal static void CheckAirports(string path)
    {
        var saved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(path));
        FoundationSuite.WithRestoredOrdinaryOwner(saved.Engine, (owner, runtime) =>
        {
            foreach (string name in new[] { "Harbor", "Juniper" })
            {
                var city = owner.Game.Player.OwnCities().Records.Single(c => c.Name == name);
                if (!runtime.World.Entities.Cities.At(city.Slot).Flags.Airlifted)
                    throw new InvalidDataException($"Airlift did not use {name}.");
            }
        });
    }

    internal static void CheckJob(string path, int actor, string task)
    {
        var saved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(path));
        FoundationSuite.WithRestoredOrdinaryOwner(saved.Engine, (owner, runtime) =>
        {
            var world = runtime.World;
            var original = owner.Game.Player.OwnUnits().Records.Single(u => u.Slot.Value == actor);
            ref var unit = ref world.Entities.Units.At(original.Slot);
            if (task == "recall")
            {
                if (unit.Orders != UnitOrder.GoTo || unit.Home is not { } home ||
                    unit.Destination != world.Entities.Cities.At(home).Position ||
                    unit.Destination != new MapPoint(18, 20) || unit.Position != new MapPoint(22, 20))
                    throw new InvalidDataException("City recall did not preserve the route to the supporting city.");
                return;
            }
            if (task == "automate")
            {
                if (!unit.Flags.Automated)
                    throw new InvalidDataException("Worker did not keep its automation flag.");
                return;
            }
            if (world.Globals.ActiveUnit == original.Slot)
                throw new InvalidDataException("Order did not advance activation.");
            if (task == "pillage")
            {
                var features = world.Map.TileAt(unit.Position).Features;
                if (features.HasFlag(MapFeatures.Road) || !features.HasFlag(MapFeatures.Irrigation) || unit.MovesUsed == 0)
                    throw new InvalidDataException("Pillage should remove only the road and spend movement.");
            }
            else
            {
                var order = (UnitOrder)int.Parse(task, System.Globalization.CultureInfo.InvariantCulture);
                if (unit.Orders != order || TerrainWorkOrders.IsWork(order) &&
                    (unit.Counter != (unit.Type.Value == UnitTypeIds.Engineers ? 2 : 1) || unit.MovesUsed == 0))
                    throw new InvalidDataException("Restored order or work counter mismatch.");
            }
        });
    }

    internal static void CheckStackOrder(string path)
    {
        var saved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(path));
        FoundationSuite.WithRestoredOrdinaryOwner(saved.Engine, (owner, runtime) =>
        {
            var veteran = owner.Game.Player.ObserveSinglePlayer()!.Units.Single(u => u.Veteran && u.Unit.Type.Value == 0);
            var city = owner.Game.Player.OwnCities().Records.Single(c => c.Name == "Juniper");
            ref var unit = ref runtime.World.Entities.Units.At(veteran.Unit.Slot);
            if (unit.Orders != UnitOrder.GoTo || unit.Destination != city.Position || unit.Position == city.Position || unit.MovesUsed != 0)
                throw new InvalidDataException("Saved Goto City did not preserve the chosen unit, destination and movement.");
        });
    }

    internal static void Compare(string first, string second)
    {
        var a = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(first));
        var b = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(second));
        FoundationSuite.CompareArrivalMoveOwners(a.Engine, b.Engine);
        Console.WriteLine("World, gameplay/presentation RNG and command state agree.");
    }
}
