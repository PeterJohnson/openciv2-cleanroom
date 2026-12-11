using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static JsonObject NativeRansomDocument()
    {
        var document = NativeThroneDocument();
        document["barbarianRansom"] = new JsonArray("ransom.first", "ransom.second", "ransom.third");
        foreach (string name in new[] { "first", "second", "third" })
            document["messages"]!.AsArray().Add(JsonNode.Parse($$"""
                {"id":"ransom.{{name}}","parameters":{},"body":[{"text":"Native ransom {{name}} %STRING0"}],"choices":[]}
                """));
        return document;
    }

    private static void NativeRansomSelection()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var document = NativeRansomDocument();
            var text = new NativeRansomText(NativeThronePack(document, locale));
            Equal(new BarbarianRansomText(true, "Native ransom second %STRING0"), text.Read(new(11, 9)));
            Equal(new BarbarianRansomText(true, "Native ransom first %STRING0"), text.Read(new(12, 10)));
            Equal(new BarbarianRansomText(true, "Native ransom third %STRING0"), text.Read(new(10, 10)));
            document["barbarianRansom"] = null;
            Equal(new BarbarianRansomText(false, null), new NativeRansomText(NativeThronePack(document, locale)).Read(new(12, 10)));
            document["barbarianRansom"] = new JsonArray();
            Equal(new BarbarianRansomText(true, null), new NativeRansomText(NativeThronePack(document, locale)).Read(new(12, 10)));
            document["barbarianRansom"] = new JsonArray("ransom.first");
            document["messages"]!.AsArray().Single(row => row!["id"]!.GetValue<string>() == "ransom.first")!["body"] = new JsonArray();
            Equal(new BarbarianRansomText(true, ""), new NativeRansomText(NativeThronePack(document, locale)).Read(new(12, 10)));
        }
    }

    private static void NativeRansomAdmission()
    {
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var document = NativeRansomDocument();
            var message = document["messages"]!.AsArray().Last()!.AsObject();
            edit(document, message);
            ContentError("invalid-content", () => new NativeRansomText(NativeThronePack(document)).Read(new(10, 10)));
        }
        Reject((d, _) => d.Remove("barbarianRansom"));
        Reject((d, _) => d["barbarianRansom"] = "ransom.first");
        Reject((d, _) => d["barbarianRansom"] = new JsonArray("missing"));
        Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["name"] = "text");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "pay" }));
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeRansomText.MaximumCharacters + 1) }));
        var document = NativeRansomDocument();
        document["messages"]!.AsArray().Add((JsonNode)new JsonObject { ["id"] = "unused" });
        _ = new NativeRansomText(NativeThronePack(document)).Read(new(12, 10));
        // An absent source does not validate unused message bodies or fabricate a prompt.
        document["barbarianRansom"] = null;
        document["messages"] = null;
        Equal(new BarbarianRansomText(false, null), new NativeRansomText(NativeThronePack(document)).Read(new(12, 10)));
    }

    public static void WithNativeRansomOwner(Action<SinglePlayerGame, SessionRuntime> action)
        => WithNativeRansomOwner(action, null);

    private static void WithNativeRansomOwner(Action<SinglePlayerGame, SessionRuntime> action, Action<JsonObject>? edit)
    {
        using var fixture = new LoadedOwnerFixture();
        ConfigureScenarioRuleCapture(fixture);
        using var game = StartNativeOwner(fixture, NativeOwnerSelection(fixture, [], configure: pack =>
        {
            var document = NativeRansomDocument(); edit?.Invoke(document);
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("ransom.en.json", document.ToJsonString());
            pack.Manifest["files"]!["council"]!["en"] = pack.Source("council.en.json", new CouncilInput().Document.ToJsonString());
        }));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var runtime = fixture.Candidate!; var world = runtime.World;
        int human = game.Player.Identity.Observer.Value;
        ref var attacker = ref world.Entities.Units.Storage[0];
        ref var city = ref world.Entities.Cities.Storage[1];
        int rival = city.Owner.Value;
        world.Civilizations[human].UnitsActive[attacker.Type.Value] = 0;
        world.Civilizations[0].UnitsActive[attacker.Type.Value] = 1;
        attacker.Owner = new(0); attacker.MovesUsed = 0; attacker.Orders = UnitOrder.None;
        world.Map.TileAt(attacker.Position).Owner = 0;
        city.Owner = new((byte)human); city.Name = "Ransom Harbor";
        world.Map.TileAt(city.Position).Owner = (byte)human;
        world.Civilizations[human].CityCount = 2; world.Civilizations[rival].CityCount = 1;
        world.Civilizations[human].Gold = 1000;
        world.Globals.CivsAlive = world.Globals.CivsAlive.With(0);
        world.Globals.Turn = 3;
        action(game, runtime);
    }

    public static CommandUpdate ReachNativeRansom(SinglePlayerGame game)
    {
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
        for (int i = 0; i < 30; ++i)
        {
            var step = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Advance, new([])), true);
            while (step.Interaction is { } prompt)
            {
                if (prompt.Spec.Prompt.StartsWith("Native ransom ", StringComparison.Ordinal)) return step;
                step = ReplyOwnedOutcome(game, step, prompt.Spec.Options?.FirstOrDefault(o => o.Label == "Close council")?.Value
                    ?? prompt.Spec.DefaultChoice ?? prompt.Spec.Choices[0]);
            }
            if (step.Status != CommandStatus.Completed)
                throw new InvalidOperationException("Ransom round failed: " + step.Code);
        }
        throw new InvalidOperationException("Actual barbarian round did not offer ransom");
    }

    private static void NativeRansomOwnerRound()
    {
        foreach (bool pay in new[] { false, true })
            WithNativeRansomOwner((game, runtime) =>
            {
                using var recording = BeginFixtureNativeReplay(game);
                var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                void Execute(SinglePlayerGame owner, SessionRuntime state)
                {
                    var offer = ReachNativeRansom(owner);
                    int actor = owner.Player.Identity.Observer.Value;
                    var city = state.World.Entities.Cities.Storage[1];
                    string name = new[] { "first", "second", "third" }[(3 * city.Position.Y + 5 * city.Position.X) % 3];
                    Equal(true, offer.Interaction!.Spec.Prompt.StartsWith("Native ransom " + name + " %STRING0\n", StringComparison.Ordinal));
                    Equal(owner.Player.Identity.Participant, offer.Interaction.Recipient);
                    Equal(false, owner.CanCaptureNativeScenarioOwner);
                    int gold = state.World.Civilizations[actor].Gold;
                    int demand = Math.Max(50, Math.Max(gold / 2, 25 * city.Size));
                    var step = ReplyOwnedOutcome(owner, offer, pay ? 1 : 0);
                    if (pay)
                    {
                        Equal(gold - demand, state.World.Civilizations[actor].Gold);
                        Equal(false, state.World.Entities.Units.Storage[0].Token.Occupied);
                    }
                    while (step.Interaction is { } next)
                        step = ReplyOwnedOutcome(owner, step, next.Spec.DefaultChoice ?? next.Spec.Choices[0]);
                    Equal(CommandStatus.Completed, step.Status);
                    Equal(pay ? actor : 0, (int)state.World.Entities.Cities.Storage[1].Owner.Value);
                    for (int i = 0; i < 30 && !owner.Player.ObserveSinglePlayer()!.CanAct; ++i)
                        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
                    Equal(true, owner.CanCaptureNativeScenarioOwner);
                }
                Execute(game, runtime);
                WithRestoredNativeOwnerState(saved, (restored, target) => { Execute(restored.Game, target); SameNativeReplayWorld(runtime, target); });
                WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (_, target) => SameNativeReplayWorld(runtime, target));
                WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
            });
    }

    private static void NativeRansomOwnerSourceOutcomes()
    {
        foreach (string source in new[] { "absent", "empty", "missing", "broken" })
            WithNativeRansomOwner((game, runtime) =>
            {
                int actor = game.Player.Identity.Observer.Value;
                int gold = runtime.World.Civilizations[actor].Gold;
                using var recording = BeginFixtureNativeReplay(game);
                var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                void Execute(SinglePlayerGame owner, SessionRuntime state)
                {
                    Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.EndTurn).Status);
                    CommandUpdate? step = null;
                    for (int i = 0; i < 30; ++i)
                    {
                        step = DriveOwnedGame(owner, owner.Player, new(SinglePlayerSession.Advance, new([])), true);
                        while (step.Interaction is { } prompt)
                        {
                            Equal(false, prompt.Spec.Prompt.Contains(" gold to spare ", StringComparison.Ordinal));
                            step = ReplyOwnedOutcome(owner, step, prompt.Spec.Options?.FirstOrDefault(o => o.Label == "Close council")?.Value
                                ?? prompt.Spec.DefaultChoice ?? prompt.Spec.Choices[0]);
                        }
                        if (step.Status == CommandStatus.Failed || owner.Player.ObserveSinglePlayer()!.CanAct) break;
                        Equal(CommandStatus.Completed, step.Status);
                    }
                    bool failed = source is "missing" or "broken";
                    Equal(failed ? CommandStatus.Failed : CommandStatus.Completed, step!.Status);
                    Equal(source == "empty" ? 0 : actor, (int)state.World.Entities.Cities.Storage[1].Owner.Value);
                    Equal((short)4, state.World.Globals.Turn); // The accepted end/global-turn prefix survives failure.
                    if (failed) Equal(gold, state.World.Civilizations[actor].Gold);
                }
                Execute(game, runtime);
                WithRestoredNativeOwnerState(saved, (restored, target) => { Execute(restored.Game, target); SameNativeReplayWorld(runtime, target); });
                WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
            }, document =>
            {
                if (source == "missing") document.Remove("barbarianRansom");
                else document["barbarianRansom"] = source == "absent" ? null
                    : source == "empty" ? new JsonArray() : new JsonArray("unresolved");
            });
    }

    private static void NativeRansomOwnerPrivacy() => WithNativeRansomOwner((game, runtime) =>
    {
        var foreign = SessionClient(runtime, 2);
        var step = ReachNativeRansom(game);
        Equal(null, foreign.Result(step.Correlation.Command));
        Equal(false, foreign.Reply(step.Interaction!.Id, 1).Accepted);
        Equal(false, foreign.Updates().Any(update => update.Interaction is not null));
        var accepted = ReplyOwnedOutcome(game, step, 1);
        while (accepted.Interaction is { } next)
            accepted = ReplyOwnedOutcome(game, accepted, next.Spec.DefaultChoice ?? next.Spec.Choices[0]);
        Equal(CommandStatus.Completed, accepted.Status);
        Equal(false, game.Player.Reply(step.Interaction.Id, 1).Accepted);
    });
}
