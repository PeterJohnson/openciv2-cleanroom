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
    private static long nextRuntime;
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

    public SinglePlayerDesktopGame Start(string contentDirectory, string saveDirectory, SinglePlayerDesktopPresentation presentation)
        => Start(contentDirectory, saveDirectory, presentation, this, this, (_, _) => new WorldParameterChoice.Random(),
            NewWorldChoice.Random, (_, _) => { }) ?? throw new InvalidOperationException("Generated setup was cancelled");

    public SinglePlayerDesktopGame? Start(string contentDirectory, string saveDirectory, SinglePlayerDesktopPresentation presentation,
        IWorldSizeInteraction size, IPlayerSetupInteraction players, Func<WorldParameter, short, WorldParameterChoice> parameter,
        NewWorldChoice choice, Action<CivilizationSlot, string> introduce, CancellationToken cancellation = default)
    {
        Validate();
        var data = new ClassicStorage(contentDirectory);
        Directory.CreateDirectory(saveDirectory);
        var storage = new ClassicStorage(saveDirectory);
        var preferenceState = new ProcessContext();
        if (PreferenceFiles.Load(preferenceState, new(1024, true), storage) == PreferenceLoadStatus.Input)
        { throw new IOException("Could not read gameplay preferences"); }
        var directories = new TextDirectories(data.Working, data.Working, data.Working);
        var text = new TextFiles(new ClassicTextFiles(data).Open);
        var workspace = new TextWorkspace();
        ClassicReader Reader() => new(workspace, directories, text, TextCase.Ascii);
        LoadedContent content;
        using (var reader = Reader())
        {
            var labels = ClassicLabels.Load(reader, directories);
            content = new(new RuleLoader(reader, TextCase.Ascii).Load("RULES"), labels);
        }
        var values = GameplayContent.Builtin.Values;
        var preferences = new ClassicPreferenceWriter(storage);
        OpenCiv2.Core.City.NameCatalog names;
        using (var reader = Reader())
        { names = ClassicCityContent.LoadNames(reader, directories, TextCase.Ascii); }
        var setup = new WorldEntryServices(() => { }, () => content, size, null, null,
            new(parameter, preferences), players, () => { }, null, null, null,
            introduce, new(unchecked((uint)Seed)), new(names), cancellation);
        var media = new GeneratedMedia(data);
        try
        {
            var services = new GeneratedSinglePlayerServices(setup, values, (runtime, starts) =>
                new ClassicGameplayContent(workspace, directories, text, TextCase.Ascii).Load(runtime.Process.Rules,
                    new(), starts, values, new(runtime.World.Map), media, lines => lines, "Food", " (Spy)"),
                new(new(false), 0, 0, "", "Diplomat", ""), new ClassicRansomText(Reader()), presentation.Create,
                new(storage), new(storage.Working, new(storage, storage.Rename, storage.ChangeDirectory, () => "Auto")));
            var game = SinglePlayerGame.StartGenerated(new(checked((ulong)Interlocked.Increment(ref nextRuntime))), new(Seed, Seed ^ 0x9e3779b97f4a7c15UL),
                PreferenceFiles.Capture(preferenceState), choice, services);
            if (game is null)
            { media.Dispose(); return null; }
            string path = Path.Combine(storage.Working, "Generated.SAV");
            return new(game, () => game.SaveClassic(path, storage), path, media.Dispose);
        }
        catch { media.Dispose(); throw; }
    }

    private sealed class GeneratedMedia(ClassicStorage storage) : IScenarioMedia, IDisposable
    {
        private readonly NativeAudio audio = new();
        private readonly CancellationTokenSource cancellation = new();
        public string ScenarioDirectory => storage.Working;
        public string HomeDirectory => storage.Working;
        public bool WaveExists(string path) => storage.Exists(storage.Working, path);
        public void PlayWave(string path)
        {
            using var input = storage.OpenReadStream(storage.Working, path, out _)
                ?? throw new IOException("Selected wave is unavailable");
            if (input.Length > 64 * 1024 * 1024)
            { throw new InvalidDataException("Wave exceeds the desktop media limit"); }
            using var bytes = new MemoryStream();
            input.CopyTo(bytes);
            _ = audio.PlayAsync(new(path, Path.GetFileName(path), WaveAudio.Decode(bytes.ToArray())), cancellation.Token);
        }
        public int CdTrackCount() => 0; // This host has no CD drive provider.
        public void CloseCd() { }
        public void PlayCdTrack(int track, bool forced) => throw new NotSupportedException("No CD drive provider");
        public void Dispose() { cancellation.Cancel(); cancellation.Dispose(); }
    }
}
