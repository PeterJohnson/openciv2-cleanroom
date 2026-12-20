using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>Implementation-generated F06 fixtures, without an original installation.</summary>
internal static class DesktopClassicSaveChecks
{
    internal static void Run(string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        using var painter = new MapPainter(null, null);
        static void Require(bool valid, string detail)
        {
            if (!valid) { throw new InvalidOperationException(detail); }
        }
        static Control? Find(Control view, string id) => view.GetLogicalDescendants().OfType<Control>()
            .SingleOrDefault(c => AutomationProperties.GetAutomationId(c) == id);
        static void Click(Control view, string id)
        {
            if (Find(view, id) is not Button { IsEffectivelyEnabled: true } button)
            { throw new InvalidOperationException("Unavailable button " + id); }
            DesktopMenuInput.Invoke(button);
        }
        static void Until(Func<bool> ready, string name)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!ready())
            {
                Dispatcher.UIThread.RunJobs();
                Thread.Sleep(5);
                if (clock.Elapsed.TotalSeconds > 15) { throw new TimeoutException(name); }
            }
        }
        void Snapshot(Window window, string name)
        {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            using var bitmap = new RenderTargetBitmap(new((int)window.Bounds.Width, (int)window.Bounds.Height), new(96, 96));
            bitmap.Render(window);
            bitmap.Save(Path.Combine(output, name + ".png"), PngBitmapEncoderOptions.Default);
        }
        string saves = Directory.CreateDirectory(Path.Combine(output, "saves")).FullName;
        string source = Directory.CreateDirectory(Path.Combine(output, "source")).FullName;
        string modified = Directory.CreateDirectory(Path.Combine(output, "modified")).FullName;
        string single = Path.Combine(source, "ordinary.sAv");
        string hot = Path.Combine(source, "seats.HOT");
        FoundationSuite.WithOrdinaryOwner((game, _) => Require(game.SaveClassic(single, new ClassicStorage(source)) == CoreSaveStatus.Success, "make SAV"));
        File.WriteAllBytes(hot, FoundationSuite.DesktopHotseatSave());

        SinglePlayerDesktopGame Load(string file, string folder = "")
        {
            var owner = LoadedGame.Start(folder, file, saves, 33, new(), CancellationToken.None);
            for (int i = 0; i < 10 && !owner.Game.NeedsInput && !owner.Stopped; i++)
            { DesktopOrdinaryReplayChecks.Command(owner.Game, new(SinglePlayerSession.Advance, new([]))); }
            return owner;
        }
        void Seats(string file, Action<HotseatDesktopGame> check, string folder = "", Action<SinglePlayerView, HotseatDesktopGame>? edit = null)
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = LoadedHotseatGame.Start(new(folder, 33, false, file, Hotseat: true), saves, presentation,
                CancellationToken.None, null, null, _ => throw new InvalidOperationException("Unexpected setup prompt"))!;
            var view = new SinglePlayerView(owner, presentation, painter, false, cancelLoad: () => { });
            var window = new Window { Width = 1200, Height = 850, Content = view };
            window.Show();
            try
            {
                bool installed = false;
                for (int i = 0; i < 1000 && !owner.Stopped; i++)
                {
                    view.Tick();
                    Dispatcher.UIThread.RunJobs();
                    if (owner.Ready && !installed) { view.AttachAutomation(null); owner.MarkInstalled(); installed = true; }
                    if (owner.CanSaveNative && owner.Player?.ObserveSinglePlayer()?.CanAct == true) { break; }
                    if (owner.Access is { } a) { owner.Answer(a, true, ""); }
                    else if (owner.Handoff is { ReadyForReply: true } h) { owner.Answer(h, true, ""); }
                }
                Require(owner.CanSaveNative, "hotseat input: " + owner.Failure);
                check(owner);
                edit?.Invoke(view, owner);
            }
            finally { window.Close(); }
        }
        string Inspect(string folder = "") => DesktopBases.Inspect(new(), scenario: source, saveBase: folder);
        Require(Inspect().StartsWith("Rules · Modern", StringComparison.Ordinal), "Modern preview");
        using var ordinary = Load(single);
        Require(ordinary.Ready && ordinary.CanSaveNative, "SAV ready");
        var stock = ordinary.RuleIdentity;
        Require(ordinary.SaveNative() == CoreSaveStatus.Success, "SAV native resave");
        var original = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(ordinary.NativeSavePath!));
        Require(original.Resources.Context.ModernBase is not null, "missing Modern base");
        byte[] envelope = ClassicGameplayResourcesCodec.Encode(original.Resources);
        Require(envelope.AsSpan().StartsWith("OC2GRC10"u8) &&
            ClassicGameplayResourcesCodec.Encode(ClassicGameplayResourcesCodec.Decode(envelope)).SequenceEqual(envelope), "Modern resource round trip");
        Require(ordinary.PrepareEncyclopediaPages()?.Topics.Count > 0, "Modern Civilopedia");
        // The inner archive still has to validate when the enclosing checksum is correct.
        envelope[^33] ^= 1;
        System.Security.Cryptography.SHA256.HashData(envelope.AsSpan(0, envelope.Length - 32), envelope.AsSpan(envelope.Length - 32));
        try { ClassicGameplayResourcesCodec.Decode(envelope); throw new InvalidOperationException("damaged Modern archive accepted"); }
        catch (InvalidDataException) { }
        Seats(hot, seats =>
        {
            Require(seats.RuleIdentity == stock, "HOT stock rules");
            Require(seats.SaveNative() == CoreSaveStatus.Success, "HOT native resave");
        });
        byte[] replay;
        byte[] expected;
        using (var recording = new DesktopReplaySegment(new string('c', 64)))
        {
            using (var live = recording.StartLoaded("", single, saves, 33, new()))
            {
                for (int i = 0; i < 10 && !live.Game.NeedsInput && !live.Stopped; i++)
                { DesktopOrdinaryReplayChecks.Command(live.Game, new(SinglePlayerSession.Advance, new([]))); }
                Require(live.Save() == CoreSaveStatus.Success, "recording resave");
                expected = File.ReadAllBytes(live.SavePath);
            }
            replay = recording.Capture();
        }
        var fixture = FoundationSuite.DesktopArtworkFixture();
        File.WriteAllText(Path.Combine(modified, "rules.txt"), fixture.Rules);
        File.WriteAllText(Path.Combine(modified, "labels.txt"), fixture.Labels);
        Require(Inspect(modified).StartsWith("Rules · Selected data folder", StringComparison.Ordinal), "explicit folder preview");
        using var custom = Load(single, modified);
        Require(custom.RuleIdentity != stock, "explicit folder");
        Seats(hot, seats => Require(seats.RuleIdentity == custom.RuleIdentity, "explicit HOT folder"), modified);
        Require(custom.SaveNative() == CoreSaveStatus.Success, "explicit folder resave");
        var explicitSave = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(custom.NativeSavePath!));
        Require(explicitSave.Resources.Context.ModernBase is null, "explicit folder stays classic");
        string localRules = Path.Combine(source, "RuLeS.TxT");
        File.WriteAllText(localRules, fixture.Rules);
        File.WriteAllText(Path.Combine(source, "CITY.TXT"), "@Romans\r\nTest Town\r\n\r\n");
        File.WriteAllText(Path.Combine(source, "CITYPREF.TXT"), "@NODEFEND\r\n");
        File.WriteAllText(Path.Combine(source, "DESCRIBE.TXT"), DesktopEncyclopediaFixture.Describe);
        File.WriteAllText(Path.Combine(source, "PEDIA.TXT"), DesktopEncyclopediaFixture.Pedia);
        string sound = Directory.CreateDirectory(Path.Combine(source, "SOUND")).FullName;
        File.WriteAllBytes(Path.Combine(sound, "BIGGUN.WAV"), DesktopEditorChecks.EventWave());
        Require(Inspect(modified).StartsWith("Rules · RULES.TXT beside the save", StringComparison.Ordinal), "local precedence preview");
        byte[] sheet = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), ClassicAssetPalette.Create()).EncodeBmp();
        File.WriteAllBytes(Path.Combine(source, "UNITS.BMP"), sheet);
        File.WriteAllBytes(Path.Combine(modified, "UNITS.GIF"), FoundationSuite.AssetInputGif());
        using var local = Load(single);
        Require(local.RuleIdentity == custom.RuleIdentity, "local rules before bundled");
        Require(local.SaveNative() == CoreSaveStatus.Success, "local native resave");
        var captured = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(local.NativeSavePath!)).Resources;
        Require(DesktopBases.Effect(captured, captured.ScenarioDirectory, "BIGGUN.WAV") is not null, "local effect");
        Seats(hot, seats => Require(seats.RuleIdentity == local.RuleIdentity, "local HOT rules"));
        Require(captured.Encyclopedia.Description(EncyclopediaKind.Advance, 0, false).Text?.Contains("Captured description", StringComparison.Ordinal) == true, "local Civilopedia");
        Require(captured.Artwork?.Selection.Sources.Any(s => s.Source == "scenario/UNITS.BMP") == true, "local unit art");
        string profile = Path.Combine(output, "profile");
        var preferences = new GraphicsPreferences(profile);
        SeamApp.GraphicsPreferences = preferences;
        var setup = new NewGameView((_, _, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException());
        var setupWindow = new Window { Width = 1100, Height = 900, Content = setup };
        setupWindow.Show();
        Dispatcher.UIThread.RunJobs();
        Click(setup, "setup.load-game");
        ((TextBox)Find(setup, "setup.load-path")!).Text = single;
        ((TextBox)Find(setup, "setup.directory")!).Text = modified;
        Click(setup, "setup.game-content");
        foreach (string key in new[] { "artwork", "sound", "rules" })
        { ((CheckBox)Find(setup, "setup.save-" + key)!).IsChecked = false; }
        Snapshot(setupWindow, "save-content");
        Click(setup, "setup.save-art");
        Until(() => !preferences.Artwork.SaveRules, "saving category choices");
        Click(setup, "setup.home");
        Require(((TextBox)Find(setup, "setup.load-path")!).Text == single &&
            ((TextBox)Find(setup, "setup.directory")!).Text == modified, "paths preserved across content screen");
        setupWindow.Close();
        var reloaded = new GraphicsPreferences(profile);
        reloaded.LoadArtwork();
        Require(reloaded.Artwork == new ArtworkPreferences { SaveArtwork = false, SaveSound = false, SaveRules = false },
            "mixed priority settings retained");
        Require(DesktopBases.Inspect(reloaded.Artwork, scenario: source, saveBase: "").StartsWith("Rules · Modern", StringComparison.Ordinal),
            "preview skips nearby rules");
        using (var mixed = Load(single))
        {
            Require(mixed.RuleIdentity == stock && mixed.BaselineArt is null, "Modern rules and art override local files");
            var live = (DesktopSessionContent)mixed.SessionContent!;
            live.Prepare(new(modified, Art: ContentMode.Classic, Articles: ContentMode.OpenCiv2)).GetAwaiter().GetResult()();
            Require(mixed.SaveNative() == CoreSaveStatus.Success, "mixed native resave");
            var loaded = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(mixed.NativeSavePath!)).Resources;
            Require(DesktopBases.Effect(loaded, loaded.ScenarioDirectory, "BIGGUN.WAV") is null &&
                loaded.Encyclopedia.ScenarioDescribePresent == true && loaded.Artwork is null &&
                live.Present(loaded).Encyclopedia.ScenarioDescribePresent == false, "temporary choices leave saved media intact");
            byte[] image = ClassicGameplayResourcesCodec.Encode(loaded);
            Require(image.AsSpan().StartsWith("OC2GRC11"u8) && image.SequenceEqual(
                ClassicGameplayResourcesCodec.Encode(ClassicGameplayResourcesCodec.Decode(image))), "category choices round trip");
        }
        Seats(hot, seats => Require(seats.RuleIdentity == stock && seats.BaselineArt is null, "HOT mixed priority"));
        string mixedPath = Path.Combine(saves, "mixed.oc2save");
        File.Copy(Path.Combine(saves, "Single-Loaded.oc2save"), mixedPath);
        var defaults = new ArtworkPreferences { SaveArticles = false };
        preferences.SelectArtwork(defaults, false).GetAwaiter().GetResult();
        using (var oversized = File.Create(Path.Combine(source, "PEDIA.TXT"))) { oversized.SetLength(4 * 1024 * 1024 + 1L); }
        using (var book = Load(single))
        {
            Require(book.RuleIdentity == custom.RuleIdentity && book.SaveNative() == CoreSaveStatus.Success, "local rules and base articles");
            var loaded = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(book.NativeSavePath!)).Resources;
            Require(loaded.Encyclopedia.Description(EncyclopediaKind.Advance, 0, false).Text?.Contains("Captured description", StringComparison.Ordinal) != true,
                "skip local Civilopedia");
            Require(DesktopBases.Effect(loaded, loaded.ScenarioDirectory, "BIGGUN.WAV") is not null, "retain local sound");
        }
        File.WriteAllText(Path.Combine(source, "PEDIA.TXT"), DesktopEncyclopediaFixture.Pedia);
        preferences.SelectArtwork(new(), false).GetAwaiter().GetResult();
        Seats(hot, _ => { }, edit: (view, seats) =>
        {
            var session = (DesktopSessionContent)seats.SessionContent!;
            void Open()
            {
                view.Tick();
                DesktopMenuInput.Invoke(DesktopMenuInput.Require(view, "single-player.options.graphics"));
                Require(Find(view, "options.field.2") is null && Find(view, "options.field.3") is CheckBox, "herald choice removed");
                ((Expander)Find(view, "options.content")!).IsExpanded = true;
                Dispatcher.UIThread.RunJobs();
            }
            ComboBox Choice(string name) => (ComboBox)Find(view, "options.content." + name)!;
            void Apply()
            {
                Click(view, "options.apply");
                Until(() => Find(view, "options.apply") is null, "apply in-game content");
            }
            var rules = seats.RuleIdentity;
            Open();
            Require(!((ComboBoxItem)Choice("art").Items[2]!).IsEnabled, "Classic needs installation");
            Choice("art").SelectedIndex = 1;
            Click(view, "options.cancel");
            Require(session.Selection.Art == ContentMode.GameDefault, "cancel keeps loaded art");
            Open();
            Choice("art").SelectedIndex = Choice("sound").SelectedIndex = 1;
            Apply();
            Require(session.Selection.Art == ContentMode.OpenCiv2 && DesktopBases.Effect(session.Present(captured), captured.ScenarioDirectory, "BIGGUN.WAV") is null
                && session.Present(captured).Encyclopedia.ScenarioDescribePresent == true, "live Modern art and sound, local articles");
            Open();
            ((TextBox)Find(view, "options.content.folder")!).Text = modified;
            Until(() => ((ComboBoxItem)Choice("art").Items[2]!).IsEnabled, "validate classic folder");
            Choice("art").SelectedIndex = Choice("music").SelectedIndex = 2;
            Choice("articles").SelectedIndex = 1;
            Choice("sound").SelectedIndex = 0;
            Snapshot((Window)TopLevel.GetTopLevel(view)!, "session-content");
            Apply();
            Require(session.Artwork?.Sources.Any(s => s.Source == "installation/UNITS.GIF") == true,
                "live Classic art " + session.Selection + DesktopArtwork.Summary(session.Artwork, false, true));
            Require(session.Present(captured).Encyclopedia.ScenarioDescribePresent == false, "live Modern articles " + session.Selection);
            Require(DesktopBases.Effect(session.Present(captured), captured.ScenarioDirectory, "BIGGUN.WAV") is not null,
                "live restored sound " + session.Selection);
            Open();
            foreach (string key in new[] { "art", "sound", "music", "articles" })
            { Choice(key).SelectedIndex = 0; }
            Apply();
            Require(ReferenceEquals(session.Present(captured), captured) && seats.RuleIdentity == rules, "reset preserves the world");
        });
        string scenario = Path.Combine(source, "campaign.SAV");
        File.WriteAllBytes(scenario, fixture.Scenario);
        File.WriteAllText(Path.Combine(source, "EVENTS.TXT"),
            "@BEGINEVENTS\n@IF\nScenarioLoaded\n@THEN\nPlayWaveFile\nBELL.WAV\nJustOnce\n@ENDIF\n");
        File.WriteAllBytes(Path.Combine(sound, "BELL.WAV"), DesktopEditorChecks.EventWave());
        using (var campaign = Load(scenario))
        {
            Require(campaign.CanSaveNative && campaign.SaveNative() == CoreSaveStatus.Success, "scenario save import");
            var game = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(campaign.NativeSavePath!));
            Require(game.Resources.Waves.Any(w => w.Path.EndsWith("BELL.WAV", StringComparison.Ordinal) && w.Bytes is not null), "scenario event capture");
        }
        preferences.SelectArtwork(new() { SaveRules = false }, false).GetAwaiter().GetResult();
        File.WriteAllText(localRules, "incomplete");
        using (var selected = Load(single, modified))
        {
            Require(selected.RuleIdentity == custom.RuleIdentity && selected.SaveNative() == CoreSaveStatus.Success, "force explicit rules over broken local file");
            var saved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(selected.NativeSavePath!));
            var bad = ClassicGameplayResourcesCodec.Encode(saved.Resources);
            bad[^33] = 255;
            System.Security.Cryptography.SHA256.HashData(bad.AsSpan(0, bad.Length - 32), bad.AsSpan(bad.Length - 32));
            try { ClassicGameplayResourcesCodec.Decode(bad); throw new InvalidOperationException("unknown category flags accepted"); }
            catch (InvalidDataException) { }
            Require(saved.Resources.Context.ModernBase is null && saved.Resources.Context.Exclusions == ClassicSaveExclusions.Rules,
                "explicit base retains rule priority");
        }
        using (var selected = Load(single)) { Require(selected.RuleIdentity == stock, "force Modern over broken local file"); }
        using (var oversized = File.Create(localRules)) { oversized.SetLength(4 * 1024 * 1024 + 1L); }
        byte[] forcedReplay;
        using (var recording = new DesktopReplaySegment(new string('c', 64)))
        {
            using (var live = recording.StartLoaded("", single, saves, 33, new()))
            {
                for (int i = 0; i < 10 && !live.Game.NeedsInput && !live.Stopped; i++)
                { DesktopOrdinaryReplayChecks.Command(live.Game, new(SinglePlayerSession.Advance, new([]))); }
                Require(live.RuleIdentity == stock && live.Save() == CoreSaveStatus.Success, "record with nearby rules disabled");
            }
            forcedReplay = recording.Capture();
        }
        SeamApp.GraphicsPreferences = null;
        File.WriteAllText(localRules, fixture.Rules);
        File.WriteAllText(Path.Combine(modified, "rules.txt"), "incomplete");
        using (var layered = Load(single, modified))
        { Require(layered.RuleIdentity == local.RuleIdentity, "local rules before selected folder"); }
        File.WriteAllText(localRules, "incomplete");
        try { using var failed = Load(single); throw new InvalidOperationException("invalid rules replaced with stock"); }
        catch (RuleLoadException) { }
        Require(local.SaveNative() == CoreSaveStatus.Success, "resave after source changed");
        Directory.Move(source, source + "-away");
        Require(expected.SequenceEqual(DesktopReplaySegment.Replay(replay)), "replay after removing source");
        Require(expected.SequenceEqual(DesktopReplaySegment.Replay(forcedReplay)), "replay honors captured rules priority");
        using var mixedAgain = Load(mixedPath);
        Require(mixedAgain.RuleIdentity == stock && mixedAgain.BaselineArt is null &&
            mixedAgain.PrepareEncyclopediaPages()?.Topics.Count > 0, "reopen mixed selection without original files or profile");
        using var reopened = Load(local.NativeSavePath!);
        Require(reopened.PrepareEncyclopediaPages()?.Topics.Count > 0, "restored Civilopedia");
        Require(reopened.RuleIdentity == local.RuleIdentity && reopened.CanSaveNative, "native reopen after removal");
        Seats(Path.Combine(saves, "Hotseat-Loaded.oc2save"), restored =>
            Require(restored.RuleIdentity == stock, "HOT native reopen after removal"));
        Console.WriteLine("Classic save import checks passed");
    }
}
