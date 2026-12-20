using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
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
        void Seats(string file, Action<HotseatDesktopGame> check, string folder = "")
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
        using var local = Load(single);
        Require(local.RuleIdentity == custom.RuleIdentity, "local rules before bundled");
        Require(local.SaveNative() == CoreSaveStatus.Success, "local native resave");
        var captured = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(local.NativeSavePath!)).Resources;
        Require(DesktopBases.Effect(captured, captured.ScenarioDirectory, "BIGGUN.WAV") is not null, "local effect");
        Seats(hot, seats => Require(seats.RuleIdentity == local.RuleIdentity, "local HOT rules"));
        Require(captured.Encyclopedia.Description(EncyclopediaKind.Advance, 0, false).Text?.Contains("Captured description", StringComparison.Ordinal) == true, "local Civilopedia");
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
        File.WriteAllText(Path.Combine(modified, "rules.txt"), "incomplete");
        using (var layered = Load(single, modified))
        { Require(layered.RuleIdentity == local.RuleIdentity, "local rules before selected folder"); }
        File.WriteAllText(localRules, "incomplete");
        try { using var failed = Load(single); throw new InvalidOperationException("invalid rules replaced with stock"); }
        catch (RuleLoadException) { }
        Require(local.SaveNative() == CoreSaveStatus.Success, "resave after source changed");
        Directory.Move(source, source + "-away");
        Require(expected.SequenceEqual(DesktopReplaySegment.Replay(replay)), "replay after removing source");
        using var reopened = Load(local.NativeSavePath!);
        Require(reopened.PrepareEncyclopediaPages()?.Topics.Count > 0, "restored Civilopedia");
        Require(reopened.RuleIdentity == local.RuleIdentity && reopened.CanSaveNative, "native reopen after removal");
        Seats(Path.Combine(saves, "Hotseat-Loaded.oc2save"), restored =>
            Require(restored.RuleIdentity == stock, "HOT native reopen after removal"));
        Console.WriteLine("Classic save import checks passed");
    }
}
