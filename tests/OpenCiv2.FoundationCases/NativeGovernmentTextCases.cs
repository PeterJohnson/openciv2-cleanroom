using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void AddNativeGovernmentMessages(JsonObject document)
    {
        // Default native fixtures explicitly author the familiar wording. The
        // dedicated consumer tests replace it with visibly different content.
        foreach (var (id, names, body) in new[]
        {
            ("selection", Array.Empty<string>(), """[{"text":"Choose a new government."}]"""),
            ("revolution", new[] { "current" }, """[{"text":"Start a revolution against "},{"parameter":"current"},{"text":"?"}]"""),
            ("advance-revolution", new[] { "current", "proposed" }, """[{"text":"Begin a revolution from "},{"parameter":"current"},{"text":" toward "},{"parameter":"proposed"},{"text":"?"}]""")
        })
        {
            var parameters = new JsonObject(); foreach (string name in names) parameters[name] = "text";
            document["messages"]!.AsArray().Add((JsonNode)new JsonObject
            { ["id"] = "government." + id, ["parameters"] = parameters, ["body"] = JsonNode.Parse(body), ["choices"] = new JsonArray() });
        }
        document["labels"]!.AsArray().Add((JsonNode)new JsonObject { ["id"] = "government.start-revolution", ["text"] = "Start revolution" });
        document["labels"]!.AsArray().Add((JsonNode)new JsonObject { ["id"] = "government.keep-current", ["text"] = "Keep current government" });
    }
    private static void AuthorGovernmentMessages(JsonObject document)
    {
        foreach (string id in new[] { "selection", "revolution", "advance-revolution" })
        {
            var message = document["messages"]!.AsArray().Single(n => (string?)n!["id"] == "government." + id)!;
            var body = new JsonArray(new JsonObject { ["text"] = "Polity " + id + " café %STRING0 ^" });
            foreach (string parameter in message["parameters"]!.AsObject().Select(p => p.Key))
            {
                body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" });
                body.Add((JsonNode)new JsonObject { ["parameter"] = parameter });
            }
            message["body"] = body;
        }
        foreach (var (id, text) in new[] { ("start-revolution", "Begin civic change"), ("keep-current", "Retain civic order") })
            document["labels"]!.AsArray().Single(n => (string?)n!["id"] == "government." + id)!["text"] = text;
    }
    private static ResolvedPack GovernmentTextPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorGovernmentMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }
    private static void NativeGovernmentTextCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var pack = GovernmentTextPack(locale: locale);
            Equal(new GovernmentPromptText("Polity selection café %STRING0 ^", "", ""), NativeGovernmentText.Read(pack, GovernmentTextKind.Selection, new()));
            Equal(new GovernmentPromptText("Polity revolution café %STRING0 ^ | current=Old %STRING1", "Begin civic change", "Retain civic order"),
                NativeGovernmentText.Read(pack, GovernmentTextKind.Revolution, new("Old %STRING1")));
            Equal(new GovernmentPromptText("Polity advance-revolution café %STRING0 ^ | current=Old | proposed=New ^", "Begin civic change", "Retain civic order"),
                NativeGovernmentText.Read(pack, GovernmentTextKind.AdvanceRevolution, new("Old", "New ^")));
        }
    }
    private static void NativeGovernmentTextAdmission()
    {
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = GovernmentTextPack(d => edit(d, d["messages"]!.AsArray().Single(n => (string?)n!["id"] == "government.revolution")!.AsObject()));
            ContentError("invalid-content", () => NativeGovernmentText.Read(pack, GovernmentTextKind.Revolution, new("Old")));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m));
        Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeGovernmentText.MaximumCharacters + 1) }));
        Reject((d, _) => d["labels"]!.AsArray().Remove(d["labels"]!.AsArray().Single(n => (string?)n!["id"] == "government.keep-current")));
        Reject((d, _) => d["labels"]!.AsArray().Single(n => (string?)n!["id"] == "government.start-revolution")!["text"] = "");
        Throws<InvalidDataException>(() => NativeGovernmentText.Read(GovernmentTextPack(), GovernmentTextKind.Revolution, new()));
        // A government picker needs installed rule names, not confirmation labels.
        var selection = GovernmentTextPack(d => d["labels"] = new JsonArray());
        Equal("Polity selection café %STRING0 ^", NativeGovernmentText.Read(selection, GovernmentTextKind.Selection, new()).Prompt);
    }
    public static void WithNativeGovernmentTextOwner(Action<SinglePlayerGame, SessionRuntime> run) =>
        WithGovernmentOwner(false, false, (game, runtime, _) => run(game, runtime), AuthorGovernmentMessages);

    private static void NativeGovernmentPreparedText()
    {
        var fixture = WorkingFixture(); var effects = new List<string>();
        var pack = GovernmentTextPack();
        var context = OutcomeContext(fixture, effects) with
        { GovernmentText = (kind, values) => NativeGovernmentText.Read(pack, kind, values) };
        using var original = new GovernmentSelectionOperation(1, new(7), new BufferedPreferenceWriter(), new(), true);
        var offered = original.Resume(context, new());
        Equal("Polity selection café %STRING0 ^", offered.Interaction!.Prompt);
        var saved = original.Capture();
        using var restored = GovernmentSelectionOperation.Restore(new BufferedPreferenceWriter(), new(), saved);
        var unavailable = context with { GovernmentText = (_, _) => throw new IOException("Catalog unavailable after preparation") };
        Equal(offered, restored.Resume(unavailable, new()));
        Equal(CommandStatus.Completed, restored.Resume(unavailable, new(OperationInputKind.Choice, 0)).Status);
        Equal(Government.Anarchy, fixture.World.Civilizations[1].Government);
    }

    private static void NativeGovernmentSelectionRestore()
    {
        foreach (bool accepted in new[] { false, true })
            foreach (int reply in new[] { 0, 5 })
                WithNativeGovernmentTextOwner((game, runtime) =>
                {
                    using var recording = BeginFixtureNativeReplay(game);
                    var command = SubmitGovernment(game); Equal(true, game.AdvanceOne());
                    var prompt = game.Player.Result(command)!.Interaction!;
                    Equal("Polity selection café %STRING0 ^", prompt.Spec.Prompt);
                    Sequence(Enumerable.Range(0, 7), prompt.Spec.Choices);
                    Equal(game.Player.Identity.Participant, prompt.Recipient);
                    if (accepted) Equal(true, game.Player.Reply(prompt.Id, reply).Accepted);
                    var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                    WithRestoredNativeOwnerState(saved, (restored, target) =>
                    {
                        SameGovernmentOwners(game, runtime, restored.Game, target, command);
                        if (!accepted)
                        {
                            Equal(prompt, restored.Game.Player.Result(command)!.Interaction);
                            Equal(true, game.Player.Reply(prompt.Id, reply).Accepted);
                            Equal(true, restored.Game.Player.Reply(prompt.Id, reply).Accepted);
                        }
                        Finish(game); Finish(restored.Game);
                        SameGovernmentOwners(game, runtime, restored.Game, target, command);
                    });
                    Equal((Government)reply, runtime.World.Civilizations[game.Player.Identity.Observer.Value].Government);
                    WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
                    void Finish(SinglePlayerGame owner)
                    {
                        Equal(true, owner.AdvanceOne());
                        if (reply != 0)
                        { Equal(true, owner.Player.Cancel(command).Accepted); Equal(true, owner.AdvanceOne()); }
                        Equal(CommandStatus.Completed, owner.Player.Result(command)!.Status);
                        Equal(1, owner.Player.Result(command)!.Committed.Count(e => e.Name == "civilization.government"));
                    }
                });
    }
    private static void NativeGovernmentPlayerReplies()
    {
        foreach (int reply in new[] { 0, 1 })
            WithNativeGovernmentTextOwner((game, runtime) =>
            {
                int human = game.Player.Identity.Observer.Value;
                runtime.World.Scenario.Flags.GovernmentLock = false;
                runtime.World.Civilizations[human].Flags.GovernmentChanged = false;
                using var recording = BeginFixtureNativeReplay(game);
                var pending = DriveOwnedGame(game, game.Player, new(LocalGameplaySession.Revolution, new([])), stopAtInteraction: true);
                var prompt = pending.Interaction!;
                Equal(true, prompt.Spec.Prompt.StartsWith("Polity revolution café %STRING0 ^ | current=", StringComparison.Ordinal));
                Equal("Begin civic change", prompt.Spec.Options![0].Label);
                Equal("Retain civic order", prompt.Spec.Options[1].Label);
                Equal(false, game.CanCaptureNativeScenarioOwner); // No new pending revolution admission.
                var done = ReplyOwnedOutcome(game, pending, reply);
                Equal(CommandStatus.Completed, done.Status);
                Equal(reply == 0 ? Government.Anarchy : Government.Fundamentalism, runtime.World.Civilizations[human].Government);
                WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
            });
    }
    public static void WithNativeGovernmentGrant(Action<SinglePlayerGame, SessionRuntime, IScenarioClient, CommandId> run) =>
        WithScenarioTechnologyOwner((game, runtime, other) =>
        {
            var task = TechnologyClient(game);
            var command = task.Submit(ScenarioTechnologyRequest(other)).Correlation.Command;
            Equal(true, game.AdvanceOne());
            Equal(CommandStatus.AwaitingInteraction, task.Result(command)!.Status);
            run(game, runtime, task, command);
        }, editText: AuthorGovernmentMessages);

    private static void NativeGovernmentGrantRestore()
    {
        foreach (bool accepted in new[] { false, true })
            foreach (int reply in new[] { 0, 1 })
                WithScenarioTechnologyOwner((game, runtime, other) =>
                {
                    var task = TechnologyClient(game);
                    using var recording = BeginFixtureNativeReplay(game);
                    var command = task.Submit(ScenarioTechnologyRequest(other)).Correlation.Command;
                    Equal(true, game.AdvanceOne());
                    var prompt = task.Result(command)!.Interaction!;
                    Equal(true, prompt.Spec.Prompt.StartsWith("Polity advance-revolution café %STRING0 ^ | current=", StringComparison.Ordinal));
                    Equal("Retain civic order", prompt.Spec.Options![0].Label);
                    Equal("Begin civic change", prompt.Spec.Options[1].Label);
                    int human = game.Player.Identity.Observer.Value;
                    Equal(true, runtime.World.Civilizations[human].Advances.Contains(AdvanceIds.Monarchy));
                    if (accepted) Equal(true, game.Player.Reply(prompt.Id, reply).Accepted);
                    var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                    WithRestoredNativeOwnerState(saved, (restored, target) =>
                    {
                        // An accepted reply withdraws the public interaction while
                        // retaining its continuation/input for exactly-once resume.
                        Equal(task.Result(command), restored.Scenarios[0].Result(command));
                        if (!accepted)
                        {
                            Equal(prompt, restored.Scenarios[0].Result(command)!.Interaction);
                            Equal(true, game.Player.Reply(prompt.Id, reply).Accepted);
                            Equal(true, restored.Game.Player.Reply(prompt.Id, reply).Accepted);
                        }
                        Equal(true, game.AdvanceOne()); Equal(true, restored.Game.AdvanceOne());
                        Equal(CommandStatus.Completed, task.Result(command)!.Status);
                        Equal(task.Result(command), restored.Scenarios[0].Result(command));
                        SameNativeReplayWorld(runtime, target);
                    });
                    Equal(reply == 1 ? Government.Anarchy : Government.Despotism, runtime.World.Civilizations[human].Government);
                    Equal((byte)1, runtime.World.Civilizations[human].NumAdvances);
                    WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
                }, editText: AuthorGovernmentMessages);
    }
    private static void NativeGovernmentGrantMissingText() => WithScenarioTechnologyOwner((game, runtime, other) =>
    {
        var task = TechnologyClient(game);
        var command = task.Submit(ScenarioTechnologyRequest(other)).Correlation.Command;
        Equal(true, game.AdvanceOne());
        Equal(CommandStatus.Failed, task.Result(command)!.Status);
        int human = game.Player.Identity.Observer.Value;
        Equal(true, runtime.World.Civilizations[human].Advances.Contains(AdvanceIds.Monarchy));
        Equal(true, runtime.World.Civilizations[other].Advances.Contains(AdvanceIds.Monarchy));
        Equal(Government.Despotism, runtime.World.Civilizations[human].Government);
        Equal((byte)1, runtime.World.Civilizations[human].NumAdvances);
    }, editText: document => document["messages"]!.AsArray().Remove(document["messages"]!.AsArray()
        .Single(n => (string?)n!["id"] == "government.advance-revolution")));
}
