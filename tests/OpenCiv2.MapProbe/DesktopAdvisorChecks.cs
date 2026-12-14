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
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>P07 actual command preparation, read-only presentation and private lifecycle.
/// Authored regression fixtures, not original-game observations.</summary>
internal static partial class DesktopAdvisorChecks
{
    // The fixture deletes a city without deleting a unit or performing network work.
    private sealed class NoUnitDeletion : IUnitDeletionEffects, IUnitLossEffects
    {
        public void UnitRemoved(MapPoint position) => throw new InvalidOperationException();
        public void RefreshHomeCity(int city) => throw new InvalidOperationException();
        public void CheckCivilization(int owner, int killer) => throw new InvalidOperationException();
        public void SynchronizeDeletion(MapPoint position, CitySlot? home) => throw new InvalidOperationException();
        public void UnitsChangedAt(MapPoint position) => throw new InvalidOperationException();
        public void RedrawTile(MapPoint position) => throw new InvalidOperationException();
        public void SynchronizeLoss(MapPoint? redraw) => throw new InvalidOperationException();
    }
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output); int checks = NativeCityNoticeActions(atlas, fonts, output) + ClassicMenuActions(atlas, fonts, output) + NativeMenuActions(atlas, fonts, output) + StockRulesActions(atlas, fonts, output) + NativeProductionTextActions(atlas, fonts, output) + NativeUnitActionTextActions(atlas, fonts, output) + ProductionAdviceActions(atlas, fonts, output) + NativeCityContentActions(atlas, fonts, output);
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        Presentation();
        string referenceRoot = Path.Combine(Path.GetTempPath(), "oc2-foreign-reference-" + Guid.NewGuid().ToString("N"));
        ClassicGameplayResources referenceResources;
        Directory.CreateDirectory(referenceRoot);
        try
        {
            File.WriteAllText(Path.Combine(referenceRoot, "DESCRIBE.TXT"), DesktopEncyclopediaFixture.Describe.Replace(
                "@@ADVANCE_INDEX\n0\n-2\n", "@@ADVANCE_INDEX\n0\n-1\n-2\n", StringComparison.Ordinal));
            File.WriteAllText(Path.Combine(referenceRoot, "PEDIA.TXT"), DesktopEncyclopediaFixture.Pedia);
            referenceResources = ClassicGameplayResources.Capture(new(referenceRoot), new(referenceRoot, referenceRoot, referenceRoot),
                "GAME", new(), referenceRoot, referenceRoot);
        }
        finally { Directory.Delete(referenceRoot, true); }
        FoundationSuite.WithOrdinaryOwner((game, runtime) => Check(game, runtime, "classic"));
        FoundationSuite.WithNativeEncyclopediaOwner((game, runtime) => Check(game, runtime, "native"));
        RestoredForeign(true);
        RestoredForeign(false);
        checks += ReportActions(atlas, fonts, referenceResources);
        checks += CouncilActions(atlas, fonts, output);
        checks += InvitedCouncilActions(atlas, fonts);
        checks += ClassicCouncilActions(atlas, fonts, output);
        checks += AuthoredThroneActions(atlas, fonts, output);
        checks += AuthoredEndingActions(atlas, fonts, output);
        checks += NativeEndingActions(atlas, fonts, output);
        checks += EndingMovieActions(atlas, fonts, output);
        checks += LaunchMovieActions(atlas, fonts, output);
        checks += EndingFallbackActions(atlas, fonts, output);
        checks += NativeThroneActions(atlas, fonts, output);
        checks += NativeTutorialActions(atlas, fonts);
        checks += NativeTurnNoticeActions(atlas, fonts);
        checks += NativeGovernmentActions(atlas, fonts, output);
        checks += NativeRateActions(atlas, fonts, output);
        checks += NativeResearchActions(atlas, fonts, output);
        checks += NativeResearchCompletionActions(atlas, fonts, output);
        checks += NativeForeignActions(atlas, fonts, output);
        checks += NativeAudienceActions(atlas, fonts, output);
        checks += NativeDiplomacyActions(atlas, fonts, output);
        checks += NativeEspionageActions(atlas, fonts, output);
        checks += NativeRansomActions(atlas, fonts, output);
        checks += PackageRuleActions(atlas, fonts, output);
        checks += NativePaidRevoltActions(atlas, fonts, output);
        checks += HotseatScenarioRuleActions(atlas, fonts, output);
        checks += CreditsActions(atlas, fonts, output);
        checks += TimedCouncilActions(atlas, fonts);
        checks += VideoCouncilActions(atlas, fonts, output);
        checks += WonderActions(atlas, fonts, output);
        checks += HeraldActions(atlas, fonts, output);
        foreach (int profile in new[] { 0, 1 })
            foreach (bool accepted in new[] { false, true }) RestoredHotseatForeign(profile, accepted);
        Hotseat();
        File.WriteAllText(Path.Combine(output, "desktop-advisors.json"), JsonSerializer.Serialize(new { passed = true, checks, councilVideo = Environment.GetEnvironmentVariable("OC2_TEST_COUNCIL_VIDEO") is not null }));
        File.WriteAllText(Path.Combine(output, "desktop-advisors.identity.json"), ApplicationIdentity.Read(typeof(DesktopAdvisorChecks).Assembly, typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        Console.WriteLine("Desktop advisor checks passed: " + checks);

        void RestoredHotseatForeign(int profile, bool accepted) => FoundationSuite.WithHotseatForeignOwner(profile, accepted, saved =>
        {
            using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
            using var painter = new MapPainter(atlas, fonts); var presentation = new SinglePlayerDesktopPresentation();
            var state = new HotseatDesktopState(saved, new(saved.View.Cursor, null, null, null, null, false, null, false, false),
                new(0, 0, 0, false, false, false, 0));
            using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create }, presentation,
                "unused", _ => throw new InvalidOperationException("No classic save"), () => { }, playWave: _ => { }, playMusic: _ => { });
            int saves = 0;
            owner.ConfigureNativeSave("retained-hotseat.oc2", captured =>
            {
                byte[] bytes = NativeHotseatOwnerStateCodec.Encode(captured.Engine);
                Require(bytes.AsSpan().StartsWith("OC2HOT10"u8)
                    && NativeHotseatOwnerStateCodec.Decode(bytes).PendingPlayerCommand == saved.PendingPlayerCommand,
                    "hotseat desktop native saving retains the same foreign command");
                ++saves; return CoreSaveStatus.Success;
            });
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            var foreign = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Require(!foreign.IsVisible && owner.Player is null && !owner.CanSaveNative, "restored foreign report stays concealed before authentication");
            owner.Answer(owner.Access!, true, "wrong");
            Require(!foreign.IsVisible && owner.Player is null, "wrong password cannot expose the retained foreign decision");
            owner.Answer(owner.Access!, true, "Secret"); view.Activate(); owner.MarkInstalled();
            for (int i = 0; i < 100 && !foreign.IsVisible; ++i) view.Tick(false);
            Require(foreign.IsVisible && owner.Player!.Result(saved.PendingPlayerCommand!.Value)!.Interaction is not null,
                "authenticated hotseat restore follows the retained command");
            Require(accepted ? foreign.Prompt.StartsWith("Foreign Minister") : foreign.Choices.ContainsKey(6),
                "accepted attitude input advances once; unanswered input retains the original choice");
            var world = NativeWorldCodec.Encode(fixture.TargetRuntime.World, fixture.TargetRuntime.Process);
            var random = fixture.TargetRuntime.GameplayRandom.Capture();
            Require(owner.SaveNative() == CoreSaveStatus.Success && saves == 1, "restored hotseat report saves through the desktop port");
            for (int i = 0; i < 3; ++i) view.Tick(false);
            Require(world.AsSpan().SequenceEqual(NativeWorldCodec.Encode(fixture.TargetRuntime.World, fixture.TargetRuntime.Process))
                && random == fixture.TargetRuntime.GameplayRandom.Capture(), "hotseat save and repaint preserve world and RNG");
            if (!accepted) { Click(foreign.Choices[6]); view.Tick(false); }
            Click(foreign.Choices[-1]); view.Tick(false);
            Require(!foreign.IsVisible && owner.CanCaptureNative && owner.CaptureNative().Engine.PendingPlayerCommand is null,
                "desktop retires the completed foreign command and retains a savable hotseat owner");
            window.Close();
        });

        void RestoredForeign(bool ordinary) => FoundationSuite.WithRestoredForeignOwner(ordinary, (game, runtime, command) =>
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation) { FollowOnAttach = command };
            if (ordinary)
            {
                owner.ConfigureNativeSave("foreign.oc2save", saved =>
                {
                    var bytes = NativeSinglePlayerOwnerStateCodec.Encode(saved);
                    Require(bytes.AsSpan().StartsWith("OC2ONE11"u8), "desktop save retains pending Foreign Minister command");
                    _ = NativeSinglePlayerOwnerStateCodec.Decode(bytes);
                    return CoreSaveStatus.Success;
                }, primary: true);
            }
            var view = new SinglePlayerView(owner, presentation, painter, false, iconAtlas: atlas) { Background = Brushes.White };
            var window = new Window { Width = 1100, Height = 850, Content = view };
            view.AttachAutomation(null);
            window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate(); view.Tick(false);
            var foreign = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Require(foreign.IsVisible && foreign.Choices.ContainsKey(6), "restored owner displays the retained attitude decision on attachment");
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture();
            if (ordinary)
            {
                Require(owner.CanSave && owner.CanSaveNative, "desktop native saving is enabled during restored report");
                Require(owner.SaveNative() == CoreSaveStatus.Success, "desktop native save encodes the pending command");
            }
            for (int i = 0; i < 3; ++i) { view.Tick(false); Dispatcher.UIThread.RunJobs(); }
            Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture(),
                "attaching, saving and repainting a retained report do not appraise or draw RNG");
            Click(foreign.Choices[6]); view.Tick(false);
            Require(foreign.IsVisible && foreign.Prompt.StartsWith("Foreign Minister"), "restored attitude reply returns to captured chooser");
            Click(foreign.Choices[-1]); view.Tick(false);
            Require(!foreign.IsVisible, "restored report completes through actual desktop controls");
            window.Close();
        });

        void Check(SinglePlayerGame game, SessionRuntime runtime, string mode)
        {
            if (game.Player.OwnCities().Records.Count == 0)
            {
                var settler = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
                RunCommand(new(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
            }
            var city = game.Player.OwnCities().Records.First();
            runtime.World.Entities.Cities.At(city.Slot).Name = "Harbor";
            var labels = runtime.Process.Rules.Labels.Entries;
            while (labels.Count < 432) labels.Add(null);
            labels[0] = "BC"; labels[1] = "AD"; labels[421] = "Springtide";
            runtime.World.Globals.Year = (short)(mode == "native" ? 1201 : -4000);
            if (mode == "native") runtime.World.Scenario.YearIncrement = -1;
            var actor = game.Player.Identity.Observer.Value;
            runtime.Process.Rules.Leaders[runtime.World.Civilizations[actor].Tribe].Plural = new("unused", Custom: true);
            runtime.World.Names[actor].Tribe = "Mariners";
            foreach (ref var rival in runtime.World.Entities.Cities.Scanned)
            {
                if (!rival.Token.Occupied || rival.Owner.Value == actor)
                { continue; }
                rival.Name = "Inland";
                runtime.Process.Rules.Leaders[runtime.World.Civilizations[rival.Owner.Value].Tribe].Plural = new("unused", Custom: true);
                runtime.World.Names[rival.Owner.Value].Tribe = "Highlanders";
            }
            runtime.World.Globals.WonderCity[0] = (short)city.Slot.Value;
            runtime.World.Globals.WonderCity[7] = -2;
            var wonder = runtime.Process.Rules.Definitions.Improvements[39];
            runtime.Process.Rules.Definitions.Improvements[39] = wonder with { Identity = wonder.Identity with { Name = "Harbor monument" } };
            var presentation = new SinglePlayerDesktopPresentation();
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
            DesktopEncyclopedia.Attach(owner, () => mode == "native"
                ? throw new InvalidOperationException("Native intelligence requested classic content") : referenceResources);
            var view = new SinglePlayerView(owner, presentation, painter, false, iconAtlas: atlas) { Background = Brushes.White };
            var window = new Window { Width = 1100, Height = 850, Content = view };
            window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate();
            var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
            var category = (ComboBox)report.Controls["category"];
            var search = (TextBox)report.Controls["search"];
            var sort = (ComboBox)report.Controls["sort"];
            void OpenAdvisors() => Click(Find(view, "single-player.advisors"));
            ulong cursor = game.Player.SubmissionCursor;
            OpenAdvisors();
            Require(report.IsVisible && report.Report is null && game.Player.SubmissionCursor == cursor + 1,
                mode + " opens exactly one preparation before showing data");
            category.SelectedIndex = (int)AdvisorKind.Military;
            Require(category.SelectedIndex == (int)AdvisorKind.CityStatus && game.Player.SubmissionCursor == cursor + 1,
                "queued category callback cannot replace a pending report or its displayed category");
            Complete();
            foreach (var kind in Enum.GetValues<AdvisorKind>())
            {
                if (kind != AdvisorKind.CityStatus)
                {
                    cursor = game.Player.SubmissionCursor; category.SelectedIndex = (int)kind; Complete();
                    Require(game.Player.SubmissionCursor == cursor + 1, "category selection prepares exactly once");
                }
                Require(report.Report?.Kind == kind && ReferenceEquals(report.Report, game.Player.ObserveAdvisor(kind)?.Report),
                    mode + " displays the actual owned " + kind + " report");
                Require(report.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains(mode == "native" ? "Native february %STRING0 100" : "4000 BC", StringComparison.Ordinal) == true),
                    "report heading displays the captured annual or scenario-monthly date");
                if (kind == AdvisorKind.Wonders)
                {
                    Require(report.VisibleRows.Any(r => r.Era == 0 && r.Name == "Harbor monument" && r.Detail.Contains("Harbor"))
                        && report.VisibleRows.Any(r => r.Era == 1 && r.Detail.Contains("Destroyed")), "era groups keep occupied and destroyed wonders");
                }
                if (kind == AdvisorKind.TopCities)
                    Require(report.VisibleRows.Any(r => r.Name == "Harbor" && r.Detail.Contains("Mariners") && r.Detail.Contains("Harbor monument")),
                        "top cities display prepared civilization and custom wonder names");
                if (kind is AdvisorKind.TopCities or AdvisorKind.Attitudes)
                {
                    Require(report.GetLogicalDescendants().OfType<RuleIconControl>().Any(icon =>
                        icon.Pixels is not null && icon.Width == 15 && icon.Height == 26 &&
                        AutomationProperties.GetName(icon) is "happy" or "ordinary" or "unhappy"),
                        kind + " shows labeled compact mood portraits");
                }
                if (kind == AdvisorKind.TopCities)
                    Require(report.GetLogicalDescendants().OfType<RuleIllustrationView>().Any(), "top cities show wonder art");
                byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var rng = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                cursor = game.Player.SubmissionCursor; var prepared = report.Report;
                search.Text = "nothing matches this phrase"; sort.SelectedIndex = 2; Layout(800, 600); view.Activate();
                Require(report.VisibleRows.Count == 0 && ReferenceEquals(prepared, report.Report), "filter retains owned snapshot");
                search.Clear(); sort.SelectedIndex = 1; Layout(1100, 850); view.Activate();
                Require(before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                    && rng == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture()
                    && game.Player.SubmissionCursor == cursor, "layout/filter/sort/art refresh never calculates or submits");
                Capture(mode + "-" + kind + ".png", kind == AdvisorKind.Demographics ? 800 : 1100, kind == AdvisorKind.Demographics ? 600 : 850);
            }
            category.SelectedIndex = (int)AdvisorKind.CityStatus; Complete();
            var cityButton = report.GetLogicalDescendants().OfType<Button>().First(b => AutomationProperties.GetAutomationId(b)?.StartsWith("advisors.city.", StringComparison.Ordinal) == true);
            var previous = report.Report; cursor = game.Player.SubmissionCursor;
            Click((Button)report.Controls["refresh"]); Complete();
            Require(!ReferenceEquals(previous, report.Report) && game.Player.SubmissionCursor == cursor + 1, "explicit refresh replaces snapshot once");
            Click(cityButton); Require(report.IsVisible && !presentation.CityOpen, "captured old report button cannot open a city after refresh");
            cityButton = report.GetLogicalDescendants().OfType<Button>().First(b => AutomationProperties.GetAutomationId(b)?.StartsWith("advisors.city.", StringComparison.Ordinal) == true);
            RunCommand(new(SinglePlayerSession.PrepareCity, new([new("city", new CommandValue.City(new(city.Slot, city.Token)))])));
            cursor = game.Player.SubmissionCursor;
            Click(cityButton); Require(report.Report is null && report.VisibleRows.Count == 0 && !presentation.CityOpen
                && game.Player.SubmissionCursor == cursor, "stale callback checks live revision before city navigation");
            view.Activate(); view.Tick(false); Require(report.Report is null && game.Player.SubmissionCursor == cursor, "invalidated report does not retry automatically");
            Click((Button)report.Controls["refresh"]); Complete();
            cityButton = report.GetLogicalDescendants().OfType<Button>().First(b => AutomationProperties.GetAutomationId(b)?.StartsWith("advisors.city.", StringComparison.Ordinal) == true);
            Click(cityButton); view.Tick(false);
            Require(!report.IsVisible && report.Report is null && presentation.SelectedCity == new CityTarget(city.Slot, city.Token)
                && presentation.CityOpen, "current city button prepares exact owned city and conceals report");
            view.CloseCityForTimer(); view.Activate();
            OpenAdvisors(); Click((Button)report.Controls["close"]); view.Tick(false);
            Require(!report.IsVisible && report.Report is null, "closing pending preparation does not reopen on completion");
            OpenAdvisors();
            using (var snapshot = JsonDocument.Parse(view.Snapshot()))
            {
                var command = new CommandId(snapshot.RootElement.GetProperty("command").GetProperty("Correlation").GetProperty("Command").GetProperty("Value").GetUInt64());
                Require(game.Player.Cancel(command).Accepted, "another controller cancels pending preparation");
            }
            view.Tick(false); cursor = game.Player.SubmissionCursor; view.Tick(false);
            Require(report.IsVisible && report.Report is null && report.VisibleRows.Count == 0 && game.Player.SubmissionCursor == cursor
                && ((TextBlock)report.Controls["status"]).Text!.StartsWith("Unable to prepare report:", StringComparison.Ordinal), "cancelled preparation clears fields and never retries");
            Click((Button)report.Controls["refresh"]); Complete();
            var external = game.Player.Submit(new(SinglePlayerSession.PrepareCity, new([new("city", new CommandValue.City(new(city.Slot, city.Token)))])));
            view.Tick(false);
            Require(game.Player.Result(external.Correlation.Command)?.Status == CommandStatus.Completed && report.Report is null,
                "presentation hold permits another controller's pending command and clears the stale report");
            game.RetireCommand(external.Correlation.Command);
            Click((Button)report.Controls["close"]);
            OpenAdvisors(); Complete();
            Click(Find(view, "single-player.editor")); Require(!report.IsVisible && report.Report is null, "editor entry clears private report");
            var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); Click((Button)editor.Controls["close"]);
            int counterpart = Enumerable.Range(1, 7).First(c => c != actor && runtime.World.Globals.CivsAlive.Contains(c));
            runtime.World.Civilizations[actor].Treaties[counterpart].Contact = true;
            runtime.World.Civilizations[actor].Treaties[counterpart].Embassy = true;
            runtime.World.Civilizations[counterpart].Advances = runtime.World.Civilizations[counterpart].Advances.With(1);
            var referenceAdvance = runtime.Process.Rules.Definitions.Advances[1];
            runtime.Process.Rules.Definitions.Advances[1] = referenceAdvance with { Enabled = true };
            Click(Find(view, "single-player." + SinglePlayerSession.Foreign)); view.Tick(false); Dispatcher.UIThread.RunJobs();
            var foreign = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Require(foreign.IsVisible && foreign.Prompt.StartsWith("Foreign Minister"), mode + " opens the scoped foreign report from its toolbar");
            byte[] foreignWorld = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var foreignRandom = runtime.GameplayRandom.Capture();
            string foreignText = foreign.Prompt;
            Layout(800, 600); Layout(1100, 850); view.Tick(false);
            Require(foreign.Prompt == foreignText && foreignWorld.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                && foreignRandom == runtime.GameplayRandom.Capture(), "foreign report layout and idle preserve prepared facts and random state");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, mode + "-foreign.png"), PngBitmapEncoderOptions.Default); }
            Click(foreign.Choices[counterpart]); view.Tick(false); Dispatcher.UIThread.RunJobs();
            Require(foreign.IsVisible && foreign.Prompt.StartsWith("Intelligence:"), mode + " opens permitted embassy facts for the selected civilization");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, mode + "-intelligence.png"), PngBitmapEncoderOptions.Default); }
            var intelligenceText = foreign.Prompt;
            foreignWorld = NativeWorldCodec.Encode(runtime.World, runtime.Process); foreignRandom = runtime.GameplayRandom.Capture();
            Click(foreign.Choices[3]); view.Tick(false); Click(foreign.Choices[101]); view.Tick(false);
            Require(foreign.Reference is { IsVisible: true }, "known advance exposes its identified Civilopedia reference");
            Click(foreign.Reference!);
            var book = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
            Require(book.IsVisible && book.Page?.Topic.RuleSlot == 1,
                $"intelligence reference opens the selected advance page: visible={book.IsVisible}, page={book.Page?.Topic.Id}, error={((TextBlock)book.Controls["error"]).Text}");
            Click((Button)book.Controls["close"]);
            Click(foreign.Choices[0]); view.Tick(false); Click(foreign.Choices[0]); view.Tick(false);
            Require(foreign.Prompt == intelligenceText && foreignWorld.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                && foreignRandom == runtime.GameplayRandom.Capture(), "advance help and return preserve the captured embassy and simulation");
            Click(foreign.Choices[0]); view.Tick(false);
            Require(foreign.Prompt == foreignText, "back navigation reuses the captured contact report");
            Click(foreign.Choices[counterpart + 8]); view.Tick(false); Dispatcher.UIThread.RunJobs();
            Require(foreign.Prompt.StartsWith("Your attitude toward") && foreign.Choices.ContainsKey(8), "foreign report offers all nine attitude categories");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, mode + "-attitude.png"), PngBitmapEncoderOptions.Default); }
            Click(foreign.Choices[6]); view.Tick(false);
            Require(runtime.World.Civilizations[actor].Attitude[counterpart] == 82 && foreign.Prompt.StartsWith("Foreign Minister"),
                "accepted attitude uses the specified mapped value and refreshes the report");
            runtime.World.Events.Collection.Reset(); runtime.World.Events.Loaded = true;
            var veto = runtime.World.Events.Collection.Append();
            veto.Values = new()
            {
                Trigger = EventTrigger.Negotiation,
                WhoCiv = actor,
                WhomCiv = counterpart,
                TalkerType = 4,
                ListenerType = 4,
                DenyNegotiation = true,
                Actions = new() { Text = true, ChangeMoney = true },
                MoneyReceiverCiv = actor,
                MoneyAmount = 11
            };
            veto.SetString(4, new("The scenario bars this audience."));
            runtime.World.Civilizations[actor].Treaties[counterpart].Contact = false;
            runtime.World.Civilizations[counterpart].Treaties[actor].Contact = false;
            int gold = runtime.World.Civilizations[actor].Gold;
            Click(foreign.Choices[16 + counterpart]); view.Tick(false);
            Require(foreign.Prompt == "The scenario bars this audience." && runtime.World.Civilizations[actor].Gold == gold + 11
                && !runtime.World.Civilizations[actor].Treaties[counterpart].Contact,
                mode + " Contact runs retained scenario effects before publishing Contact");
            Click(foreign.Choices[0]); view.Tick(false);
            Require(foreign.Prompt == "Scenario rules prohibit this negotiation.", "denied Contact displays its private explanation");
            Layout(1100, 850);
            Require(foreign.Choices[0].Bounds.Height > 0 && foreign.Choices[0].Bounds.Width > 0, "veto dismissal has a visible hit region");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, mode + "-contact-veto.png"), PngBitmapEncoderOptions.Default); }
            Click(foreign.Choices[0]); view.Tick(false);
            Require(!foreign.IsVisible && !runtime.World.Civilizations[actor].Treaties[counterpart].Contact
                && !runtime.World.Diplomacy.AiMeetingActive, "veto exits the report without starting a meeting");
            runtime.World.Events.Loaded = false;
            runtime.World.Civilizations[actor].Treaties[counterpart] = runtime.World.Civilizations[counterpart].Treaties[actor] =
                new() { Contact = true, Alliance = true, Peace = true };
            runtime.World.Civilizations[counterpart].Attitude[actor] = 0;
            runtime.World.Civilizations[counterpart].DiploRequestCount = 0;
            runtime.World.Civilizations[actor].Gold = 200; runtime.World.Civilizations[counterpart].Gold = 300;
            runtime.World.Multiplayer.Saved.AutoplayActive = false;
            Click(Find(view, "single-player." + SinglePlayerSession.Foreign)); view.Tick(false);
            Click(foreign.Choices[16 + counterpart]); view.Tick(false);
            for (int i = 0; i < 100 && foreign.IsVisible && !foreign.Prompt.StartsWith("Speak with"); ++i)
            { Click(foreign.Choices.TryGetValue(0, out var dismiss) ? dismiss : foreign.Choices.First().Value); view.Tick(false); }
            Require(foreign.IsVisible && foreign.Prompt.StartsWith("Speak with"), mode + " Contact opens the actual diplomacy conversation");
            Layout(1100, 850);
            Require(foreign.Choices[8].Bounds.Height > 0 && foreign.Choices[8].Bounds.Width > 0, "gift action has a laid-out hit region");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, mode + "-contact-conversation.png"), PngBitmapEncoderOptions.Default); }
            Click(foreign.Choices[8]); view.Tick(false); Click(foreign.Choices[2]); view.Tick(false);
            int amount = foreign.Choices.Keys.First(value => value > 0);
            gold = runtime.World.Civilizations[actor].Gold; int recipientGold = runtime.World.Civilizations[counterpart].Gold;
            Click(foreign.Choices[amount]); view.Tick(false);
            Require(foreign.Prompt.StartsWith("Speak with") && runtime.World.Civilizations[actor].Gold == gold - amount
                && runtime.World.Civilizations[counterpart].Gold == recipientGold + amount, "desktop gift commits the actual treasury transfer");
            Click(foreign.Choices[0]); view.Tick(false);
            Require(!foreign.IsVisible && !runtime.World.Diplomacy.AiMeetingActive, "ending Contact releases the private conversation");
            // Publish real C01 mutations while the report is open, as another controller can do.
            for (int pass = 0; pass < 2; ++pass)
            {
                OpenAdvisors(); Complete();
                Click(Find(report, $"advisors.city.city.{city.Slot.Value}.{city.Token.Value}"));
                view.Tick(false);
                var delayed = Find(view, "city-management.refresh");
                Require(presentation.CityOpen && delayed.IsEffectivelyVisible, mode + " opens owned city before mutation");
                cursor = game.Player.SubmissionCursor;
                var world = runtime.World;
                if (pass == 0)
                    CityTransfer.Transfer(world, city.Slot, actor, counterpart);
                else
                {
                    var rules = runtime.Process.Rules.Definitions;
                    var budget = new StackBudget(1_000_000, 64);
                    var stacks = new StackOperations(world, budget);
                    var effects = new NoUnitDeletion();
                    var loss = new UnitLoss(world, rules, stacks, new(world, rules, stacks), new(world, rules, budget, effects), effects);
                    new CityRemoval(world, rules, stacks, loss, removed => Require(removed == new CityTarget(city.Slot, city.Token), "deleted displayed city")).Delete(city.Slot.Value);
                }
                // Keep automatic F04 advancement separate from the delayed control submission.
                runtime.Publish(); view.Tick(false);
                Require(!presentation.CityOpen && presentation.SelectedCity is null && !delayed.IsEffectivelyVisible,
                    mode + " clears city after " + (pass == 0 ? "transfer" : "deletion"));
                Click(delayed); view.Tick(false);
                Require(game.Player.SubmissionCursor == cursor && game.Player.OwnCities().Records.All(c => c.Slot != city.Slot),
                    "stale city refresh cannot act on lost slot");
                if (pass == 0)
                {
                    ref var transferred = ref world.Entities.Cities.At(city.Slot);
                    var originalMask = transferred.KnownTo;
                    var originalScored = world.Globals.Status.Scored;
                    world.Globals.Status.Scored = false;
                    transferred.KnownTo = originalMask.With(actor);
                    runtime.Publish(); view.Tick(false);
                    var results = view.GetLogicalDescendants().OfType<ListBox>().Single(list => AutomationProperties.GetAutomationId(list) == "single-player.find.locations");
                    int Harbor() => results.Items.Cast<string>().ToList().FindIndex(label => label.StartsWith("Harbor (", StringComparison.Ordinal));
                    // Temporary second row to exercise identical names without changing map occupancy.
                    var pool = world.Entities.Cities;
                    int end = pool.End;
                    var extra = new CitySlot((ushort)end);
                    var reservedCity = pool.At(extra);
                    pool.At(extra) = transferred with { Position = new(transferred.Position.X + 2, transferred.Position.Y), Token = new(1234) };
                    pool.SetEnd(end + 1);
                    Click(Find(view, "single-player.find"));
                    var duplicates = results.Items.Cast<string>().Where(label => label.StartsWith("Harbor (", StringComparison.Ordinal)).ToArray();
                    Require(duplicates.Length == 2 && duplicates[0] != duplicates[1], "same-name cities include distinguishing locations");
                    results.SelectedIndex = results.Items.IndexOf(duplicates[1]);
                    Click(Find(view, "single-player.find.center"));
                    Require(presentation.Cursor == pool.At(extra).Position, "second duplicate centers the selected location");
                    pool.SetEnd(end);
                    pool.At(extra) = reservedCity;
                    Click(Find(view, "single-player.find"));
                    results.SelectedIndex = Harbor();
                    Require(results.SelectedIndex >= 0 && Find(view, "single-player.find.center").IsEnabled && !Find(view, "single-player.find.open").IsEnabled,
                        mode + " known foreign city permits centering only");
                    transferred.KnownTo = originalMask.With(actor, false);
                    runtime.Publish(); view.Tick(false);
                    Require(results.ItemCount == 0, "lost knowledge clears the picker");
                    Click(Find(view, "single-player.find"));
                    Require(Harbor() < 0, "reopening cannot reveal a forgotten city");
                    if (results.IsVisible && results.ItemCount != 0) Click(Find(view, "single-player.find.cancel"));
                    world.Globals.Status.Scored = true;
                    runtime.Publish(); view.Tick(false);
                    Click(Find(view, "single-player.find"));
                    results.SelectedIndex = Harbor();
                    Require(results.SelectedIndex >= 0 && Find(view, "single-player.find.open").IsEnabled, "scored game permits a private visit");
                    Click(Find(view, "single-player.find.open")); view.Tick(false); Dispatcher.UIThread.RunJobs();
                    Require(foreign.IsVisible && foreign.Model?.Spec.CityReport?.City == new CityTarget(city.Slot, city.Token)
                        && game.Player.ObserveCity(new(city.Slot, city.Token)) is null && !presentation.CityOpen,
                        mode + " inspection never publishes an owned report");
                    Layout(800, 600);
                    using (var bitmap = new RenderTargetBitmap(new(800, 600), new(96, 96)))
                    { bitmap.Render(view); bitmap.Save(Path.Combine(output, mode + "-visit.png"), PngBitmapEncoderOptions.Default); }
                    Click(foreign.Choices[0]); view.Tick(false);
                    Require(!foreign.IsVisible && !presentation.CityOpen, "visit returns to the map");
                    Layout(1100, 850);
                    world.Globals.Status.Scored = originalScored;
                    transferred.KnownTo = originalMask;
                    CityTransfer.Transfer(world, city.Slot, counterpart, actor);
                    runtime.Publish(); view.Tick(false);
                }
            }
            OpenAdvisors(); Complete(); window.Close();
            Require(report.Report is null && report.VisibleRows.Count == 0 && !report.IsVisible, "detaching discards private rows");

            void Complete()
            {
                for (int i = 0; i < 1000 && report.Report is null; i++) { view.Tick(false); Dispatcher.UIThread.RunJobs(); }
                Require(report.Report is not null, mode + " preparation completes: " + ((TextBlock)report.Controls["status"]).Text);
            }
            void Layout(int width, int height)
            { window.Width = view.Width = width; window.Height = view.Height = height; view.Measure(new(width, height)); view.Arrange(new(0, 0, width, height)); view.UpdateLayout(); Dispatcher.UIThread.RunJobs(); }
            void Capture(string name, int width, int height)
            {
                Layout(width, height);
                var close = report.Controls["close"]; var point = close.TranslatePoint(new(0, 0), view)!.Value;
                Require(point.X >= 0 && point.X + close.Bounds.Width <= width && point.Y >= 0 && point.Y + close.Bounds.Height <= height
                    && report.Controls["scroll"].Bounds.Height > 0, "report actions and rows remain accessible in viewport");
                using var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96)); bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
            }
            void RunCommand(CommandRequest request)
            {
                var result = game.Player.Submit(request);
                for (int i = 0; i < 100000 && !result.Status.Terminal(); i++)
                {
                    if (result.Interaction is { } ask)
                    {
                        int reply = ask.Spec.TextInput?.SubmitChoice ?? ask.Spec.DefaultChoice ?? ask.Spec.Choices[0];
                        if (ask.Spec.TextInput is { } text) game.Player.Reply(ask.Id, reply, text.InitialText); else game.Player.Reply(ask.Id, reply);
                    }
                    game.AdvanceOne(); result = game.Player.Result(result.Correlation.Command)!;
                }
                Require(result.Status == CommandStatus.Completed, "fixture command: " + result.Code); game.RetireCommand(result.Correlation.Command);
            }
        }
        void Presentation()
        {
            var heading = new AdvisorHeading(new(1), "Test nation", "Ruler", "Test", "Republic", -4000);
            var first = new CityTarget(new(1), new(11)); var second = new CityTarget(new(2), new(22));
            CityTarget? opened = null; int requests = 0;
            var report = new AdvisorView(new(atlas), _ => ++requests, target => opened = target, () => { }, _ => { }, _ => { });
            var window = new Window { Width = 800, Height = 600, Content = report }; window.Show();
            report.Show(new CityStatusReport(heading, new([new(first, "Same city", -1, -2, -3, 4, "Guard", 27, -7),
                new(second, "Same city", 1, 2, 3, -39, "Custom wonder", 9, 120)]))); Dispatcher.UIThread.RunJobs();
            Require(report.VisibleRows[0].Detail.Contains("-1") && report.VisibleRows[0].Detail.Contains("27/-7")
                && report.VisibleRows[1].Art == new RuleIllustration(RuleIllustrationKind.Building, 39), "signed yields/costs and custom production retain exact values");
            ((ComboBox)report.Controls["sort"]).SelectedIndex = 2;
            Click(Find(report, "advisors.city.city.2.22")); Require(opened == second && requests == 0, "same-name sorted city uses slot and token");
            // A fresh report after a production edit must not jump back to the top.
            var many = Enumerable.Range(1, 50).Select(i => new CityStatusRow(
                new(new((ushort)i), new(11)), $"Town {i:D2}", 1, 2, 3, 4, "Guard", 5, 10)).ToArray();
            report.Show(new CityStatusReport(heading, new(many)));
            var search = (TextBox)report.Controls["search"];
            var list = (ScrollViewer)report.Controls["scroll"];
            search.Text = "Town"; Dispatcher.UIThread.RunJobs();
            list.Offset = new(0, list.Extent.Height - list.Viewport.Height);
            Dispatcher.UIThread.RunJobs();
            var bookmark = report.SavePosition(many[0].City);
            Require(bookmark.Offset.Y > 0 && report.VisibleRows[^1].Name == "Town 01", "scrolled descending status list reaches first slot");
            report.Conceal();
            many[0] = many[0] with { ProductionName = "Scout" };
            report.Show(new CityStatusReport(heading, new(many)));
            report.RestorePosition(bookmark);
            Dispatcher.UIThread.RunJobs();
            Require(Math.Abs(bookmark.Offset.Y - list.Offset.Y) < 2 && search.Text == "Town"
                && report.VisibleRows[^1].Detail.Contains("Scout") && requests == 0, "fresh status row retains search, ordering and scroll");
            report.Conceal();
            report.Show(new TradeAdvisorReport(heading, new([new(first, "Disorder", true, null, null)]), new([new(1, "Palace", 2, 6)]), -3, 4, 6, 20));
            Require(report.VisibleRows.Single(r => r.City is not null).Detail.Contains("Tax: Unavailable · Science: Unavailable"), "disorder never invents zero income");
            report.Show(new ScienceAdvisorReport(heading, 2, "Custom research", 50, 10, 0, null,
                new([new(1, "Same advance", 4, 3, true), new(2, "Same advance", 1, 2, false)])));
            Require(report.VisibleRows.Select(r => r.Art!.Index).Order().SequenceEqual(new[] { 6, 19 }), "known advances retain distinct classification art");
            report.Show(new DemographicsReport(heading, new(Enum.GetValues<DemographicMetric>().Select(metric => new DemographicRow(metric,
                metric == DemographicMetric.FamilySize ? 27 : 12, 2, metric == DemographicMetric.FamilySize ? new(new(2), "Other nation", 3) : null)))));
            Require(report.VisibleRows.Count == 13 && report.VisibleRows.Single(r => r.Key == "metric.9").Detail == "2.7 children · Rank 2\nLeader: Other nation · 3.0 children", "family size distinguishes actor tenths and leader whole units");
            Require(report.VisibleRows.Single(r => r.Key == "metric.1").Detail == "120,000 people · Rank 2"
                && report.VisibleRows.Single(r => r.Key == "metric.4").Detail == "12,000 sq. miles · Rank 2"
                && report.VisibleRows.Single(r => r.Key == "metric.7").Detail == "120 tons · Rank 2", "demographic units expand once");
            Require(report.VisibleRows.Where(r => r.Key != "metric.9").All(r => !r.Detail.Contains("Leader")), "absent leader fields remain absent");
            report.Unavailable("Preparation failed"); Require(report.Report is null && report.VisibleRows.Count == 0, "failure clears old private fields");
            window.Close();
        }
        void Hotseat()
        {
            using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
            using var painter = new MapPainter(atlas, fonts); var presentation = new SinglePlayerDesktopPresentation();
            var state = new HotseatDesktopState(fixture.Saved, new(fixture.Saved.View.Cursor, null, null, null, null, false, null, false, false),
                new(2, 0, 30, true, true, true, 100));
            using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create }, presentation,
                "unused", _ => throw new InvalidOperationException("No file transaction"), () => { });
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
            Require(DesktopMenuInput.Find(view, "single-player.advisors") is null && !report.IsVisible && report.Report is null, "authentication gate cannot open advisor content");
            var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
            Require(!menu.IsEffectivelyVisible, "hotseat menu is concealed before authentication");
            owner.Answer(owner.Access!, true, "Secret"); view.Activate(); owner.MarkInstalled();
            var outgoingSave = ((MenuItem)menu.Items[0]!).Items.OfType<MenuItem>().First();
            Click(Find(view, "single-player.advisors")); for (int i = 0; i < 1000 && report.Report is null; ++i) view.Tick(false);
            Require(report.Report?.Heading.Actor.Value == 1, "authenticated report belongs to restored seat: " + ((TextBlock)report.Controls["status"]).Text);
            var retained = report.Report; ulong cursor = owner.Player!.SubmissionCursor;
            for (int i = 0; i < 5; ++i) view.Tick(false);
            Require(ReferenceEquals(retained, report.Report) && owner.Player.SubmissionCursor == cursor, "open hotseat report holds input tail without recalculation");
            using (var stop = new CancellationTokenSource(1800)) Dispatcher.UIThread.MainLoop(stop.Token);
            Require(!report.IsVisible && report.Report is null && report.VisibleRows.Count == 0, "native deadline clears report without game pump");
            Require(!menu.IsEffectivelyVisible && menu.Items.Count == 0, "deadline destroys outgoing menu controls before handoff");
            for (int i = 0; i < 100000 && !(owner.CanSave && owner.Player!.Identity.Observer.Value == 2); ++i)
            {
                if (owner.Handoff is { ReadyForReply: true } handoff) owner.Answer(handoff, true, "");
                else if (owner.Access is { } access) owner.Answer(access, true, ""); else Require(owner.AdvanceOne(), "hotseat round advances");
            }
            view.Activate();
            menu.Open(); ulong incomingCursor = owner.Player!.SubmissionCursor;
            ClickMenuItem(outgoingSave); menu.Close();
            Require(owner.Player.SubmissionCursor == incomingCursor, "outgoing menu controls cannot use a fresh authenticated seat");
            Click(Find(view, "single-player.advisors")); for (int i = 0; i < 1000 && report.Report is null; ++i) view.Tick(false);
            Require(report.Report?.Heading.Actor.Value == 2, "incoming seat prepares its own report");
            Click((Button)report.Controls["close"]);
            var local = fixture.TargetRuntime.World;
            var un = local.Globals.WonderCity[WonderIds.UnitedNations];
            var marco = local.Globals.WonderCity[WonderIds.MarcoPolo];
            var difficulty = local.Globals.Difficulty;
            var starts = local.Multiplayer.Saved.ShowHumanStarts;
            bool scored = local.Globals.Status.Scored;
            local.Globals.Status.Scored = false;
            local.Globals.WonderCity[WonderIds.UnitedNations] = BuildingQueries.Unbuilt;
            local.Globals.WonderCity[WonderIds.MarcoPolo] = BuildingQueries.Unbuilt;
            local.Globals.Difficulty = Difficulty.Prince;
            local.Multiplayer.Saved.ShowHumanStarts = 0;
            local.Civilizations[2].Treaties[1].Contact = false;
            var contacts = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Click(Find(view, "single-player." + SinglePlayerSession.Foreign)); view.Tick(false);
            Require(contacts.ForeignHelp is not null && !contacts.Choices.ContainsKey(1) && !contacts.Choices.ContainsKey(17), "F3 omits an unknown human when starts are hidden");
            local.Multiplayer.Saved.ShowHumanStarts = 1;
            Click(contacts.Choices[0]); view.Tick(false);
            Require(!local.Globals.HumanPlayers.Contains(1) && !contacts.Choices.ContainsKey(1), "movement masks the other seat even with visible starts");
            // Author a two-human live mask for the P07 alternative. The ordinary
            // hotseat movement host exposes just the active human above.
            var movementHumans = local.Globals.HumanPlayers;
            local.Globals.HumanPlayers = movementHumans.With(1);
            Click(contacts.Choices[0]); view.Tick(false);
            Require(contacts.Choices.ContainsKey(1) && contacts.Choices.ContainsKey(17), "two live humans with visible starts are eligible");
            local.Multiplayer.Saved.ShowHumanStarts = 0;
            local.Globals.Difficulty = Difficulty.Chieftain;
            Click(contacts.Choices[0]); view.Tick(false);
            Require(contacts.Choices.ContainsKey(1), "Chieftain admits the human independently of the starts switch");
            Click(contacts.Choices[-1]); view.Tick(false);
            local.Globals.HumanPlayers = movementHumans;
            local.Globals.Status.Scored = scored;
            local.Globals.WonderCity[WonderIds.UnitedNations] = un;
            local.Globals.WonderCity[WonderIds.MarcoPolo] = marco;
            local.Globals.Difficulty = difficulty;
            local.Multiplayer.Saved.ShowHumanStarts = starts;
            fixture.TargetRuntime.World.Civilizations[2].Treaties[1].Contact = true;
            fixture.TargetRuntime.World.Civilizations[1].Attitude[2] = 17;
            Click(Find(view, "single-player." + SinglePlayerSession.Foreign)); view.Tick(false);
            var foreign = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Require(foreign.IsVisible && foreign.Prompt.StartsWith("Foreign Minister"), "incoming hotseat player can open the private foreign report");
            Click(foreign.Choices[9]); view.Tick(false); Click(foreign.Choices[7]); view.Tick(false);
            Require(fixture.TargetRuntime.World.Civilizations[2].Attitude[1] == 95 && fixture.TargetRuntime.World.Civilizations[1].Attitude[2] == 17,
                "hotseat attitude acceptance changes only the authenticated seat's directed value");
            var world = fixture.TargetRuntime.World;
            world.Events.Collection.Reset(); world.Events.Loaded = true;
            var reverse = world.Events.Collection.Append();
            reverse.Values = new()
            {
                Trigger = EventTrigger.Negotiation,
                WhoCiv = 1,
                WhomCiv = 2,
                TalkerType = 1,
                ListenerType = 1,
                DenyNegotiation = true,
                Actions = new() { ChangeMoney = true },
                MoneyReceiverCiv = 2,
                MoneyAmount = 999
            };
            world.Civilizations[2].Treaties[1] = world.Civilizations[1].Treaties[2] = new() { Alliance = true, Peace = true };
            world.Civilizations[1].Attitude[2] = 0; world.Civilizations[1].DiploRequestCount = 0;
            world.Multiplayer.Saved.AutoplayActive = false;
            int gold = world.Civilizations[2].Gold;
            Click(foreign.Choices[17]); view.Tick(false);
            Require(world.Civilizations[2].Treaties[1].Contact && world.Civilizations[1].Treaties[2].Contact
                && world.Civilizations[2].Gold == gold, "two-human hotseat contact follows the local branch without reversing Negotiation selectors");
            for (int i = 0; i < 100 && foreign.IsVisible && !foreign.Prompt.StartsWith("Speak with"); ++i)
            { Click(foreign.Choices.TryGetValue(0, out var dismiss) ? dismiss : foreign.Choices.First().Value); view.Tick(false); }
            Require(foreign.IsVisible && foreign.Prompt.StartsWith("Speak with"), "hotseat Contact retains the actual local audience");
            Click(foreign.Choices[0]); view.Tick(false);
            Require(!foreign.IsVisible && !world.Diplomacy.AiMeetingActive, "hotseat audience completion closes the report");
            Click(Find(view, "single-player." + SinglePlayerSession.Foreign)); view.Tick(false);
            owner.Dispose(); Require(report.Report is null && !report.IsVisible && !foreign.IsVisible, "disposal clears active private reports"); window.Close();
        }
    }
    private static Control Find(Control root, string id) => (Control?)root.GetLogicalDescendants().OfType<Button>().SingleOrDefault(b => AutomationProperties.GetAutomationId(b) == id) ?? DesktopMenuInput.Require(root, id);
    private static void Click(Control button) => DesktopMenuInput.Invoke(button);
}
