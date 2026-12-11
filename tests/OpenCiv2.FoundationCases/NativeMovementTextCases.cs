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
    private static void AddNativeMovementMessages(JsonObject document)
    {
        foreach (var (id, template) in new[] {
            ("not-on-map", "This unit is not currently on the map."),
            ("too-many-cities", "No free city capacity remains. The new city could not be created."),
            ("allied-repair", "Your {unit} stopped for allied repairs with the {name}."),
            ("no-landfall", "The troops aboard {unit} have insufficient movement left to make landfall."),
            ("cannot-occupy", "Your {unit} cannot occupy this foreign city."),
            ("landing", "Troops from the {name} are landing near {city}."),
            ("sinking", "Your {name} was lost at sea."),
            ("fuel-loss", "Your {name} ran out of fuel and was lost."),
            ("foreign-requires-amphibious", "Your {unit} needs amphibious attack capability to attack from the sea."),
            ("foreign-noncombat-unit", "Your {unit} cannot attack another unit."),
            ("foreign-requires-fighter", "Your {unit} cannot make this attack. A fighter is required."),
            ("expulsion-cannot-expel", "The {adjective} {unit} cannot be expelled."),
            ("expulsion-victim-returned", "The {name} expelled the {adjective} {unit} to {city}."),
            ("expulsion-allied-return", "The allied {adjective} {unit} returned to {city}."),
            ("expulsion-expelled", "The {adjective} {unit} was expelled to {city}."),
            ("food-delivery", "{cargo} delivery from {home} to {city}. Food shipment."),
            ("trade-delivery", "{cargo} delivery from {home} to {city}. Payment: {number} gold and {number} research."),
            ("reciprocal", "{adjective} trade from {home} delivered {cargo} to {city}. Return cargo from {city} to {home}: {return}."),
            ("donation", "{city} received {number} shields toward its wonder. {remaining} shields remain to be produced."),
            ("hut-scrolls", "Ancient scrolls describe {advance}."),
            ("hut-tribe", "This village offers to join your civilization."),
            ("hut-mercenaries", "Mercenaries offer to join your civilization."),
            ("hut-metals", "You found treasure worth {number} gold."),
            ("hut-nothing", "The village is deserted."),
            ("hut-barbarians", "You disturbed a hostile village."),
            ("hut-nomads", "A band of nomads offers to join your civilization."),
            ("village", "Village at ({x}, {y}): {text}"),
            ("landfall", "Disembark from {unit}?"),
            ("stay-aboard", "Stay aboard"),
            ("disembark", "Disembark"),
            ("stop-movement", "Stop this unit's automated movement?"),
            ("continue", "Continue"),
            ("stop", "Stop"),
            ("deliver", "Deliver"),
            ("help-wonder", "Help build wonder"),
            ("demanded", " This cargo is demanded."),
            ("not-demanded", " This cargo is not demanded."),
            ("caravan", "{cargo} caravan at {city}.{demand}"),
            ("expel-prompt", "Expel the {adjective} {unit}?"),
            ("fatigue", "Attack with {number} of {remaining} movement remaining?"),
            ("expel", "Expel"),
            ("attack", "Attack"),
            ("cancel", "Cancel"),
            ("palace", "Move the Palace to {city} for {number}?"),
            ("decline", "Decline"),
            ("move-palace", "Move Palace"),
            ("research-goal", "Research goal"),
            ("captured-technology", "Choose captured technology"),
            ("paradrop-already-moved", "This unit has already moved or paradropped this turn."),
            ("paradrop-requires-city-or-airbase", "A paradrop must begin in a city or at an airbase."),
            ("paradrop-ocean", "A paradrop cannot land in the ocean."),
            ("paradrop-foreign-unit", "A foreign unit occupies the paradrop destination."),
            ("paradrop-range", "The destination is beyond this unit's paradrop range of {number}."),
            ("nuclear-use-weapons", "The {name} have used nuclear weapons."),
            ("nuclear-intercepted", "The nuclear attack was intercepted by the defenses of {name}."),
            ("treaty-sneak-attack", "The {winner} have launched a sneak attack."),
            ("treaty-break-ceasefire", "The {winner} have broken the ceasefire by attacking."),
            ("combat-multiple-loss", "You lost {number} units in the battle between the {winner} and the {loser}."),
            ("combat-multiple-win", "You defeated {number} units in the battle between the {winner} and the {loser}."),
            ("combat-ransom", "You received {number} gold in ransom for the captured barbarian leader."),
            ("combat-cancel-peace", "The battle between the {winner} and the {loser} has ended their peace agreement."),
            ("combat-ally-under-attack", "Your allies, the {loser}, are under attack by the {winner}."),
            ("combat-ally-attacking", "Your allies, the {winner}, are attacking the {loser}."),
            ("paradrop-city", "A {adjective} {unit} is paradropping to ({x}, {y}) near {city}."),
            ("paradrop-destination", "A {adjective} {unit} is paradropping to ({x}, {y})."),
            ("partisans", "{adjective} partisans have gathered near {city}."),
            ("promotion", "Your {name} has become a veteran."),
            ("recapture-capture", "The {winner} have recaptured {city} from the {loser} civilization. Plunder: {number} gold."),
            ("capture-capture", "The {winner} have captured {city} from the {loser} civilization. Plunder: {number} gold."),
            ("recapture-winner-ally", "Your allies, the {winner}, have recaptured {city} from the {loser} civilization."),
            ("capture-winner-ally", "Your allies, the {winner}, have captured {city} from the {loser} civilization."),
            ("recapture-general", "The {winner} have recaptured {city} from the {loser} civilization."),
            ("capture-general", "The {winner} have captured {city} from the {loser} civilization."),
            ("capture-incited", "{city} has revolted against the {loser} and joined the {winner} civilization."),
            ("capture-palace-escape", "The {loser} government has escaped to {city}, spending {number} gold to establish its new capital."),
            ("capture-abandoned-wonder", "The {loser} have abandoned work on {wonder} after losing {city}."),
            ("capture-still-one-wonder", "The {loser} continue building {wonder} in one other city after losing {city}."),
            ("capture-still-wonders", "The {loser} continue building {wonder} in {number} other cities after losing {city}."),
            ("capture-captured-wonder", "You captured {wonder} in {city}."),
            ("capture-lost-wonder", "You lost {wonder} in {city} to the {winner}."),
            ("capture-loser-ally", "Your allies, the {loser}, have lost {city} to the {winner}."),
            ("opening-missile-attack", "A missile attack is approaching {argument0}."),
            ("opening-pearl-harbor", "A {argument0} {argument1} is attacking {argument2} ships."),
            ("opening-battery", "{argument1} defends {argument2} against this attack."),
            ("opening-battery-with-sdi", "{argument1} and {argument3} defend {argument2} against this attack."),
            ("opening-scramble", "A {argument0} {argument1} scrambles to defend {argument2}."),
            ("opening-amphibious-attack", "A {argument1} {argument2} is making an amphibious attack.") })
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
            { ["id"] = "movement." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static void AuthorMovementMessages(JsonObject document)
    {
        foreach (var message in document["messages"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("movement.", StringComparison.Ordinal)))
        {
            var body = new JsonArray(new JsonObject { ["text"] = (string?)message!["id"] + " café %STRING0 ^" });
            foreach (string parameter in message!["parameters"]!.AsObject().Select(p => p.Key))
            { body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" }); body.Add((JsonNode)new JsonObject { ["parameter"] = parameter }); }
            message["body"] = body;
        }
    }


    private static ResolvedPack MovementTextPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorMovementMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }
    private static void NativeMovementTextCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var reader = new NativeMovementText(MovementTextPack(locale: locale));
            var values = new MovementTextValues(Adjective: "Coastal", Advance: "Charts", Argument0: "Navy", Argument1: "Battery",
                Argument2: "Port", Argument3: "Shield", Cargo: "Food", City: "Town ^", Demand: "Wanted", Home: "Home",
                Loser: "Hills", Name: "People %STRING1", Number: "-23", Remaining: "51", Return: "Wool", Text: "Scrolls",
                Unit: "Scout", Winner: "River", Wonder: "Archive", X: "20", Y: "12");
            foreach (var kind in Enum.GetValues<MovementTextKind>())
            {
                string text = reader.Read(kind, values); Equal(true, text.StartsWith("movement.", StringComparison.Ordinal));
                Equal(true, text.Contains("café %STRING0 ^", StringComparison.Ordinal));
            }
            Equal("movement.hut-metals café %STRING0 ^ | number=-23", reader.Read(MovementTextKind.HutMetals, values));
            Equal("movement.village café %STRING0 ^ | x=20 | y=12 | text=Scrolls", reader.Read(MovementTextKind.Village, values));
        }
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = MovementTextPack(d => edit(d, d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "movement.hut-metals")!.AsObject()));
            ContentError("invalid-content", () => new NativeMovementText(pack).Read(MovementTextKind.HutMetals, new(Number: "2")));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m)); Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text"); Reject((_, m) => m["parameters"]!["number"] = "integer");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeMovementText.MaximumCharacters + 1) }));
        Throws<InvalidDataException>(() => new NativeMovementText(MovementTextPack()).Read(MovementTextKind.HutMetals, new()));
        var composed = new NativeMovementText(MovementTextPack(d =>
            d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "movement.village")!["body"] =
                new JsonArray(new JsonObject { ["text"] = new string('x', 40_000) }, new JsonObject { ["parameter"] = "text" })));
        ContentError("invalid-content", () => composed.Read(MovementTextKind.Village, new(Text: new string('y', 40_000))));
        var sparse = new NativeMovementText(MovementTextPack(d => d["messages"]!.AsArray().Add((JsonNode)new JsonObject { ["id"] = "unused" })));
        Equal(true, sparse.Read(MovementTextKind.NotOnMap, new()).StartsWith("movement.not-on-map", StringComparison.Ordinal));
    }
    private static void NativeMovementTextNotices()
    {
        using var runtime = new SessionRuntime(new(), new(320));
        var data = CreationFixture(new(runtime.Process, runtime.World));
        var reader = new NativeMovementText(MovementTextPack());
        List<(CivilizationSlot Recipient, string Text)> delivered = [];
        runtime.RegisterCommand(CommandDefinitionFor(_ => new TestContinuation((context, _) =>
        {
            var publish = context.Notify!;
            context = context with { MovementText = reader.Read, Notify = (recipient, text) => { delivered.Add((recipient, text)); publish(recipient, text); } };
            runtime.World.Entities.Units.Storage[0].Owner = new(2);
            var unit = new UnitTarget(new(0), new(1));
            var p = new SinglePlayerMovementPresentation(() => context, () => 3);
            p.NotOnMap(2, unit); p.TooManyCities(); p.AlliedRepair(new(2, unit, "River", "Scout", false));
            p.NoLandfall(new(0), "Vessel"); p.CannotOccupy(new(2, unit, "Scout"));
            p.Landing(new(2, 4, new(new(0), new(1)), "Harbor"));
            foreach (bool sinking in new[] { false, true }) p.Lost(new(new(0), "Scout", sinking, 2));
            foreach (var kind in Enum.GetValues<ForeignUnitNoticeKind>()) p.Notice(new ForeignUnitNotice(kind, 2, unit, "Scout"));
            foreach (var kind in Enum.GetValues<ExpulsionNoticeKind>()) p.Notice(new ExpulsionNotice(kind, 2, new(1, 2, unit, unit, "Coastal", "Scout", "River"), "Harbor"));
            foreach (int cargo in new[] { -1, 2 }) p.Delivery(new(2, unit, new(new(0), 1, 2, cargo, false, 27), "Food", "Home", "Harbor"));
            p.Reciprocal(new(2, new(0), 1, 2, 1, 2, "Coastal", "Silk", "Home", "Harbor", "Wool"));
            p.Donation(new(2, new(0), "Harbor", 50, 73));
            foreach (var kind in Enum.GetValues<HutNoticeKind>()) p.Notice(new HutNotice(kind, 2, new(20, 12), 25, 0));
            var combat = new SinglePlayerCombatPresentation(() => context, () => 3, _ => 0, _ => { });
            foreach (var kind in Enum.GetValues<ParadropRejection>()) combat.Rejected(new(0), kind, 8);
            foreach (string? city in new string?[] { null, "Harbor" }) combat.Announce(new(new(0), "Coastal", "Scout", city, new(20, 12)));
            combat.Notice(new CapturePartisansNotice(1, 2, "Coastal", "Harbor", null));
            foreach (var kind in Enum.GetValues<NuclearNoticeKind>()) combat.Notice(new NuclearNotice(kind, 2, "River"));
            foreach (var kind in Enum.GetValues<CombatTreatyNoticeKind>()) combat.Treaty(new(kind, 2, 1, unit, "River"));
            combat.Promotion(new(unit, new(0), 2, "Scout"));
            foreach (var kind in Enum.GetValues<CombatFinalNoticeKind>()) combat.Notice(new CombatFinalNotice(kind, 2, 1, 2, "River", "Coast", 3, 49));
            foreach (bool restored in new[] { false, true }) foreach (var kind in Enum.GetValues<CaptureNoticeKind>())
                combat.Notice(new CaptureNotice(kind, null, 1, 2, 2, "Harbor", "River", "Coast", 37, restored, 1, "Archive"));
            foreach (var kind in Enum.GetValues<CombatOpeningNoticeKind>())
                combat.Opening(new(2, unit, unit, new(2, 2), new(4, 2), 1, new([new(kind, unit, null, new(["Coastal", "Battery", "Harbor", "Shield"]))]), null));
            // The optional city branch may not demand an absent city's fragment.
            var sparse = new NativeMovementText(MovementTextPack(d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "movement.paradrop-city"))));
            context = context with { MovementText = sparse.Read }; combat.Announce(new(new(0), "Coastal", "Scout", null, new(20, 12)));
            return new(Result: new([new("value", new CommandValue.Integer(0))]));
        })));
        runtime.BeginClientSession(new()); var initiator = SessionClient(runtime); var receiver = SessionClient(runtime, 2); var viewer = SessionClient(runtime, 3);
        var command = initiator.Submit(CommandRequestFor()).Correlation.Command; Equal(true, runtime.AdvanceOne());
        Equal(CommandStatus.Completed, initiator.Result(command)!.Status);
        Equal(0, initiator.ObserveNotices()!.Items.Count);
        Sequence(delivered.Where(n => n.Recipient.Value == 2).TakeLast(64).Select(n => n.Text), receiver.ObserveNotices()!.Items.Select(n => n.Text));
        Sequence(delivered.Where(n => n.Recipient.Value == 3).Select(n => n.Text), viewer.ObserveNotices()!.Items.Select(n => n.Text));
        Equal(true, delivered.Count > 64); Equal(true, delivered.All(n => n.Text.StartsWith("movement.", StringComparison.Ordinal)));
        foreach (string marker in new[] { "movement.hut-scrolls", "movement.recapture-capture", "movement.capture-capture", "number=49", "return=Wool", "argument3=Shield", "x=20 | y=12" })
            Equal(true, delivered.Any(n => n.Text.Contains(marker, StringComparison.Ordinal)));
        Equal(0UL, runtime.GameplayRandom.Draws); Equal(0UL, runtime.PresentationRandom.Draws);
    }
    private static void NativeMovementTextTrade()
    {
        foreach (bool failure in new[] { false, true })
        {
            var reader = new NativeMovementText(MovementTextPack(d =>
            { if (failure) d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "movement.donation")); }));
            using var s = new MovementPresentationSession { Text = reader.Read };
            var f = s.F; f.AtBirch(); f.Data.Unit(0).Type = new(3);
            f.Data.Unit(0).Counter = 255; f.Data.Unit(0).Home = null; f.Data.Unit(0).Destination = new(-1, -1);
            f.F.Capture.City.Owner = new(1); f.F.Capture.City.Name = "Stone Haven";
            f.World.Map.TileAt(new(12, 8)).Owner = 1; f.F.Capture.City.Production = -39;
            f.Data.Rules.Units[3] = f.Data.Rules.Units[3] with { CostRows = 5 };
            s.Start();
            var prompt = RequiredResult(s.Actor, s.Command).Interaction!;
            Equal(true, prompt.Spec.Prompt.StartsWith("movement.caravan", StringComparison.Ordinal));
            Equal("movement.help-wonder café %STRING0 ^", prompt.Spec.Options!.Single(o => o.Value == (int)CaravanAction.HelpBuildWonder).Label);
            Equal(false, s.Observer.Reply(prompt.Id, 2).Accepted);
            s.Answer(s.Actor, (int)CaravanAction.HelpBuildWonder);
            Equal(failure ? CommandStatus.Failed : CommandStatus.Completed, RequiredResult(s.Initiator, s.Command).Status);
            Equal((short)50, f.F.Capture.City.ShieldBox); Equal(failure, f.Data.Unit(0).Token.Occupied);
            Equal(failure ? 0 : 1, s.Actor.ObserveNotices()!.Items.Count); Equal(0, s.Observer.ObserveNotices()!.Items.Count);
            Equal(false, s.Runtime.AdvanceOne()); Equal(false, s.Actor.Reply(prompt.Id, 2).Accepted);
            f.Consumed();
        }
    }

    public static void WithDesktopNativeHutMove(Action<SinglePlayerGame, SessionRuntime, UnitTarget> run, Action<JsonObject>? edit = null)
    {
        using var f = new LoadedOwnerFixture();
        var selection = NativeOwnerSelection(f, [], configure: pack =>
        {
            var document = NativeThroneDocument(); AuthorMovementMessages(document); AuthorGovernmentMessages(document); edit?.Invoke(document);
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("movement.en.json", document.ToJsonString());
        });
        using var game = StartNativeOwner(f, selection);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var runtime = f.Candidate!;
        runtime.Process.Rules.Definitions.Governments[(int)Government.Despotism] = runtime.Process.Rules.Definitions.Governments[(int)Government.Despotism] with { Identity = new("despotism", "Despotism") };
        runtime.Process.Rules.Definitions.Governments[(int)Government.Monarchy] = runtime.Process.Rules.Definitions.Governments[(int)Government.Monarchy] with { Identity = new("monarchy", "Monarchy") };
        for (int i = 0; i < RuleLimits.Advances; ++i) runtime.Process.Rules.Definitions.Advances[i] = runtime.Process.Rules.Definitions.Advances[i] with { Enabled = i == AdvanceIds.Monarchy };
        var unit = PrepareDesktopHutMove(game, runtime);
        run(game, runtime, unit);
    }
    private static CommandId ReachNativeHutChoice(SinglePlayerGame game, UnitTarget unit)
    {
        var command = game.Player.Submit(ArrivalMoveRequest(unit)).Correlation.Command;
        Equal(false, game.CanCaptureNativeScenarioOwner);
        for (int i = 0; i < 100 && game.Player.Result(command)!.Status == CommandStatus.Pending; ++i) Equal(true, game.AdvanceOne());
        Equal(CommandStatus.AwaitingInteraction, game.Player.Result(command)!.Status);
        Equal(true, game.Player.Result(command)!.Interaction!.Spec.Prompt.StartsWith("Polity advance-revolution café %STRING0 ^", StringComparison.Ordinal));
        return command;
    }
    private static void NativeMovementTextHut()
    {
        foreach (int choice in new[] { -1, 0, 1 }) WithDesktopNativeHutMove((game, runtime, unit) =>
        {
            var command = ReachNativeHutChoice(game, unit); var prompt = game.Player.Result(command)!.Interaction!;
            int actor = game.Player.Identity.Observer.Value;
            Equal(new MapPoint(20, 12), runtime.World.Entities.Units.At(unit.Slot).Position);
            Equal(true, runtime.World.Entities.Units.At(unit.Slot).MovesUsed > 0);
            Equal(false, runtime.World.Map.Hut(new(20, 12))); Equal(true, runtime.World.Civilizations[actor].Advances.Contains(AdvanceIds.Monarchy));
            Equal(1, game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("movement.village", StringComparison.Ordinal)));
            Equal(false, game.CanCaptureNativeScenarioOwner);
            Throws<InvalidOperationException>(() => game.CaptureNativeScenarioOwner());
            Equal(false, game.Player.Reply(prompt.Id, 99).Accepted);
            Equal(true, choice < 0 ? game.Player.Cancel(command).Accepted : game.Player.Reply(prompt.Id, choice).Accepted);
            for (int i = 0; i < 100 && !game.Player.Result(command)!.Status.Terminal(); ++i) Equal(true, game.AdvanceOne());
            Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            Equal(choice == 1 ? Government.Anarchy : Government.Despotism, runtime.World.Civilizations[actor].Government);
            Equal(1, game.Player.Result(command)!.Committed.Count(e => e.Name == "unit.move.completed"));
            Equal(false, game.Player.Reply(prompt.Id, choice).Accepted); Equal(false, game.AdvanceOne());
        });
    }
    public static void WithDesktopNativeCaptureText(Action<SinglePlayerGame, SessionRuntime, UnitTarget, CityTarget> run)
        => WithDesktopScenarioCaptureMove(run, AuthorMovementMessages);
    private static void NativeMovementTextRestore()
    {
        foreach (bool accepted in new[] { false, true }) foreach (bool cancel in new[] { false, true })
            WithDesktopNativeCaptureText((game, runtime, unit, city) =>
            {
                using var recording = BeginFixtureNativeReplay(game);
                var command = ReachCaptureMoveWindow(game, unit); var prompt = game.Player.Result(command)!.Interaction!;
                int actor = game.Player.Identity.Observer.Value;
                Equal(city, prompt.Spec.CityReport!.City); Equal(actor, (int)runtime.World.Entities.Cities.At(city.Slot).Owner.Value);
                int gold = runtime.World.Civilizations[actor].Gold, size = runtime.World.Entities.Cities.At(city.Slot).Size;
                var notices = game.Player.ObserveNotices(); var random = runtime.GameplayRandom.Capture();
                Equal(1, notices!.Items.Count(n => n.Text.StartsWith("movement.capture-capture", StringComparison.Ordinal)));
                Equal(true, runtime.World.Events.Collection.At(0).Values.Actions.Consumed);
                if (accepted) Equal(true, Answer(game).Accepted);
                var image = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                WithRestoredNativeOwnerState(image, (restoration, state) =>
                {
                    var restored = restoration.Game; SameArrivalMoveWorld(runtime, state);
                    Equal(game.Player.Result(command), restored.Player.Result(command)); Equal(notices, restored.Player.ObserveNotices());
                    if (!accepted)
                    {
                        Equal(false, restored.AdvanceOne()); Equal(prompt, restored.Player.Result(command)!.Interaction);
                        Equal(true, Answer(game).Accepted); Equal(true, Answer(restored).Accepted);
                    }
                    Equal(false, restored.Player.Reply(prompt.Id, 0).Accepted);
                    for (int i = 0; i < 100 && !game.Player.Result(command)!.Status.Terminal(); ++i)
                    { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                    Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                    Equal(game.Player.Result(command), restored.Player.Result(command)); SameArrivalMoveWorld(runtime, state);
                    Equal(game.Player.ObserveNotices(), restored.Player.ObserveNotices());
                    Equal(random, state.GameplayRandom.Capture()); Equal(gold, state.World.Civilizations[actor].Gold);
                    Equal(size, (int)state.World.Entities.Cities.At(city.Slot).Size);
                    Equal(true, state.World.Events.Collection.At(0).Values.Actions.Consumed);
                    Equal(1, restored.Player.Result(command)!.Committed.Count(e => e.Name == "movement.completed"));
                    Equal(1, restored.Player.Result(command)!.Committed.Count(e => e.Name == "unit.move.completed"));
                    Equal(false, state.World.UnitMovementActive); Equal(false, restored.AdvanceOne());
                    Equal(true, restored.CanCaptureNativeScenarioOwner);
                });
                WithReplayedNativeScenario(recording.Capture(), (_, state) => SameArrivalMoveWorld(runtime, state));
                InputReceipt Answer(SinglePlayerGame owner) => cancel ? owner.Player.Cancel(command) : owner.Player.Reply(prompt.Id, 0);
            });
    }
    private static void NativeMovementTextPrivacy() => WithDesktopNativeHutMove((game, runtime, unit) =>
    {
        var command = ReachNativeHutChoice(game, unit); var prompt = game.Player.Result(command)!.Interaction!;
        var participant = runtime.AddParticipant(new(2)); var observer = runtime.Bind(participant, ControllerKind.Scripted);
        Equal(null, observer.Result(command)); Equal(0, observer.ObserveNotices()!.Items.Count);
        Equal(false, observer.Reply(prompt.Id, 1).Accepted); Equal(false, game.CanCaptureNativeScenarioOwner);
        Equal(false, game.AdvanceOne()); Equal(prompt, game.Player.Result(command)!.Interaction);
    });
    private static void NativeMovementTextFailure() => WithDesktopNativeHutMove((game, runtime, unit) =>
    {
        var command = game.Player.Submit(ArrivalMoveRequest(unit)).Correlation.Command;
        for (int i = 0; i < 100 && !game.Player.Result(command)!.Status.Terminal(); ++i) Equal(true, game.AdvanceOne());
        Equal(CommandStatus.Failed, game.Player.Result(command)!.Status);
        Equal(new MapPoint(20, 12), runtime.World.Entities.Units.At(unit.Slot).Position);
        Equal(true, runtime.World.Entities.Units.At(unit.Slot).MovesUsed > 0); Equal(false, runtime.World.Map.Hut(new(20, 12)));
        Equal(false, runtime.World.Civilizations[game.Player.Identity.Observer.Value].Advances.Contains(AdvanceIds.Monarchy));
        Equal(0, game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("movement.village", StringComparison.Ordinal)));
        Equal(false, game.AdvanceOne());
    }, d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "movement.hut-scrolls")));

    private static void NativeMovementTextRequests()
    {
        var reader = new NativeMovementText(MovementTextPack());
        OperationContext Context(RevelationFixture f) => new(f.World, f.Process, new(1, "native-movement"), new(1, "native-movement"),
            new(default, new(1)), default, (_, _) => { }, () => { })
        { MovementText = reader.Read };
        foreach (bool cancel in new[] { false, true })
        {
            var f = new TransportFixture(1, 0); f.Data.Unit(1).Orders = UnitOrder.Sleeping;
            using var op = new LandfallOperation(f.Transport.BeginLandfall(new(0), f.Movement), c => new((ulong)c));
            var context = Context(f.Data); var prompt = op.Resume(context, new()).Interaction!;
            Equal(true, prompt.Prompt.StartsWith("movement.landfall", StringComparison.Ordinal));
            Equal("movement.disembark café %STRING0 ^", prompt.Options![1].Label);
            Sequence(new[] { 0, 1 }, prompt.Choices);
            var result = op.Resume(context, cancel ? new(OperationInputKind.Cancel) : new(OperationInputKind.Choice, 1));
            Equal(CommandStatus.Completed, result.Status); Equal(new CommandValue.Boolean(!cancel), result.Result!.Single().Value);
        }
        foreach (bool cancel in new[] { false, true })
        {
            var f = new RevelationFixture(); f.AddUnit(0, 1, 0, new(10, 8)); f.Unit(0).Orders = UnitOrder.GoTo;
            f.Unit(0).Flags.Automated = true; f.Unit(0).AuxiliaryTimer = 47; f.Unit(0).LastDirection = 1;
            var context = Context(f); using var op = new LongMoveOperation(new LongMove(f.World).Begin(new(0), 1, true), c => new((ulong)c));
            var prompt = op.Resume(context, new()).Interaction!; Equal("movement.stop-movement café %STRING0 ^", prompt.Prompt);
            Sequence(new[] { 0, 1 }, prompt.Choices); Equal("movement.stop café %STRING0 ^", prompt.Options![1].Label);
            Equal(CommandStatus.Completed, op.Resume(context, cancel ? new(OperationInputKind.Timeout) : new(OperationInputKind.Choice, 1)).Status);
            Equal(cancel, f.Unit(0).Flags.Automated);
        }
        foreach (bool expel in new[] { false, true })
        {
            var f = new ForeignFixture(); if (expel) f.Diplomat(); else { f.Data.Unit(0).MovesUsed = 5; f.World.Civilizations[1].Treaties[2].Peace = true; }
            using var op = new ForeignUnitOperation(f.Begin(), c => new((ulong)c), _ => throw new InvalidOperationException(), _ => throw new InvalidOperationException());
            var context = Context(f.Data); var prompt = op.Resume(context, new()).Interaction!;
            Equal(true, prompt.Prompt.StartsWith(expel ? "movement.expel-prompt" : "movement.fatigue", StringComparison.Ordinal));
            Equal("movement.cancel café %STRING0 ^", prompt.Options!.Last().Label);
            Equal(CommandStatus.Completed, op.Resume(context, new(OperationInputKind.Cancel)).Status);
            Equal(true, f.Data.Unit(1).Token.Occupied);
        }
        foreach (bool accept in new[] { false, true })
        {
            var f = new CityCaptureFixture(); var w = f.World; w.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); w.Multiplayer.LocalHuman = 2;
            f.City.Size = 10; f.Theft.Damage.Install(1); w.Entities.Cities.Storage[1].Size = 9; w.Entities.Cities.Storage[1].Name = "Refuge";
            w.Civilizations[2].Gold = 1500; w.Civilizations[2].TotalCitySize = 19;
            using var op = new CityCaptureOperation(f.Begin(), c => new((ulong)c), request => new("Report", new((ulong)request.Owner), null, new([0])));
            var context = Context(f.Data); var prompt = op.Resume(context, new()).Interaction!;
            Equal(true, prompt.Prompt.StartsWith("movement.palace", StringComparison.Ordinal));
            Equal("movement.move-palace café %STRING0 ^", prompt.Options![1].Label);
            var visit = op.Resume(context, new(OperationInputKind.Choice, accept ? 1 : 0)); Equal("Report", visit.Interaction!.Prompt);
            Equal(accept ? 0 : 750, w.Civilizations[2].Gold);
            Equal(CommandStatus.Completed, op.Resume(context, new(OperationInputKind.Choice, 0)).Status);
        }
        var captured = new CityCaptureFixture([CaptureParity(0)]); captured.City.Size = 1; captured.Theft.Known(90); captured.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
        using var technology = new CityCaptureOperation(captured.Begin(0), c => new((ulong)c), _ => throw new InvalidOperationException());
        var selection = technology.Resume(Context(captured.Data), new()).Interaction!;
        Equal("movement.captured-technology café %STRING0 ^", selection.Prompt); Equal(false, selection.Cancellable);
        Equal("movement.research-goal café %STRING0 ^", selection.Options!.Single(o => o.Value == 100).Label);
    }
}
