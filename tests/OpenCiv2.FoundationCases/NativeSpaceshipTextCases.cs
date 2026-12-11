using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void AddNativeSpaceshipMessages(JsonObject document)
    {
        foreach (var (id, template) in new (string, string)[]
        {
            ("none", "No spaceships."),
            ("select", "View a spaceship"),
            ("close", "Close"),
            ("cancel", "Cancel"),
            ("close-report", "Close report"),
            ("launch-spaceship", "Launch spaceship"),
            ("heading", "{adjective} spaceship"),
            ("ruler", "{leader} · {plural}"),
            ("structural", "Structural: {number}"),
            ("structural-over-capacity", "Structural: {number}*"),
            ("propulsion", "Propulsion: {number}"),
            ("fuel-parts", "Fuel: {number}"),
            ("habitation", "Habitation: {number}"),
            ("life-support", "Life support: {number}"),
            ("solar-energy", "Solar energy: {number}"),
            ("population", "Population: {number}"),
            ("support", "Support: {number}%"),
            ("energy", "Energy: {number}%"),
            ("mass", "Mass: {number} tons"),
            ("fuel", "Fuel: {number}%"),
            ("fusion-fuel", "Fuel: {number}% (Fusion power)"),
            ("flight", "Flight time: {number} years"),
            ("success", "Success: {number}%"),
            ("arrived", "Arrived"),
            ("in-flight", "In flight · Arrival {date}"),
            ("confirm", "Launch spaceship?\nSuccess probability: {number}%"),
            ("keep-building", "Keep building"),
            ("launch", "Launch"),
            ("launching", "Launching the {adjective} spaceship"),
            ("continue", "Continue")
        })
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
            { ["id"] = "spaceship." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static void AuthorSpaceshipMessages(JsonObject document)
    {
        foreach (var message in document["messages"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("spaceship.", StringComparison.Ordinal)))
        {
            var body = new JsonArray(new JsonObject { ["text"] = (string?)message!["id"] + " café %STRING0 ^" });
            foreach (string parameter in message!["parameters"]!.AsObject().Select(p => p.Key))
            { body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" }); body.Add((JsonNode)new JsonObject { ["parameter"] = parameter }); }
            message["body"] = body;
        }
    }
    private static ResolvedPack SpaceshipTextPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorSpaceshipMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }

    private static void NativeSpaceshipTextCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var reader = new NativeSpaceshipText(SpaceshipTextPack(locale: locale));
            var values = new SpaceshipTextValues("Coastal %STRING1", "Ruler ^", "People", "15.6", 2000);
            foreach (var kind in Enum.GetValues<SpaceshipTextKind>())
            {
                string text = reader.Read(kind, values);
                Equal(true, text.StartsWith("spaceship.", StringComparison.Ordinal));
                Equal(true, text.Contains("café %STRING0 ^", StringComparison.Ordinal));
            }
            Equal("spaceship.in-flight café %STRING0 ^ | date=2000 Native after %STRING0", reader.Read(SpaceshipTextKind.InFlight, values));
            Equal("spaceship.in-flight café %STRING0 ^ | date=Native november %STRING0 1", reader.Read(SpaceshipTextKind.InFlight, values with { ArrivalYear = -13, Monthly = true }));
        }
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = SpaceshipTextPack(d => edit(d, d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "spaceship.confirm")!.AsObject()));
            ContentError("invalid-content", () => new NativeSpaceshipText(pack).Read(SpaceshipTextKind.Confirm, new(Number: "23")));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m)); Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text"); Reject((_, m) => m["parameters"]!["number"] = "integer");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "launch" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeSpaceshipText.MaximumCharacters + 1) }));
        Throws<InvalidDataException>(() => new NativeSpaceshipText(SpaceshipTextPack()).Read(SpaceshipTextKind.Confirm, new()));
        ContentError("invalid-content", () => new NativeSpaceshipText(SpaceshipTextPack()).Read(SpaceshipTextKind.Ruler, new(Leader: new string('x', 40000), Plural: new string('y', 40000))));
    }

    // V07 §7: raw counts, retained report, live confirmation scratch, and accepted launch tail.
    private static void NativeSpaceshipTextReport()
    {
        var reader = new NativeSpaceshipText(SpaceshipTextPack());
        var f = new ShipFixture(); f.Parts(39, 8, 8, 4, 4, 4); var effects = new List<string>();
        var context = ShipContext(f, effects) with { SpaceshipText = reader.Read };
        using var operation = new SpaceshipStatusOperation(1, true, _ => f.Construction, new(77));
        var step = operation.Resume(context, new()); var prompt = step.Interaction!;
        Equal(new ParticipantId(77), prompt.Recipient!.Value); Sequence(new[] { 0, 1 }, prompt.Choices);
        foreach (string expected in new[] { "population café %STRING0 ^ | number=40000", "mass café %STRING0 ^ | number=29500", "flight café %STRING0 ^ | number=15.6", "success café %STRING0 ^ | number=100" })
            Equal(true, prompt.Prompt.Contains("spaceship." + expected, StringComparison.Ordinal));
        Equal("spaceship.launch-spaceship café %STRING0 ^", prompt.Options![1].Label);
        f.World.Spaceship.Success = 23;
        Equal(step, operation.Resume(context, new()));
        var confirm = operation.Resume(context, new(OperationInputKind.Choice, 1));
        Equal("spaceship.confirm café %STRING0 ^ | number=23", confirm.Interaction!.Prompt);
        f.World.Globals.HumanPlayers = CivilizationSet.Only(2); f.Parts(0, 0, 0, 0, 0, 0);
        var launch = operation.Resume(context, new(OperationInputKind.Choice, -7));
        Equal(new CivilizationSlot(1), launch.Interaction!.SpaceshipLaunch!.Value);
        Equal("spaceship.continue café %STRING0 ^", launch.Interaction.Options![0].Label);
        Equal(false, f.World.Civilizations[1].SpaceshipFlags.Launched);
        Equal(launch, operation.Resume(context, new()));
        var done = operation.Resume(context, new(OperationInputKind.Choice, 0));
        Equal(CommandStatus.Completed, done.Status); Equal(true, f.World.Civilizations[1].SpaceshipFlags.Launched);
        Equal(done, operation.Resume(context, new(OperationInputKind.Choice, 0)));
        Equal(1, f.Launches.Count); Sequence(new[] { "spaceship.launched" }, effects);

        foreach (bool arrived in new[] { false, true })
        {
            f = new(); f.Parts(15, 8, 8, 4, 4, 4);
            f.World.Civilizations[1].SpaceshipFlags.Launched = true; f.World.Civilizations[1].SpaceshipFlags.FusionAtLaunch = true;
            f.World.Globals.Status.Scenario = true; f.World.Scenario.YearIncrement = -1;
            f.World.Civilizations[1].SpaceshipArrivalYear = -13; f.World.Globals.Year = (short)(arrived ? -12 : -13);
            context = ShipContext(f) with { SpaceshipText = reader.Read };
            using var flight = new SpaceshipStatusOperation(1, true, _ => f.Construction);
            var report = flight.Resume(context, new()).Interaction!;
            Sequence(new[] { 0 }, report.Choices);
            Equal(true, report.Prompt.Contains("spaceship.structural-over-capacity café %STRING0 ^ | number=15", StringComparison.Ordinal));
            Equal(true, report.Prompt.Contains("spaceship.fusion-fuel café", StringComparison.Ordinal));
            Equal(true, report.Prompt.EndsWith(arrived ? "spaceship.arrived café %STRING0 ^" : "spaceship.in-flight café %STRING0 ^ | date=Native november %STRING0 1", StringComparison.Ordinal));
        }
    }
    private static void NativeSpaceshipTextSession()
    {
        var reader = new NativeSpaceshipText(SpaceshipTextPack());
        foreach (bool accept in new[] { false, true })
        {
            using var f = new PlaySessionFixture([], spaceshipText: reader.Read); BeginOrders(f);
            f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { SpaceshipMassThrustParadigm = 75 };
            short[] parts = [39, 8, 8, 4, 4, 4];
            for (int i = 0; i < 6; ++i) f.World.Civilizations[1].SpaceshipParts[i] = parts[i];
            f.World.Civilizations[1].SpaceshipFlags.Exists = true; f.World.Civilizations[2].SpaceshipFlags.Exists = true;
            f.World.Globals.CivsAlive = CivilizationSet.Only(1);
            var step = f.Run(SinglePlayerSession.Spaceship);
            Sequence(new[] { 1, 2, -1 }, step.Interaction!.Spec.Choices);
            Equal("spaceship.select café %STRING0 ^", step.Interaction.Spec.Prompt);
            step = ReplyOrder(f, step, 1); var report = step.Interaction!;
            Equal(false, f.Other.Reply(report.Id, 1).Accepted);
            step = ReplyOrder(f, step, 1); Equal(false, f.Player.Reply(report.Id, 1).Accepted);
            step = ReplyOrder(f, step, accept ? 1 : 0);
            if (accept)
            {
                Equal(false, f.World.Civilizations[1].SpaceshipFlags.Launched);
                step = ReplyOrder(f, step, 0);
            }
            Equal(CommandStatus.Completed, step.Status);
            Equal(accept, f.World.Civilizations[1].SpaceshipFlags.Launched);
            Equal(accept ? 1 : 0, step.Committed.Count(e => e.Name == "spaceship.launched")); f.Done();
        }
        var empty = new ShipFixture(); var context = ShipContext(empty) with { SpaceshipText = reader.Read };
        using var selector = new SpaceshipSelectionOperation(_ => empty.Construction, (_, _) => null);
        var none = selector.Resume(context, new()).Interaction!;
        Equal("spaceship.none café %STRING0 ^", none.Prompt); Sequence(new[] { 0 }, none.Choices);
    }
    private static void NativeSpaceshipTextFailures()
    {
        // Nonlaunchable reports do not depend on unoffered launch labels.
        var reader = new NativeSpaceshipText(SpaceshipTextPack(d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "spaceship.launch-spaceship"))));
        var f = new ShipFixture(); f.Parts(39, 8, 8, 4, 4, 4);
        var context = ShipContext(f) with { SpaceshipText = reader.Read };
        using var readonlyReport = new SpaceshipStatusOperation(1, false, _ => f.Construction);
        Sequence(new[] { 0 }, readonlyReport.Resume(context, new()).Interaction!.Choices);
        using var unavailable = new SpaceshipStatusOperation(1, true, _ => f.Construction);
        ContentError("invalid-content", () => unavailable.Resume(context, new()));
        Equal((short)1915, f.World.Civilizations[1].SpaceshipArrivalYear); Equal(false, f.World.Civilizations[1].SpaceshipFlags.Launched);
        Throws<InvalidOperationException>(() => unavailable.Resume(context, new()));
        foreach (string id in new[] { "spaceship.confirm", "spaceship.launching" })
        {
            f = new(); f.Parts(39, 8, 8, 4, 4, 4);
            reader = new(SpaceshipTextPack(d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == id))));
            context = ShipContext(f) with { SpaceshipText = reader.Read };
            using var op = new SpaceshipStatusOperation(1, true, _ => f.Construction);
            op.Resume(context, new());
            if (id.EndsWith("launching", StringComparison.Ordinal)) op.Resume(context, new(OperationInputKind.Choice, 1));
            ContentError("invalid-content", () => op.Resume(context, new(OperationInputKind.Choice, 1)));
            Equal(false, f.World.Civilizations[1].SpaceshipFlags.Launched); Equal(0, f.Launches.Count);
            Throws<InvalidOperationException>(() => op.Resume(context, new(OperationInputKind.Choice, 0)));
        }
        reader = new(SpaceshipTextPack(d =>
        {
            foreach (string id in new[] { "spaceship.heading", "spaceship.ruler" })
                d["messages"]!.AsArray().Single(m => (string?)m!["id"] == id)!["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', 40000) });
        }));
        f = new(); f.Parts(39, 8, 8, 4, 4, 4); context = ShipContext(f) with { SpaceshipText = reader.Read };
        using var oversized = new SpaceshipStatusOperation(1, true, _ => f.Construction);
        Throws<InvalidDataException>(() => oversized.Resume(context, new()));
        Equal((short)1915, f.World.Civilizations[1].SpaceshipArrivalYear); Equal(false, f.World.Civilizations[1].SpaceshipFlags.Launched);
    }
    public static void WithNativeSpaceshipTextOwner(Action<SinglePlayerGame, SessionRuntime> run)
        => WithNativeThroneOwner((game, runtime) => { PrepareLaunchOwner(runtime); run(game, runtime); }, AuthorSpaceshipMessages);

    private static void NativeSpaceshipTextOwner() => WithNativeSpaceshipTextOwner((game, runtime) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        var before = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        CommandUpdate Launch(SinglePlayerGame owner)
        {
            var command = OpenLaunchMovie(owner); var prompt = owner.Player.Result(command)!;
            Equal(true, prompt.Interaction!.Spec.Prompt.StartsWith("spaceship.launching café", StringComparison.Ordinal));
            Equal(false, owner.CanCaptureNativeScenarioOwner);
            var done = ReplyOwnedOutcome(owner, prompt, 0);
            Equal(CommandStatus.Completed, done.Status); Equal(1, done.Committed.Count(e => e.Name == "spaceship.launched"));
            return done;
        }
        var completed = Launch(game);
        // The retained launch media notice is not a supported pending/history wire shape.
        // Actual desktop delivery consumes these updates before offering settled Save.
        Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
        _ = game.Player.Updates();
        WithRestoredNativeOwnerState(before, (restored, target) => { Equal(completed.Result, Launch(restored.Game).Result); SameNativeReplayWorld(runtime, target); });
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (_, target) => SameNativeReplayWorld(runtime, target));
        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
    });
}
