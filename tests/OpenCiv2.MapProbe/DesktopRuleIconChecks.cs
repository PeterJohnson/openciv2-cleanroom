using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void RuleIconPresentation(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string root = Path.GetFullPath(Path.Combine(output, "rule-icons"));
        string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
        Directory.CreateDirectory(home); Directory.CreateDirectory(saves);
        var stock = new RuleIconSource(atlas);
        for (int c = 0; c < 5; c++) for (int e = 0; e < 4; e++)
        { Require(stock.Technology(c, e) is { Width: > 0, Height: > 0 }, "stock technology icon binding exists"); }
        for (int i = 1; i <= 66; i++) { Require(stock.Building(i) is { Width: > 0, Height: > 0 }, "stock building/wonder icon binding exists"); }
        Require(stock.Building(0) is null && stock.Building(67) is null && stock.Technology(5, 0) is null, "invalid rule icon identifiers are not clamped");
        Require(ReferenceEquals(stock.Building(1), stock.Building(1)), "immutable stock icon decode is cached");
        Require(Enumerable.Range(0, 42).All(id => stock.Leader(id) is not null) && stock.Leader(42) is null
            && Enumerable.Range(901, 13).All(id => stock.Artwork($"resource/intro.dll/gifs/{id}") is not null),
            "setup and ruler illustrations respect the portrait range");
        Require(new[] { "food", "production", "trade", "gold", "luxury", "science" }.All(k => stock.Artwork("economy/" + k) is not null)
            && new[] { "Alliance", "Peace", "Ceasefire", "War" }.All(k => stock.Agreement(k) is not null) && stock.Agreement("Unknown") is null,
            "economy and disclosed agreements have icons without guessing unknown states");
        Require(stock.AdvanceArt(0, "Advanced Flight", 4, 3) is not null && stock.WonderArt(0, "Pyramids") is not null
            && stock.AdvanceArt(0, "Advanced Flight", 3, 3) is null && stock.AdvanceArt(24, "Currency", 1, 0) is null
            && stock.AdvanceArt(0, "Renamed", 4, 3) is null && stock.WonderArt(0, "Renamed") is null
            && new RuleIconSource(atlas) { CustomRules = true }.WonderArt(0, "Pyramids") is null,
            "named illustrations only represent matching stock subjects");
        for (int kind = 0; kind < 11; ++kind)
        {
            for (int style = 0; style < 4; ++style)
            { Require(stock.Citizen(kind, style) is { Width: > 0 }, "full citizen art by era, mood, parity and role"); }
            Require(stock.Citizen(kind, 0, small: true) is { Height: > 0 }, "compact Happiness citizen art");
        }
        Require(CityOverview.Portrait(null, 0, 0, 0) is CityOverview.Face
            && CityOverview.Portrait(stock, -2, 1, 3) is RuleIconControl portrait
            && ReferenceEquals(portrait.Pixels, stock.Citizen(7, 3)), "very unhappy citizen uses the second portrait and fallback works without graphics");
        for (int item = 1; item <= 66; ++item)
        {
            if (item == 8 || item is >= 35 and <= 38) { continue; }
            Require(CityArtwork.FacilityKey(item) is { } key && stock.Artwork(key) is not null, "panorama building and wonder binding");
        }
        uint[] palette = Enumerable.Range(0, 256).Select(i => 0x201000u + (uint)i).ToArray();
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Technology, AssetSheet(7));
        for (int i = 0; i < 20; i++) { family.Replace(ClassicAssetKind.Technology, i, Solid((byte)(20 + i))); }
        for (int i = 0; i < 66; i++) { family.Replace(ClassicAssetKind.Building, i, Solid((byte)(100 + i))); }
        var initial = new ClassicAssetArchive([new(family, palette)]);
        var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithGraphics(initial);
        FoundationSuite.WithScenarioModeOwner(home, (game, _) =>
        {
            Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable rule icon owner");
            using var content = new DesktopClassicGameplayContent(resources);
            var presentation = new SinglePlayerDesktopPresentation { Cursor = game.Player.OwnUnits().Records.First().Position };
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
            { RuleEditor = DesktopAdvanceRuleEditor.Bind(game), ImprovementEditor = DesktopImprovementRuleEditor.Bind(game), RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, content) };
            DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "icons.oc2save"), new ClassicStorage(saves), primary: true);
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, ruleEditor: owner.RuleEditor, improvementEditor: owner.ImprovementEditor, iconAtlas: atlas) { Background = Brushes.White };
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate();
            var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
            var scope = (ComboBox)editor.Controls["scope"]; scope.SelectedItem = "Technology rules";
            var advances = view.GetLogicalDescendants().OfType<AdvanceRuleEditorPanel>().Single();
            var (currentAdvance, cancelAdvance) = OpenAssetRules(owner, RuleAssetParent.Advance); advances.Load(); view.Tick(resume: false);
            var advanceIcon = (RuleIconControl)advances.Controls["icon"];
            Require(Blue(advanceIcon) == 39, "technology image follows staged category four and epoch three");
            ((ComboBox)advances.Controls["category"]).SelectedIndex = 0; Dispatcher.UIThread.RunJobs();
            Require(Blue(advanceIcon) == 39, "unstaged category changes do not select a different accepted technology icon");
            advances.Load(); Capture("technology-staged", view, advanceIcon);
            Import(currentAdvance(), 0x21d759, 20); advances.Load(); view.Tick(resume: false);
            Require(Rgb(advanceIcon) == 0x21d759, "live game view refreshes technology image after trusted import");
            Capture("technology-imported", view, advanceIcon); cancelAdvance(); advances.Load(); view.Tick(resume: false);
            scope.SelectedItem = "Improvement and wonder rules";
            var improvements = view.GetLogicalDescendants().OfType<ImprovementRuleEditorPanel>().Single();
            var (currentBuilding, cancelBuilding) = OpenAssetRules(owner, RuleAssetParent.Improvement); improvements.Load(); view.Tick(resume: false);
            var buildingIcon = (RuleIconControl)improvements.Controls["icon"];
            foreach (int item in new[] { 1, 38, 39, 66 })
            {
                ((ComboBox)improvements.Controls["improvement"]).SelectedIndex = item; Dispatcher.UIThread.RunJobs();
                Require(Blue(buildingIcon) == 99 + item, "rule editor maps improvement/wonder boundary to its own icon");
            }
            ((ComboBox)improvements.Controls["improvement"]).SelectedIndex = 0; Dispatcher.UIThread.RunJobs();
            Require(!buildingIcon.IsVisible && buildingIcon.Pixels is null, "improvement row zero has no synthetic icon");
            ((ComboBox)improvements.Controls["improvement"]).SelectedIndex = 66; Dispatcher.UIThread.RunJobs(); Capture("wonder", view, buildingIcon);
            Import(currentBuilding(), 0xf1513c, 66); improvements.Load(); view.Tick(resume: false);
            Require(Rgb(buildingIcon) == 0xf1513c, "live game view refreshes the selected wonder after bulk import");
            cancelBuilding(); improvements.Load(); view.Tick(resume: false);
            string accepted = owner.Graphics!.Identity; Directory.Delete(home, true);
            Require(owner.Save() == CoreSaveStatus.Success, "rule icon resources save after source removal");
            byte[] saved = File.ReadAllBytes(owner.SavePath);
            window.Close(); Dispatcher.UIThread.RunJobs();
            using var restored = DesktopSinglePlayerPersistence.Load(saved, saves, new(), null, null, CancellationToken.None, null, null)!;
            using var restoredPainter = new MapPainter(atlas, fonts);
            var restoredView = new SinglePlayerView(restored, new(), restoredPainter, false, ruleEditor: restored.RuleEditor, improvementEditor: restored.ImprovementEditor, iconAtlas: atlas);
            restoredView.Activate();
            var (_, cancelRestored) = OpenAssetRules(restored, RuleAssetParent.Advance);
            var restoredPanel = restoredView.GetLogicalDescendants().OfType<AdvanceRuleEditorPanel>().Single(); restoredPanel.Load(); restoredView.Tick(resume: false);
            Require(Rgb((RuleIconControl)restoredPanel.Controls["icon"]) == 0xf1513c, "cold restore displays captured technology pixels and the shared ICONS palette"); cancelRestored();
            Require(restored.Save() == CoreSaveStatus.Success && DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(restored.SavePath)).Resources.Graphics.Identity == accepted && !Directory.Exists(home),
                "cold rule icon resave retains resources without opening source folders");

            void Import(RuleAssetRequest request, uint color, int count)
            {
                palette[13] = color;
                var bmp = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), palette).EncodeBmp();
                var result = owner.RuleAssetImporter!.Apply(new(request, "ICONS.BMP", new(bmp), true));
                Require(result.Receipt.Accepted && result.Imported == count, "rule icon display uses a confirmed owner import");
            }
        });
        var source = new RuleIconSource(atlas); source.Select(MapArtSelection.ApplyAccepted(null, initial));
        var target = new CityTarget(new(1), new(1));
        var report = new CityManagementReport(target, new(1), "Icon city", new(2, 2), 3, 4, false, false, false,
            new(6, 6, 20, 0, 0, 3, 0, 0, 4, 0, 0, 2, 2, 0), new(5, 5, 0, 10), new(1, 0, 0, new([])),
            new(-39, "First wonder", 3, 40, 13, false, false, false), new([]),
            new([new(1, "Palace", 0, false), new(38, "Last improvement", 1, false), new(39, "First wonder", 0, false), new(66, "Last wonder", 0, true)]),
            new([]), new([]), new([]), new([]), new([]));
        SceneLayouts(stock, report, root, checks);
        var readOnly = new CityReportView(); readOnly.Show(report, source);
        Require(Blue(Find(readOnly, "city-report.production.icon")) == 138, "read-only city production resolves the negative wonder item");
        foreach (int item in new[] { 1, 38, 39, 66 }) { Require(Blue(Find(readOnly, "city-report.facility." + item)) == 99 + item, "read-only city facility resolves its positive item"); }
        int submitted = 0;
        var city = new CityManagementView((command, cityTarget, args) =>
        {
            Require(command == SinglePlayerSession.Sell && cityTarget == target && args.Single().Value is CommandValue.Integer { Value: 38 }, "icon rows preserve the authorized sell command and target"); ++submitted;
        }, () => { });
        city.Show(report, true, true, "", null, source);
        var cityWindow = new Window { Width = 700, Height = 650, Content = city }; cityWindow.Show(); Dispatcher.UIThread.RunJobs();
        var destination = new CityTarget(new(2), new(2));
        var roster = new LiveRecords<OwnCity>(new(new(1), new(1), 1, report.Owner), new([
            new(target.Slot, target.Token, report.Position, report.Name, 3, 0, 0, 0),
            new(destination.Slot, destination.Token, new(4, 2), "Next city", 2, 0, 0, 0)]));
        var previous = (Button)city.Controls["previous"];
        city.Show(null, true, false, "", null, source, pending: destination, roster: roster);
        Require(city.IsVisible && city.Heading!.Contains(report.Name) && !previous.IsEffectivelyEnabled,
            "city navigation keeps the outgoing report visible and inert while awaiting the destination");
        city.Show(report with { City = destination, Name = "Next city" }, true, true, "", null, source);
        Require(city.IsVisible && city.Heading!.Contains("Next city") && city.Controls["next"].IsEffectivelyEnabled,
            "prepared city replaces the previous report without closing the window");
        city.Show(null, true, false, "", null, source, pending: target,
            roster: roster with { Observation = roster.Observation with { Observer = new(2) } });
        Require(!city.IsVisible, "an observer change cannot retain the outgoing city while cycling");
        city.Show(report, true, true, "", null, source);
        ((TabItem)city.Controls["production-tab"]).IsSelected = true;
        Require(Blue(Find(city, "city-management.production.icon")) == 138, "owned city production displays its wonder icon");
        var oldSell = (Button)city.Controls["sell.38"]; ((TextBox)city.Controls["name"]).Text = "Keep draft";
        CaptureCity("city-accepted");
        palette[14] = 0x3377aa; byte[] baselineBytes = new ClassicAssetSheet(Enumerable.Repeat((byte)14, 640 * 480).ToArray(), palette).EncodeBmp();
        string baselinePath = Path.Combine(root, "ICONS.BMP");
        File.WriteAllBytes(baselinePath, baselineBytes);
        var original = ClassicArtwork.Capture(root, Path.Combine(root, "pictures"));
        var environment = new DesktopNativeEnvironment(home, home, saves, ClassicTextSnapshotCodec.Encode(resources.Text),
            new(), [], new(new(0, 0), null))
        { Artwork = original, Graphics = initial };
        var encoded = DesktopNativeReplayCodec.EncodeEnvironment(environment);
        File.Delete(baselinePath);
        var decoded = DesktopNativeReplayCodec.DecodeEnvironment(encoded);
        var baseline = decoded.Artwork!.Selection;
        Require(encoded.AsSpan().StartsWith("OC2ENV09"u8) && baseline.Sources.SequenceEqual(original.Selection.Sources)
            && baseline.Image("advance/0") is not null && decoded.Graphics.Family("ICONS") is not null,
            "native replay keeps sheet, illustrations and accepted editor archive separate");
        source.Select(baseline);
        Require(source.AdvanceArt(0, "Advanced Flight", 4, 3) is null && source.WonderArt(0, "Pyramids") is null,
            "scenario graphics take priority over named illustrations");
        readOnly.Show(report, source); city.Show(report, true, true, "", null, source);
        Require(Rgb(Find(readOnly, "city-report.facility.38")) == 0x3377aa && Rgb(Find(city, "city-management.facility.38")) == 0x3377aa,
            "same immutable city report refreshes when icon selection changes");
        Require(((TextBox)city.Controls["name"]).Text == "Keep draft", "icon refresh preserves an edited city name");
        oldSell.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Require(submitted == 0, "old icon row cannot submit after presentation replacement");
        ((Button)city.Controls["sell.38"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Require(submitted == 1, "current icon row retains its sell control");
        CaptureCity("city-baseline");
        var unchanged = Find(city, "city-management.facility.38"); city.Show(report, true, true, "", null, source);
        Require(ReferenceEquals(unchanged, Find(city, "city-management.facility.38")), "unchanged report and art reuse city controls");
        source.Select(null); city.Show(report, true, true, "", null, source);
        Require(ReferenceEquals(Find(city, "city-management.facility.38").Pixels, source.Building(38)), "removing custom icons restores pinned stock art");
        CaptureCity("city-stock");
        ((Button)city.Controls["view"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        CaptureCity("city-panorama");
        var panorama = city.Panorama ?? throw new InvalidOperationException("City view did not open");
        var art = panorama.GetLogicalDescendants().OfType<RuleIconControl>().Select(icon => icon.Pixels).ToArray();
        Require(art.Contains(source.Artwork("resource/cv.dll/gifs/350")) && art.Contains(source.Artwork("city/buildings.palace"))
            && art.Contains(source.Artwork("city/wonders.pyramids")) && art.Contains(source.Artwork("city/wonders.cure-for-cancer")),
            "City View paints its site, palace, first and final wonders");
        var coast = CityArtwork.Compose(report with { Facilities = new([new(8, "Walls", 0, false), new(30, "Harbor", 0, false), new(1, "Palace", 0, false)]) },
            source, new(new([]), new([])) { Site = CitySite.Coast });
        var layers = coast.Children.OfType<RuleIconControl>().ToArray();
        Require(layers.Last().Pixels == source.Artwork("city/city-panorama.gate")
            && Canvas.GetLeft(layers.Single(l => l.Pixels == source.Artwork("city/buildings.harbor"))) > 950
            && Canvas.GetLeft(layers.Single(l => l.Pixels == source.Artwork("city/buildings.palace"))) < 900,
            "coast keeps harbor on water, palace on land and gate in front of walls");
        panorama.ReturnButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(!city.Viewing && submitted == 1, "return from panorama issues no command");
        var fallback = new CityPanorama(report, null, null, () => { });
        Require(!fallback.GetLogicalDescendants().OfType<IllustratedScene>().Any(), "City View remains available without a graphics package");
        readOnly.Show(null, source); city.Conceal(); Require(readOnly.Children.Count == 0 && !city.IsVisible, "concealing city information clears its icon rows");
        cityWindow.Close(); Dispatcher.UIThread.RunJobs();

        void Capture(string name, Control control, Control focus)
        {
            focus.BringIntoView(); Dispatcher.UIThread.RunJobs();
            using var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)); bitmap.Render(control); bitmap.Save(Path.Combine(root, name + ".png"), PngBitmapEncoderOptions.Default);
        }
        void CaptureCity(string name)
        { Dispatcher.UIThread.RunJobs(); using var bitmap = new RenderTargetBitmap(new(700, 650), new(96, 96)); bitmap.Render(city); bitmap.Save(Path.Combine(root, name + ".png"), PngBitmapEncoderOptions.Default); }
        static RuleIconControl Find(Control root, string id) => root.GetLogicalDescendants().OfType<RuleIconControl>().Distinct().Single(c => AutomationProperties.GetAutomationId(c) == id);
        static int Blue(RuleIconControl icon) => icon.Pixels is { } p ? p.Pixels[2] : -1;
        static uint Rgb(RuleIconControl icon) => icon.Pixels is { } p ? ((uint)p.Pixels[0] << 16) | ((uint)p.Pixels[1] << 8) | p.Pixels[2] : 0;
        static ClassicIndexedSprite Solid(byte color) => new(36, 20, 7, Enumerable.Repeat(color, 720).ToArray());
        void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } checks.Add(message); }
    }
}
