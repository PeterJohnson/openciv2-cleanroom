using OpenCiv2.App;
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

// Native host composition with retained owner access for measurement. All mechanics,
// F06 initialization, presentation and F04 continuations are production services.
internal sealed class WorkloadGame : IDisposable
{
    public SessionRuntime Runtime { get; private set; } = null!;
    public SinglePlayerGame Game { get; }
    public ClassicStorage Storage { get; }
    private ClassicGameMedia? media;

    public WorkloadGame(string content, string save, string directory, GameplayBundle bundle, IRuleHookCompiler? compiler)
    {
        Directory.CreateDirectory(directory);
        Storage = new(directory);
        var data = new ClassicStorage(content);
        var workspace = new TextWorkspace();
        var text = new TextFiles(new ClassicTextFiles(data).Open);
        var presentation = new SinglePlayerDesktopPresentation();
        ClassicFileState? files = null;
        ClassicReader Reader() => new(workspace, files!.Text, text, TextCase.Ascii);
        var services = new LoadedSinglePlayerServices(ClassicStorage.ClassicPath(content), (runtime, selected) =>
        {
            Runtime = runtime; files = selected;
            return new(new(data, () => { }, data.ChangeDirectory, data.Exists, ClassicStorage.PathEqual, () =>
            {
                using var rules = new ClassicRuleContext(selected, workspace, text, data.Exists, TextCase.Ascii);
                return rules.Load();
            }), TextCase.Ascii.UppercasePath, _ => { }, (_, _) => throw new InvalidOperationException("Ordinary fixture has no variants"),
                () => throw new InvalidOperationException("Ordinary fixture has no events"), null!, () => { }, null, _ => { }, _ => { }, null!);
        }, bundle.Values, (runtime, selected) =>
        {
            if (runtime.World.Globals.Status.Scenario || runtime.World.Events.Loaded)
                throw new InvalidDataException("Workload must be an ordinary game");
            selected.Text.Search = selected.ScenarioDirectory;
            media = new(data, selected.ScenarioDirectory, selected.Text.Home);
            presentation.Cursor = selected.Cursor;
            return new ClassicGameplayContent(workspace, selected.Text, text, TextCase.Ascii).Load(runtime.Process.Rules,
                new(), selected.Starts, bundle.Values, selected.RecordBytes!.Map!, media, lines => lines, "Food", " (Spy)", selected.GameStem);
        }, new(new(false), 0, 0, "", "Diplomat", ""), new Ransom(Reader), presentation.Create,
            new ClassicPreferenceWriter(Storage), new(Storage), new(Storage.Working, new(Storage, Storage.Rename, Storage.ChangeDirectory, () => "Auto")))
        { Bundle = bundle, RuleHooks = compiler };
        Game = SinglePlayerGame.LoadClassic(new(1), new(99, 100), PreferenceFiles.Capture(new ProcessContext()),
            ClassicStorage.ClassicPath(save), services, "rule-workload").Game ?? throw new InvalidDataException("Fixture load failed");
    }

    public void Dispose() { Game.Dispose(); media?.Dispose(); }
    private sealed class Ransom(Func<ClassicReader> reader) : IBarbarianRansomText
    {
        public BarbarianRansomText Read(MapPoint city) => new ClassicRansomText(reader()).Read(city);
    }
}
