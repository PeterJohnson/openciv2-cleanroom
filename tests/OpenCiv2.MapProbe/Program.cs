using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using OpenCiv2.App;
using OpenCiv2.App.Map;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.MapRendering;
using SkiaSharp;

if (args is ["--observation-replacement"])
{
    string snapshot = Path.GetTempFileName();
    try
    {
        File.WriteAllText(snapshot, "142");
        using (var reader = File.OpenRead(snapshot))
        {
            bool replaced = DesktopHost.TryPublishObservation(snapshot, "143");
            if (replaced == OperatingSystem.IsWindows() ||
                File.ReadAllText(snapshot) != (replaced ? "143" : "142"))
            { throw new InvalidOperationException("Unexpected publication with active reader."); }
        }
        if (!DesktopHost.TryPublishObservation(snapshot, "144") ||
            File.ReadAllText(snapshot) != "144" || File.Exists(snapshot + ".tmp"))
        { throw new InvalidOperationException("Latest observation was not published after release."); }
        // The previous rename may have been blocked, leaving staging open
        // for a reader when the next dispatcher tick tries to write.
        File.WriteAllText(snapshot + ".tmp", "145");
        using (var held = File.Open(snapshot + ".tmp", FileMode.Open, FileAccess.Read, FileShare.None))
        {
            if (DesktopHost.TryPublishObservation(snapshot, "146") || File.ReadAllText(snapshot) != "144")
            { throw new InvalidOperationException("Replaced an observation with busy staging."); }
        }
        if (!DesktopHost.TryPublishObservation(snapshot, "147") ||
            File.ReadAllText(snapshot) != "147" || File.Exists(snapshot + ".tmp"))
        { throw new InvalidOperationException("Publication did not recover after staging was released."); }
    }
    finally
    {
        File.Delete(snapshot + ".tmp");
        File.Delete(snapshot);
    }
    return;
}
if (args is ["--manual-save-paths"])
{
    string folder = Path.GetFullPath("Saved Games");
    foreach (string extension in new[] { ".NET", ".SAV", ".HOT", ".oc2save" })
    {
        string format = Path.Combine(folder, "default" + extension);
        string suggested = Path.Combine(folder, "is_b3960" + extension.ToLowerInvariant());
        if (ManualSaveTarget.Destination(suggested, format) != suggested ||
            ManualSaveTarget.Destination("is_b3960", format) != suggested ||
            ManualSaveTarget.Destination(format, format) != format)
        { throw new InvalidOperationException("Manual save destination changed."); }
        foreach (string invalid in new[] { "", folder + Path.DirectorySeparatorChar, "game.txt" })
        {
            try { ManualSaveTarget.Destination(invalid, format); }
            catch (ArgumentException) { continue; }
            throw new InvalidOperationException("Accepted invalid save destination.");
        }
    }
    return;
}
if (args is ["--event-audio-checks", string savePath])
{
    await DesktopEventAudioChecks.Run(savePath);
    return;
}
if (args is ["--desktop-foreign-fixture", string foreignFile, string foreignVariant] && (DesktopHutMoveFiles.CityMissionFixture(foreignVariant) || foreignVariant is "warning" or "withdraw" or "violate" or "democracy" or "demand" or "assist" or "declinehelp" or "compulsory" or "news" or "receive" or "rebuff" or "consult" or "nuclear" or "peace" or "cease" or "senate" or "pact" or "cancelpact" or "price" or "declineprice" or "tribute" or "resist" or "cede" or "withhold" or "share" or "vacant" or "unit" or "rejected" or "exchange" or "decline" or "sale" or "nosale" or "known" or "grant" or "allies" or "intervene" or "refuse" or "patience" or "audience" or "embassy" or "denied" or "veto" or "empty"))
{
    DesktopHutMoveFiles.Create(foreignFile, foreignReport: args[2]);
    return;
}
if (args is ["--captured-editor", string editorRoot, "prepare" or "edit" or "restore"])
{
    DesktopEditorChecks.CapturedEditor(Path.GetFullPath(editorRoot), args[2]);
    return;
}
if (args is ["--desktop-defense-fixture", string defenseFile, "log" or "empty" or "battle" or "spoils" or "recapture" or "partisans" or "palaceai" or "schism" or "evacuate" or "stay" or "friend" or "partner"])
{
    DesktopHutMoveFiles.Create(defenseFile, defense: args[2]);
    return;
}
if (args is ["--desktop-research-fixture", string researchFile, ..] && (args.Length == 2 || args is [_, _, "future"]))
{
    DesktopHutMoveFiles.Create(researchFile, science: true, future: args.Length == 3);
    return;
}
if (args is ["--desktop-cargo-fixture", string cargoPath, string cargoType] && cargoType is "fullarmy" or "mining" or "military" or "caravan" or "teach" or "persistent" or "king" or "heat" or "climate" or "smog" or "disaster" or "shortage" or "famine" or "limit" or "upkeep" or "riot" or "calm" or "revolt" or "festival" or "ended" or "abandon" or "withdraw" or "rival" or "near" or "monument" or "expired" or "lostwonder" or "diplomat" or "build" or "automatic" or "repeat" or "obsolete" or "lasttown" or "visit" or "empty" or "disabled" or "trade")
{
    DesktopHutMoveFiles.Create(cargoPath, cargo: cargoType);
    return;
}
if (args is ["--desktop-ship-fixture", string shipPath, string shipType] && shipType is "fleet" or "solo" or "disabled" or "empty" or "first" or "engine" or "fuel" or "habitat" or "life" or "solar" or "maxed" or "automatic" or "pending" or "arrival" or "rival" or "defeat" or "conquest" or "recall" or "destroy" or "score" or "locked" or "retire" or "quit" or "low"
                        or "scheduled" or "warning" or "limit" or "victory" or "loss" or "chronicle")
{
    DesktopHutMoveFiles.Create(shipPath, ship: shipType);
    return;
}
if (args is ["--verify-arrival", string arrivalFile, string year])
{
    DesktopHutMoveFiles.CheckArrival(arrivalFile, int.Parse(year, System.Globalization.CultureInfo.InvariantCulture));
    return;
}
if (args is ["--read-throne-save", string throneSave])
{
    DesktopHutMoveFiles.ReadThrone(throneSave);
    return;
}
if (args is ["--verify-caravan-stack", string freightBefore, string freightAfter])
{
    DesktopHutMoveFiles.CheckCaravanStack(freightBefore, freightAfter);
    return;
}
if (args is ["--compare-map-motion", string steady, string fast, string reduced])
{
    DesktopHutMoveFiles.CompareMotion(steady, fast, reduced);
    return;
}
if (args is ["--verify-opponent", string originalTurn, string nextTurn])
{
    DesktopHutMoveFiles.CheckOpponent(originalTurn, nextTurn);
    return;
}
if (args is ["--verify-encounter", string encounterFile, string outcome])
{
    DesktopHutMoveFiles.CheckEncounter(encounterFile, outcome);
    return;
}
if (args is ["--verify-airports", string liftFile])
{
    DesktopHutMoveFiles.CheckAirports(liftFile);
    return;
}
if (args is ["--verify-job", string jobFile, string jobActor, string jobName])
{
    DesktopHutMoveFiles.CheckJob(jobFile, int.Parse(jobActor, System.Globalization.CultureInfo.InvariantCulture), jobName);
    return;
}
if (args is ["--verify-stack-order", string orderFile])
{
    DesktopHutMoveFiles.CheckStackOrder(orderFile);
    return;
}
if (args is ["--desktop-throne-fixture", string throneFile, string roomVariant] && roomVariant is "pieces" or "decorations")
{
    DesktopHutMoveFiles.Create(throneFile, throne: roomVariant);
    return;
}
if (args is ["--desktop-turn-fixture", string turnFile, string flow] && flow is "wait" or "auto" or "city" or "pair" or "opponent" or "noslide" or "unseen" or "nohold")
{
    DesktopHutMoveFiles.Create(turnFile, turn: flow);
    return;
}
if (args is ["--desktop-drop-fixture", string dropFixture, string variant] && variant is "base" or "field" or "moved" or "trooper")
{
    DesktopHutMoveFiles.Create(dropFixture, drop: variant);
    return;
}
if (args is ["--desktop-order-fixture", string orderPath, "compass" or "empire" or "translated" or "links" or "gap" or "tradehome" or "rehome" or "credit" or "return" or "remove" or "worker" or "engineer" or "pillage" or "blocked" or "settle" or "last" or "join" or "crowded" or "adjacent" or "sea" or "capacity" or "zone" or "ford" or "fuel" or "wreck" or "partial" or "tribe" or "mercenaries" or "metals" or "deserted" or "hostile" or "scrolls" or "nomads" or "race" or "advice" or "poor" or "purchase" or "disorder" or "sell" or "industry" or "garrison" or "workers" or "flatborder" or "wrapborder" or "tiny" or "crowded" or "fighter" or "amphibious" or "pacifist" or "tired" or "keepgoing" or "halt" or "market" or "unseen" or "notrade" or "investigated" or "ownvisit" or "expel" or "unnamed" or "standdown" or "challenge" or "outside" or "overrule" or "reprisal" or "truce" or "stackwin" or "lostattack" or "chieftain" or "swift" or "customsound" or "badwave" or "obscured" or "reduced" or "declinespecial" or "shield" or "special" or "coast" or "port" or "unload" or "stranded" or "lift" or "intercept" or "alone" or "used" or "busy" or "nofield" or "aircraft" or "ship"])
{
    DesktopHutMoveFiles.Create(orderPath, stack: true, order: args[2]);
    return;
}
if (args is ["--desktop-stack-fixture", string stackFixture])
{
    DesktopHutMoveFiles.Create(stackFixture, stack: true);
    return;
}
if (args is ["--hut-move-fixture", string hutFixture])
{
    DesktopHutMoveFiles.Create(hutFixture);
    return;
}
if (args is ["--rule-return-checks", string ruleExported, string ruleReturned, string ruleReturnOutput])
{
    DesktopRuleInterchangeChecks.VerifyReturned(ruleExported, ruleReturned, ruleReturnOutput);
    return;
}
if (args is ["--capture-move-fixture", string captureFixture])
{
    DesktopHutMoveFiles.Create(captureFixture, capture: true);
    return;
}
if (args is ["--native-capture-text-move-fixture", string nativeCaptureTextFixture])
{
    DesktopHutMoveFiles.CreateScenario(nativeCaptureTextFixture, nativeText: true);
    return;
}
if (args is ["--scenario-capture-move-fixture", string scenarioCaptureFixture])
{
    DesktopHutMoveFiles.CreateScenario(scenarioCaptureFixture);
    return;
}
if (args is ["--scenario-capture-move-compare", string scenarioCaptureFirst, string scenarioCaptureSecond])
{
    DesktopHutMoveFiles.CompareScenario(scenarioCaptureFirst, scenarioCaptureSecond);
    return;
}
if (args is ["--hut-move-compare", string hutFirst, string hutSecond])
{
    DesktopHutMoveFiles.Compare(hutFirst, hutSecond);
    return;
}

if (args is ["--classic-save-checks", string importOutput])
{
    DesktopClassicSaveChecks.Run(importOutput);
    return;
}

if (args is ["--content-checks", string baseOutput])
{
    await DesktopBaseChecks.Run(baseOutput);
    return;
}
if (args is ["--scenario-bases", string classicFile, string bases])
{
    DesktopBaseChecks.Saved(classicFile, bases);
    return;
}
if (args is ["--media-ui-checks", string mediaUiRoot, string mediaUiOutput])
{
    DesktopMediaUiChecks.Run(mediaUiRoot, mediaUiOutput);
    return;
}

if (args is ["--media-checks", string mediaRoot, string mediaOutput])
{
    await DesktopMediaChecks.Run(mediaRoot, mediaOutput);
    return;
}

if (args is ["--encyclopedia-content-checks", string encyclopediaOutput])
{
    DesktopEncyclopediaChecks.Run(encyclopediaOutput);
    return;
}

if (args is ["--single-player-save-identity", string savedFile])
{
    var saved = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(savedFile));
    Console.WriteLine(System.Text.Encoding.UTF8.GetString(
        OpenCiv2.Formats.Content.GameRuleIdentityContent.Encode(saved.Engine.RuleIdentity)));
    return;
}

bool presentation = args.Length == 4 && args[3] is "--presentation-checks" or "--gpu-presentation-checks";
bool rendererOptions = args.Length == 4 && args[3] == "--renderer-options";
bool desktopBindings = args.Length == 4 && args[3] == "--desktop-binding-checks";
bool desktopMusic = args.Length == 4 && args[3] == "--music-ui-checks";
bool desktopEditor = args.Length == 4 && args[3] == "--editor-checks";
bool worldPackage = args.Length == 4 && args[3] is "--world-package-export-checks" or "--world-package-open-checks" or "--world-package-restore-checks" or "--world-package-revised-checks" or "--world-package-autosave-checks" or "--world-package-autosave-revised-checks";
bool ruleInterchange = args.Length == 5 && args[3] == "--rule-interchange-checks";
bool desktopEncyclopedia = args.Length == 4 && args[3] == "--encyclopedia-ui-checks";
if (args is [_, _, _, "--bundled-startup-checks" or "--bundled-autosave-checks" or "--bundled-resume-checks", string selection, string installation] && selection.Length == 3 && selection.All(c => c is 'c' or 'o' or 'd'))
{
    DesktopBundledContentChecks.Selection = selection;
    if (args[3] == "--bundled-startup-checks")
    {
        if (selection[0] == 'c') { DesktopStockMedia.InstallationArt = Path.GetFullPath(installation); }
        DesktopBase Choice(char mode) => DesktopBase.Parse(mode switch { 'o' => "openciv2", 'c' => installation, _ => "default" });
        DesktopBases.Sound = Choice(selection[1]);
        DesktopBases.Articles = Choice(selection[2]);
    }
    args = args[..4];
}
if (args is [_, _, _, "--bundled-startup-checks", string artDirectory])
{
    DesktopStockMedia.InstallationArt = Path.GetFullPath(artDirectory);
    args = args[..4];
}
bool bundledStartup = args.Length == 4 && args[3] is "--bundled-startup-checks" or "--bundled-resume-checks" or "--bundled-autosave-checks";
bool packageEditor = args.Length == 4 && args[3] is "--package-editor-checks" or "--package-editor-open-checks" or "--package-editor-step-checks" or "--package-editor-hotseat-checks" or "--package-editor-hotseat-open-checks" or "--package-editor-live-open-checks";
string? packageArt = null;
if (args is [_, _, _, "--package-startup-checks" or "--package-resume-checks" or "--generated-package-startup-checks" or "--generated-package-resume-checks", "base" or "declared"])
{
    packageArt = args[4];
    args = args[..4];
}
bool packageStartup = args.Length == 4 && args[3] is "--package-startup-checks" or "--package-resume-checks" or "--generated-package-startup-checks" or "--generated-package-resume-checks";
bool desktopAdvisors = args.Length == 4 && args[3] is "--advisor-ui-checks" or "--herald-ui-checks" or "--ending-ui-checks" or "--launch-ui-checks";
bool hotseatReplay = args.Length == 4 && args[3] == "--hotseat-replay-checks";
bool ordinaryReplay = args.Length is 5 or 6 && args[3] == "--ordinary-replay-checks";
bool desktopTimer = args.Length == 4 && args[3] == "--turn-timer-checks";
bool desktopHotseatOwner = args.Length == 4 && args[3] == "--hotseat-owner-checks";
bool desktopSingleFile = args.Length == 4 && args[3] == "--single-player-file-checks";
bool desktopHotseatFile = args.Length == 4 && args[3] is "--hotseat-file-checks" or "--hotseat-custom-file-checks";
bool desktopHotseatContinuation = args.Length == 5 && args[3] is "--hotseat-continuation-checks" or "--hotseat-interchange-checks";
bool optimizationChecks = args.Length == 5 && args[3] == "--gpu-optimization-checks";
bool samplingChecks = args.Length == 5 && args[3] == "--gpu-sampling-checks";
bool matrix = args.Length == 5 && args[3] == "--matrix";
bool experiments = args.Length == 5 && args[3] == "--gpu-experiments";
bool uploadChecks = args.Length == 4 && args[3] == "--gpu-upload-check";
bool gpuMatrix = args.Length == 5 && args[3] is "--gpu-matrix" or "--gpu-experiment-matrix";
bool performance = args.Length is 4 or 5 && args[3] is "--performance" or "--diagnostic-performance" or "--diagnostic-direct-performance";
bool replay = args.Length == 5 && args[3] is "--replay-native-map" or "--replay-native-navigation" or "--replay-gpu-map" or "--replay-gpu-experiment";
bool panOverlap = args.Length == 5 && args[3] == "--diagnostic-pan-overlap";
bool pixels = args.Length == 4 && args[3] == "--atlas-pixels";
if (args.Length != 3 && !presentation && !optimizationChecks && !samplingChecks && !rendererOptions && !desktopBindings && !desktopTimer && !desktopMusic && !desktopEditor && !ruleInterchange && !worldPackage && !desktopEncyclopedia && !desktopAdvisors && !packageStartup && !packageEditor && !bundledStartup && !ordinaryReplay && !hotseatReplay && !desktopHotseatOwner && !desktopHotseatFile && !desktopSingleFile && !desktopHotseatContinuation && !matrix && !experiments && !uploadChecks && !gpuMatrix && !performance && !replay && !panOverlap && !pixels)
    throw new ArgumentException("Usage: OpenCiv2.MapProbe ASSET_ROOT FONT_ROOT OUTPUT [--music-ui-checks | --package-editor-checks | --package-editor-open-checks | --package-editor-step-checks | --package-editor-hotseat-checks | --package-editor-hotseat-open-checks | --bundled-startup-checks | --bundled-resume-checks | --bundled-autosave-checks | --package-startup-checks | --package-resume-checks | --generated-package-startup-checks | --generated-package-resume-checks | --advisor-ui-checks | --herald-ui-checks | --ending-ui-checks | --launch-ui-checks | --encyclopedia-ui-checks | --editor-checks | --rule-interchange-checks CLASSIC_CONTENT | --world-package-export-checks | --world-package-open-checks | --world-package-restore-checks | --world-package-revised-checks | --world-package-autosave-checks | --world-package-autosave-revised-checks | --ordinary-replay-checks CLASSIC_CONTENT [RETURNED_FLAT_MAP] | --hotseat-replay-checks | --hotseat-continuation-checks FILE | --hotseat-interchange-checks CLASSIC_CONTENT_OR_HOT | --hotseat-file-checks | --hotseat-custom-file-checks | --hotseat-owner-checks | --turn-timer-checks | --desktop-binding-checks | --presentation-checks | --gpu-presentation-checks | --matrix ART_FIXTURES | --gpu-matrix ART_FIXTURES | --gpu-experiment-matrix ART_FIXTURES | --gpu-experiments RECEIPT | --gpu-upload-check | --performance [WORKLOAD] | --diagnostic-performance [WORKLOAD] | --diagnostic-direct-performance [WORKLOAD] | --replay-native-map RECEIPT | --replay-gpu-map RECEIPT | --replay-gpu-experiment RECEIPT | --diagnostic-pan-overlap RECEIPT | --atlas-pixels]");

Func<string, Stream> Root(string directory) => name => File.OpenRead(Path.Combine(directory, name));
var start = Stopwatch.GetTimestamp();
var atlas = PinnedGraphics.LoadAtlas(Root(args[0]));
double admissionMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
start = Stopwatch.GetTimestamp();
var fonts = PinnedGraphics.LoadFonts(Root(args[1]));
double fontsMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
if (desktopMusic)
{
    DesktopMusicChecks.Run(atlas, fonts, args[2]);
    return;
}
if (bundledStartup)
{
    DesktopBundledContentChecks.Run(atlas, fonts, args[2], args[3] != "--bundled-startup-checks", args[3] == "--bundled-autosave-checks");
    return;
}
if (packageEditor)
{
    DesktopPackageEditorChecks.Run(atlas, fonts, args[2], args[3] is "--package-editor-open-checks" or "--package-editor-hotseat-open-checks" or "--package-editor-live-open-checks", args[3] == "--package-editor-step-checks", args[3].Contains("hotseat", StringComparison.Ordinal), args[3] == "--package-editor-live-open-checks");
    return;
}
if (packageStartup)
{
    DesktopPackageStartupChecks.Run(atlas, fonts, args[2], args[3] is "--package-resume-checks" or "--generated-package-resume-checks", args[3].StartsWith("--generated-package", StringComparison.Ordinal), packageArt);
    return;
}
if (desktopAdvisors)
{
    if (args[3] == "--herald-ui-checks") DesktopAdvisorChecks.RunHerald(atlas, fonts, args[2]);
    else if (args[3] == "--launch-ui-checks") DesktopAdvisorChecks.RunLaunches(atlas, fonts, args[2]);
    else if (args[3] == "--ending-ui-checks") DesktopAdvisorChecks.RunEndings(atlas, fonts, args[2]);
    else DesktopAdvisorChecks.Run(atlas, fonts, args[2]);
    return;
}
if (desktopEncyclopedia)
{
    DesktopEncyclopediaViewChecks.Run(atlas, fonts, args[2]);
    return;
}
if (desktopEditor)
{
    DesktopEditorChecks.Run(atlas, fonts, args[2]);
    return;
}
if (worldPackage)
{
    DesktopWorldPackageChecks.Run(atlas, fonts, args[2], args[3] != "--world-package-export-checks", args[3] is "--world-package-restore-checks" or "--world-package-autosave-checks",
        args[3] is "--world-package-revised-checks" or "--world-package-autosave-revised-checks",
        args[3] is "--world-package-autosave-checks" or "--world-package-autosave-revised-checks");
    return;
}
if (ruleInterchange)
{
    DesktopRuleInterchangeChecks.Run(atlas, fonts, args[2], args[4]);
    return;
}
if (ordinaryReplay)
{
    DesktopOrdinaryReplayChecks.Run(args[4], args[2], atlas, fonts, args.Length == 6 ? args[5] : null);
    return;
}
if (desktopTimer)
{
    DesktopTimerChecks.Run(args[2]);
    return;
}
if (hotseatReplay)
{
    DesktopHotseatReplayChecks.Run(atlas, fonts, args[2]);
    return;
}
if (desktopHotseatOwner)
{
    DesktopHotseatOwnerChecks.Run(atlas, fonts, args[2]);
    return;
}
if (desktopSingleFile)
{
    DesktopSinglePlayerFileChecks.Run(atlas, fonts, args[2]);
    return;
}
if (desktopHotseatFile)
{
    DesktopHotseatFileChecks.Run(atlas, fonts, args[2], args[3] == "--hotseat-custom-file-checks");
    return;
}
if (desktopHotseatContinuation)
{
    if (args[3] == "--hotseat-interchange-checks")
        DesktopHotseatContinuationChecks.Exchange(atlas, fonts, args[2], args[4]);
    else
        DesktopHotseatContinuationChecks.Run(atlas, fonts, args[2], args[4]);
    return;
}
if (desktopBindings)
{
    DesktopBindingChecks.Run(atlas, fonts, args[2]);
    return;
}
if (presentation)
{
    using var context = args[3] == "--gpu-presentation-checks" ? new MapProbeGlContext() : null;
    MapPresentationChecks.Run(atlas, fonts, args[2], context?.Context);
    return;
}
if (optimizationChecks)
{
    using var gl = new MapProbeGlContext();
    GpuOptimizationChecks.Run(gl.Context, atlas, fonts, args[2], args[4], gl.Renderer, gl.Version);
    return;
}
if (samplingChecks)
{
    using var gl = new MapProbeGlContext();
    GpuSamplingChecks.Run(gl.Context, atlas, fonts, args[2], args[4]);
    return;
}
if (rendererOptions)
{
    RendererOptionChecks.Run(atlas, fonts, args[2]);
    return;
}
if (experiments)
{
    GpuMapExperiments.Run(atlas, fonts, args[4], args[2]);
    return;
}
if (uploadChecks)
{
    GpuUploadChecks.Run(atlas, fonts, args[2]);
    return;
}
if (performance)
{
    NativeMapPerformance.Run(atlas, fonts, args[2], args[3] != "--performance", admissionMilliseconds, fontsMilliseconds,
        args.Length == 5 ? args[4] : null, direct: args[3] == "--diagnostic-direct-performance");
    return;
}
if (replay)
{
    NativeMapNavigationReplay.Run(atlas, fonts, args[4], args[2], useGpu: args[3] is "--replay-gpu-map" or "--replay-gpu-experiment",
        gpuExperiment: args[3] == "--replay-gpu-experiment");
    return;
}
if (panOverlap)
{
    NativeMapPanOverlap.Run(atlas, fonts, args[4], args[2]);
    return;
}
Require(atlas.Sprites.Count == 2105 && fonts.Faces.Count == 12, "pinned catalog counts");
if (pixels)
{
    start = Stopwatch.GetTimestamp();
    var decoded = atlas.Sprites.ToDictionary(sprite => sprite.Key, sprite =>
        Convert.ToHexStringLower(SHA256.HashData(atlas.Decode(sprite.Key).Pixels)), StringComparer.Ordinal);
    var report = new
    {
        format = "openciv2-atlas-pixels/1",
        admissionMilliseconds,
        decodeAndHashMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds,
        identity = JsonDocument.Parse(ApplicationIdentity.Read(typeof(Program).Assembly)).RootElement,
        sprites = decoded
    };
    File.WriteAllText(args[2], JsonSerializer.Serialize(report) + Environment.NewLine);
    return;
}
if (matrix)
{
    NativeMapMatrix.Run(atlas, fonts, args[2], args[4]);
    return;
}
if (gpuMatrix)
{
    GpuMapMatrix.Run(atlas, fonts, args[2], args[4], experiment: args[3] == "--gpu-experiment-matrix");
    return;
}
start = Stopwatch.GetTimestamp();
long decodedPixels = 0;
foreach (var sprite in atlas.Sprites)
{
    var decoded = atlas.Decode(sprite.Key);
    Require(decoded.Width == sprite.PixelWidth && decoded.Height == sprite.PixelHeight, "catalog and decoded dimensions agree");
    decodedPixels += (long)decoded.Width * decoded.Height;
}
double decodeAllMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;

RendererLibraryChecks.Run(atlas, fonts);
using var session = new SeamSession();
var authored = new MapScene(session.Player.ObserveMap()!);
GeometryChecks(authored);
start = Stopwatch.GetTimestamp();
using var painter = new MapPainter(atlas, fonts);
double textureMilliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
var (textures, textureBytes) = painter.TextureUsage;
ValidateFrames(painter, session, authored);
FeatureArtChecks(painter, authored.Map);
Console.WriteLine($"Validated {atlas.Sprites.Count} atlas bindings, {fonts.Faces.Count} faces, geometry and raster cache lifetimes.");

var scenarios = new List<object>
{
    Measure(session, painter, "authored", 1020, 720, 1.25, 1)
};
SeedStressWorld(session);
foreach (var (name, width, height, zoom, scaling) in new[]
{
    ("half-world-1080p", 1920, 1080, 0.31, 1.0),
    ("4k-standard", 3840, 2160, 1.0, 1.0),
    ("4k-zoomed-out", 3840, 2160, 0.25, 1.0),
    ("5k-zoomed-out-2x", 5120, 2880, 0.25, 2.0),
    ("5k-half-world", 5120, 2880, 0.83, 1.0)
})
    scenarios.Add(Measure(session, painter, name, width, height, zoom, scaling));
string rasterReport = JsonSerializer.Serialize(new
{
    format = "openciv2-map-raster/1",
    platform = RuntimeInformation.OSDescription,
    architecture = RuntimeInformation.ProcessArchitecture.ToString(),
    scope = "Simulated physical-pixel workloads using the production Skia CPU raster renderer. No display, GPU, compositor or frame-pacing measurement.",
    identity = JsonDocument.Parse(ApplicationIdentity.Read(typeof(Program).Assembly)).RootElement,
    assets = new { admissionMilliseconds, fontsMilliseconds, decodeAllMilliseconds, decodedPixels, textures, textureBytes, textureMilliseconds },
    checks = new[] { "full pinned corpus", "flat and wrapped diamond edges", "object hit regions", "cached/dirty pixel equivalence",
        "scene and DPI invalidation", "obsolete scene epoch", "texture disposal", "unchanged gameplay and presentation RNG", "pinned feature art and observer-filtered joins" },
    scenarios
}, new JsonSerializerOptions { WriteIndented = true });
File.WriteAllText(args[2], rasterReport + Environment.NewLine);

static void Require(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Map check failed: {name}");
}

static void GeometryChecks(MapScene scene)
{
    var map = scene.Map;
    var flat = map with { Flat = true };
    var camera = new MapCamera(50, 40, 0.75);
    Require(camera.Hit(camera.ScreenX(-1), camera.ScreenY(1), flat) is null, "flat left");
    Require(camera.Hit(camera.ScreenX(-1), camera.ScreenY(1), map) == new MapPoint(map.Width - 1, 1), "western wrap on odd row");
    Require(camera.Hit(camera.ScreenX(map.Width), camera.ScreenY(0), map) == new MapPoint(0, 0), "eastern wrap on even row");
    Require(camera.Hit(camera.ScreenX(-2 * map.Width + 2), camera.ScreenY(2), map) == new MapPoint(2, 2), "multiple display copies resolve canonically");
    Require(camera.Hit(camera.ScreenX(0), camera.ScreenY(-1), map) == new MapPoint(0, 0), "closed north diamond tip");
    Require(camera.Hit(camera.ScreenX(0), camera.ScreenY(-1) - 0.1, map) is null, "north exterior");
    Require(camera.Hit(camera.ScreenX(0), camera.ScreenY(map.Height + 1), map) is null, "south exterior");
    Require(camera.Hit(camera.ScreenX(map.Width - 1) + 15, camera.ScreenY(1), flat) == new MapPoint(map.Width - 1, 1), "east edge inside diamond");
    Require(camera.Hit(camera.ScreenX(map.Width - 1) + 25, camera.ScreenY(1), flat) is null, "east edge outside diamond");
    var zoomed = camera.ZoomAt(camera.ScreenX(2), camera.ScreenY(2), 3);
    Require(zoomed.Hit(camera.ScreenX(2), camera.ScreenY(2), map) == new MapPoint(2, 2), "pointer anchored zoom");
    for (int y = 0; y < map.Height; y++)
        for (int x = y & 1; x < map.Width; x += 2)
            Require(camera.Hit(camera.ScreenX(x), camera.ScreenY(y), flat) == new MapPoint(x, y), "flat centre round trip");
    var unit = new MapPick(new(2, 2), MapPickKind.Unit);
    Require(scene.Pick(camera, camera.ScreenX(2), camera.ScreenY(2) - camera.Zoom * 12) == unit &&
        scene.Pick(camera, camera.ScreenX(2), camera.ScreenY(2) - camera.Zoom * 17) != unit, "Modern unit stays inside its tile");
    Require(scene.Pick(camera, camera.ScreenX(6) - 6 * camera.Zoom, camera.ScreenY(4) - 5) == new MapPick(new(6, 4), MapPickKind.City), "city art");
}

// P02 known feature joins, W01 §3 directions, P03 §5 crop identities.
static void FeatureArtChecks(MapPainter painter, MapObservation authored)
{
    var road = new ObservedTile(2, MapFeatures.Road, true, 0, false);
    var known = new ObservedTile(2, default, false, 0, false);
    var tiles = Enumerable.Repeat(known, 16).ToArray();
    var point = new MapPoint(0, 2);
    tiles[8] = road;
    tiles[4] = road; // NE.
    tiles[11] = road; // West neighbor across the horizontal seam.
    tiles[15] = road; // SW neighbor across the seam.
    tiles[12] = road with { Terrain = null }; // Hidden SE supplies no art join.
    var map = authored with { Width = 8, Height = 4, Flat = false, Tiles = new(tiles), Units = new([]), Cities = new([]) };
    Require(new MapScene(map).Connections(point, road) == new TileConnections(5, 49), "wrapped river and road joins");
    Require(new MapScene(map with { Flat = true }).Connections(point, road) == new TileConnections(1, 1), "flat river and road joins");
    Require(MapScene.Route(road with { Improvements = MapFeatures.Road | MapFeatures.Railroad }) ==
        MapFeatures.Railroad, "rail takes precedence over the road art");
    Require(MapArtCatalog.Stock.Terrain[0].FirstResource == "resource/0" &&
        MapArtCatalog.Stock.Terrain[10].SecondResource == "resource/21", "pinned resource variants");

    using var surface = SKSurface.Create(new SKImageInfo(80, 60));
    var camera = new MapCamera(40, 30, 1);
    string Render(ObservedTile tile, int batches)
    {
        long epoch = painter.SetScene(new(map with { Width = 2, Height = 1, Flat = true, Tiles = new([tile]) }));
        var stats = painter.Draw(surface.Canvas, epoch, camera, 80, 60, 1, null);
        Require(stats.Batches == batches, "feature image added to its own atlas batch");
        return Hash(surface);
    }
    string grass = Render(known, 1);
    Require(grass != Render(known with { GrasslandShield = true }, 2), "grassland shield sprite contributes pixels");
    Require(grass != Render(known with { River = true }, 2), "river sprite contributes pixels");
    Require(grass != Render(known with { Improvements = MapFeatures.Road }, 2), "road sprite contributes pixels");
    Require(grass != Render(known with { Improvements = MapFeatures.Railroad }, 2), "rail sprite contributes pixels");
    var desert = known with { Terrain = 0 };
    string desertBase = Render(desert, 1);
    var resource = Render(desert with { Resource = 1 }, 2);
    Require(desertBase != resource && resource != Render(desert with { Resource = 2 }, 2), "different resource variants");
}

static void ValidateFrames(MapPainter painter, SeamSession session, MapScene scene)
{
    var game = session.Runtime.GameplayRandom.Capture();
    var presentation = session.Runtime.PresentationRandom.Capture();
    var before = session.Runtime.World.Map.Tiles.ToArray();
    var units = session.Runtime.World.Entities.Units.Scanned.ToArray();
    var cities = session.Runtime.World.Entities.Cities.Scanned.ToArray();
    using var output = SKSurface.Create(new SKImageInfo(800, 600));
    using var expected = SKSurface.Create(new SKImageInfo(800, 600));
    var camera = MapCamera.Initial;
    long epoch = painter.SetScene(scene);
    MapDrawStats Draw(SKSurface target, MapPick? pick, double scaling = 1, long? version = null) =>
        painter.Draw(target.Canvas, version ?? epoch, camera, 400, 300, scaling, pick);
    var unit = new MapPick(new(2, 2), MapPickKind.Unit);
    var city = new MapPick(new(6, 4), MapPickKind.City);
    Require(Draw(output, unit, 2).Redraw == MapRedraw.Full, "initial render");
    string selected = Hash(output);
    Require(Draw(output, unit, 2).Redraw == MapRedraw.Cached && Hash(output) == selected, "cached pixel equivalence");
    Require(Draw(output, city, 2).Redraw == MapRedraw.Dirty && Hash(output) != selected, "dirty pixel change");
    painter.InvalidateFrame();
    Require(Draw(expected, city, 2).Redraw == MapRedraw.Full && Hash(output) == Hash(expected), "dirty equals clean full redraw");
    Require(Draw(output, city).Redraw == MapRedraw.Full, "DPI cache separation");

    var other = session.Runtime.Bind(session.Runtime.AddParticipant(new(2)), ControllerKind.Frontend);
    long next = painter.SetScene(new(other.ObserveMap()!));
    Require(Draw(output, city, version: epoch).Tiles == 0, "previous observer draw suppressed");
    var draw = Draw(output, null, version: next);
    Require(draw.Redraw == MapRedraw.Full && draw.Tiles > 0 && draw.PreparedChunks > 0, "fresh observer viewport");
    using (var empty = new MapTextures(null))
    {
        _ = empty.Get("terrain/2");
        Require(empty.Count == 1 && empty.PixelBytes > 0, "owned fallback images");
        empty.Dispose();
        empty.Dispose();
        Require(empty.Count == 0 && empty.PixelBytes == 0, "texture release");
        try { _ = empty.Get("terrain/2"); throw new InvalidOperationException("disposed textures remained accessible"); }
        catch (ObjectDisposedException) { }
    }
    Require(game == session.Runtime.GameplayRandom.Capture() && presentation == session.Runtime.PresentationRandom.Capture(), "unchanged RNG");
    Require(session.Runtime.World.Map.Tiles.SequenceEqual(before) &&
        session.Runtime.World.Entities.Units.Scanned.SequenceEqual(units) &&
        session.Runtime.World.Entities.Cities.Scanned.SequenceEqual(cities), "unchanged world after drawing");
}

static string Hash(SKSurface target)
{
    using var pixels = target.PeekPixels();
    return Convert.ToHexString(SHA256.HashData(pixels.GetPixelSpan()));
}

static void SeedStressWorld(SeamSession session)
{
    var world = session.Runtime.World;
    var geometry = new Geometry(384, 124);
    world.Map.Allocate(geometry);
    var memory = world.Map.RememberedLayer(1);
    for (int i = 0; i < geometry.Area; i++)
    {
        var point = geometry.Coordinates(i);
        world.Map.Tiles[i] = new Tile
        {
            Terrain = (Terrain)((i + point.Y) % 11),
            RevealedTo = new CivilizationSet().With(1, point.X % 13 != 0),
            River = i % 17 == 0,
            Owner = null
        };
        memory[i] = i % 17 == 0 ? MapFeatures.Road : i % 23 == 0 ? MapFeatures.Irrigation : MapFeatures.None;
    }
    world.Entities.Units.SetEnd(1600);
    for (int i = 0; i < 1600; i++)
    {
        var point = geometry.Coordinates(i * 13);
        world.Entities.Units.Storage[i] = new()
        {
            Token = new((uint)i + 100),
            Owner = new((byte)(i % 4 + 1)),
            Position = point,
            Type = new((byte)(i % 6)),
            Visibility = new CivilizationSet().With(1, i % 3 == 0)
        };
    }
    world.Entities.Cities.SetEnd(180);
    for (int i = 0; i < 180; i++)
    {
        var point = geometry.Coordinates(i * 103);
        world.Entities.Cities.Storage[i] = new()
        {
            Token = new((uint)i + 4000),
            Owner = new(1),
            Position = point,
            Name = "Riverbend",
            Size = (sbyte)(1 + i % 12)
        };
    }
    session.Runtime.Publish();
}

static object Measure(SeamSession session, MapPainter painter, string name, int width, int height, double zoom, double scaling)
{
    const int repeats = 16;
    var projection = new List<double>();
    var preparation = new List<double>();
    MapScene? scene = null;
    for (int i = 0; i <= repeats; i++)
    {
        long start = Stopwatch.GetTimestamp();
        var map = session.Player.ObserveMap()!;
        if (i != 0) projection.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        start = Stopwatch.GetTimestamp();
        scene = new(map);
        if (i != 0) preparation.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }
    long epoch = painter.SetScene(scene);
    using var target = SKSurface.Create(new SKImageInfo(width, height));
    target.Canvas.Scale((float)scaling);
    var camera = new MapCamera(18, 17, zoom);
    var full = new List<double>();
    var cached = new List<double>();
    var dirty = new List<double>();
    MapDrawStats count = default;
    for (int i = 0; i <= repeats; i++)
    {
        var first = new MapPick(new(2, 2), MapPickKind.Tile);
        var second = new MapPick(new(4, 2), MapPickKind.Tile);
        painter.InvalidateFrame();
        count = Draw(first, MapRedraw.Full, full);
        Draw(first, MapRedraw.Cached, cached);
        Draw(second, MapRedraw.Dirty, dirty);

        MapDrawStats Draw(MapPick pick, MapRedraw kind, List<double> samples)
        {
            long start = Stopwatch.GetTimestamp();
            var outcome = painter.Draw(target.Canvas, epoch, camera, width / scaling, height / scaling, scaling, pick);
            target.Canvas.Flush();
            if (i != 0) samples.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            Require(outcome.Redraw == kind, $"{name} {kind}");
            return outcome;
        }
    }
    var visible = camera.Visible(scene!.Map, width / scaling, height / scaling).Select(tile => tile.Point).Distinct().Count();
    Console.WriteLine($"{name}: {width}x{height}, {count.Tiles} tile instances, {count.Objects} objects, {count.Batches} texture batches");
    return new
    {
        name,
        width,
        height,
        zoom,
        scaling,
        worldTiles = scene.Map.Tiles.Count,
        worldObservedUnits = scene.Map.Units.Count,
        worldObservedCities = scene.Map.Cities.Count,
        distinctPreparedTiles = visible,
        tileInstances = count.Tiles,
        visibleObjects = count.Objects,
        textureBatches = count.Batches,
        modelProjection = Summary(projection),
        modelPreparation = Summary(preparation),
        full = Summary(full),
        cached = Summary(cached),
        dirty = Summary(dirty)
    };
}

static object Summary(List<double> samples)
{
    samples.Sort();
    return new { medianMs = (samples[7] + samples[8]) / 2, p95Ms = samples[15], samplesMs = samples };
}
