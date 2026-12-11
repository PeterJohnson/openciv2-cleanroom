using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V03 §§5–6: exact identities/operands, private navigation and retained recommendation.
    private static void AddNativeResearchMessages(JsonObject document)
    {
        foreach (var (id, template) in new[] {
            ("choice", "Choose the next advance."), ("forced-choice", "Choose research for the {civilization} civilization."),
            ("goal", "Choose a research goal to see the advances leading to it."), ("help", "Which subject would you like help with?"),
            ("help-option", "Help: {name}"), ("future-option", "{name} {number}"), ("prerequisite-option", "{name} ({prerequisite})"),
            ("research-path", "Advances to research toward {name}: {path}."), ("no-research-path", "No available advances to research toward {name}."),
            ("steal-path", "Advances to steal toward {name}: {path}."), ("no-steal-path", "No available advances to steal toward {name}."),
            ("goal-action", "Research goal"), ("browse-advances", "Browse advances"), ("browse-units", "Browse units"),
            ("browse-improvements", "Browse improvements"), ("none", "None"), ("back", "Back"), ("continue", "Continue") })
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
            { ["id"] = "research-navigation." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static void AuthorResearchMessages(JsonObject document)
    {
        foreach (var message in document["messages"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("research-navigation.", StringComparison.Ordinal)))
        {
            var body = new JsonArray(new JsonObject { ["text"] = (string?)message!["id"] + " café %STRING0 ^" });
            foreach (string parameter in message!["parameters"]!.AsObject().Select(p => p.Key))
            { body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" }); body.Add((JsonNode)new JsonObject { ["parameter"] = parameter }); }
            message["body"] = body;
        }
    }
    private static ResolvedPack ResearchTextPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorResearchMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }
    private static void NativeResearchTextCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var reader = new NativeResearchText(ResearchTextPack(locale: locale));
            foreach (ResearchTextKind kind in Enum.GetValues<ResearchTextKind>())
            {
                string text = reader.Read(kind, new("Topic %STRING1", "Earlier ^", "12", "People", "First, Second"));
                Equal(true, text.StartsWith("research-navigation.", StringComparison.Ordinal)); Equal(true, text.Contains("café %STRING0 ^", StringComparison.Ordinal));
            }
            Equal("research-navigation.future-option café %STRING0 ^ | name=Future | number=13", reader.Read(ResearchTextKind.FutureOption, new("Future", Number: "13")));
            Equal("research-navigation.prerequisite-option café %STRING0 ^ | name=Unit | prerequisite=Advance", reader.Read(ResearchTextKind.PrerequisiteOption, new("Unit", "Advance")));
        }
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = ResearchTextPack(d => edit(d, d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "research-navigation.forced-choice")!.AsObject()));
            ContentError("invalid-content", () => new NativeResearchText(pack).Read(ResearchTextKind.ForcedChoice, new(Civilization: "People")));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m)); Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text"); Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeResearchText.MaximumCharacters + 1) }));
        Throws<InvalidDataException>(() => new NativeResearchText(ResearchTextPack()).Read(ResearchTextKind.ForcedChoice, new()));
    }
    public static void WithNativeResearchTextOwner(Action<SinglePlayerGame, SessionRuntime, CivilizationSlot> run) =>
        WithScenarioTechnologyOwner((game, runtime, other) =>
        {
            var selected = new CivilizationSlot((byte)other); PrepareResearchEditor(runtime, selected);
            var rules = runtime.Process.Rules.Definitions;
            for (int i = 0; i < RuleLimits.UnitTypes; ++i) rules.Units[i] = rules.Units[i] with { Prerequisite = AdvanceReference.Never };
            for (int i = 0; i < RuleLimits.Improvements; ++i) rules.Improvements[i] = rules.Improvements[i] with { Prerequisite = AdvanceReference.Never };
            rules.Units[2] = rules.Units[2] with { Prerequisite = (AdvanceReference)1 };
            rules.Improvements[1] = rules.Improvements[1] with { Prerequisite = (AdvanceReference)2 };
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            run(game, runtime, selected);
        }, library: false, editText: d => { AuthorResearchMessages(d); AuthorResearchInformationMessages(d); });

    private static void NativeResearchTextRestore()
    {
        foreach (bool accepted in new[] { false, true })
            for (int boundary = 0; boundary < ResearchNavigation.Length; ++boundary)
                WithNativeResearchTextOwner((game, runtime, selected) =>
                {
                    using var recording = BeginFixtureNativeReplay(game);
                    var command = SubmitResearch(game, selected); Equal(true, game.AdvanceOne());
                    Equal(true, game.Player.Result(command)!.Interaction!.Spec.Prompt.StartsWith("research-navigation.forced-choice café", StringComparison.Ordinal));
                    ulong draws = runtime.GameplayRandom.Draws;
                    foreach (int reply in ResearchNavigation.Take(boundary)) ResearchReply(game, command, reply);
                    var prompt = game.Player.Result(command)!.Interaction!;
                    Equal(game.Player.Identity.Observer, prompt.Observer); // Foreign subject, local editor recipient.
                    if (accepted) Equal(true, game.Player.Reply(prompt.Id, ResearchNavigation[boundary]).Accepted);
                    WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                    {
                        SameResearchOwners(game, runtime, restored.Game, target, command);
                        if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.Game.AdvanceOne()); }
                        else { Equal(false, restored.Game.AdvanceOne()); Equal(prompt, restored.Game.Player.Result(command)!.Interaction); }
                        foreach (int reply in ResearchNavigation.Skip(boundary + (accepted ? 1 : 0)))
                        { ResearchReply(game, command, reply); ResearchReply(restored.Game, command, reply); }
                        SameResearchOwners(game, runtime, restored.Game, target, command);
                        Equal(CommandStatus.Completed, restored.Game.Player.Result(command)!.Status);
                        Equal(1, restored.Game.Player.Result(command)!.Committed.Count(e => e.Name == "editor.research.selected"));
                    });
                    Equal((short)1, runtime.World.Civilizations[selected.Value].Researching);
                    Equal((short)123, runtime.World.Civilizations[selected.Value].ResearchProgress);
                    Equal(default(AdvanceSet), runtime.World.Civilizations[selected.Value].Advances); Equal(draws, runtime.GameplayRandom.Draws);
                    WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
                });
    }
    private static void NativeResearchTextFailure() => WithScenarioTechnologyOwner((game, runtime, _) =>
    {
        var selected = game.Player.Identity.Observer; PrepareResearchEditor(runtime, selected);
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var command = SubmitResearch(game, selected); Equal(true, game.AdvanceOne());
        Equal(CommandStatus.Failed, game.Player.Result(command)!.Status);
        Equal((short)73, runtime.World.Civilizations[selected.Value].Researching);
        Equal((short)123, runtime.World.Civilizations[selected.Value].ResearchProgress);
        Equal(true, game.Editor.Status.Available);
    }, library: false, editText: d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray()
        .Single(m => (string?)m!["id"] == "research-navigation.forced-choice")));
}
