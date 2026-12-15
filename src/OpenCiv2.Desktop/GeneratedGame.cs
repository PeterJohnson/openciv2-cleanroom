using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

/// <summary>Selected classic data and real F05/W02/session composition for native play.
/// Launch choices are user inputs; no generation, initialization or gameplay child is supplied.</summary>
internal sealed record GeneratedGameOptions(ulong Seed, int Size = 1, int Difficulty = 2,
    int Opponents = 6, int Barbarians = 2, int Tribe = 0, bool Flat = false, string? Leader = null)
    : IWorldSizeInteraction, IPlayerSetupInteraction
{
    public GameplayBundle? SelectedRules { get; init; }
    public IRuleHookCompiler? RuleHooks { get; init; }
    public IDesktopScenarioPersistence? Persistence { get; init; }
    public DesktopNativeScenario? NativePackage { get; init; }
    public DesktopNativeReplay? NativeRecording { get; init; }
    private static long nextRuntime;
    internal static RuntimeId NextRuntime() => new(checked((ulong)Interlocked.Increment(ref nextRuntime)));
    public void Validate()
    {
        if (Size is < 0 or > 2 || Difficulty is < 0 or > 5 || Opponents is < 2 or > 6
            || Barbarians is < 0 or > 3 || Tribe is < 0 or >= RuleLimits.Tribes
            || Leader is { } name && (string.IsNullOrWhiteSpace(name) || name.EnumerateRunes().Count() > 23 || name.Any(char.IsControl)))
        { throw new ArgumentException("Generated settings require size 0..2, difficulty 0..5, opponents 2..6, barbarians 0..3, tribe 0..20 and a leader of at most 23 characters."); }
    }
    public WorldSizeChoice ChoosePreset(WorldSize rememberedPreset) => new WorldSizeChoice.Preset(Size);
    public CustomSizeResponse ChooseCustom(string widthDefault, string heightDefault) => throw new InvalidOperationException("No custom size was selected");
    public int ChooseDifficulty(Difficulty remembered) => Difficulty;
    public int ChooseRules(RuleSelection remembered) => Flat ? 1 : 0;
    public int ChooseGender(Gender remembered) => 0;
    public SetupNumericChoice ChooseOpponents(short remembered) => new SetupNumericChoice.Selected(6 - Opponents);
    public SetupNumericChoice ChooseBarbarians(short remembered) => new SetupNumericChoice.Selected(Barbarians);
    public SetupAdvancedResponse ChooseAdvanced(SetupAdvancedChoices defaults) => new(0, new(FlatWorld: Flat));
    public int ChooseAcceleration(AccelerationYears years, short remembered) => 0;
    public SetupTribeChoice ChooseTribe(OwnedList<SetupTribeOption> options, short remembered) => new(Tribe);
    public SetupNameResponse ChooseNames(bool custom, SetupNames current) => new(SetupNameAction.Accept, current with { Leader = Leader ?? current.Leader });
    public SetupTitleResponse ChooseTitles(GovernmentTitles current) => new(SetupTitleStatus.Cancel, current);
    public void ChoosePortrait(CivilizationSlot civilization) { }
    public int ChooseCityStyle(short tribeStyle, short currentOverride) => tribeStyle;
    public SetupNumericChoice ChooseOpponentTribe(CivilizationSlot civilization, OwnedList<SetupTribeOption> options) => new SetupNumericChoice.Random();

    public SinglePlayerDesktopGame Start(string contentDirectory, string saveDirectory, SinglePlayerDesktopPresentation presentation,
        DesktopGameStorage? suppliedStorage = null, DesktopReplayStartup? replayStartup = null)
        => Start(contentDirectory, saveDirectory, presentation, this, this, (_, _) => new WorldParameterChoice.Random(),
            NewWorldChoice.Random, (_, _) => { }, suppliedStorage: suppliedStorage, replayStartup: replayStartup) ?? throw new InvalidOperationException("Generated setup was cancelled");

    public SinglePlayerDesktopGame? Start(string contentDirectory, string saveDirectory, SinglePlayerDesktopPresentation presentation,
        IWorldSizeInteraction size, IPlayerSetupInteraction players, Func<WorldParameter, short, WorldParameterChoice> parameter,
        NewWorldChoice choice, Action<CivilizationSlot, string> introduce, CancellationToken cancellation = default,
        string? mapPath = null, PremadeWorldChoices? mapChoices = null, DesktopGameStorage? suppliedStorage = null, DesktopReplayStartup? replayStartup = null)
    {
        Validate();
        var artwork = replayStartup is null ? DesktopStockMedia.SelectArtwork() : null;
        if (size is GeneratedGameSetup setupChoices)
        { setupChoices.Artwork = artwork?.Selection; }
        bool standalone = NativePackage is not null && string.IsNullOrWhiteSpace(contentDirectory);
        if (standalone)
        { Directory.CreateDirectory(saveDirectory); contentDirectory = Path.GetFullPath(saveDirectory); }
        var data = new ClassicStorage(contentDirectory);
        string home = replayStartup?.Home ?? data.Working;
        var storage = NativeRecording?.Initialize(data, saveDirectory) ?? suppliedStorage ?? DesktopGameStorage.Native(saveDirectory);
        var preferenceState = new ProcessContext();
        if (PreferenceFiles.Load(preferenceState, new(1024, true), storage.Files) == PreferenceLoadStatus.Input)
        { throw new IOException("Could not read gameplay preferences"); }
        var directories = new TextDirectories(home, home, home);
        var text = new TextFiles(replayStartup is null ? new ClassicTextFiles(data).Open : replayStartup.Open);
        var workspace = new TextWorkspace();
        ClassicReader Reader() => new(workspace, directories, text, TextCase.Ascii);
        LoadedContent content;
        if (NativePackage is not null)
        {
            content = new(NativeRules.Load(NativePackage.Pack).Input);
        }
        else
        {
            using (var reader = Reader())
            {
                var labels = ClassicLabels.Load(reader, directories);
                content = new(new RuleLoader(reader, TextCase.Ascii).Load("RULES"), labels);
            }
        }

        var bundle = NativePackage is null ? SelectedRules ?? GameplayContent.Builtin
            : DesktopRuleSelection.Match(NativePackage.Pack.Gameplay.Bundle, SelectedRules);
        var values = bundle.Values;
        var preferences = new ClassicPreferenceWriter(storage.Files);
        OpenCiv2.Core.City.NameCatalog names;
        if (NativePackage is not null)
        {
            names = NativeCityContent.LoadNames(NativePackage.Pack, content.Rules.Definitions, TextComparison.AsciiNameEqual).Catalog;
        }
        else
        {
            using (var reader = Reader())
            { names = ClassicCityContent.LoadNames(reader, directories, TextCase.Ascii); }
        }

        var mapSource = mapPath is null ? null : new ClassicPremadeWorldSource(data);
        var premade = mapSource is null ? null : new PremadeWorldServices(mapSource,
            () => throw new InvalidDataException("The selected classic map could not be read."),
            mapChoices ?? throw new ArgumentException("Premade maps require seed and starting-location choices", nameof(mapChoices)));
        var setup = new WorldEntryServices(() => { }, () => content, size, () => mapPath, premade,
            new(parameter, preferences), players, () => { }, null, null, null,
            introduce, new(unchecked((uint)Seed)), new(names), cancellation);
        SinglePlayerGame? mediaOwner = null;
        var media = new ClassicGameMedia(data, home, home, scenarioDirectory: () => mediaOwner?.ClassicScenarioDirectory ?? home);
        DesktopClassicGameplayContent? captured = null;
        SinglePlayerDesktopGame? owner = null;
        try
        {
            var services = new GeneratedSinglePlayerServices(setup, values, (runtime, starts) =>
            {
                media.Music.BindPreference(() => runtime.World.Globals.GameOptions.Music);
                if (NativePackage is not null || suppliedStorage is null || replayStartup is not null)
                {
                    captured = replayStartup?.CreateContent(data, directories, "GAME", runtime.World.Events.Collection, home, home,
                        () => mediaOwner?.ClassicScenarioDirectory ?? home)
                        ?? new(standalone ? DesktopPackageMedia.Install(DesktopStockMedia.Standalone(ClassicGameplayResources.WithoutClassicFiles(data.Working, directories, "GAME", home, home), NativePackage?.Pack), NativePackage?.Pack, artwork)
                            : DesktopPackageMedia.Install(DesktopStockMedia.Capture(data, directories, "GAME", runtime.World.Events.Collection, home, home, package: NativePackage?.Pack), NativePackage?.Pack, artwork));
                    NativeRecording?.Bind(runtime, home);
                    NativeRecording?.UseResources(captured.Resources);
                    if (NativeRecording is not null)
                    { captured.ResourcesChanged += NativeRecording.UseResources; captured.SoundPublished += NativeRecording.SoundPublished; captured.GraphicsPublished += NativeRecording.GraphicsPublished; }
                    return captured.Load(runtime, starts, bundle, mapSource?.MapBytes ?? new(runtime.World.Map), false, nativeEvents: NativePackage is not null);
                }
                return new ClassicGameplayContent(workspace, directories, text, TextCase.Ascii).Load(runtime.Process.Rules,
                    new(), starts, values, mapSource?.MapBytes ?? new(runtime.World.Map), media, lines => lines, "Food", " (Spy)");
            },
                new(new(false), 0, 0, "", "Diplomat", ""), new GeneratedRansom(() => captured is null ? new ClassicRansomText(Reader()) : captured), presentation.Create,
                new(storage.Files), new(storage.Working, new(storage.Files, storage.Rename, storage.ChangeDirectory, () => "Auto")))
            {
                Bundle = bundle,
                RuleHooks = RuleHooks,
                HomeDirectory = home,
                NativeContent = NativePackage is null ? null : new(NativePackage.Content, NativePackage.Id,
                    wave => captured!.PlayNativeWave(wave), track => captured!.PlayNativeTrack(track), NativePackage.EnableScripts)
            };
            var game = SinglePlayerGame.StartNew(NextRuntime(), new(Seed, Seed ^ 0x9e3779b97f4a7c15UL),
                PreferenceFiles.Capture(preferenceState), choice, services);
            if (game is null)
            { media.Dispose(); captured?.Dispose(); return null; }
            mediaOwner = game;
            bool continuation = NativePackage is not null || bundle.CustomMode;
            string path = Path.Combine(storage.Working, continuation ? "Single-Generated.oc2save" : "Generated.SAV");
            owner = new SinglePlayerDesktopGame(game, () => continuation ? game.SaveContinuation(owner!.ManualSave.Resolve(path), storage.Files) : game.SaveClassic(owner!.ManualSave.Resolve(path), storage.Files),
                path, presentation, () => { media.Dispose(); captured?.Dispose(); })
            { Music = captured?.Music ?? media.Music, CosmicRuleEditor = DesktopCosmicRuleEditor.Bind(game), TribeRuleEditor = DesktopTribeRuleEditor.Bind(game), TerrainRuleEditor = DesktopTerrainRuleEditor.Bind(game), UnitRuleEditor = DesktopUnitRuleEditor.Bind(game, captured), UnitSoundEditor = DesktopUnitSoundEditor.Bind(game, captured), UnitAssetImporter = DesktopUnitAssetImporter.Bind(game, captured), RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, captured), ImprovementEditor = DesktopImprovementRuleEditor.Bind(game), RuleEditor = DesktopAdvanceRuleEditor.Bind(game), EventEditor = DesktopEventEditor.Bind(game, captured), ScenarioModeEditor = DesktopScenarioFolders.Bind(game, captured) };
            if (captured is not null && NativePackage is not null)
            {
                owner.ConfigureGraphics(() => captured.Resources.Graphics, captured.Resources.Artwork?.Selection);
                DesktopEncyclopedia.Attach(owner, () => captured.Resources);
                DesktopNativeContentPersistence.Attach(owner, presentation, captured, path, storage.Files);
                if (standalone)
                { DesktopPackageWorkspace.AttachWorldExport(owner, captured); }
                Persistence?.Prepare(owner, presentation, bytes => DesktopScenarioResourcesCodec.Encode(bytes, captured.Resources, Persistence.MaximumBytes));
                NativeRecording?.Attach(owner, presentation);
            }
            else if (captured is not null && suppliedStorage is null)
            {
                var save = DesktopSinglePlayerPersistence.Attach(owner, presentation, captured, false,
                    Path.Combine(storage.Working, "Single-Generated.oc2save"), storage.Files, primary: bundle.CustomMode);
                Persistence?.PreparePlayer(owner, save);
            }
            else if (captured is not null)
            {
                owner.ConfigureGraphics(() => captured.Resources.Graphics, captured.Resources.Artwork?.Selection);
                DesktopEncyclopedia.Attach(owner, () => captured.Resources);
            }
            if (captured is not null)
            { owner.Installed += captured.ActivateEffects; }
            return owner;
        }
        catch
        {
            if (owner is not null)
            { owner.Dispose(); }
            else
            { media.Dispose(); captured?.Dispose(); }
            throw;
        }
    }

    private sealed class GeneratedRansom(Func<IBarbarianRansomText> source) : IBarbarianRansomText
    {
        public BarbarianRansomText Read(MapPoint city) => source().Read(city);
    }
}
