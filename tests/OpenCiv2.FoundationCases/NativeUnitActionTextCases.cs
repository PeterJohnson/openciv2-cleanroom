using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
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
    // Authored cleanroom presentation fixtures, not original-game observations.
    private static void AddNativeUnitActionMessages(JsonObject document)
    {
        foreach (var (id, template) in new[] {
            ("airlift-ship", "Ships cannot be airlifted."),
            ("airlift-aircraft", "Aircraft cannot be airlifted."),
            ("airlift-no-airport", "This unit must be in a city with an airport to airlift."),
            ("airlift-already-used", "The airport at {name} has already been used this turn."),
            ("airlift-no-destinations", "No other owned city has an airport."),
            ("airlift-shot-down", "{name} fighters shot down the airlift."),
            ("airlift-arrived", "The airlift from {name} arrived at {destination}."),
            ("founding-requires-settler", "Only settler-role units can found or join a city."),
            ("founding-ocean", "A city cannot be founded on the ocean."),
            ("founding-adjacent-city", "A city cannot be founded next to another city."),
            ("founding-population-limit", "This city has reached the population limit of {number} for joining settlers."),
            ("work-action-fortress", "build a fortress"),
            ("work-action-road", "build a road or railroad"),
            ("work-action-irrigate", "irrigate"),
            ("work-action-mine", "mine"),
            ("work-action-transform", "transform terrain"),
            ("work-action-clean", "clean pollution"),
            ("work-action-airbase", "build an airbase"),
            ("work-action-other", "perform this terrain work"),
            ("work-rejected", "{unit} cannot {action}. {reason}"),
            ("founded", "Founded {city} in year {year}."),
            ("first-production", "Choose what to produce in {city} using the city window."),
            ("barbarian-landing", "Barbarians are landing near {city} at ({x}, {y})."),
            ("name-city", "Name the new city"),
            ("found-city", "Found city"),
            ("city-name", "City name"),
            ("disband-prompt", "Disband {name}?"),
            ("keep", "Keep"),
            ("disband", "Disband"),
            ("airlift-warning", "Enemy fighters threaten this airlift. Proceed?"),
            ("cancel", "Cancel"),
            ("airlift", "Airlift"),
            ("airlift-destination", "Select an airlift destination"),
            ("ransom", "{text}\n\nPay {number} gold to spare {city}?"),
            ("pay-ransom", "Pay {number} gold"),
            ("refuse", "Refuse"),
            ("creation-too-many-units", "No free unit capacity remains. The new unit could not be created."),
            ("creation-ships", "A naval unit is ready. Select it to inspect its movement and orders."),
            ("creation-aircraft", "An aircraft is ready. Select it to inspect its movement and orders."),
            ("creation-caravan", "A trade unit is ready. It can travel to a city to deliver its cargo."),
            ("creation-first-military", "Your first military unit is ready. Select it to inspect its movement and orders."),
            ("creation-second-military", "Your second military unit is ready. Select a unit to give it orders."),
            ("spy-survived", "Your {unit} escaped and will become a veteran."),
            ("spy-veteran-survived", "Your {unit} survived another mission as a veteran."),
            ("spy-died", "Your {unit} died during the escape attempt."),
            ("spy-caught", "Your {unit} was caught and lost."),
            ("spy-destination", "{text} Destination: {destination}."),
            ("civilization-destroyed", "The {adjective} civilization has been destroyed by the {name}."),
            ("spaceship-returning", "The {adjective} spaceship is returning home."),
            ("spaceship-destroyed", "The {adjective} spaceship has been destroyed."),
            ("civil-war", "Civil war has divided the {adjective} civilization. The {other} rebels have emerged."),
            ("incident-leniency", "The {name} show leniency over the stolen knowledge. Attitude: {attitude}."),
            ("incident-terror", "The {name} vow revenge over your espionage."),
            ("incident-war", "Your espionage against the {name} has become a cause for war."),
            ("incident-allied", "The {name} are breaking their alliance over your espionage."),
            ("incident-senate-scandal", "An espionage scandal involving the {name} forces your government to resign."),
            ("requires-unit-role", "Requires a unit with the {name} role."),
            ("configured-location", "the configured location"),
            ("requires-building-advance", "Requires {advance}, the prerequisite for {name}."),
            ("building-advance-unavailable", "The prerequisite for {name} is unavailable."),
            ("rejection-requires-advance", "Requires {name}."),
            ("rejection-already-building", "{name} is already present in this city."),
            ("rejection-excludes-building", "Cannot build while {name} is present in this city."),
            ("rejection-excludes-wonder", "Cannot build while {name} has an active effect."),
            ("rejection-excludes-wonder-exists", "Cannot build after {name} has been built."),
            ("rejection-requires-building", "Requires {name} in this city."),
            ("rejection-requires-unit-type", "Requires {name}."),
            ("rejection-requires-government", "Requires {name} government."),
            ("rejection-requires-location", "Requires {name}."),
            ("rejection-requires-wonder", "Requires the active effect of {name}."),
            ("rejection-requires-wonder-exists", "Requires {name} to have been built."),
            ("rejection-rule-hook", "The configured requirement '{name}' is not met."),
            ("rejection-cannot-improve", "This terrain cannot receive that improvement."),
            ("rejection-already-airbase", "An airbase is already present."),
            ("rejection-already-fortress", "A fortress is already present."),
            ("rejection-already-railroad", "A railroad is already present."),
            ("rejection-already-mining", "A mine is already present."),
            ("rejection-no-water", "No irrigation water is available."),
            ("rejection-already-farmland", "Farmland is already present."),
            ("rejection-no-pollution", "There is no pollution to clean."),
            ("rule-unavailable", "The configured rule does not permit this action."),
            ("role-attack", "Attack"),
            ("role-defend", "Defend"),
            ("role-naval-superiority", "NavalSuperiority"),
            ("role-air-superiority", "AirSuperiority"),
            ("role-sea-transport", "SeaTransport"),
            ("role-settle", "Settle"),
            ("role-diplomacy", "Diplomacy"),
            ("role-trade", "Trade"),
            ("work-label-road", "Build road or railroad"),
            ("work-label-irrigate", "Irrigate"),
            ("work-label-mine", "Mine"),
            ("work-label-fortress", "Build fortress"),
            ("work-label-airbase", "Build airbase"),
            ("work-label-transform", "Transform terrain"),
            ("work-label-clean", "Clean pollution"),
            ("continue", "Continue"),
            ("cancel-alliance", "Cancel the alliance"),
            ("declare-war", "Declare war"),
            ("decline", "Decline"),
            ("incident-pretext", "Espionage incident\n{name} agents were caught acting against the {other}.\n{action}?") })
        {
            var parameters = new JsonObject(); var body = new JsonArray(); int cursor = 0;
            foreach (Match match in Regex.Matches(template, "\\{([a-z0-9]+)\\}"))
            {
                if (cursor < match.Index) body.Add((JsonNode)new JsonObject { ["text"] = template[cursor..match.Index] });
                string name = match.Groups[1].Value; parameters[name] = "text"; body.Add((JsonNode)new JsonObject { ["parameter"] = name });
                cursor = match.Index + match.Length;
            }
            if (cursor < template.Length) body.Add((JsonNode)new JsonObject { ["text"] = template[cursor..] });
            document["messages"]!.AsArray().Add((JsonNode)new JsonObject
            { ["id"] = "unit-action." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static void AuthorUnitActionMessages(JsonObject document)
    {
        foreach (var message in document["messages"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("unit-action.", StringComparison.Ordinal)))
        {
            var body = new JsonArray(new JsonObject { ["text"] = (string?)message!["id"] + " café %STRING0 ^" });
            foreach (string parameter in message!["parameters"]!.AsObject().Select(p => p.Key))
            { body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" }); body.Add((JsonNode)new JsonObject { ["parameter"] = parameter }); }
            message["body"] = body;
        }
    }



    private static ResolvedPack UnitActionTextPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorUnitActionMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }
    private static void NativeUnitActionTextCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var reader = new NativeUnitActionText(UnitActionTextPack(locale: locale));
            var values = new UnitActionTextValues(Action: "Build", Adjective: "Coastal", Advance: "Charts", Attitude: "Warm",
                City: "Town ^", Destination: "Port", Name: "People %STRING1", Number: "-23", Other: "Hills", Reason: "Water",
                Text: "Message", Unit: "Scout", X: "20", Y: "12", Year: "-4000");
            foreach (var kind in Enum.GetValues<UnitActionTextKind>())
            {
                string text = reader.Read(kind, values); Equal(true, text.StartsWith("unit-action.", StringComparison.Ordinal));
                Equal(true, text.Contains("café %STRING0 ^", StringComparison.Ordinal));
            }
            Equal("unit-action.founded café %STRING0 ^ | city=Town ^ | year=-4000", reader.Read(UnitActionTextKind.Founded, values));
        }
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = UnitActionTextPack(d => edit(d, d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "unit-action.founded")!.AsObject()));
            ContentError("invalid-content", () => new NativeUnitActionText(pack).Read(UnitActionTextKind.Founded, new(City: "Town", Year: "2")));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m)); Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text"); Reject((_, m) => m["parameters"]!["year"] = "integer");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeUnitActionText.MaximumCharacters + 1) }));
        Throws<InvalidDataException>(() => new NativeUnitActionText(UnitActionTextPack()).Read(UnitActionTextKind.Founded, new()));
        var composed = new NativeUnitActionText(UnitActionTextPack(d =>
            d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "unit-action.founded")!["body"] =
                new JsonArray(new JsonObject { ["text"] = new string('x', 40_000) }, new JsonObject { ["parameter"] = "city" })));
        ContentError("invalid-content", () => composed.Read(UnitActionTextKind.Founded, new(City: new string('y', 40_000), Year: "1")));
    }

    // C01: native naming keeps reply ownership and the committed founding prefix on a missing notice.
    private static void NativeUnitActionTextFounding()
    {
        foreach (bool failure in new[] { false, true })
        {
            var reader = new NativeUnitActionText(UnitActionTextPack(d =>
            { if (failure) d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "unit-action.founded")); }));
            using var s = new UnitExecutionPresentationSession { Text = reader.Read }; var f = s.F;
            f.Data.Unit(0).Type = new(0); f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Role = RuleRole.Settle };
            f.World.Civilizations[1].Tribe = 0; f.World.Civilizations[1].CityCount = 0;
            f.World.Names[1].Tribe = "tribes 0"; f.Data.Process.Rules.Leaders[0].CityNameIndex = 0;
            f.World.Globals.GameOptions.Tutorial = true; f.World.Globals.RevealMap = 1; f.World.Multiplayer.LocalHuman = 2;
            var position = f.Data.Unit(0).Position;
            s.Start(() => new CityFoundingOperation(s.Units.Founding.BeginPlayer(new(0), "native-founding"),
                c => new((ulong)c), city => new("Visit " + city.Name, null, new CommandValue.City(city.City), new([0]))), "founding");
            Equal(null, s.Result.Interaction);
            var prompt = s.Actor.Result(s.Command)!.Interaction!;
            Equal("unit-action.name-city café %STRING0 ^", prompt.Spec.Prompt);
            Equal("unit-action.found-city café %STRING0 ^", prompt.Spec.Options!.Single().Label);
            s.Answer(s.Actor, "River Haven");
            Equal("River Haven", f.World.Entities.Cities.At(CityQueries.At(f.World, position)!.Value).Name);
            Equal(false, f.Data.Unit(0).Token.Occupied);
            if (!failure) s.Answer(s.Actor);
            Equal(failure ? CommandStatus.Failed : CommandStatus.Completed, s.Result.Status);
            var notices = s.Actor.ObserveNotices()!.Items;
            Equal(failure ? 0 : 2, notices.Count);
            if (!failure) Equal(true, notices[0].Text.Contains("unit-action.founded café %STRING0 ^ | city=River Haven", StringComparison.Ordinal));
            Equal(0, s.Observer.ObserveNotices()!.Items.Count); s.Done();
        }
    }

    // U04/U05/W06: native labels do not change response values, cancellation, charges or losses.
    private static void NativeUnitActionTextRequests()
    {
        var reader = new NativeUnitActionText(UnitActionTextPack());
        OperationContext Context(RevelationFixture f, GameplayRandom random) => new(f.World, f.Process, random, new PresentationRandom(1, "unit-action"),
            new(default, new(1)), default, (_, _) => { }, () => { })
        { UnitActionText = reader.Read };
        foreach (bool accept in new[] { false, true })
        {
            var f = new DisbandFixture(); using var op = new UnitDisbandOperation(f.Begin(), c => new((ulong)c));
            var context = Context(f.Data, f.Life.Random); var prompt = op.Resume(context, new()).Interaction!;
            Equal(true, prompt.Prompt.StartsWith("unit-action.disband-prompt", StringComparison.Ordinal));
            Sequence(new[] { 0, 1 }, prompt.Choices); Equal("unit-action.keep café %STRING0 ^", prompt.Options![0].Label);
            Equal(CommandStatus.Completed, op.Resume(context, accept ? new(OperationInputKind.Choice, 1) : new(OperationInputKind.Timeout)).Status);
            Equal(!accept, f.Data.Unit(0).Token.Occupied);
        }
        {
            var f = new PlayerAirliftFixture(); f.Fighter(1, 2, CargoPoint);
            using var op = new PlayerAirliftOperation(f.Begin(), c => new((ulong)c)); var context = Context(f.Data, f.Life.Random);
            var prompt = op.Resume(context, new()).Interaction!;
            Equal("unit-action.airlift-destination café %STRING0 ^", prompt.Prompt); Sequence(new[] { -1, 2 }, prompt.Choices);
            prompt = op.Resume(context, new(OperationInputKind.Choice, 2)).Interaction!;
            Equal("unit-action.airlift-warning café %STRING0 ^", prompt.Prompt); Sequence(new[] { 0, 1 }, prompt.Choices);
            Equal(CommandStatus.Completed, op.Resume(context, new(OperationInputKind.Cancel)).Status);
            Equal(false, f.World.Entities.Cities.Storage[0].Flags.Airlifted); Equal(CargoPoint, f.Data.Unit(0).Position);
        }
        foreach (bool pay in new[] { false, true })
        {
            var f = new RansomFixture(); using var op = new BarbarianRansomOperation(f.Begin(), c => new((ulong)c)); var context = Context(f.Data, f.Life.Random);
            var prompt = op.Resume(context, new()).Interaction!;
            Equal(true, prompt.Prompt.Contains("unit-action.ransom café %STRING0 ^ | text=Leave your gold!", StringComparison.Ordinal));
            Equal("unit-action.pay-ransom café %STRING0 ^ | number=100", prompt.Options!.Single(o => o.Value == 1).Label);
            Equal(CommandStatus.Completed, op.Resume(context, pay ? new(OperationInputKind.Choice, 1) : new(OperationInputKind.Timeout)).Status);
            Equal(pay ? 50 : 150, f.World.Civilizations[1].Gold); Equal(!pay, f.Data.Unit(0).Token.Occupied);
        }
    }

    private static void NativeUnitActionTextPrivacy() => WithNativeUnitActionTextOwner((game, runtime) =>
    {
        var unit = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0); var target = new UnitTarget(unit.Slot, unit.Token);
        var command = game.Player.Submit(new(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(target))]))).Correlation.Command;
        for (int i = 0; i < 100 && game.Player.Result(command)!.Status == CommandStatus.Pending; ++i) Equal(true, game.AdvanceOne());
        var prompt = game.Player.Result(command)!.Interaction!;
        int other = game.Player.Identity.Observer.Value == 2 ? 3 : 2;
        var observer = runtime.Bind(runtime.AddParticipant(new((byte)other)), ControllerKind.Scripted);
        Equal(null, observer.Result(command)); Equal(null, observer.ObserveTerrainWorkChoices(target));
        Equal(0, observer.ObserveNotices()!.Items.Count); Equal(false, observer.Reply(prompt.Id, 0, "Intruder").Accepted);
        Equal(false, game.CanCaptureNativeScenarioOwner); Equal(false, game.AdvanceOne());
        Equal(prompt, game.Player.Result(command)!.Interaction);
    });
    private static void NativeUnitActionTextPretext()
    {
        var reader = new NativeUnitActionText(UnitActionTextPack());
        foreach (bool accept in new[] { false, true })
        {
            var loss = new EliminationFixture(); var f = new IncidentFixture(loss.Random, loss.Data); var w = f.World;
            f.Treaty(); w.Globals.HumanPlayers = CivilizationSet.Only(2); loss.Data.AddUnit(0, 1, 4, new(10, 10));
            w.Espionage.LastMission = CityMission.Incite;
            var context = new OperationContext(w, f.Data.Process, f.Random, new PresentationRandom(2, "native-incident"),
                new(default, new(2)), default, (_, _) => { }, () => { })
            { UnitActionText = reader.Read };
            using var op = new SpyEscapeOperation(loss.Elimination, f.Incidents, 0, 0, 2, "escape", _ => new(2));
            var prompt = op.Resume(context, new()).Interaction!;
            Equal(true, prompt.Prompt.StartsWith("unit-action.incident-pretext café", StringComparison.Ordinal));
            Equal("unit-action.declare-war café %STRING0 ^", prompt.Options!.Single(o => o.Value == 1).Label);
            Equal(false, loss.Data.Unit(0).Token.Occupied); int prefix = loss.Order.Count;
            Equal(CommandStatus.Completed, op.Resume(context, accept ? new(OperationInputKind.Choice, 1) : new(OperationInputKind.Cancel)).Status);
            Equal(accept, w.Civilizations[2].Treaties[1].War); Equal(prefix, loss.Order.Count); f.Random.RequireChoicesConsumed();
        }
    }

    public static void WithNativeUnitActionTextOwner(Action<SinglePlayerGame, SessionRuntime> run) => WithNativeCityContentOwner(run, AuthorUnitActionMessages);
    private static void NativeUnitActionTextOwner()
    {
        WithNativeUnitActionTextOwner((game, runtime) =>
        {
            var unit = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0); var target = new UnitTarget(unit.Slot, unit.Token);
            var world = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            for (int i = 0; i < 3; ++i)
            {
                var choices = game.Player.ObserveTerrainWorkChoices(target)!;
                Equal(true, choices.Options.All(o => o.Name.StartsWith("unit-action.work-label-", StringComparison.Ordinal)));
                Equal(true, choices.Options.Where(o => o.Rejection is not null).All(o => o.Message!.StartsWith("unit-action.", StringComparison.Ordinal)));
            }
            Sequence(world, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture()); Equal(cosmetic, runtime.PresentationRandom.Capture());
            Equal(null, game.Player.ObserveTerrainWorkChoices(target with { Token = default }));
            using var recording = BeginFixtureNativeReplay(game);
            var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
            Equal(CommandStatus.Completed, FoundNativeCity(game).Status);
            Equal(1, game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("unit-action.founded", StringComparison.Ordinal)));
            WithRestoredNativeOwnerState(saved, (restored, state) =>
            {
                Equal(CommandStatus.Completed, FoundNativeCity(restored.Game).Status); SameNativeReplayWorld(runtime, state);
                Equal(game.Player.ObserveNotices(), restored.Game.Player.ObserveNotices());
            });
            WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, state) =>
            { SameNativeReplayWorld(runtime, state); Equal(game.Player.ObserveNotices(), restored.Game.Player.ObserveNotices()); });
            WithReplayedNativeScenario(recording.Capture(), (_, state) => SameNativeReplayWorld(runtime, state));
        });
    }

    // U01/V06/V07: whole native messages preserve explicit recipients and concealed hotseat broadcasts.
    private static void NativeUnitActionTextNotices()
    {
        using var runtime = new SessionRuntime(new(), new(320));
        var data = CreationFixture(new(runtime.Process, runtime.World));
        var reader = new NativeUnitActionText(UnitActionTextPack());
        List<(CivilizationSlot Recipient, string Text)> delivered = [];
        runtime.RegisterCommand(CommandDefinitionFor(_ => new TestContinuation((context, _) =>
        {
            var notify = context.Notify!;
            context = context with { UnitActionText = reader.Read, Notify = (who, text) => { delivered.Add((who, text)); notify(who, text); } };
            runtime.World.Entities.Units.Storage[0].Owner = new(2);
            var unit = new UnitTarget(new(0), new(1));
            var p = new SinglePlayerUnitExecutionPresentation(() => context, () => 3, () => null, () => { }, _ => { });
            foreach (var kind in Enum.GetValues<AirliftNoticeKind>()) p.Notice(new(kind, new(0), Name: "Origin", Destination: "Harbor"));
            foreach (var kind in Enum.GetValues<FoundingRejection>()) p.Rejected(new(2, new(0), kind, Limit: 8));
            foreach (var work in new[] { UnitOrder.Fortress, UnitOrder.Road, UnitOrder.Irrigate, UnitOrder.Mine, UnitOrder.Transform, UnitOrder.Clean, UnitOrder.Airbase, UnitOrder.None })
                p.Notice(new(0), work, new("no_water", null));
            p.Founded(new(2, new(new(0), new(1)), "Harbor", -4000)); p.FirstProduction(2, new(0)); p.Landing(new(2, unit, "Harbor", new(20, 12)));
            int viewer = 3; var life = new SinglePlayerLifecyclePresentation(() => context, () => viewer);
            foreach (var kind in Enum.GetValues<UnitCreationNotice>()) life.Notice(kind);
            foreach (var fate in Enum.GetValues<SpyFate>()) foreach (string? destination in new string?[] { null, "Refuge" }) life.Notice(new SpyNotice(unit, new(0), 2, fate, destination));
            foreach (var kind in Enum.GetValues<EspionageIncidentKind>()) life.Incident(new(kind, new(2, "Coast", "Coastal"), new(1, "Hills", "Hill"), 0));
            life.Destroyed(new(1, 2, "Hill", "Coast", 0)); life.SpaceshipLost(new(1, "Hill", false)); life.SpaceshipLost(new(1, "Hill", true)); life.Schism(new(1, 2, "Hill", "Coastal"));
            // Only public lifecycle news broadcasts; an explicit spy owner remains private.
            runtime.World.Globals.Multiplayer = GameMode.Hotseat; runtime.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); viewer = -1;
            life.Destroyed(new(1, 2, "Public", "Coast", 0)); life.Notice(new SpyNotice(unit, new(0), 2, SpyFate.Caught));
            var sparse = new NativeUnitActionText(UnitActionTextPack(d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "unit-action.spy-destination"))));
            context = context with { UnitActionText = sparse.Read }; life.Notice(new SpyNotice(unit, new(0), 2, SpyFate.Caught));
            return CommandDone(1);
        })));
        runtime.BeginClientSession(new()); var caller = SessionClient(runtime); var receiver = SessionClient(runtime, 2); var viewer = SessionClient(runtime, 3);
        var command = caller.Submit(CommandRequestFor()).Correlation.Command; Equal(true, runtime.AdvanceOne());
        Equal(CommandStatus.Completed, caller.Result(command)!.Status);
        Equal(1, caller.ObserveNotices()!.Items.Count); Equal(true, caller.ObserveNotices()!.Items.Single().Text.Contains("adjective=Public", StringComparison.Ordinal));
        foreach (var client in new[] { caller, receiver, viewer })
            Sequence(delivered.Where(n => n.Recipient == client.Identity.Observer).TakeLast(64).Select(n => n.Text), client.ObserveNotices()!.Items.Select(n => n.Text));
        Equal(true, delivered.All(n => n.Text.StartsWith("unit-action.", StringComparison.Ordinal)));
        foreach (string marker in new[] { "year=-4000", "x=20 | y=12", "unit-action.work-rejected", "unit-action.spy-destination", "unit-action.incident-leniency" })
            Equal(true, delivered.Any(n => n.Text.Contains(marker, StringComparison.Ordinal)));
        Equal(0UL, runtime.GameplayRandom.Draws); Equal(0UL, runtime.PresentationRandom.Draws);
    }
    private static void NativeUnitActionTextRejections()
    {
        var f = new RevelationFixture(); var reader = new NativeUnitActionText(UnitActionTextPack());
        var rules = f.Rules;
        foreach (var (code, kind, index) in new[] {
            ("requires_advance",RuleReferenceKind.Advance,0), ("already_building",RuleReferenceKind.Building,1),
            ("excludes_building",RuleReferenceKind.Building,1), ("excludes_wonder",RuleReferenceKind.Wonder,0),
            ("excludes_wonder_exists",RuleReferenceKind.Wonder,0), ("requires_building",RuleReferenceKind.Building,1),
            ("requires_building_advance",RuleReferenceKind.BuildingPrerequisite,1), ("requires_unit_type",RuleReferenceKind.UnitType,0),
            ("requires_government",RuleReferenceKind.Government,0), ("requires_wonder",RuleReferenceKind.Wonder,0),
            ("requires_wonder_exists",RuleReferenceKind.Wonder,0) })
        {
            var rejection = new RuleRejection(code, "configured") { Reference = new(kind, index) };
            string result = RuleRejectionPresentation.Describe(rejection, rules, reader.Read);
            Equal(true, result.StartsWith("unit-action.", StringComparison.Ordinal));
            var values = RuleRejectionPresentation.Values(rejection, rules, reader.Read);
            Equal(new CommandValue.Text(code), values.Single(v => v.Name == "reason").Value);
            Equal(new CommandValue.Text(result), values.Single(v => v.Name == "message").Value);
        }
        foreach (var role in Enum.GetValues<RuleRole>())
        {
            string result = RuleRejectionPresentation.Describe(new("requires_unit_role", null) { Reference = new(RuleReferenceKind.UnitRole, (int)role) }, rules, reader.Read);
            Equal(true, result.StartsWith("unit-action.requires-unit-role café %STRING0 ^ | name=unit-action.role-", StringComparison.Ordinal));
        }
        foreach (string code in new[] { "rule_hook", "cannot_improve", "already_airbase", "already_fortress", "already_railroad", "already_mining", "no_water", "already_farmland", "no_pollution", "unknown" })
            Equal(true, RuleRejectionPresentation.Describe(new(code, "hook"), rules, reader.Read).StartsWith("unit-action.", StringComparison.Ordinal));
        var sparse = new NativeUnitActionText(UnitActionTextPack(d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "unit-action.requires-building-advance"))));
        Equal("unit-action.rejection-no-water café %STRING0 ^", RuleRejectionPresentation.Describe(new("no_water", null), rules, sparse.Read));
    }
}
