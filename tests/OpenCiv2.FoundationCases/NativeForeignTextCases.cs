using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P07 §10: authored presentation content, not original-game text observations.
    private static void AddNativeForeignMessages(JsonObject document)
    {
        foreach (var (id, template) in new[] {
            ("heading", "Foreign Minister"),
            ("intelligence-option", "Intelligence: {name}"),
            ("attitude-option", "Set attitude toward {name}"),
            ("contact-option", "Contact {name}"),
            ("refresh-foreign", "Refresh foreign report"),
            ("close", "Close"),
            ("power", "Power rank: {number}."),
            ("reputation", "Reputation level: {number}."),
            ("no-contacts", "No known foreign civilizations."),
            ("contact-row", "{title} {leader} of the {name}: {attitude}; {treaty}."),
            ("treasury", "Treasury: {number}."),
            ("no-embassy", "No embassy."),
            ("military", "Military units: {number}."),
            ("unavailable", "This civilization is no longer available."),
            ("no-intelligence", "No intelligence is available for this civilization."),
            ("back-foreign", "Back to foreign report"),
            ("refresh-intelligence", "Refresh intelligence"),
            ("browse-advances", "Browse known advances"),
            ("current", "{name} (current)"),
            ("attitude-prompt", "Your attitude toward {title} {leader} of the {name}"),
            ("back-intelligence", "Back to intelligence"),
            ("known-advances", "Known advances of the {name}"),
            ("back-advances", "Back to advances"),
            ("negotiation-denied", "Scenario rules prohibit this negotiation."),
            ("intelligence-heading", "Intelligence: {title} {leader} of the {name}"),
            ("attitude-treaty", "Attitude: {attitude}. Treaty: {treaty}."),
            ("government-capital-gold", "Government: {government}. Capital: {capital}. Treasury: {number}."),
            ("none", "None"),
            ("traits", "Traits: {items}."),
            ("aggressive", "Aggressive"),
            ("peaceful", "Peaceful"),
            ("civilized", "Civilized"),
            ("militaristic", "Militaristic"),
            ("expansionist", "Expansionist"),
            ("perfectionist", "Perfectionist"),
            ("research", "Research: {name}."),
            ("relation", "{treaty} with {title} {leader} of the {name}."),
            ("cities", "Cities: {items}."),
            ("capital-city", "{name} (capital)"),
            ("building-wonder", "{name} (building {wonder})"),
            ("advances", "Advances: {items}."),
            ("advance-known", "{name} ({category}, {epoch})"),
            ("advance-unknown", "{name} ({category}, {epoch}; unknown to you)"),
            ("treaty-none", "None"),
            ("treaty-war", "War"),
            ("treaty-alliance", "Alliance"),
            ("treaty-peace", "Peace"),
            ("treaty-ceasefire", "Ceasefire"),
            ("category-military", "Military"),
            ("category-economic", "Economic"),
            ("category-social", "Social"),
            ("category-academic", "Academic"),
            ("category-applied", "Applied"),
            ("epoch-ancient", "Ancient"),
            ("epoch-renaissance", "Renaissance"),
            ("epoch-industrial", "Industrial"),
            ("epoch-modern", "Modern") })
        {
            var parameters = new JsonObject(); var body = new JsonArray(); int cursor = 0;
            foreach (Match match in Regex.Matches(template, "\\{([a-z]+)\\}"))
            {
                if (cursor < match.Index) body.Add((JsonNode)new JsonObject { ["text"] = template[cursor..match.Index] });
                string name = match.Groups[1].Value; parameters[name] = "text"; body.Add((JsonNode)new JsonObject { ["parameter"] = name });
                cursor = match.Index + match.Length;
            }
            if (cursor < template.Length) body.Add((JsonNode)new JsonObject { ["text"] = template[cursor..] });
            document["messages"]!.AsArray().Add((JsonNode)new JsonObject
            { ["id"] = "foreign-report." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static void AuthorForeignMessages(JsonObject document)
    {
        foreach (var message in document["messages"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("foreign-report.", StringComparison.Ordinal)))
        {
            var body = new JsonArray(new JsonObject { ["text"] = (string?)message!["id"] + " café %STRING0 ^" });
            foreach (string parameter in message!["parameters"]!.AsObject().Select(p => p.Key))
            { body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" }); body.Add((JsonNode)new JsonObject { ["parameter"] = parameter }); }
            message["body"] = body;
        }
    }

    private static ResolvedPack ForeignTextPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorForeignMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }
    private static void NativeForeignTextCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var reader = new NativeForeignText(ForeignTextPack(locale: locale));
            var values = new ForeignTextValues(Name: "People %STRING1", Number: "23", Title: "Queen", Leader: "Morgan", Attitude: "Friendly",
                Treaty: "Peace", Government: "Council", Capital: "Town ^", Items: "First, Second", Wonder: "Library", Category: "Social", Epoch: "Ancient");
            foreach (var kind in Enum.GetValues<ForeignTextKind>())
            {
                string text = reader.Read(kind, values); Equal(true, text.StartsWith("foreign-report.", StringComparison.Ordinal));
                Equal(true, text.Contains("café %STRING0 ^", StringComparison.Ordinal));
            }
            Equal("foreign-report.capital-city café %STRING0 ^ | name=People %STRING1", reader.Read(ForeignTextKind.CapitalCity, values));
            Equal("foreign-report.military café %STRING0 ^ | number=44", reader.Read(ForeignTextKind.Military, new(Number: "44")));
        }
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = ForeignTextPack(d => edit(d, d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "foreign-report.military")!.AsObject()));
            ContentError("invalid-content", () => new NativeForeignText(pack).Read(ForeignTextKind.Military, new(Number: "2")));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m)); Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text"); Reject((_, m) => m["parameters"]!["number"] = "integer");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeForeignText.MaximumCharacters + 1) }));
        Throws<InvalidDataException>(() => new NativeForeignText(ForeignTextPack()).Read(ForeignTextKind.Military, new()));
    }
    private static void NativeForeignTextModel()
    {
        var reader = new NativeForeignText(ForeignTextPack());
        var report = new EmbassyReport(1, new(2, "Queen", "Morgan", "People %STRING1", 3, "Friendly", ReportTreaty.Peace),
            Government.Republic, "Council", 1, -1, 1, "Town ^", 123, 4, 5, "Records", new([new(3, "King", "Dale", "Neighbors", ReportTreaty.Alliance)]),
            new([new(5, "Records", AdvanceCategory.Social, AdvanceEpoch.Ancient, true)]), new([new(default, "Town ^", true, "Library")]));
        string text = SinglePlayerIntelligence.Text(report, reader.Read);
        Equal(true, text.Contains("government=Council | capital=Town ^ | number=123", StringComparison.Ordinal));
        Equal(true, text.Contains("foreign-report.military café %STRING0 ^ | number=4", StringComparison.Ordinal));
        Equal(true, text.Contains("foreign-report.aggressive", StringComparison.Ordinal) && text.Contains("foreign-report.militaristic", StringComparison.Ordinal));
        Equal(true, text.Contains("foreign-report.capital-city café %STRING0 ^ | name=Town ^", StringComparison.Ordinal));
        Equal(true, text.Contains("foreign-report.advance-unknown", StringComparison.Ordinal) && text.Contains("foreign-report.category-social", StringComparison.Ordinal));
        var noMilitary = new NativeForeignText(ForeignTextPack(d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray()
            .Single(m => (string?)m!["id"] == "foreign-report.military"))));
        text = SinglePlayerIntelligence.Text(report with
        {
            MilitaryCount = null,
            Capital = null,
            ResearchName = null,
            Aggression = -1,
            CivilizationTrait = 1,
            Expansion = -1,
            Advances = new([new(5, "Records", (AdvanceCategory)255, (AdvanceEpoch)254, false)])
        }, noMilitary.Read);
        Equal(false, text.Contains("foreign-report.military", StringComparison.Ordinal));
        Equal(true, text.Contains("foreign-report.peaceful", StringComparison.Ordinal) && text.Contains("foreign-report.civilized", StringComparison.Ordinal)
            && text.Contains("foreign-report.perfectionist", StringComparison.Ordinal));
        Equal(true, text.Contains("category=255 | epoch=254", StringComparison.Ordinal));
        Equal(true, text.Contains("foreign-report.none", StringComparison.Ordinal));
        Throws<InvalidDataException>(() => SinglePlayerIntelligence.Text(report, (_, _) => new string('x', 20_000)));
    }
    public static void WithNativeForeignTextOwner(Action<SinglePlayerGame, SessionRuntime, int> run, Action<JsonObject>? edit = null, bool negotiationVeto = false)
    {
        using var fixture = new LoadedOwnerFixture();
        var selection = NativeOwnerSelection(fixture, [], configure: pack =>
        {
            var document = NativeEspionageDocument(); AuthorForeignMessages(document); edit?.Invoke(document);
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("foreign.en.json", document.ToJsonString());
            if (negotiationVeto)
            {
                // StartNativeOwner explicitly selects civilization 4. Declare this event
                // before installation so its identity and runtime state belong to the package.
                pack.Manifest["files"]!["events"] = pack.Source("foreign-events.json", new JsonObject
                {
                    ["format"] = "openciv2-events/1",
                    ["events"] = new JsonArray(NativeEventRow(
                        """{"type":"negotiation","talker":{"civilizationSlot":4},"listener":{"special":"anybody"},"talkerType":"human","listenerType":"either"}""",
                        """{"changeTreasury":{"receiver":{"civilizationSlot":4},"amount":11}}""", true))
                }.ToJsonString());
            }
        });
        using var game = StartNativeOwner(fixture, selection); var runtime = fixture.Candidate!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        int other = PrepareNativeGrant(runtime, game.Player, false);
        int actor = game.Player.Identity.Observer.Value;
        runtime.World.Globals.WonderCity[WonderIds.UnitedNations] = BuildingQueries.Destroyed;
        runtime.World.Multiplayer.Saved.AutoplayActive = false;
        runtime.World.Civilizations[actor].Treaties[other] = default;
        runtime.World.Civilizations[other].Treaties[actor] = default;
        runtime.World.Civilizations[actor].Treaties[other].Embassy = true;
        runtime.World.Civilizations[other].Advances = default(AdvanceSet).With(1);
        runtime.World.Names[other].Leader = "Morgan";
        runtime.World.Names[other].Tribe = "Cedar Union";
        runtime.World.Civilizations[other].Gold = 321;
        for (int i = 0; i < runtime.World.Entities.Cities.End; ++i)
        {
            ref var city = ref runtime.World.Entities.Cities.Storage[i];
            if (city.Token.Occupied && city.Owner.Value == other) city.Name = "Cedar Haven";
        }
        run(game, runtime, other);
    }
    private static CommandId OpenNativeForeign(SinglePlayerGame game)
    {
        var command = game.Player.Submit(new(SinglePlayerSession.Foreign, new([]))).Correlation.Command;
        Equal(true, game.AdvanceOne()); return command;
    }
    private static void NativeForeignTextRestore()
    {
        foreach (bool accepted in new[] { false, true })
            WithNativeForeignTextOwner((game, runtime, other) =>
            {
                using var recording = BeginFixtureNativeReplay(game);
                var command = OpenNativeForeign(game);
                Equal(true, game.Player.Result(command)!.Interaction!.Spec.Prompt.StartsWith("foreign-report.heading café", StringComparison.Ordinal));
                foreach (int choice in new[] { other, 3, 101, 0, 0, -2, 0, 8 + other, -2, 8 + other, 6, 0, -1 })
                {
                    var prompt = game.Player.Result(command)!.Interaction!;
                    Equal(game.Player.Identity.Observer, prompt.Observer);
                    if (accepted) Equal(true, game.Player.Reply(prompt.Id, choice).Accepted);
                    WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                    {
                        SameGovernmentOwners(game, runtime, restored.Game, target, command);
                        if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.Game.AdvanceOne()); }
                        else
                        {
                            var random = target.GameplayRandom.Capture(); Equal(false, restored.Game.AdvanceOne());
                            Equal(prompt, restored.Game.Player.Result(command)!.Interaction); Equal(random, target.GameplayRandom.Capture());
                            ForeignReply(game, command, choice); ForeignReply(restored.Game, command, choice);
                        }
                        SameGovernmentOwners(game, runtime, restored.Game, target, command);
                    });
                }
                Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                Equal((byte)82, runtime.World.Civilizations[game.Player.Identity.Observer.Value].Attitude[other]);
                Equal(1, game.Player.Result(command)!.Committed.Count(e => e.Name == "diplomacy.attitude.set"));
                WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
            });
    }
    private static void NativeForeignTextVeto()
    {
        foreach (bool accepted in new[] { false, true })
            WithNativeForeignTextOwner((game, runtime, other) =>
            {
                int actor = game.Player.Identity.Observer.Value; var world = runtime.World;
                var veto = world.Events.Collection.At(0);
                using var recording = BeginFixtureNativeReplay(game);
                int gold = world.Civilizations[actor].Gold;
                var command = OpenNativeForeign(game); ForeignReply(game, command, 16 + other);
                var prompt = game.Player.Result(command)!.Interaction!;
                Equal("foreign-report.negotiation-denied café %STRING0 ^", prompt.Spec.Prompt);
                Equal(gold + 11, world.Civilizations[actor].Gold); Equal(false, world.Civilizations[actor].Treaties[other].Contact);
                Equal(true, veto.Values.Actions.Consumed);
                if (accepted) Equal(true, game.Player.Reply(prompt.Id, 0).Accepted);
                WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                {
                    if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.Game.AdvanceOne()); }
                    else { ForeignReply(game, command, 0); ForeignReply(restored.Game, command, 0); }
                    SameGovernmentOwners(game, runtime, restored.Game, target, command);
                    Equal(CommandStatus.Completed, restored.Game.Player.Result(command)!.Status);
                    Equal(gold + 11, target.World.Civilizations[actor].Gold);
                    Equal(false, target.World.Civilizations[actor].Treaties[other].Contact || target.World.Diplomacy.MeetingActive);
                });
                WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
            }, negotiationVeto: true);
    }
    private static void NativeForeignTextDisclosure() => WithNativeForeignTextOwner((game, runtime, other) =>
    {
        int actor = game.Player.Identity.Observer.Value;
        for (int c = 1; c < EntityLimits.Civilizations; ++c) runtime.World.Civilizations[actor].Treaties[c].Embassy = false;
        runtime.World.Globals.WonderCity[WonderIds.MarcoPolo] = BuildingQueries.Destroyed;
        runtime.World.Globals.Status.Scored = false;
        runtime.World.Globals.Difficulty = Difficulty.Prince;
        runtime.World.Civilizations[other].Gold = 19753;
        var command = OpenNativeForeign(game);
        var prompt = game.Player.Result(command)!.Interaction!;
        Equal(true, prompt.Spec.Prompt.Contains("foreign-report.no-embassy", StringComparison.Ordinal));
        Equal(false, prompt.Spec.Prompt.Contains("19753", StringComparison.Ordinal));
        var foreign = SessionClient(runtime, (byte)other);
        Equal(null, foreign.Result(command)); Equal(false, foreign.Reply(prompt.Id, other).Accepted);
        ForeignReply(game, command, other);
        Equal("foreign-report.no-intelligence café %STRING0 ^", game.Player.Result(command)!.Interaction!.Spec.Prompt);
        ForeignReply(game, command, -1); Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
        runtime.Revoke(foreign.Identity.Controller);
    }, edit: d =>
    {
        foreach (string suffix in new[] { "military", "treasury", "intelligence-heading" })
            d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "foreign-report." + suffix));
    });
    private static void NativeForeignTextFailure()
    {
        foreach (bool veto in new[] { false, true }) WithNativeForeignTextOwner((game, runtime, other) =>
        {
            int actor = game.Player.Identity.Observer.Value;
            runtime.World.Civilizations[other].UnitsActive[UnitTypeIds.NuclearMissile] = 1;
            int gold = runtime.World.Civilizations[actor].Gold;
            var command = OpenNativeForeign(game);
            if (veto) ForeignReply(game, command, 16 + other);
            Equal(CommandStatus.Failed, game.Player.Result(command)!.Status);
            Equal(true, runtime.World.Civilizations[other].Treaties[actor].NuclearThreat);
            Equal(false, runtime.World.Civilizations[actor].Treaties[other].Contact || runtime.World.Diplomacy.MeetingActive);
            Equal(gold + (veto ? 11 : 0), runtime.World.Civilizations[actor].Gold);
            if (veto) Equal(true, runtime.World.Events.Collection.At(0).Values.Actions.Consumed);
            Equal(false, game.AdvanceOne());
        }, edit: d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m =>
            (string?)m!["id"] == (veto ? "foreign-report.negotiation-denied" : "foreign-report.heading"))), negotiationVeto: veto);
    }
}
