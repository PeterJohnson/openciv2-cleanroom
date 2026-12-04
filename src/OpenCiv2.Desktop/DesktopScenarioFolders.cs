using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal sealed class DesktopScenarioFolders : IScenarioModeEditor
{
    private readonly SinglePlayerGame game;
    private readonly DesktopClassicGameplayContent? content;
    private readonly ClassicStorage storage;
    private readonly IScenarioModeEditor port;
    private DesktopScenarioFolders(SinglePlayerGame game, DesktopClassicGameplayContent? content)
    {
        this.game = game;
        this.content = content;
        // Absolute game paths select their own root; never change process cwd.
        storage = new ClassicStorage(Path.GetPathRoot(Path.GetFullPath("."))!);
        port = game.ScenarioModeEditor(new(storage.EntryExists, storage.CreateDirectory, new NewOutput(storage)));
    }
    internal static IScenarioModeEditor Bind(SinglePlayerGame game, DesktopClassicGameplayContent? content = null) => new DesktopScenarioFolders(game, content);
    public ScenarioModeInspection? Inspect() => port.Inspect();
    public ScenarioFolderPreview? PreviewFolder(ScenarioModeEdit edit) => port.PreviewFolder(edit);
    public ScenarioModeResult Apply(ScenarioModeEdit edit)
    {
        var preview = content is null ? null : port.PreviewFolder(edit);
        ClassicGameplayResources? prepared = null;
        if (preview is not null && !storage.EntryExists(preview.Directory))
        {
            try
            { prepared = DesktopStockMedia.CaptureAdditional(content!.Resources, preview.ClassicWaves, preview.Directory); }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            { return new(new(false, "scenario_media_capture_failed"), true); }
        }
        try
        { return port.Apply(edit); }
        finally
        {
            // S03 keeps the directory even when mkdir/SCN output fails. Follow the
            // published owner state, rather than requiring successful filesystem output.
            if (prepared is not null && game.ClassicScenarioDirectory == preview!.Directory)
            { content!.PublishResources(prepared); }
        }
    }
    private sealed class NewOutput(ClassicStorage storage) : IFileStorage
    {
        public CoreInput? Read(string path) => throw new NotSupportedException("Scenario folder creation does not read files");
        public bool Remove(string path) => throw new NotSupportedException("Scenario folder creation does not remove files");
        public CoreOutput? Replace(string path) => storage.CreateNew(path);
    }
}
