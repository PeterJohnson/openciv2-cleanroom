using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // F04 human-turn hints, V03 research notices, U02 movement and V05 conversation.
    // Authored content regression, not an original-game text observation.
    private static readonly (TutorialTextKind Kind, string Id)[] TutorialMessages =
    [
        (TutorialTextKind.FirstMove, "first-move"), (TutorialTextKind.FirstHelp, "first-help"),
        (TutorialTextKind.SecondHelp, "second-help"), (TutorialTextKind.OneCity, "one-city"),
        (TutorialTextKind.Expansion, "expansion"), (TutorialTextKind.FirstResearch, "first-research"),
        (TutorialTextKind.Republic, "republic"), (TutorialTextKind.Railroad, "railroad"),
        (TutorialTextKind.Refrigeration, "refrigeration"), (TutorialTextKind.Trade, "trade"),
        (TutorialTextKind.Seafaring, "seafaring"), (TutorialTextKind.Writing, "writing"),
        (TutorialTextKind.ZoneOfControl, "zone-of-control"), (TutorialTextKind.Schism, "schism")
    ];
    private static JsonObject NativeTutorialDocument()
    {
        var document = NativeThroneDocument();
        foreach (var (_, id) in TutorialMessages)
            document["messages"]!.AsArray().Add((JsonNode)new JsonObject
            {
                ["id"] = "tutorial." + id,
                ["parameters"] = new JsonObject(),
                ["title"] = new JsonArray(new JsonObject { ["text"] = "Guide: " + id }),
                ["body"] = new JsonArray(new JsonObject { ["text"] = "Authored café %STRING0 ^" }),
                ["choices"] = new JsonArray()
            });
        return document;
    }
    private static void NativeTutorialSelection()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var pack = NativeThronePack(NativeTutorialDocument(), locale);
            foreach (var (kind, id) in TutorialMessages)
                Equal("Guide: " + id + "\nAuthored café %STRING0 ^", NativeTutorialText.Read(pack, kind));
        }
        var document = NativeTutorialDocument();
        var writing = document["messages"]!.AsArray().Single(n => (string?)n!["id"] == "tutorial.writing")!;
        writing["parameters"] = new JsonObject { ["advance"] = "text", ["details"] = "text" };
        writing["body"] = new JsonArray(new JsonObject { ["parameter"] = "advance" },
            new JsonObject { ["text"] = "\n" }, new JsonObject { ["parameter"] = "details" });
        var selected = NativeThronePack(document);
        Equal("Guide: writing\nRecords %NUMBER0\nEnvoy ^", NativeTutorialText.Read(selected,
            TutorialTextKind.Writing, new("Records %NUMBER0", "Envoy ^")));
        Throws<InvalidDataException>(() => NativeTutorialText.Read(selected, TutorialTextKind.Writing));
    }
    private static void NativeTutorialAdmission()
    {
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var document = NativeTutorialDocument();
            var message = document["messages"]!.AsArray().Last()!.AsObject();
            edit(document, message);
            ContentError("invalid-content", () => NativeTutorialText.Read(NativeThronePack(document), TutorialTextKind.Schism));
        }
        Reject((d, _) => d["messages"]!.AsArray().RemoveAt(d["messages"]!.AsArray().Count - 1));
        Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["advance"] = "text");
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["parameter"] = "invented" }));
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => { m["title"] = new JsonArray(); m["body"] = new JsonArray(); });
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeTutorialText.MaximumCharacters) }));
    }
    private static void NativeTutorialRetainedPrompt()
    {
        var f = new TurnNoticeFixture();
        f.World.Globals.GameOptions.Council = false;
        f.World.Globals.Turn = 35; f.World.Civilizations[1].CityCount = 1;
        f.World.Civilizations[1].TotalCitySize = 3; f.City(0, 3);
        var pack = NativeThronePack(NativeTutorialDocument());
        var context = CouncilContext(f.Data) with
        { TutorialText = (kind, values) => NativeTutorialText.Read(pack, kind, values) };
        var service = new HumanTurnNotices(f.World, f.Random, _ => { });
        using var original = new HumanTurnNoticesOperation(service.Begin(1, "native-tutorial"), _ => new(1));
        var prompt = original.Resume(context, new());
        Equal("Guide: one-city\nAuthored café %STRING0 ^", prompt.Interaction!.Prompt);
        Equal(new ParticipantId(1), prompt.Interaction.Recipient);
        Equal((short)0, f.World.Civilizations[1].LastCityTurn);
        var saved = NativeScenarioOwnerStateCodec.DecodeTurnNotices(NativeScenarioOwnerStateCodec.EncodeTurnNotices(original.Capture()));
        Equal(new EncyclopediaSubject(EncyclopediaSubjectKind.Unit, 0), EncyclopediaSubject.FromTarget(saved.Prompt.Target));
        Equal(new RuleIllustration(RuleIllustrationKind.Unit, 0), saved.Prompt.Options.Single().Illustration);
        var legacy = saved with { Prompt = saved.Prompt with { Target = null, Options = new([new(0, "Continue")]) } };
        Equal(legacy, NativeScenarioOwnerStateCodec.DecodeTurnNotices(NativeScenarioOwnerStateCodec.EncodeTurnNotices(legacy)));
        Throws<InvalidDataException>(() => HumanTurnNoticesOperation.ValidateState(saved with
        { Prompt = saved.Prompt with { Target = new EncyclopediaSubject(EncyclopediaSubjectKind.Unit, 3).Target() } }));
        using var restored = HumanTurnNoticesOperation.Restore(service, _ => new(1), null,
            _ => throw new InvalidOperationException("No council child"), saved);
        // Prepared text is retained; restoring/repainting must not perform a new lookup.
        var unavailable = context with { TutorialText = (_, _) => throw new IOException("Catalog unavailable") };
        var random = f.Random.Capture();
        Equal(prompt, restored.Resume(unavailable, new(OperationInputKind.Proceed)));
        Equal(random, f.Random.Capture());
        Equal(CommandStatus.Completed, restored.Resume(unavailable, new(OperationInputKind.Choice, 0)).Status);
        Equal((short)10, f.World.Civilizations[1].LastCityTurn);
        Equal(CommandStatus.Completed, restored.Resume(unavailable, new(OperationInputKind.Choice, 0)).Status);
        Equal((short)10, f.World.Civilizations[1].LastCityTurn);
    }
    private static void NativeTutorialPrivateCallers()
    {
        using var runtime = new SessionRuntime(new(), new(305));
        var pack = NativeThronePack(NativeTutorialDocument());
        runtime.RegisterCommand(CommandDefinitionFor(_ => new TestContinuation((borrowed, _) =>
        {
            var context = borrowed with { TutorialText = (kind, values) => NativeTutorialText.Read(pack, kind, values) };
            var research = new SinglePlayerResearchPresentation(() => context, () => 1);
            research.FirstCivilization(2);
            foreach (var tutorial in Enum.GetValues<ResearchTutorial>()) research.Tutorial(2, tutorial);
            new SinglePlayerMovementPresentation(() => context, () => 1).ZoneTutorial(2);
            new SinglePlayerDiplomacyPresentation(() => context, () => 1).Notice(
                new ConversationNotice(ConversationNoticeKind.SchismTutorial, 2, new(1, "Partners", "Partner")));
            return CommandDone(1);
        })));
        runtime.BeginClientSession(new());
        var actor = SessionClient(runtime); var recipient = SessionClient(runtime, 2);
        var command = actor.Submit(CommandRequestFor()).Correlation.Command; runtime.AdvanceOne();
        Equal(CommandStatus.Completed, RequiredResult(actor, command).Status);
        Equal(0, actor.ObserveNotices()!.Items.Count);
        var notices = recipient.ObserveNotices()!.Items;
        Equal(9, notices.Count);
        Equal("Guide: first-research\nAuthored café %STRING0 ^", notices[0].Text);
        Equal("Guide: zone-of-control\nAuthored café %STRING0 ^", notices[7].Text);
        Equal("Guide: schism\nAuthored café %STRING0 ^", notices[8].Text);
        Equal(0UL, runtime.GameplayRandom.Draws);
    }

    public static void WithNativeTutorialOwner(Action<SinglePlayerGame, SessionRuntime, CommandId> run)
    {
        using var f = new LoadedOwnerFixture();
        var selection = NativeOwnerSelection(f, [], configure: pack =>
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("tutorial.en.json", NativeTutorialDocument().ToJsonString()));
        using var game = StartNativeOwner(f, selection);
        Equal(CommandStatus.Completed, OwnedCommand(game, LocalGameplaySession.Advance).Status);
        var runtime = f.Candidate!;
        runtime.World.Globals.Turn = 19;
        runtime.World.Globals.NextHistoryTurn = short.MaxValue;
        runtime.World.Globals.GameOptions.Council = false;
        runtime.World.Globals.GameOptions.Tutorial = true;
        var command = game.Player.Submit(new(LocalGameplaySession.EndTurn, new([]))).Correlation.Command;
        for (int step = 0; step < 2000; ++step)
        {
            var update = game.Player.Result(command)!;
            if (update.Interaction is { } prompt)
            {
                if (prompt.Spec.Prompt.StartsWith("Guide: first-help", StringComparison.Ordinal))
                { run(game, runtime, command); return; }
                Equal(true, game.Player.Reply(prompt.Id, prompt.Spec.Choices[0]).Accepted);
            }
            else if (update.Status.Terminal())
            {
                Equal(CommandStatus.Completed, update.Status);
                command = game.Player.Submit(new(LocalGameplaySession.Advance, new([]))).Correlation.Command;
            }
            game.AdvanceOne();
        }
        throw new InvalidOperationException("Native tutorial did not arrive");
    }
    private static void NativeTutorialOwnerRestore()
    {
        foreach (bool accepted in new[] { false, true })
            WithNativeTutorialOwner((game, runtime, command) =>
            {
                var prompt = game.Player.Result(command)!.Interaction!;
                Equal("Guide: first-help\nAuthored café %STRING0 ^", prompt.Spec.Prompt);
                Equal(game.Player.Identity.Participant, prompt.Recipient);
                if (accepted) Equal(true, game.Player.Reply(prompt.Id, 0).Accepted);
                var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                WithRestoredNativeOwnerState(saved, (restored, target) =>
                {
                    SameGovernmentOwners(game, runtime, restored.Game, target, command);
                    if (!accepted)
                    {
                        Equal(prompt, restored.Game.Player.Result(command)!.Interaction);
                        Equal(true, game.Player.Reply(prompt.Id, 0).Accepted);
                        Equal(true, restored.Game.Player.Reply(prompt.Id, 0).Accepted);
                    }
                    for (int step = 0; step < 2000 && !game.Player.Result(command)!.Status.Terminal(); ++step)
                    {
                        Equal(game.AdvanceOne(), restored.Game.AdvanceOne());
                        if (game.Player.Result(command)!.Interaction is { } next)
                        {
                            Equal(true, game.Player.Reply(next.Id, next.Spec.Choices[0]).Accepted);
                            Equal(true, restored.Game.Player.Reply(next.Id, next.Spec.Choices[0]).Accepted);
                        }
                    }
                    Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                    SameGovernmentOwners(game, runtime, restored.Game, target, command);
                });
            });
    }

}
