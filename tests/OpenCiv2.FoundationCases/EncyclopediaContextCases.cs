using System.Text.Json.Nodes;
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
    private static void EncyclopediaSinglePlayerContext()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        Equal(game.Player.Identity, game.PrepareEncyclopedia()!.Observer);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var runtime = f.Loaded!; int observer = game.Player.Identity.Observer.Value;
        runtime.World.Civilizations[observer].Advances = new AdvanceSet().With(0).With(99);
        runtime.World.Civilizations[observer == 1 ? 2 : 1].Advances = new AdvanceSet().With(17);
        var rules = runtime.Process.Rules;
        rules.Labels.Entries.Clear(); rules.Labels.Entries.AddRange(["Original label", null, ""]);
        byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
        var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
        var context = game.PrepareEncyclopedia()!;
        Equal(game.Player.Identity, context.Observer); Sequence(new[] { 0, 99 }, context.KnownAdvances);
        Equal(null, context.NativeCatalog); Equal(null, context.NativeScenarioId); Equal(false, context.ScenarioMode);
        Equal("Original label", context.Labels[0]); Equal(null, context.Labels[1]); Equal("", context.Labels[2]);
        Sequence(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
        Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
        string prior = context.Rules.Units[0].Identity.Name;
        rules.Definitions.Units[0] = rules.Definitions.Units[0] with { Identity = rules.Definitions.Units[0].Identity with { Name = "Changed name" } };
        rules.Labels.Entries[0] = "Changed label"; runtime.World.Civilizations[observer].Advances = new AdvanceSet().With(4);
        var refreshed = game.PrepareEncyclopedia()!;
        Equal("Changed name", refreshed.Rules.Units[0].Identity.Name); Equal("Changed label", refreshed.Labels[0]);
        Sequence(new[] { 4 }, refreshed.KnownAdvances);
        Equal(prior, context.Rules.Units[0].Identity.Name); Equal("Original label", context.Labels[0]); Sequence(new[] { 0, 99 }, context.KnownAdvances);
        game.Dispose(); Throws<ObjectDisposedException>(() => game.PrepareEncyclopedia());
    }

    public static void WithNativeEncyclopediaOwner(Action<SinglePlayerGame, SessionRuntime> action)
    {
        using var f = new LoadedOwnerFixture(); var input = new EncyclopediaInput(); var names = input.Definitions();
        var original = f.Source.Entry.Input.Definitions;
        f.Source.Entry.Input = f.Source.Entry.Input with
        {
            Definitions = original with
            {
                Advances = new(original.Advances.Select((r, i) => r with { Identity = names.Advances[i].Identity })),
                Improvements = new(original.Improvements.Select((r, i) => r with { Identity = names.Improvements[i].Identity })),
                Units = new(original.Units.Select((r, i) => r with { Identity = names.Units[i].Identity })),
                Terrain = new(original.Terrain.Select((r, i) => r with { Identity = names.Terrain[i].Identity })),
                Governments = new(original.Governments.Select((r, i) => r with { Identity = names.Governments[i].Identity }))
            }
        };
        input.Document["scenarioPolicies"] = JsonNode.Parse("""[{"scenario":"scenario.authored","descriptionsAvailable":false,"showStandardAdvanceFacts":false}]""");
        var selection = NativeOwnerSelection(f, [], configure: pack =>
        {
            pack.Manifest["files"]!["encyclopedia"]!["en"] = pack.Source("encyclopedia.en.json", input.Document.ToJsonString());
            var text = EncyclopediaTextDocument(names); AddNativeResearchMessages(text); AddNativeResearchInformationMessages(text); AddNativeForeignMessages(text);
            AddNativeAudienceMessages(text);
            AddNativeDiplomacyMessages(text);
            AddNativeMovementMessages(text);
            AddNativeUnitActionMessages(text);
            AddNativeProductionMessages(text); AddNativeSpaceshipMessages(text);
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("text.en.json", text.ToJsonString());
        });
        using var game = StartNativeOwner(f, selection); var runtime = f.Candidate!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        action(game, runtime);
    }

    private static void EncyclopediaNativeOwnerContext() => WithNativeEncyclopediaOwner((game, runtime) =>
    {
        int observer = game.Player.Identity.Observer.Value;
        runtime.World.Civilizations[observer].Advances = new AdvanceSet().With(3);
        var context = game.PrepareEncyclopedia()!;
        Equal("scenario.authored", context.NativeScenarioId); Equal(true, context.ScenarioMode);
        Equal(new EncyclopediaScenarioPolicy(false, false), context.NativeCatalog!.Policy(context.NativeScenarioId));
        Equal("Concept prose", context.NativeCatalog.Find("concept.0")!.Topic.Body);
        Sequence(new[] { 3 }, context.KnownAdvances);
        Equal("Concept prose", NativeEncyclopediaPages.Create(context).Prepare("concept.0").Description);
        // The selected native source is already archived; no original fixture files remain.
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        WithRestoredNativeOwnerState(saved, (restored, target) =>
        {
            var next = restored.Game.PrepareEncyclopedia()!;
            Equal("Concept prose", NativeEncyclopediaPages.Create(next).Prepare("concept.0").Description);
            Equal(context.Observer, next.Observer); Sequence(context.KnownAdvances, next.KnownAdvances);
            Equal(context.NativeCatalog.Source.Receipt.Sha256, next.NativeCatalog!.Source.Receipt.Sha256);
            Sequence(context.NativeCatalog.Topics, next.NativeCatalog.Topics);
            var unit = target.Process.Rules.Definitions.Units[0];
            target.Process.Rules.Definitions.Units[0] = unit with { Identity = unit.Identity with { Name = "Current custom unit" } };
            Equal("Current custom unit", restored.Game.PrepareEncyclopedia()!.NativeCatalog!.Find(EncyclopediaKind.Unit, 0)!.Name);
            Equal(context.NativeCatalog.Find(EncyclopediaKind.Unit, 0)!.Name, next.NativeCatalog.Find(EncyclopediaKind.Unit, 0)!.Name);
            target.Process.Rules.Definitions.Units[0] = unit with { Identity = new("unmapped.unit", "Unmapped") };
            byte[] before = NativeWorldCodec.Encode(target.World, target.Process); var random = target.GameplayRandom.Capture();
            Throws<ContentException>(() => restored.Game.PrepareEncyclopedia());
            Sequence(before, NativeWorldCodec.Encode(target.World, target.Process)); Equal(random, target.GameplayRandom.Capture());
            Equal("Concept prose", next.NativeCatalog.Find("concept.0")!.Topic.Body);
        });
    });

    private static void EncyclopediaHotseatContext()
    {
        using var f = new HotseatOwnerFixture(); var game = f.Start()!;
        Equal(null, game.PrepareEncyclopedia());
        PumpHotseatOwner(game, () => game.CanSave);
        var world = f.Runtime.World;
        world.Civilizations[1].Advances = new AdvanceSet().With(0).With(4);
        world.Civilizations[2].Advances = new AdvanceSet().With(99);
        var first = game.PrepareEncyclopedia()!;
        Equal(1, first.Observer.Observer.Value); Sequence(new[] { 0, 4 }, first.KnownAdvances);
        int concealed = 0;
        f.Concealing = () => { ++concealed; Equal(null, game.PrepareEncyclopedia()); };
        var password = game.BeginPasswordChange(); Equal(null, game.PrepareEncyclopedia());
        game.AnswerPasswordChange(password, false); Equal(first.Observer, game.PrepareEncyclopedia()!.Observer);
        _ = game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        Equal(true, concealed > 0); var second = game.PrepareEncyclopedia()!;
        Equal(2, second.Observer.Observer.Value); Sequence(new[] { 99 }, second.KnownAdvances);
        Sequence(new[] { 0, 4 }, first.KnownAdvances); // Owned historical data, not an active capability.
        game.Dispose(); Throws<ObjectDisposedException>(() => game.PrepareEncyclopedia());
    }
}
