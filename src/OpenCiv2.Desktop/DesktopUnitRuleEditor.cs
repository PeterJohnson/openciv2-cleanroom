using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>Qualified RULES and captured scenario EVENTS output, with retained classic wave resources.</summary>
internal sealed class DesktopUnitRuleEditor : IUnitRuleEditor, IBackupFileStorage
{
    private readonly IUnitRuleEditor port;
    private readonly DesktopClassicGameplayContent? content;
    private EventFileContext? files;
    private DesktopUnitRuleEditor(SinglePlayerGame game, DesktopClassicGameplayContent? content)
    { this.content = content; port = game.UnitRuleEditor(new(new ClassicStorage(Directory.GetCurrentDirectory()), this)); }
    internal static IUnitRuleEditor Bind(SinglePlayerGame game, DesktopClassicGameplayContent? content = null) => new DesktopUnitRuleEditor(game, content);
    public UnitRuleInspection? Inspect() => port.Inspect();
    public OwnedList<string>? PreviewClassicWaves(UnitRuleEdit edit) => port.PreviewClassicWaves(edit);
    public UnitRuleResult Apply(UnitRuleEdit edit)
    {
        if (edit.Kind == UnitRuleEditKind.Begin && port.Inspect() is { Open: false } opening)
        { files = opening.EventFiles; }
        ClassicGameplayResources? prepared = null;
        if (content is not null && port.PreviewClassicWaves(edit) is { } waves)
        {
            try
            { prepared = DesktopStockMedia.CaptureAdditional(content.Resources, waves); }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                var view = port.Inspect()!;
                return new(new(false, "event_media_capture_failed"), view.Session, true, false, null, null, 0, false);
            }
        }
        var result = port.Apply(edit);
        if (prepared is not null && result.Receipt.Accepted && !result.Open)
        { content!.PublishResources(prepared); }
        if (result.Open)
        { files = port.Inspect()!.EventFiles; }
        else
        { files = null; }
        return result;
    }
    private EventFileContext Context => files ?? port.Inspect()?.EventFiles ?? throw new InvalidOperationException("Unit event file context is unavailable");
    private ClassicStorage Storage => new(Path.GetFullPath(string.IsNullOrEmpty(Context.Working) ? "." : Context.Working.Replace('\\', Path.DirectorySeparatorChar)));
    private string Output(string name) => string.IsNullOrEmpty(Context.Directory) ? name : Context.Directory + "\\" + name;
    public byte[]? ReadAll(string path) => Storage.ReadAll(Output(path));
    public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes) => Storage.ReplaceWithBackup(Output(path), Output(backupPath), bytes);
}
