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
    private static JsonObject NativeThroneDocument()
    {
        var document = ProductionAdviceDocument();
        AddNativeCityNoticeMessages(document);
        AddNativeTurnNoticeMessages(document);
        document["labels"] = NativeCalendarLabels();
        AddNativeGovernmentMessages(document);
        AddNativeRateMessages(document);
        AddNativeResearchMessages(document); AddNativeResearchInformationMessages(document); AddNativeForeignMessages(document);
        AddNativeAudienceMessages(document);
        AddNativeDiplomacyMessages(document);
        AddNativeMovementMessages(document);
        AddNativeUnitActionMessages(document);
        AddNativeProductionMessages(document); AddNativeSpaceshipMessages(document);
        document["messages"]!.AsArray().Add(JsonNode.Parse("""
            {"id":"throne.introduction","parameters":{},"title":[{"text":"A room for your achievements"}],
             "body":[{"text":"Native honors, literally %STRING0 ^."}],"choices":[]}
            """));
        document["messages"]!.AsArray().Add(JsonNode.Parse("""
            {"id":"throne.selection","parameters":{},"body":[{"text":"Choose a feature, or leave the room unchanged."}],
             "choices":[],"inputs":[],"defaults":{"choice":null}}
            """));
        return document;
    }
    private static ResolvedPack NativeThronePack(JsonObject document, string locale = "en")
    {
        var pack = new PackInput();
        if (locale != "en")
            foreach (string kind in ContentPacks.LocalizedComponents) pack.Document(kind, locale, kind + "." + locale + ".json", "locale fixture");
        document["locale"] = locale;
        pack.Manifest["files"]!["text"]![locale] = pack.Source("text." + locale + ".json", document.ToJsonString());
        var archive = ContentArchive.Capture(pack.Mount(), requestedLocale: locale); pack.Files.Clear();
        return archive.Load();
    }
    private static void NativeThroneTextSelection()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var document = NativeThroneDocument();
            Equal(new ThroneUpgradeText("A room for your achievements\nNative honors, literally %STRING0 ^.",
                "Choose a feature, or leave the room unchanged."), NativeThroneContent.Load(NativeThronePack(document, locale)));
            document["messages"]!.AsArray().Last()!["body"] = new JsonArray();
            Equal("", NativeThroneContent.Load(NativeThronePack(document, locale)).Selection);
        }
    }
    private static void NativeThroneTextAdmission()
    {
        void Reject(Action<JsonObject, JsonObject> change)
        {
            var document = NativeThroneDocument(); var selection = document["messages"]!.AsArray().Last()!.AsObject();
            change(document, selection);
            ContentError("invalid-content", () => NativeThroneContent.Load(NativeThronePack(document)));
        }
        Reject((d, _) => d["messages"]!.AsArray().RemoveAt(d["messages"]!.AsArray().Count - 1));
        Reject((d, s) => d["messages"]!.AsArray().Add(s.DeepClone()));
        Reject((_, s) => s["parameters"]!["name"] = "text");
        Reject((_, s) => s["body"] = new JsonArray(new JsonObject { ["parameter"] = "name" }));
        Reject((_, s) => s["choices"] = new JsonArray(new JsonObject { ["id"] = "upgrade" }));
        Reject((_, s) => s["inputs"] = new JsonArray(new JsonObject { ["id"] = "choice" }));
        Reject((_, s) => s["defaults"]!["choice"] = "upgrade");
        Reject((_, s) => s["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeThroneContent.MaximumCharacters + 1) }));
        // Unused messages cannot execute, but their IDs remain globally unique.
        var opaque = NativeThroneDocument(); opaque["messages"]!.AsArray().Add((JsonNode)new JsonObject { ["id"] = "unrelated" });
        _ = NativeThroneContent.Load(NativeThronePack(opaque));
    }

    public static void WithNativeThroneReadyOwner(Action<SinglePlayerGame, SessionRuntime> action) =>
        WithNativeThroneOwner(action, null);
    private static void WithNativeThroneOwner(Action<SinglePlayerGame, SessionRuntime> action, Action<JsonObject>? edit, Action<PackInput>? resources = null)
    {
        using var f = new LoadedOwnerFixture();
        var selection = NativeOwnerSelection(f, [], configure: pack =>
        {
            var document = NativeThroneDocument(); edit?.Invoke(document);
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("throne.en.json", document.ToJsonString());
            resources?.Invoke(pack);
        });
        using var game = StartNativeOwner(f, selection);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        PrepareThroneOwner(game, f.Candidate!);
        // P09 disables throne upgrades while scenario mode is active. A native
        // package remains selected when the game's scenario flag is disabled.
        f.Candidate!.World.Globals.Status.Scenario = false;
        action(game, f.Candidate!);
    }
    private static void CompleteNativeThrone(SinglePlayerGame game, CommandId command)
    {
        for (int i = 0; i < 2000 && !game.Player.Result(command)!.Status.Terminal(); ++i)
        {
            game.AdvanceOne();
            if (game.Player.Result(command)!.Interaction is { } next)
                Equal(true, game.Player.Reply(next.Id, next.Spec.Choices[0]).Accepted);
        }
        Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
    }
    private static void NativeThroneOwnerText()
    {
        foreach (bool accepted in new[] { false, true })
            foreach (int choice in new[] { -1, 0 })
                WithNativeThroneReadyOwner((game, runtime) =>
                {
                    using var recording = BeginFixtureNativeReplay(game);
                    int actor = game.Player.Identity.Observer.Value;
                    byte piece = runtime.World.Civilizations[actor].ThroneRoom[0];
                    var command = OpenThroneUpgrade(game); var prompt = game.Player.Result(command)!.Interaction!;
                    Equal(true, prompt.Spec.Prompt.Contains("Native honors, literally %STRING0 ^.", StringComparison.Ordinal));
                    Equal(game.Player.Identity.Participant, prompt.Recipient);
                    Equal((short)1, runtime.World.Civilizations[actor].ThroneRoomUpgrades);
                    Equal(piece, runtime.World.Civilizations[actor].ThroneRoom[0]);
                    if (accepted) Equal(true, game.Player.Reply(prompt.Id, choice).Accepted);
                    var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                    WithRestoredNativeOwnerState(saved, (restored, target) =>
                    {
                        SameNativeReplayWorld(runtime, target);
                        Equal(game.Player.Result(command), restored.Game.Player.Result(command));
                        if (!accepted)
                        {
                            Equal(prompt, restored.Game.Player.Result(command)!.Interaction);
                            Equal(true, game.Player.Reply(prompt.Id, choice).Accepted);
                            Equal(true, restored.Game.Player.Reply(prompt.Id, choice).Accepted);
                        }
                        CompleteNativeThrone(game, command); CompleteNativeThrone(restored.Game, command);
                        SameNativeReplayWorld(runtime, target);
                    });
                    Equal((short)1, runtime.World.Civilizations[actor].ThroneRoomUpgrades);
                    Equal((byte)(piece + (choice < 0 ? 0 : 1)), runtime.World.Civilizations[actor].ThroneRoom[0]);
                    WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
                });
    }
    private static void NativeThroneOwnerFailure() => WithNativeThroneOwner((game, runtime) =>
    {
        int actor = game.Player.Identity.Observer.Value;
        byte piece = runtime.World.Civilizations[actor].ThroneRoom[0];
        var result = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.EndTurn, new([])));
        if (result.Status == CommandStatus.Completed)
            result = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Advance, new([])));
        Equal(CommandStatus.Failed, result.Status);
        Equal((short)1, runtime.World.Civilizations[actor].ThroneRoomUpgrades);
        Equal(piece, runtime.World.Civilizations[actor].ThroneRoom[0]);
    }, document => document["messages"]!.AsArray().RemoveAt(document["messages"]!.AsArray().Count - 1));
}
