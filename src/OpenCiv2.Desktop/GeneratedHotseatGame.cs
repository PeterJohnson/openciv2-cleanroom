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

/// <summary>Selected classic content and actual N04 candidate setup for desktop hotseat.</summary>
internal static class GeneratedHotseatGame
{
    internal static HotseatDesktopGame? Start(NewGameRequest request, string saveDirectory,
        SinglePlayerDesktopPresentation presentation, Func<SetupPrompt, Task<SetupReply>> ask,
        CancellationToken cancellation, GameplayBundle bundle, IRuleHookCompiler? hooks)
    {
        if (request.LoadPath is not null || request.ScenarioPath is not null || request.NativeScenarioPath is not null)
        { throw new NotSupportedException("Use Load game or Start scenario for classic files. Native hotseat scenario packages are not available yet."); }
        if (bundle.CustomMode)
        { throw new NotSupportedException("Custom-rule hotseat games are not available yet."); }
        var data = new ClassicStorage(Path.GetFullPath(request.Directory));
        var storage = DesktopGameStorage.Native(saveDirectory);
        var preferences = new ProcessContext();
        if (PreferenceFiles.Load(preferences, new(1024, true), storage.Files) == PreferenceLoadStatus.Input)
        { throw new IOException("Could not read gameplay preferences"); }
        var directories = new TextDirectories(data.Working, data.Working, data.Working);
        var text = new TextFiles(new ClassicTextFiles(data).Open);
        var workspace = new TextWorkspace();
        ClassicReader Reader() => new(workspace, directories, text, TextCase.Ascii);
        LoadedContent content;
        OpenCiv2.Core.City.NameCatalog names;
        using (var reader = Reader())
        {
            content = new(new RuleLoader(reader, TextCase.Ascii).Load("RULES"), ClassicLabels.Load(reader, directories));
            names = ClassicCityContent.LoadNames(reader, directories, TextCase.Ascii);
        }
        var choices = new GeneratedGameSetup(ask, cancellation);
        var map = request.MapPath is null ? null : new ClassicPremadeWorldSource(data);
        var premade = map is null ? null : new PremadeWorldServices(map,
            () => throw new InvalidDataException("The selected classic map could not be read."), choices.MapChoices);
        var setup = new HotseatWorldEntryServices(() => { }, () => content, choices,
            () => request.MapPath is null ? null : Path.GetFullPath(request.MapPath), premade,
            new(choices.Parameter, new ClassicPreferenceWriter(storage.Files)), choices, choices, () => { },
            new(unchecked((uint)request.Seed)), new(names), Cancellation: cancellation);
        DesktopHotseatContent? gameplay = null;
        var services = new GeneratedHotseatServices(setup, bundle.Values, (runtime, starts) =>
        {
            gameplay = new(ClassicGameplayResources.Capture(data, directories, "GAME", runtime.World.Events.Collection, data.Working, data.Working));
            return gameplay.Load(runtime, starts, bundle, map?.MapBytes ?? new(runtime.World.Map), false);
        },
            new(new(false), 0, 0, "", "Diplomat", ""), new DesktopHotseatRansom(() => gameplay!), presentation.Create,
            new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { }), // Replaced by HotseatDesktopGame's required host bindings.
            new(storage.Files), new(storage.Working, new(storage.Files, storage.Rename, storage.ChangeDirectory, () => "Auto")))
        { Bundle = bundle, RuleHooks = hooks };
        string path = Path.Combine(storage.Working, "Generated.HOT");
        bool first = true;
        var owner = HotseatDesktopGame.StartNew(GeneratedGameOptions.NextRuntime(), new(request.Seed, request.Seed ^ 0x9e3779b97f4a7c15UL),
            PreferenceFiles.Capture(preferences), remembered =>
            {
                if (!first)
                { return choices.HotseatWorld(request.MapPath is not null, remembered); }
                first = false;
                return request.MapPath is not null ? NewWorldChoice.Premade : request.Customize ? NewWorldChoice.Customize : NewWorldChoice.Random;
            },
            services, presentation, path, game => game.SaveClassic(path, storage.Files), () => gameplay?.Dispose());
        if (owner is not null)
        {
            try
            { DesktopHotseatPersistence.Attach(owner, gameplay!.Resources, false, Path.Combine(storage.Working, "Generated.oc2save"), storage.Files); }
            catch { owner.Dispose(); throw; }
        }
        return owner;
    }
}
