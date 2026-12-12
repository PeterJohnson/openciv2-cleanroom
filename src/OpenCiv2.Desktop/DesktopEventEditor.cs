using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>Explicit desktop CITY lookup and scenario-directory EVENTS output; never changes process cwd.</summary>
internal sealed class DesktopEventEditor : IEventWorldEditor, IBackupFileStorage, OpenCiv2.App.IEventEditorHelp
{
    private readonly SinglePlayerGame game;
    public string? Help(string word)
    {
        if (content?.Resources.Menus.EventHelp(word) is { } dialog)
        { return string.Join("\n", dialog.Text.Prepend(dialog.Title).Where(t => !string.IsNullOrWhiteSpace(t))); }
        return game.ReadEventHelp(word);
    }
    private readonly IEventWorldEditor port;
    private EventFileContext? files;
    private readonly DesktopClassicGameplayContent? content;
    private DesktopEventEditor(SinglePlayerGame game, DesktopClassicGameplayContent? content)
    { this.game = game; this.content = content; port = game.EventEditor(new(KnownCityName, this)); }
    internal static IEventWorldEditor Bind(SinglePlayerGame game, DesktopClassicGameplayContent? content = null) => new DesktopEventEditor(game, content);
    public EventWorldInspection? Inspect() => port.Inspect();
    public EventWorldResult Apply(EventWorldEdit edit)
    {
        if (edit.Kind == EventWorldEditKind.Begin && port.Inspect() is { Open: false, Files: { } context })
        { files = context; }
        ClassicGameplayResources? prepared = null;
        // Prepare before closing the exclusive session. Rejected/stale requests and the first
        // clamp acknowledgement must not perform external media reads or publish new resources.
        if (content is not null && edit.Kind == EventWorldEditKind.Finish
            && edit.Event == 0 && edit.Trigger is null && edit.Action is null && edit.ActionKind is null && edit.Language is null
            && port.Inspect() is { Open: true, ClampOccurred: false } view
            && edit.Revision == view.Revision && edit.Session == view.Session)
        {
            try
            {
                prepared = DesktopStockMedia.CaptureAdditional(content.Resources, view.Events.SelectMany(e => e.Actions)
                    .Select(a => a.Draft).OfType<EventActionEdit.PlayWaveFile>().Select(a => a.Filename));
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            { return new(new(false, "event_media_capture_failed"), view.Session, 0, true, false, null); }
        }
        var result = port.Apply(edit);
        if (prepared is not null && result.Receipt.Accepted && !result.Open)
        { content!.PublishResources(prepared); }
        if (!result.Open)
        { files = null; }
        return result;
    }
    private EventFileContext Context => files ?? port.Inspect()?.Files ?? throw new InvalidOperationException("Event file context is unavailable");
    private ClassicStorage Storage => new(Path.GetFullPath(string.IsNullOrEmpty(Context.Working) ? "." : Context.Working.Replace('\\', Path.DirectorySeparatorChar)));
    private string Output(string filename) => string.IsNullOrEmpty(Context.Directory) ? filename : Context.Directory + "\\" + filename;
    public byte[]? ReadAll(string path) => Storage.ReadAll(Output(path));
    public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes) => Storage.ReplaceWithBackup(Output(path), Output(backupPath), bytes);
    public bool KnownCityName(string name)
    {
        try
        {
            var context = Context;
            byte[] sought = ClassicText.EncodeWindows1252(name, "CITY lookup");
            var native = new ClassicTextFiles(Storage);
            using var reader = new OpenCiv2.Formats.Classic.TextReader(new(),
                new(context.Working, context.Search, context.Home, context.Language), new(native.Open), TextCase.Ascii);
            if (!reader.Open("CITY", null))
            { return false; }
            long length = 0;
            while (reader.NextLine())
            {
                length += reader.Line.Length + 1;
                if (length > 16 * 1024 * 1024)
                { throw new InvalidDataException("CITY text exceeds 16 MiB"); }
                if (TextCase.Ascii.Equal(sought, reader.Line))
                { return true; }
            }
            return false;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ContentException or TextException or ArgumentException)
        { return false; }
    }
}
