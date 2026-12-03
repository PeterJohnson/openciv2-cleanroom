using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // S03 §6 / V03 §§5–6: actual desktop forced choices and native attachment.
    private static void ResearchDecisions(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string resourceRoot = Path.Combine(Path.GetTempPath(), "oc2-research-book-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(resourceRoot);
        ClassicGameplayResources resources;
        try
        {
            File.WriteAllText(Path.Combine(resourceRoot, "DESCRIBE.TXT"),
                string.Concat(new[] { ("ADVANCE", 100), ("UNIT", 62), ("IMPROVEMENT", 38), ("WONDER", 28) }
                    .Select(c => "@@" + c.Item1 + "_INDEX\n" + string.Concat(Enumerable.Repeat("0\n", c.Item2))
                        + "-2\n@@Entry\nResearch authored " + c.Item1 + "\n@END\n")));
            File.WriteAllText(Path.Combine(resourceRoot, "PEDIA.TXT"), DesktopEncyclopediaFixture.Pedia);
            resources = ClassicGameplayResources.Capture(new(resourceRoot), new(resourceRoot, resourceRoot, resourceRoot),
                "GAME", new(), resourceRoot, resourceRoot);
        }
        finally { Directory.Delete(resourceRoot, true); }
        bool missingTopic = false;
        EncyclopediaPages Prepare(EncyclopediaContext context) => missingTopic
            ? new(context, [], _ => throw new InvalidOperationException("Missing topic must not prepare text"))
            : context.NativeCatalog is null ? DesktopEncyclopedia.Classic(context, resources.Encyclopedia) : NativeEncyclopediaPages.Create(context);
        foreach (bool ordinary in new[] { false, true })
            foreach (bool nested in new[] { false, true })
                FoundationSuite.WithResearchOwner(ordinary, !ordinary, (game, runtime, selected) =>
                {
                    var rules = runtime.Process.Rules.Definitions;
                    rules.Advances[1] = rules.Advances[1] with { Category = (AdvanceCategory)4, Epoch = (AdvanceEpoch)3 };
                    rules.Units[2] = rules.Units[2] with
                    {
                        Attack = 7,
                        Defense = 4,
                        HitPoints = 30,
                        Firepower = 2,
                        Movement = 7,
                        CostRows = 12
                    };
                    rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 9 };
                    if (!ordinary)
                    {
                        if (!game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.PrepareNames,
                            game.Editor.InspectCivilizations()!.Revision, selected)).Accepted
                            || !game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Names,
                                game.Editor.InspectCivilizations()!.Revision, selected,
                                Names: new("Ada", "Arcadians", "Arcadian"))).Accepted)
                        { throw new InvalidOperationException("Name the authored AI civilization"); }
                    }
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var painter = new MapPainter(atlas, fonts);
                    using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No file save"), "", presentation);
                    owner.ConfigureEncyclopedia(Prepare);
                    ClassicAssetArchive currentArt = ClassicAssetArchive.Empty;
                    owner.ConfigureGraphics(() => currentArt);
                    var view = new SinglePlayerView(owner, presentation, painter, false, iconAtlas: atlas) { Background = Brushes.White };
                    var window = new Window { Width = 1000, Height = 750, Content = view };
                    window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate(); Layout(view);
                    var initial = NativeWorldCodec.Encode(runtime.World, runtime.Process); var initialRandom = runtime.GameplayRandom.Capture();
                    Click(view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "single-player.editor"));
                    var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                    ((ComboBox)editor.Controls["scope"]).SelectedIndex = 2;
                    ((ComboBox)editor.Controls["technology.civilization"]).SelectedIndex =
                        game.Editor.InspectCivilizations()!.Civilizations.ToList().FindIndex(c => c.Slot == selected);
                    var panel = editor.GetLogicalDescendants().OfType<TechnologyEditorPanel>().Single();
                    string adjective = game.Editor.InspectCivilizations()!.Civilizations.Single(c => c.Slot == selected).Adjective;
                    Require(initial.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                        && initialRandom == runtime.GameplayRandom.Capture(), "opening research editor and selecting a civilization is pure");
                    if (!nested)
                    {
                        ulong revision = panel.Inspection!.Revision;
                        game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, revision, selected, 123));
                        Click((Button)editor.Controls["technology.research"]);
                        Require(game.Editor.Status.Available && runtime.World.Civilizations[selected.Value].Researching == 73
                            && runtime.GameplayRandom.Capture() == initialRandom && panel.Inspection.Revision == revision
                            && ((TextBlock)editor.Controls["technology.feedback"]).Text!.Contains("Reload", StringComparison.Ordinal),
                            "stale research draft rejects without changing research or refreshing its revision");
                        Click((Button)editor.Controls["technology.reload"]);
                    }
                    Click((Button)editor.Controls["technology.research"]);
                    view.Tick(); Layout(view);
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(dialog.IsVisible && dialog.Prompt == $"Choose research for the {adjective} civilization."
                        && dialog.Choices.ContainsKey(-1) && !dialog.Cancel.IsVisible && !panel.IsEffectivelyEnabled
                        && !editor.Controls["scope"].IsEffectivelyEnabled,
                        "research action opens the actual private chooser and blocks repeat editor actions");
                    var firstChoice = dialog.Choices[1]; var firstModel = dialog.Model;
                    Snapshot(view, $"research-initial-art-{ordinary}-{nested}.png");
                    var firstImages = firstChoice.GetVisualDescendants().OfType<RuleIconControl>().ToArray();
                    Require(firstImages.Length == 1,
                        $"research choice image materializes: metadata={dialog.Model!.Spec.Options.Single(o => o.Value == 1).Illustration}, visuals={string.Join(',', firstChoice.GetVisualDescendants().Select(c => c.GetType().Name))}");
                    var firstImage = firstImages.Single();
                    Require(firstImage.Pixels!.Pixels.SequenceEqual(atlas.Decode(RuleIconBindings.Technology(4, 3)!).Pixels)
                        && !dialog.Choices[100].GetVisualDescendants().OfType<RuleIconControl>().Any()
                        && !dialog.Choices[-1].GetVisualDescendants().OfType<RuleIconControl>().Any(),
                        "research choices use retained classification, while goal/None controls have no invented illustration");
                    var unchanged = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    var unchangedRandom = runtime.GameplayRandom.Capture(); var unchangedCosmetic = runtime.PresentationRandom.Capture();
                    uint[] palette = Enumerable.Range(0, 256).Select(i => 0x204000u + (uint)i).ToArray();
                    var family = ClassicAssetFamily.Load(ClassicAssetKind.Technology,
                        new ClassicAssetSheet(Enumerable.Repeat((byte)7, 640 * 480).ToArray(), palette));
                    family.Replace(ClassicAssetKind.Technology, 19, new(36, 20, 7, Enumerable.Repeat((byte)77, 720).ToArray()));
                    currentArt = new([new(family, palette)]);
                    view.Activate(); Layout(view);
                    Require(ReferenceEquals(firstChoice, dialog.Choices[1]) && dialog.Model == firstModel
                        && dialog.Choices[1].GetVisualDescendants().OfType<RuleIconControl>().Single().Pixels!.Pixels[2] == 77
                        && unchanged.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                        && unchangedRandom == runtime.GameplayRandom.Capture() && unchangedCosmetic == runtime.PresentationRandom.Capture(),
                        "graphics refresh replaces research artwork without rebuilding buttons, changing the decision or touching world/RNG");
                    ulong draws = runtime.GameplayRandom.Draws;
                    if (nested)
                        foreach (int choice in new[] { 100, 200, 1002 })
                        {
                            Answer(view, dialog, choice);
                            Require(dialog.GetVisualDescendants().OfType<RuleIconControl>().Any(i => i.Pixels is not null),
                                "advance goals, unit goals and captured Help operands have illustrations");
                        }
                    if (nested) Require(dialog.Prompt == "Which subject would you like help with?", "research goal navigation reaches captured unit Help");
                    if (nested) Answer(view, dialog, 0);
                    var decision = dialog.Model!.Identity; string prompt = dialog.Prompt;
                    var retainedOptions = dialog.Model.Spec.Options;
                    Snapshot(view, $"research-{(ordinary ? "ordinary" : "scenario")}-{(nested ? "help" : "choice")}.png");
                    if (ordinary)
                    {
                        var saved = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
                        FoundationSuite.WithRestoredOrdinaryOwner(saved, (restored, target) => Continue(restored.Game, target, saved.PendingPlayerCommand!.Value));
                    }
                    else
                    {
                        var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                        FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) => Continue(restored.Game, target, saved.PendingPlayerCommand!.Value));
                    }
                    window.Close();

                    void Continue(SinglePlayerGame restored, SessionRuntime target, CommandId command)
                    {
                        var restoredPresentation = new SinglePlayerDesktopPresentation();
                        using var restoredPainter = new MapPainter(atlas, fonts);
                        using var restoredOwner = new SinglePlayerDesktopGame(restored, () => throw new InvalidOperationException("No file save"), "", restoredPresentation)
                        { FollowOnAttach = command };
                        restoredOwner.ConfigureEncyclopedia(Prepare);
                        currentArt = ClassicAssetArchiveCodec.Decode(ClassicAssetArchiveCodec.Encode(currentArt));
                        restoredOwner.ConfigureGraphics(() => currentArt);
                        var restoredView = new SinglePlayerView(restoredOwner, restoredPresentation, restoredPainter, false, iconAtlas: atlas) { Background = Brushes.White };
                        var restoredWindow = new Window { Width = 1000, Height = 750, Content = restoredView };
                        var before = NativeWorldCodec.Encode(target.World, target.Process);
                        restoredView.AttachAutomation(null);
                        restoredWindow.Show(); Dispatcher.UIThread.RunJobs(); restoredView.Activate(); Layout(restoredView);
                        var restoredDialog = restoredView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(restoredDialog.IsVisible && restoredDialog.Prompt == prompt && restoredDialog.Model!.Identity == decision
                            && before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && target.GameplayRandom.Draws == draws, "native desktop attachment preserves the research decision, world and recommendation");
                        Require(restoredDialog.Model!.Spec.Options.Equals(retainedOptions), "native owner restoration retains exact option illustration metadata");
                        if (!nested)
                        {
                            Require(restoredDialog.Choices[1].GetVisualDescendants().OfType<RuleIconControl>().Single().Pixels!.Pixels[2] == 77,
                                "restored research choices resolve retained metadata through source-free selected art");
                            Snapshot(restoredView, $"research-restored-art-{ordinary}.png");
                        }
                        if (nested)
                        {
                            Require(dialog.Prompt == restoredDialog.Prompt
                                && dialog.Prompt.Contains("Cost: 120 shields.", StringComparison.Ordinal)
                                && dialog.Prompt.Contains("Attack: 7 · Defense: 4 · Hit points: 3 · Firepower: 2.", StringComparison.Ordinal)
                                && dialog.Prompt.Contains("Movement: 2.", StringComparison.Ordinal)
                                && draws == runtime.GameplayRandom.Draws && draws == target.GameplayRandom.Draws,
                                "original and restored research Help shows P08 unit statistics without consuming RNG");
                            var oldReference = Browse(view, dialog, owner, game, runtime, EncyclopediaKind.Unit, 2);
                            var oldRestoredReference = Browse(restoredView, restoredDialog, restoredOwner, restored, target, EncyclopediaKind.Unit, 2);
                            Snapshot(view, $"research-{(ordinary ? "ordinary" : "scenario")}-facts.png");
                            Answer(view, dialog, 0); Answer(restoredView, restoredDialog, 0);
                            oldReference.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            oldRestoredReference.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            Require(!view.GetLogicalDescendants().OfType<EncyclopediaView>().Single().IsVisible
                                && !restoredView.GetLogicalDescendants().OfType<EncyclopediaView>().Single().IsVisible,
                                "stale Help buttons cannot reopen the previous research subject");
                            Answer(view, dialog, 1002); Answer(restoredView, restoredDialog, 1002);
                            Click((Button)editor.Controls["close"]);
                            Require(!editor.IsVisible && panel.Inspection is null && dialog.IsVisible,
                                "closing the editor discards its draft but preserves the admitted research dialog");
                            foreach (int choice in new[] { 1, 0, 2, 0, 1001, 0, 1 })
                            { Answer(view, dialog, choice); Answer(restoredView, restoredDialog, choice); }
                        }
                        else
                        {
                            Answer(view, dialog, 1001); Answer(restoredView, restoredDialog, 1001);
                            Browse(view, dialog, owner, game, runtime, EncyclopediaKind.Advance, 1);
                            Browse(restoredView, restoredDialog, restoredOwner, restored, target, EncyclopediaKind.Advance, 1);
                            Answer(view, dialog, 0); Answer(restoredView, restoredDialog, 0);
                            Answer(view, dialog, 100); Answer(restoredView, restoredDialog, 100);
                            Click(dialog.Cancel); view.Tick(); Layout(view);
                            Click(restoredDialog.Cancel); restoredView.Tick(); Layout(restoredView);
                            Require(dialog.IsVisible && !dialog.Cancel.IsVisible && runtime.World.Civilizations[selected.Value].Researching == 73,
                                "cancelling research goals returns to the outer chooser without clearing research");
                            Answer(view, dialog, -1); Answer(restoredView, restoredDialog, -1);
                            Require(((TextBlock)editor.Controls["technology.feedback"]).Text == "Research choice applied."
                                && ((TextBlock)editor.Controls["technology.details"]).Text!.Contains("Research: None", StringComparison.Ordinal),
                                "terminal research receipt refreshes the editor after the command is retired");
                        }
                        Require(!dialog.IsVisible && !restoredDialog.IsVisible && game.Editor.Status.Available && restored.Editor.Status.Available
                            && runtime.World.Civilizations[selected.Value].Researching == (nested ? 1 : -1)
                            && runtime.World.Civilizations[selected.Value].ResearchProgress == 123
                            && runtime.World.Civilizations[selected.Value].Advances == default
                            && draws == runtime.GameplayRandom.Draws && draws == target.GameplayRandom.Draws
                            && NativeWorldCodec.Encode(runtime.World, runtime.Process).AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)),
                            "original and restored desktop research replies preserve knowledge, beakers and RNG and produce identical worlds");
                        restoredWindow.Close();
                    }
                }, encyclopedia: true);
        Button Browse(SinglePlayerView view, InteractionDialogView dialog, SinglePlayerDesktopGame owner,
            SinglePlayerGame game, SessionRuntime runtime, EncyclopediaKind kind, int slot)
        {
            var reference = dialog.Reference ?? throw new InvalidOperationException("Missing research reference");
            var model = dialog.Model!; var command = game.Player.Result(model.Identity.Command.Command);
            var world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            var browser = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
            Click(reference); Layout(view);
            Require(browser.IsVisible && browser.Page?.Topic.Kind == kind && browser.Page.Topic.RuleSlot == slot
                && browser.Page.Description == (owner.PrepareEncyclopedia()!.NativeCatalog is null
                    ? "Research authored " + (kind == EncyclopediaKind.Unit ? "UNIT" : "ADVANCE") + "\r\n" : null)
                && !dialog.IsEffectivelyEnabled, $"research Help opens its exact authored page above the disabled question: visible={browser.IsVisible}, page={browser.Page?.Topic}, prose={browser.Page?.Description}, enabled={dialog.IsEffectivelyEnabled}, error={((TextBlock)browser.Controls["error"]).Text}");
            Require(browser.GetLogicalDescendants().OfType<RuleIconControl>().Any(i => i.Pixels is not null),
                "research reference prepares stock artwork before and after native owner restoration");
            Snapshot(view, $"research-reference-{kind}-{checks.Count}.png");
            Click((Button)browser.Controls["close"]);
            Require(dialog.IsVisible && dialog.IsEffectivelyEnabled && dialog.Model == model && !browser.HasBook
                && game.Player.Result(model.Identity.Command.Command) == command
                && world.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                && random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(),
                "closing research Civilopedia preserves the pending decision, world and both RNGs");
            missingTopic = true;
            Click(reference);
            Require(browser.IsVisible && !browser.HasBook && browser.Page is null
                && ((TextBlock)browser.Controls["error"]).Text!.Contains("No Civilopedia entry", StringComparison.Ordinal),
                "an unavailable research subject reports absence without selecting a different topic");
            missingTopic = false;
            Click((Button)browser.Controls["refresh"]);
            Require(browser.Page?.Topic.Kind == kind && browser.Page.Topic.RuleSlot == slot,
                "reference refresh retains the captured subject identity");
            Click((Button)browser.Controls["close"]);
            return reference;
        }
        void Require(bool condition, string label)
        {
            if (!condition) { throw new InvalidOperationException(label); }
            checks.Add(label);
        }
        static void Click(Button button)
        {
            if (!button.IsEffectivelyEnabled || !button.IsEffectivelyVisible) { throw new InvalidOperationException("Unavailable button: " + button.Content); }
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        }
        static void Answer(SinglePlayerView view, InteractionDialogView dialog, int choice)
        { Click(dialog.Choices[choice]); view.Tick(); Layout(view); }
        static void Layout(Control view)
        {
            Dispatcher.UIThread.RunJobs();
            view.Measure(new(1000, 750)); view.Arrange(new(0, 0, 1000, 750));
            Dispatcher.UIThread.RunJobs();
        }
        void Snapshot(Control view, string name)
        {
            Layout(view); Dispatcher.UIThread.RunJobs();
            using var bitmap = new RenderTargetBitmap(new(1000, 750), new(96, 96));
            bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
        }
    }
}
