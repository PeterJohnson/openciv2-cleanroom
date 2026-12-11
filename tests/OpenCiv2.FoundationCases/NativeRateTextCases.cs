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
    // V02 §§8–10: authored presentation consumes the retained report, never recalculates it.
    private static void AddNativeRateMessages(JsonObject document)
    {
        string[] parameters = ["government", "tax", "science", "luxury", "income", "upkeep", "research", "discoveryTurns", "maximum", "hold"];
        foreach (string id in new[] { "overview", "adjustment", "hold", "percentage" })
        {
            var names = id == "percentage" ? new[] { "percentage" } : id == "adjustment" ? [.. parameters, "rate"] : parameters;
            var declarations = new JsonObject(); foreach (string name in names) declarations[name] = "text";
            var body = new JsonArray();
            void Text(string value) => body.Add((JsonNode)new JsonObject { ["text"] = value });
            void Value(string name) => body.Add((JsonNode)new JsonObject { ["parameter"] = name });
            if (id == "percentage") { Value("percentage"); Text("%"); }
            else
            {
                Text("Tax "); Value("tax"); Text("% · Science "); Value("science"); Text("% · Luxury "); Value("luxury");
                Text("%\nIncome "); Value("income"); Text(", upkeep "); Value("upkeep"); Text(", science "); Value("research");
                Text(". Discovery in "); Value("discoveryTurns"); Text(" turns.\nMaximum "); Value("maximum"); Text("% · Hold: "); Value("hold"); Text(".");
                if (id == "hold") Text("\nChoose a rate to hold while adjusting another rate.");
                if (id == "adjustment") { Text("\nChoose "); Value("rate"); Text("; the other rates will balance to 100%."); }
            }
            document["messages"]!.AsArray().Add((JsonNode)new JsonObject
            { ["id"] = "rates." + id, ["parameters"] = declarations, ["body"] = body, ["choices"] = new JsonArray() });
        }
        foreach (var (id, label) in new[] { ("tax", "Tax"), ("science", "Science"), ("luxury", "Luxury"), ("none", "None"),
            ("apply", "Apply rates"), ("adjust-tax", "Adjust tax"), ("adjust-science", "Adjust science"), ("adjust-luxury", "Adjust luxury"),
            ("choose-hold", "Choose a hold"), ("no-hold", "No hold"), ("hold-tax", "Hold tax"), ("hold-science", "Hold science"), ("hold-luxury", "Hold luxury") })
            document["labels"]!.AsArray().Add((JsonNode)new JsonObject { ["id"] = "rates." + id, ["text"] = label });
    }
    private static void AuthorRateMessages(JsonObject document)
    {
        AuthorGovernmentMessages(document);
        foreach (var message in document["messages"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("rates.", StringComparison.Ordinal)))
        {
            var body = new JsonArray(new JsonObject { ["text"] = (string?)message!["id"] + " café %STRING0 ^" });
            foreach (string parameter in message!["parameters"]!.AsObject().Select(p => p.Key))
            { body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" }); body.Add((JsonNode)new JsonObject { ["parameter"] = parameter }); }
            message["body"] = body;
        }
        foreach (var label in document["labels"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("rates.", StringComparison.Ordinal)))
            label!["text"] = "Native " + (string?)label["id"];
    }
    private static ResolvedPack RateTextPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorRateMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }
    private static void NativeRateTextCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
            foreach (RateTextKind kind in Enum.GetValues<RateTextKind>())
            {
                var text = NativeRateText.Read(RateTextPack(locale: locale), kind, new("Rule %STRING1", 3, 5, 2, -12, 4, 7, 11, 8, 2));
                Equal(true, text.Prompt.Contains("government=Rule %STRING1 | tax=30 | science=50 | luxury=20 | income=-12 | upkeep=4 | research=7 | discoveryTurns=11 | maximum=80 | hold=Native rates.science", StringComparison.Ordinal));
                if (kind is RateTextKind.Overview or RateTextKind.Hold)
                { Equal(kind == RateTextKind.Overview ? "Native rates.apply" : "Native rates.no-hold", text.Labels[0]); }
                else
                {
                    Equal(9, text.Labels.Count); Equal("rates.percentage café %STRING0 ^ | percentage=80", text.Labels[8]);
                    Equal(true, text.Prompt.EndsWith("rate=Native rates." + kind.ToString().ToLowerInvariant(), StringComparison.Ordinal));
                }
            }
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = RateTextPack(d => edit(d, d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "rates.overview")!.AsObject()));
            ContentError("invalid-content", () => NativeRateText.Read(pack, RateTextKind.Overview, new("Gov", 3, 5, 2, 0, 0, 1, 10, 8, 0)));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m));
        Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeRateText.MaximumCharacters + 1) }));
        Reject((d, _) => d["labels"]!.AsArray().Single(l => (string?)l!["id"] == "rates.apply")!["text"] = " ");
        // Percentage content is required only when a numeric adjustment is reached.
        var pack = RateTextPack(d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "rates.percentage")));
        var values = new RateTextValues("Gov", 3, 5, 2, 0, 0, 1, 10, 8, 0);
        NativeRateText.Read(pack, RateTextKind.Overview, values);
        ContentError("invalid-content", () => NativeRateText.Read(pack, RateTextKind.Tax, values));
    }
    public static void WithNativeRateTextOwner(Action<SinglePlayerGame, SessionRuntime> run) =>
        WithGovernmentOwner(false, false, (game, runtime, _) => run(game, runtime), AuthorRateMessages);

    private static readonly int[] NativeRateNavigation = [5, 2, 2, 3, 3, 4, 4, 1, 1];
    private static void NativeRateTextRestore()
    {
        foreach (bool government in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                for (int boundary = 0; boundary < NativeRateNavigation.Length; ++boundary)
                    WithNativeRateTextOwner((game, runtime) =>
                    {
                        using var recording = BeginFixtureNativeReplay(game);
                        var command = government ? SubmitGovernment(game) : game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                        Equal(true, game.AdvanceOne());
                        if (government) ResearchReply(game, command, 5);
                        foreach (int reply in NativeRateNavigation.Take(boundary)) ResearchReply(game, command, reply);
                        var prompt = game.Player.Result(command)!.Interaction!;
                        Equal(true, prompt.Spec.Prompt.StartsWith("rates.", StringComparison.Ordinal));
                        if (accepted) Equal(true, game.Player.Reply(prompt.Id, NativeRateNavigation[boundary]).Accepted);
                        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                        {
                            SameGovernmentOwners(game, runtime, restored.Game, target, command);
                            if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.Game.AdvanceOne()); }
                            else
                            { Equal(false, restored.Game.AdvanceOne()); Equal(prompt, restored.Game.Player.Result(command)!.Interaction); SameNativeReplayWorld(runtime, target); }
                            foreach (int reply in NativeRateNavigation.Skip(boundary + (accepted ? 1 : 0)))
                            { ResearchReply(game, command, reply); ResearchReply(restored.Game, command, reply); }
                            SameGovernmentOwners(game, runtime, restored.Game, target, command);
                            Equal(CommandStatus.Completed, restored.Game.Player.Result(command)!.Status);
                            Equal(1, restored.Game.Player.Result(command)!.Committed.Count(e => e.Name == "civilization.rates"));
                        });
                        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
                    });
    }
    private static void NativeRateTextPrepared()
    {
        var fixture = WorkingFixture(); var effects = new List<string>(); var pack = RateTextPack();
        var context = OutcomeContext(fixture, effects) with { RateText = (kind, values) => NativeRateText.Read(pack, kind, values) };
        var choices = new RateDecisionPreferences();
        using var original = new CivilizationRateDecision(new BufferedPreferenceWriter(), choices, civilization: 1, recipient: new(7));
        var offered = original.Resume(context, new());
        using var restored = CivilizationRateDecision.Restore(new BufferedPreferenceWriter(), choices, original.Capture());
        var unavailable = context with { RateText = (_, _) => throw new IOException("Prepared rate text must not be read again") };
        Equal(offered, restored.Resume(unavailable, new()));
        Equal(CommandStatus.Completed, restored.Resume(unavailable, new(OperationInputKind.Choice, 1)).Status);
        // A separate privacy fixture deliberately adds another participant; that
        // participant graph is outside the single-frontend owner save profile.
        WithNativeRateTextOwner((game, runtime) =>
        {
            var command = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
            Equal(true, game.AdvanceOne());
            var prompt = game.Player.Result(command)!.Interaction!;
            var other = SessionClient(runtime, (byte)(game.Player.Identity.Observer.Value == 1 ? 2 : 1));
            Equal(null, other.Result(command)); Equal(false, other.Reply(prompt.Id, 1).Accepted);
        });
    }
    private static void NativeRateTextMissing() => WithGovernmentOwner(false, false, (game, runtime, _) =>
    {
        var command = SubmitGovernment(game); Equal(true, game.AdvanceOne()); ResearchReply(game, command, 2);
        Equal(CommandStatus.Failed, game.Player.Result(command)!.Status);
        int owner = game.Player.Identity.Observer.Value;
        Equal(Government.Monarchy, runtime.World.Civilizations[owner].Government);
        Equal(1, game.Player.Result(command)!.Committed.Count(e => e.Name == "civilization.government"));
        Equal(1, game.Player.Result(command)!.Committed.Count(e => e.Name == "civilization.rates.previewed"));
    }, d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "rates.overview")));
}
