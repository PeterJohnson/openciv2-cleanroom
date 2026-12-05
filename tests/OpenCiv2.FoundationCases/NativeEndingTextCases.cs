using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void AddNativeEndings(JsonObject document)
    {
        foreach (string kind in new[] { "defeat", "arrival", "competing-arrival", "conquest" })
        {
            string[] names = kind == "defeat" ? ["advance", "ruler"] : kind == "conquest" ? ["ruler"]
                : ["launchDate", "population", "civilization", "arrivalDate", "ruler"];
            var parameters = new JsonObject();
            var body = new JsonArray((JsonNode)new JsonObject { ["text"] = "Native " + kind + " — %STRING0 ^: " });
            foreach (string name in names)
            {
                parameters[name] = "text";
                body.Add((JsonNode)new JsonObject { ["parameter"] = name });
                body.Add((JsonNode)new JsonObject { ["text"] = " | " });
            }
            document["messages"]!.AsArray().Add((JsonNode)new JsonObject
            {
                ["id"] = "ending." + kind,
                ["parameters"] = parameters,
                ["title"] = new JsonArray((JsonNode)new JsonObject { ["text"] = "Épilogue 終" }),
                ["body"] = body,
                ["choices"] = new JsonArray()
            });
        }
    }
    private static JsonObject NativeEndingDocument()
    {
        var document = NativeThroneDocument(); AddNativeEndings(document); return document;
    }
    private static void NativeEndingSelection()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var document = NativeEndingDocument(); var pack = NativeThronePack(document, locale);
            var values = new EndingTextValues("君主 %STRING1", "知識", "120 avant", "20 après", "00,000", "Autres");
            Equal("Épilogue 終\nNative defeat — %STRING0 ^: 知識 | 君主 %STRING1 | ", NativeEndingText.Read(pack, EndingKind.Defeat, values));
            Equal("Épilogue 終\nNative conquest — %STRING0 ^: 君主 %STRING1 | ", NativeEndingText.Read(pack, EndingKind.Conquest, values));
            foreach (var kind in new[] { EndingKind.Arrival, EndingKind.CompetingArrival })
                Equal(true, NativeEndingText.Read(pack, kind, values).EndsWith("120 avant | 00,000 | Autres | 20 après | 君主 %STRING1 | ", StringComparison.Ordinal));
            var row = document["messages"]!.AsArray().Last()!; row["title"] = new JsonArray(); row["body"] = new JsonArray();
            Equal("", NativeEndingText.Read(NativeThronePack(document, locale), EndingKind.Conquest, values));
        }
    }
    private static void NativeEndingAdmission()
    {
        void Reject(Action<JsonObject, JsonObject> change)
        {
            var doc = NativeEndingDocument(); var row = doc["messages"]!.AsArray().Last()!.AsObject(); change(doc, row);
            ContentError("invalid-content", () => NativeEndingText.Read(NativeThronePack(doc), EndingKind.Conquest, new("Ruler")));
        }
        Reject((d, _) => d["messages"]!.AsArray().RemoveAt(d["messages"]!.AsArray().Count - 1));
        Reject((d, r) => d["messages"]!.AsArray().Add(r.DeepClone()));
        Reject((_, r) => r["parameters"]!["ruler"] = "integer");
        Reject((_, r) => r["parameters"]!["advance"] = "text");
        Reject((_, r) => r["body"] = new JsonArray(new JsonObject { ["parameter"] = "unknown" }));
        Reject((_, r) => r["choices"] = new JsonArray(new JsonObject { ["id"] = "continue" }));
        Reject((_, r) => r["inputs"] = new JsonArray(new JsonObject { ["id"] = "name" }));
        Reject((_, r) => r["defaults"] = new JsonObject { ["choice"] = "continue" });
        Reject((_, r) => r["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeEndingText.MaximumCharacters + 1) }));
        var document = NativeEndingDocument();
        // Only the reached ending is required. Unused payloads remain opaque.
        document["messages"]!.AsArray().First(r => r!["id"]!.GetValue<string>() == "ending.arrival")!.AsObject().Remove("body");
        _ = NativeEndingText.Read(NativeThronePack(document), EndingKind.Conquest, new("Ruler"));
        Throws<InvalidDataException>(() => NativeEndingText.Read(NativeThronePack(document), EndingKind.Defeat, new("Ruler")));
    }

    public static void WithNativeEndingReadyOwner(Action<SinglePlayerGame, SessionRuntime> run)
        => WithNativeThroneOwner((game, runtime) => { PrepareEndingOwner(runtime); run(game, runtime); }, AddNativeEndings);

    private static string CompleteNativeEnding(SinglePlayerGame game)
    {
        var submitted = game.Player.Submit(new(SinglePlayerSession.EndTurn, new([])));
        var command = submitted.Correlation.Command;
        string? narrative = null;
        for (int i = 0; i < 2000; ++i)
        {
            if (game.Player.Result(command)!.Status.Terminal())
            {
                if (narrative is not null) break;
                Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                command = game.Player.Submit(new(SinglePlayerSession.Advance, new([]))).Correlation.Command;
            }
            game.AdvanceOne();
            if (game.Player.Result(command)!.Interaction is not { } next) continue;
            if (next.Spec.Prompt.StartsWith("Another civilization", StringComparison.Ordinal))
            {
                narrative = next.Spec.Prompt;
                Equal(game.Player.Identity.Participant, next.Recipient);
                Equal(false, game.CanCaptureNativeScenarioOwner);
            }
            Equal(true, game.Player.Reply(next.Id, next.Spec.Prompt == "Keep playing?" ? 1 : next.Spec.Choices[0]).Accepted);
        }
        Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
        Equal(true, narrative is not null); return narrative!;
    }
    private static void NativeEndingOwnerReplay() => WithNativeEndingReadyOwner((game, runtime) =>
    {
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        using var recording = BeginFixtureNativeReplay(game);
        string prompt = CompleteNativeEnding(game);
        Equal(true, prompt.Contains("Native competing-arrival — %STRING0 ^: 1970 Native after %STRING0 | 40,000 |", StringComparison.Ordinal));
        Equal(true, prompt.Contains("Launched 1970 Native after %STRING0", StringComparison.Ordinal));
        Equal(EndReason.None, runtime.World.PendingEndReason);
        WithRestoredNativeOwnerState(saved, (restored, target) =>
        {
            Equal(prompt, CompleteNativeEnding(restored.Game)); SameNativeReplayWorld(runtime, target);
        });
        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
    });
}
