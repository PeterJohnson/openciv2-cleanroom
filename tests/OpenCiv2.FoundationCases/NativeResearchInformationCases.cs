using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V03 informational effects and P08 rule facts; authored regression content.
    private static void AddNativeResearchInformationMessages(JsonObject document)
    {
        foreach (var (id, template) in new[] {
            ("completed", "Research completed: {name}."),
            ("transform", "{name} enables terrain transformation."),
            ("fortress", "{name} enables fortresses."),
            ("airlift", "{name} enables airlifts."),
            ("railroad", "{name} enables railroads."),
            ("farmland", "{name} enables farmland."),
            ("paradrop", "{name} enables paradrops with range {range}."),
            ("advice", "Recommended research: {name}."),
            ("advice-unlocks", "Recommended research: {name}. Unlocks: {items}."),
            ("advice-following", "Recommended research: {name}. Leads to: {items}."),
            ("acquired", "{civilization} acquired {name}."),
            ("acquired-from", "{civilization} acquired {name} from {source}."),
            ("unlocks", "Unlocks: {items}."),
            ("emissary", "The {civilization} emissary reports knowledge of {name}."),
            ("barracks", "{name} made {count} barracks obsolete. Their sale returns {value} gold."),
            ("golden-age", "{city} celebrates a golden age of {civilization} philosophy."),
            ("wonder-expired", "{name} in {city} is obsolete after the discovery of {advance}."),
            ("revolution", "A revolution is beginning. Your civilization enters Anarchy."),
            ("none", "None"),
            ("requires", "Requires: {prerequisite}."),
            ("allows", "Unlocks: {items}."),
            ("also-requires", "{name} (also requires {prerequisite})"),
            ("cost", "Cost: {cost} shields."),
            ("no-cost", "Cost: None."),
            ("combat", "Attack: {attack} · Defense: {defense} · Hit points: {hitpoints} · Firepower: {firepower}."),
            ("movement", "Movement: {movement}."),
            ("obsolete", "Obsolete with: {prerequisite}."),
            ("no-entry", "No Civilopedia entry is available for this subject."),
            ("maintenance", "Maintenance: {upkeep} gold per turn."),
            ("expires", "Expires: {prerequisite}.") })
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
            { ["id"] = "research-information." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static void AuthorResearchInformationMessages(JsonObject document)
    {
        foreach (var message in document["messages"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("research-information.", StringComparison.Ordinal)))
        {
            var body = new JsonArray(new JsonObject { ["text"] = (string?)message!["id"] + " café %STRING0 ^" });
            foreach (string parameter in message!["parameters"]!.AsObject().Select(p => p.Key))
            { body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" }); body.Add((JsonNode)new JsonObject { ["parameter"] = parameter }); }
            message["body"] = body;
        }
    }

    private static ResolvedPack ResearchInformationPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorResearchInformationMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }
    private static void NativeResearchInformationCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var reader = new NativeResearchInformationText(ResearchInformationPack(locale: locale));
            var values = new ResearchInformationValues(Name: "Topic %STRING1", Range: "13", Items: "First, Second", Civilization: "People",
                Source: "Sender ^", Count: "3", Value: "90", City: "Town", Advance: "Records", Prerequisite: "Earlier", Cost: "40",
                Attack: "2", Defense: "3", Hitpoints: "20", Firepower: "1", Movement: "6", Upkeep: "4");
            foreach (var kind in Enum.GetValues<ResearchInformationKind>())
            {
                string text = reader.Read(kind, values);
                Equal(true, text.StartsWith("research-information.", StringComparison.Ordinal));
                Equal(true, text.Contains("café %STRING0 ^", StringComparison.Ordinal));
            }
            Equal("research-information.paradrop café %STRING0 ^ | name=Topic %STRING1 | range=13", reader.Read(ResearchInformationKind.Paradrop, values));
            Equal("research-information.barracks café %STRING0 ^ | name=Topic %STRING1 | count=3 | value=90", reader.Read(ResearchInformationKind.Barracks, values));
            Equal("research-information.completed café %STRING0 ^ | name=Changed", reader.Read(ResearchInformationKind.Completed, new(Name: "Changed")));
        }
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = ResearchInformationPack(d => edit(d, d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "research-information.completed")!.AsObject()));
            ContentError("invalid-content", () => new NativeResearchInformationText(pack).Read(ResearchInformationKind.Completed, new(Name: "Discovery")));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m)); Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text"); Reject((_, m) => m["parameters"]!["name"] = "integer");
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["parameter"] = "invented" }));
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeResearchInformationText.MaximumCharacters + 1) }));
        Throws<InvalidDataException>(() => new NativeResearchInformationText(ResearchInformationPack()).Read(ResearchInformationKind.Paradrop, new(Name: "Discovery")));
        var unrelated = ResearchInformationPack(d => d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "research-information.combat")!["body"] = null);
        Equal(true, new NativeResearchInformationText(unrelated).Read(ResearchInformationKind.Completed, new(Name: "Discovery")).Contains("Discovery", StringComparison.Ordinal));
    }
    private static void NativeResearchInformationRecipients()
    {
        using var runtime = new SessionRuntime(new(), new(304));
        var rules = runtime.Process.Rules.Definitions;
        rules.Advances[5] = new() { Identity = new("custom", "Shared %STRING2") };
        rules.Advances[6] = new() { Identity = new("later", "Later"), Prerequisites = new([(AdvanceReference)5, (AdvanceReference)7]) };
        rules.Units[2] = new() { Identity = new("envoy", "Envoy"), Prerequisite = (AdvanceReference)5, Attack = 2, Defense = 3 };
        runtime.World.Names[2] = new() { Tribe = "Other people" };
        runtime.World.Entities.Cities.SetEnd(1);
        runtime.World.Entities.Cities.Storage[0].Name = "Town ^";
        rules.Improvements[39] = rules.Improvements[39] with { Identity = new("wonder", "Old Wonder") };
        var reader = new NativeResearchInformationText(ResearchInformationPack());
        runtime.RegisterCommand(CommandDefinitionFor(_ => new TestContinuation((borrowed, _) =>
        {
            var context = borrowed with { ResearchInformationText = reader.Read };
            var effects = new SinglePlayerResearchPresentation(() => context, () => 1);
            effects.Completed(new(2, 5, "Other", "Shared %STRING2", false, 12));
            foreach (var ability in Enum.GetValues<ResearchAbility>()) effects.Ability(new(2, 5, ability, ability == ResearchAbility.Paradrop ? 13 : null));
            effects.Acquired(new(2, 5, 0, "Other people", "Shared %STRING2", null, false, new([])));
            effects.Acquired(new(2, 5, 1, "Other people", "Shared %STRING2", "Sender ^", false, new([new(ResearchUnlockKind.Unit, 2, "Envoy")])));
            foreach (var kind in Enum.GetValues<ResearchAdviceKind>()) effects.Advice(new(5, "Future", 12, kind, new([new(2, "Envoy", PrerequisiteName: "Shared %STRING2")])));
            effects.BarracksSold(new(2, 5, 3, 90, false)); effects.EmissaryKnowledge(2, 5);
            effects.GoldenAge(new(2, default, "Other", "Town")); effects.RevolutionStarting(2);
            effects.WonderExpired(new(5, 0, new(0), 2, false));
            effects.Encyclopedia(5); effects.Encyclopedia(ResearchTopic.Unit, 2);
            effects.Encyclopedia(ResearchTopic.Improvement, 0); effects.Encyclopedia(ResearchTopic.Improvement, 1); effects.Encyclopedia(ResearchTopic.Improvement, 39);
            return CommandDone(1);
        })));
        runtime.BeginClientSession(new()); var viewer = SessionClient(runtime); var owner = SessionClient(runtime, 2); var outsider = SessionClient(runtime, 3);
        var before = NativeWorldRecordCodec.Encode(runtime.World); var random = runtime.GameplayRandom.Capture();
        var command = owner.Submit(CommandRequestFor()).Correlation.Command; runtime.AdvanceOne();
        Equal(CommandStatus.Completed, owner.Result(command)!.Status);
        var local = viewer.ObserveNotices()!.Items.Select(n => n.Text).ToArray(); var foreign = owner.ObserveNotices()!.Items.Select(n => n.Text).ToArray();
        Equal(0, outsider.ObserveNotices()!.Items.Count);
        Equal(10, foreign.Length); Equal(12, local.Length);
        Equal("research-information.completed café %STRING0 ^ | name=Shared %STRING2 12", foreign[0]);
        Equal("research-information.paradrop café %STRING0 ^ | name=Shared %STRING2 | range=13", foreign[6]);
        Equal("research-information.barracks café %STRING0 ^ | name=Shared %STRING2 | count=3 | value=90", foreign[7]);
        Equal(true, local.Any(n => n.Contains("source=Sender ^", StringComparison.Ordinal) && n.Contains("items=Envoy", StringComparison.Ordinal)));
        Equal(true, local.Any(n => n.Contains("research-information.advice-following", StringComparison.Ordinal) && n.Contains("Envoy (Shared %STRING2)", StringComparison.Ordinal)));
        Equal(true, local.Any(n => n.Contains("research-information.also-requires", StringComparison.Ordinal)));
        Equal(true, local.Any(n => n.Contains("research-information.combat café %STRING0 ^ | attack=2 | defense=3", StringComparison.Ordinal)));
        Equal("research-information.wonder-expired café %STRING0 ^ | name=Old Wonder | city=Town ^ | advance=Shared %STRING2", foreign[9]);
        Equal(false, owner.Result(command)!.Committed.Any(e => e.Name == "research.advice"));
        BytesEqual(before, NativeWorldRecordCodec.Encode(runtime.World)); Equal(random, runtime.GameplayRandom.Capture());
    }
    public static void WithNativeResearchCompletionTextOwner(Action<SinglePlayerGame, SessionRuntime, CivilizationSlot> run) =>
        WithScenarioTechnologyOwner((game, runtime, _) =>
        {
            var human = game.Player.Identity.Observer; PrepareCompletionEditor(runtime, human, 54);
            runtime.World.Globals.Difficulty = Difficulty.Chieftain;
            runtime.World.Globals.GameOptions.AdvanceCivilopedia = false;
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            run(game, runtime, human);
        }, library: false, editText: AuthorResearchInformationMessages);
    private static void NativeResearchInformationRestore()
    {
        foreach (bool accepted in new[] { false, true })
            WithNativeResearchCompletionTextOwner((game, runtime, selected) =>
            {
                using var recording = BeginFixtureNativeReplay(game);
                var command = SubmitCompletion(game, selected); Equal(true, game.AdvanceOne());
                Equal(true, runtime.World.Civilizations[selected.Value].Advances.Contains(54));
                var notices = game.Player.ObserveNotices()!;
                Equal(1, notices.Items.Count(n => n.Text.StartsWith("research-information.completed", StringComparison.Ordinal)));
                var prompt = game.Player.Result(command)!.Interaction!;
                if (accepted) Equal(true, game.Player.Reply(prompt.Id, 0).Accepted);
                WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                {
                    SameCompletionOwners(game, runtime, restored.Game, target, command);
                    if (accepted) { game.AdvanceOne(); restored.Game.AdvanceOne(); }
                    else { Equal(false, restored.Game.AdvanceOne()); Equal(prompt, restored.Game.Player.Result(command)!.Interaction); }
                    FinishCompletion(game, command); FinishCompletion(restored.Game, command);
                    SameCompletionOwners(game, runtime, restored.Game, target, command);
                    Equal(1, restored.Game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("research-information.completed", StringComparison.Ordinal)));
                    Equal((byte)1, target.World.Civilizations[selected.Value].NumAdvances);
                });
                WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
            });
    }
    private static void NativeResearchInformationFailure() => WithScenarioTechnologyOwner((game, runtime, _) =>
    {
        var human = game.Player.Identity.Observer; PrepareCompletionEditor(runtime, human, 54);
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var command = SubmitCompletion(game, human); Equal(true, game.AdvanceOne());
        Equal(CommandStatus.Failed, game.Player.Result(command)!.Status);
        Equal(true, runtime.World.Civilizations[human.Value].Advances.Contains(54));
        Equal((byte)1, runtime.World.Civilizations[human.Value].NumAdvances);
        Equal((short)0, runtime.World.Civilizations[human.Value].ResearchProgress);
        Equal(true, game.Editor.Status.Available); Equal(false, game.AdvanceOne());
        Equal(0, game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("Research completed", StringComparison.Ordinal)));
    }, library: false, editText: d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray()
        .Single(m => (string?)m!["id"] == "research-information.completed")));
}
