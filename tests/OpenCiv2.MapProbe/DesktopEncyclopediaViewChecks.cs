using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopEncyclopediaViewChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output); int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) { throw new InvalidOperationException(message); } }
        string root = Path.Combine(Path.GetTempPath(), "oc2-pedia-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        ClassicGameplayResources captured, invalid, invalidFacts;
        try
        {
            string describe = string.Concat(new[] { ("ADVANCE", 100), ("IMPROVEMENT", 38), ("WONDER", 28), ("UNIT", 62), ("TERRAIN", 33), ("GOVERNMENT", 7) }
                .Select(c => "@@" + c.Item1 + "_INDEX\n" + string.Concat(Enumerable.Repeat("0\n", c.Item2)) + "-2\n@@Entry\nCaptured " + c.Item1 + " description %STRING0\n@END\n"))
                + "@CONCEPT_DESCRIPTIONS\n@@Same concept\nFirst concept body\n@@Same concept\nSecond concept body\n@END\n";
            File.WriteAllText(Path.Combine(root, "DESCRIBE.TXT"), describe);
            File.WriteAllText(Path.Combine(root, "PEDIA.TXT"), DesktopEncyclopediaFixture.Pedia + "@PEDIAIMPROVE39\n^Wonder fact\n@END\n");
            captured = ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root);
            File.WriteAllText(Path.Combine(root, "PEDIA.TXT"), "@PEDIAUNITFACTS\n~only one row\n");
            invalidFacts = ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root);
            File.WriteAllText(Path.Combine(root, "DESCRIBE.TXT"), "@@ADVANCE_INDEX\n-3\n-2\n");
            invalid = ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root);
        }
        finally { Directory.Delete(root, true); }
        FoundationSuite.WithOrdinaryOwner((game, runtime) => Check(game, runtime, false));
        FoundationSuite.WithNativeEncyclopediaOwner((game, runtime) => Check(game, runtime, true));
        checks += DesktopEncyclopediaArtChecks.Run(atlas, fonts, output);
        File.WriteAllText(Path.Combine(output, "desktop-encyclopedia-ui.json"), JsonSerializer.Serialize(new { passed = true, checks, classicAndNative = true }));
        File.WriteAllText(Path.Combine(output, "desktop-encyclopedia-ui.identity.json"), ApplicationIdentity.Read(typeof(DesktopEncyclopediaViewChecks).Assembly, typeof(FoundationSuite).Assembly));
        Console.WriteLine("Desktop Civilopedia UI checks passed: " + checks);

        void Check(SinglePlayerGame game, SessionRuntime runtime, bool native)
        {
            var rules = runtime.Process.Rules.Definitions;
            for (int i = 0; i < 2; i++)
            { rules.Advances[i] = rules.Advances[i] with { Identity = rules.Advances[i].Identity with { Name = "Same technology" }, Enabled = true }; }
            rules.Advances[0] = rules.Advances[0] with { Prerequisites = new([(AdvanceReference)1, (AdvanceReference)1]) };
            rules.Advances[1] = rules.Advances[1] with { Prerequisites = new([(AdvanceReference)0, AdvanceReference.None]) };
            rules.Units[0] = rules.Units[0] with { Prerequisite = AdvanceReference.None };
            rules.Units[1] = rules.Units[1] with { Identity = rules.Units[1].Identity with { Name = "Survey crew" }, Prerequisite = (AdvanceReference)1 };
            foreach (int item in new[] { 1, 39 }) { rules.Improvements[item] = rules.Improvements[item] with { Prerequisite = AdvanceReference.None }; }
            var presentation = new SinglePlayerDesktopPresentation();
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
            ClassicGameplayResources current = captured; int sourceReads = 0;
            DesktopEncyclopedia.Attach(owner, () => { ++sourceReads; if (native) { throw new InvalidOperationException("Native page requested classic text"); } return current; });
            var view = new SinglePlayerView(owner, presentation, painter, false, iconAtlas: atlas) { Background = Brushes.White };
            var window = new Window { Width = 1100, Height = 850, Content = view };
            window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate();
            var browser = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
            var open = DesktopMenuInput.Require(view, "single-player.encyclopedia");
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var rng = runtime.GameplayRandom.Capture(); var presentationRng = runtime.PresentationRandom.Capture();
            var throne = view.GetLogicalDescendants().OfType<ThroneView>().Single();
            var throneOpen = DesktopMenuInput.Require(view, "single-player.throne");
            DesktopMenuInput.Invoke(throneOpen);
            Require(throne.IsVisible && throne.Presentation?.Observer == game.Player.Identity, "private throne opens for the current player");
            Require(throne.GetLogicalDescendants().OfType<TextBlock>().Count(t => t.Text?.StartsWith("Feature ", StringComparison.Ordinal) == true) == 8
                && throne.GetLogicalDescendants().OfType<TextBlock>().Count(t => t.Text?.StartsWith("Decoration ", StringComparison.Ordinal) == true) == 7,
                "all eight piece and seven overlay identities are visible");
            Capture((native ? "native" : "classic") + "-throne.png", 800, 600);
            var live = throne.Presentation!;
            var painted = throne.GetLogicalDescendants().OfType<IllustratedScene>().Single();
            Require(painted.Children.OfType<RuleIconControl>().Count() >= 5, "starting room shows its background and four supplied pieces");
            var finished = live with
            {
                Room = live.Room with
                {
                    Pieces = new(Enumerable.Repeat((byte)4, 8)),
                    Overlays = new(Enumerable.Repeat(true, 7))
                }
            };
            throne.Open(finished);
            Capture((native ? "native" : "classic") + "-finished-throne.png", 1200, 850);
            Require(throne.GetLogicalDescendants().OfType<IllustratedScene>().Single().Children.OfType<RuleIconControl>().Count() == 18,
                "all upgrades, paired columns and braziers, and seven ornaments appear");
            var fallback = new ThroneView(() => { });
            fallback.Open(live);
            Require(fallback.GetLogicalDescendants().OfType<ThroneScene>().Any(), "room retains the drawn fallback without the atlas");
            fallback.Conceal();
            throne.Open(live);
            Layout(); Layout();
            Require(before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && rng == runtime.GameplayRandom.Capture()
                && presentationRng == runtime.PresentationRandom.Capture(), "throne viewing and painting preserve world and both RNGs");
            Click(throne.GetLogicalDescendants().OfType<Button>().Single());
            Require(!throne.IsVisible && throne.Presentation is null, "closing throne drops private snapshot");
            DesktopMenuInput.Invoke(open); Require(browser.IsVisible && browser.HasBook && browser.Page is not null, "game view opens prepared Civilopedia");
            int readsAtOpen = sourceReads;
            var category = (ComboBox)browser.Controls["category"]; var search = (TextBox)browser.Controls["search"]; var topics = (ListBox)browser.Controls["topics"];
            foreach (int kind in Enumerable.Range(1, 7))
            {
                category.SelectedIndex = kind; Dispatcher.UIThread.RunJobs();
                Require(browser.VisibleTopics.Count > 0, "each category exposes available topics");
                topics.SelectedIndex = 0; Dispatcher.UIThread.RunJobs();
                Require(browser.Page!.Topic.Id == browser.VisibleTopics[0].Id, "selected topic identity survives filtering");
            }
            category.SelectedIndex = 1; search.Text = "Same technology"; Dispatcher.UIThread.RunJobs();
            Require(browser.VisibleTopics.Count == 2, "duplicate names retain separate topics");
            topics.SelectedIndex = 0; Dispatcher.UIThread.RunJobs(); string first = browser.Page!.Topic.Id;
            topics.SelectedIndex = 1; Dispatcher.UIThread.RunJobs(); string second = browser.Page!.Topic.Id;
            Require(first != second, "duplicate display names never redirect to a different identity");
            Click((Button)browser.Controls["back"]); Require(browser.Page!.Topic.Id == first, "history restores exact first identity");
            Click((Button)browser.Controls["forward"]); Require(browser.Page!.Topic.Id == second, "forward restores exact second identity");
            Click((Button)browser.Controls["tree"]); Require(browser.TreeVisible, "technology relationships open explicitly");
            Require(browser.GetLogicalDescendants().OfType<Button>().Count(b => AutomationProperties.GetAutomationId(b)?.StartsWith("encyclopedia.link.", StringComparison.Ordinal) == true) >= 5,
                "cyclic graph retains duplicate prerequisite links without recursion");
            Capture((native ? "native" : "classic") + "-technology.png", 1100, 850);
            var branches = browser.GetLogicalDescendants().OfType<Button>()
                .Where(b => AutomationProperties.GetAutomationId(b) == "encyclopedia.branch." + first).ToArray();
            Require(branches.Length == 2, "cyclic advance is both a prerequisite and successor");
            foreach (int side in new[] { 0, 1 })
            {
                var button = browser.GetLogicalDescendants().OfType<Button>()
                    .Where(b => AutomationProperties.GetAutomationId(b) == "encyclopedia.branch." + first).ElementAt(side);
                Click(button);
                Require(browser.TreeVisible && browser.Page!.Topic.Id == first, "follow the selected prerequisite or successor");
                Require(browser.GetLogicalDescendants().OfType<Button>().Count(b => AutomationProperties.GetAutomationId(b) == "encyclopedia.branch." + second) == 3,
                    "both repeated prerequisite nodes and the successor keep their edges");
                Click((Button)browser.Controls["back"]);
            }
            var firstLink = browser.GetLogicalDescendants().OfType<Button>().First(b => AutomationProperties.GetAutomationId(b) == "encyclopedia.link." + first);
            Click(firstLink); Require(browser.Page!.Topic.Id == first && !browser.TreeVisible, "technology link targets the actual topic");
            Click((Button)browser.Controls["back"]); Require(browser.TreeVisible && browser.Page!.Topic.Id == second, "history restores relationship view");
            Click((Button)browser.Controls["tree"]); Require(!browser.TreeVisible, "relationship view returns to topic details");
            category.SelectedIndex = 7; search.Clear(); Dispatcher.UIThread.RunJobs(); topics.SelectedIndex = 0; Dispatcher.UIThread.RunJobs();
            Capture((native ? "native" : "classic") + "-concept-small.png", 800, 600);
            Require(view.Bounds.Width == 800 && browser.Controls["close"].Bounds.Width > 0 && browser.Controls["topics"].Bounds.Height > 0,
                "800-pixel layout retains close and topic controls");
            int readsBeforePaint = sourceReads; Layout(); Layout();
            Require(sourceReads == readsBeforePaint && sourceReads == readsAtOpen, "navigation and layout do not recapture content");
            Require(before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && rng == runtime.GameplayRandom.Capture()
                && presentationRng == runtime.PresentationRandom.Capture(), "browsing preserves world bytes and both RNGs");
            Click((Button)browser.Controls["close"]);
            Require(!browser.IsVisible && !browser.HasBook && browser.Page is null, "Close releases the current book");
            DesktopMenuInput.Invoke(open); Require(browser.HasBook && !browser.Controls["back"].IsEnabled && !browser.Controls["forward"].IsEnabled,
                "reopening prepares a new book without the old history");
            if (!native)
            {
                var book = DesktopEncyclopediaChecks.Expirations(owner.PrepareEncyclopedia()!, Require);
                browser.Open(book, book.Link(EncyclopediaKind.Advance, 15).TopicId!, EncyclopediaKind.Advance);
                Capture("advance-expiration.png", 1100, 850);
                foreach (int wonder in new[] { 39, 40 })
                {
                    var target = book.Link(EncyclopediaKind.Wonder, wonder).TopicId!;
                    Click(browser.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "encyclopedia.link." + target));
                    Require(browser.Page!.Topic.Id == target, "advance opens expiring wonder " + wonder);
                    Click((Button)browser.Controls["back"]);
                    Layout();
                }
            }
            var articles = new EncyclopediaPages(owner.PrepareEncyclopedia()!,
                [new("north", EncyclopediaKind.Concept,null,"Markets"),new("south",EncyclopediaKind.Concept,null,"Markets"),
                 new("glossary",EncyclopediaKind.Concept,null,"Trade")],
                t => t.Id == "north" ? new(string.Join("\n", Enumerable.Range(1, 90).Select(i => "Market district " + i)), new([]), null, new([new("Trade", "glossary")])) :
                new(t.Id == "south" ? "Second district" : null, new([]), null, new([])));
            browser.Open(articles, "north", EncyclopediaKind.Concept);
            search.Text = "market";
            Layout();
            var article = (ScrollViewer)browser.Controls["article"];
            article.ScrollToEnd();
            Layout();
            var bottom = article.Offset;
            Require(bottom.Y > 500, "long concept can scroll to its links");
            Click(browser.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "encyclopedia.link.glossary"));
            Layout();
            Require(browser.Page!.Topic.Id == "glossary" && article.Offset.Y == 0 && string.IsNullOrEmpty(search.Text) &&
                browser.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text == "No description is available for this topic."), "unavailable entry opens at top with fallback");
            Click((Button)browser.Controls["back"]);
            Layout();
            Require(browser.Page!.Topic.Id == "north" && search.Text == "market" && browser.VisibleTopics.Count == 2 && topics.SelectedIndex == 0
                && Math.Abs(article.Offset.Y - bottom.Y) < 1, "Back restores a long filtered topic at its previous offset");
            topics.SelectedIndex = 1; Layout();
            Require(browser.Page!.Topic.Id == "south" && browser.Page.Description == "Second district" && article.Offset.Y == 0
                && !browser.Controls["forward"].IsEnabled, "duplicate name selected independently clears the forward branch");
            var systems = new EncyclopediaPages(owner.PrepareEncyclopedia()!,
                [new("democracy",EncyclopediaKind.Government,(int)Government.Democracy,""),
                new("monarchy",EncyclopediaKind.Government,(int)Government.Monarchy,""),
                new("monarchy-rule",EncyclopediaKind.Advance,AdvanceIds.Monarchy,""),
                new("liberty",EncyclopediaKind.Wonder,39+WonderIds.StatueOfLiberty,"")],
                t => new("About " + t.Id, new([]), null, new([])));
            browser.Open(systems, "monarchy", EncyclopediaKind.Government);
            Require(browser.Page!.Rows.Any(r => r.Value == "70% per category") && browser.Page.Rows.Any(r => r.Links.Any(l => l.TopicId == "liberty")) &&
                browser.Page.Description == "About monarchy", "monarchy terms and active wonder alternative");
            Click(browser.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "encyclopedia.link.monarchy-rule"));
            Require(browser.Page!.Topic.Id == "monarchy-rule", "government link uses rule identity");
            Click((Button)browser.Controls["back"]);
            Require(browser.SelectedCategory == EncyclopediaKind.Government && browser.Page!.Topic.Id == "monarchy", "return to the original government category and system");
            topics.SelectedIndex = browser.VisibleTopics.ToList().FindIndex(t => t.Id == "democracy");
            Layout();
            Require(browser.Page!.Rows.Any(r => r.Value == "100% per category") && browser.Page.Description == "About democracy", "government comparison changes rule facts and description");
            var subset = new EncyclopediaPages(owner.PrepareEncyclopedia()!,
                [new("root", EncyclopediaKind.Advance, 1, ""), new("unlock", EncyclopediaKind.Unit, 1, "")],
                _ => new(null, new([]), null, new([])));
            browser.Open(subset, "root");
            Click((Button)browser.Controls["tree"]);
            Require(browser.TreeVisible && !browser.GetLogicalDescendants().OfType<Button>().Any(b =>
                AutomationProperties.GetAutomationId(b)?.StartsWith("encyclopedia.branch.", StringComparison.Ordinal) == true),
                "omitted advances retain their names without a navigable destination");
            Click(browser.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "encyclopedia.link.unlock"));
            Require(browser.Page!.Topic.Id == "unlock" && browser.Page.Topic.Name == "Survey crew" && !browser.TreeVisible, "unlock links use the replacement unit and rule slot");
            Click(browser.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "encyclopedia.link.root"));
            Require(browser.Page!.Topic.Id == "root" && !browser.TreeVisible, "unit prerequisite goes to its exact technology");
            Click((Button)browser.Controls["back"]);
            Require(browser.Page!.Topic.Id == "unlock" && browser.Page.Topic.RuleSlot == 1 && browser.Page.Topic.Kind == EncyclopediaKind.Unit,
                "return to the same replacement unit");
            Click((Button)browser.Controls["back"]);
            Require(browser.Page!.Topic.Id == "root" && browser.TreeVisible, "return from a unit to its unlocking advance");
            browser.Open(new(owner.PrepareEncyclopedia()!, [new("broken", EncyclopediaKind.Unit, 0, "")],
                _ => throw new InvalidDataException("Unavailable authored detail")));
            Require(browser.HasBook && browser.Page is null && search.IsEnabled && category.IsEnabled,
                "initial detail failure leaves browsing controls available");
            Click((Button)browser.Controls["refresh"]); Require(browser.Page is not null, "refresh recovers from initial detail failure");
            if (!native)
            {
                current = invalid; Click((Button)browser.Controls["refresh"]);
                Require(!browser.HasBook && browser.Page is null && browser.VisibleTopics.Count == 0, "failed refresh clears stale content and history");
                Require(!browser.Controls["back"].IsEnabled, "failed refresh cannot restore earlier private pages");
                current = captured; Click((Button)browser.Controls["refresh"]); Require(browser.HasBook, "valid refresh recovers");
                current = invalidFacts; Click((Button)browser.Controls["refresh"]);
                category.SelectedIndex = 7; topics.SelectedIndex = 0; Dispatcher.UIThread.RunJobs();
                string previous = browser.Page!.Topic.Id;
                category.SelectedIndex = 4; topics.SelectedIndex = 0; Dispatcher.UIThread.RunJobs();
                Require(browser.Page!.Topic.Id == previous && ((TextBlock)browser.Controls["error"]).Text!.Contains("Unable to open topic", StringComparison.Ordinal),
                    "failed detail preparation preserves the earlier page and reports the failure");
                Require(topics.SelectedItem is null, "failed navigation does not select a different displayed identity");
                current = captured; Click((Button)browser.Controls["refresh"]);
            }
            Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "trusted edit publishes a new world revision");
            view.Activate(); Require(!browser.HasBook && browser.Page is null, "changed game revision invalidates the prepared book");
            Click((Button)browser.Controls["refresh"]); Require(browser.HasBook, "explicit refresh acquires current rules");
            var editorButton = DesktopMenuInput.Require(view, "single-player.editor");
            DesktopMenuInput.Invoke(editorButton); Require(!browser.IsVisible && !browser.HasBook, "opening trusted editor discards encyclopedia data");
            Click((Button)view.GetLogicalDescendants().OfType<WorldEditorView>().Single().Controls["close"]);
            DesktopMenuInput.Invoke(throneOpen); Require(throne.IsVisible, "throne reopens after editor closes");
            Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "revision advances while throne is open");
            view.Activate(); Require(!throne.IsVisible && throne.Presentation is null, "changed revision discards throne snapshot");
            if (!game.Editor.Status.Enabled)
            { Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "restore editor mode for the following research fixture"); }
            Require(game.Editor.Status.Available && game.Editor.Status.Enabled, "research editor ready: " + game.Editor.Status);
            // Use a real private Help continuation with both native and classic content providers.
            var observer = game.Player.Identity.Observer;
            runtime.World.Globals.Turn = 0;
            runtime.World.Civilizations[observer.Value].Advances = default;
            runtime.World.Civilizations[observer.Value].Researching = -1;
            for (int i = 0; i < 2; ++i)
            { rules.Advances[i] = rules.Advances[i] with { Prerequisites = new([AdvanceReference.None, AdvanceReference.None]) }; }
            var submitted = game.Editor.SubmitResearchChoice(new(game.Editor.InspectCivilizations()!.Revision, observer));
            Require(submitted.Status == CommandStatus.Pending && game.AdvanceOne(), "research command starts through trusted editor admission");
            var command = submitted.Correlation.Command;
            Require(game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 1001).Accepted && game.AdvanceOne(),
                "research Help retains advance 1");
            owner.FollowOnAttach = command; view.AttachAutomation(null); view.Activate();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            var reference = dialog.Reference!;
            Require(reference is not null, "pending research Help exposes a semantic reference");
            var question = game.Player.Result(command); var researchRng = runtime.GameplayRandom.Capture();
            Click(reference!);
            Require(browser.Page?.Topic.Kind == EncyclopediaKind.Advance && browser.Page.Topic.RuleSlot == 1
                && browser.Page.Topic.Name == "Same technology" && !dialog.IsEffectivelyEnabled,
                "research link resolves the second same-name advance through the selected content provider");
            Require(game.Player.Result(command) == question && researchRng == runtime.GameplayRandom.Capture(),
                "opening the reference leaves the actual question and RNG unchanged");
            Require(game.Player.Reply(question!.Interaction!.Id, 0).Accepted && game.AdvanceOne(),
                "another admitted controller can answer while the reference is open");
            view.Activate();
            Require(!browser.IsVisible && !browser.HasBook && browser.Page is null && dialog.IsEffectivelyEnabled,
                "an advanced research decision clears the linked book before exposing its replacement");
            reference!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(!browser.IsVisible, "captured reference callback rejects after a different question arrives");
            Require(game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, -1).Accepted && game.AdvanceOne(),
                "research selector can finish normally after reference dismissal");
            view.Activate();
            DesktopMenuInput.Invoke(open); Require(browser.HasBook, "detach test starts with an open private book");
            window.Close(); Require(!browser.HasBook && browser.Page is null && browser.VisibleTopics.Count == 0, "detached view retains no book or private history");

            void Layout() { view.Measure(new(window.Width, window.Height)); view.Arrange(new(0, 0, window.Width, window.Height)); view.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
            void Capture(string name, int width, int height)
            {
                window.Width = view.Width = width; window.Height = view.Height = height; Layout();
                using var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96)); bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
            }
        }
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
    }
}
