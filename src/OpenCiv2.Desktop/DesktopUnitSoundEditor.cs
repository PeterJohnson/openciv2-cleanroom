using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

internal sealed record DesktopSoundPublication(string Destination, OwnedList<string> Paths);

/// <summary>S04 independent sound output. Preflight captured media before the atomic write,
/// then publish accepted bytes even if the enclosing unit-rule draft is later cancelled.</summary>
internal sealed class DesktopUnitSoundEditor : IExportFileStorage, IUnitSoundEditor, IUnitSoundPreviewSource
{
    private readonly ClassicStorage storage = new(Directory.GetCurrentDirectory());
    private readonly DesktopClassicGameplayContent? content;
    private readonly IUnitSoundEditor port;
    private DesktopUnitSoundEditor(SinglePlayerGame game, DesktopClassicGameplayContent? content)
    { this.content = content; port = game.UnitSoundEditor(new(this, storage.EntryExists)); }
    internal static IUnitSoundEditor Bind(SinglePlayerGame game, DesktopClassicGameplayContent? content)
    {
        return new DesktopUnitSoundEditor(game, content);
    }
    public UnitSoundInspection? Inspect(int row) => port.Inspect(row);
    public UnitSoundResult Apply(UnitSoundEdit edit) => port.Apply(edit);
    public UnitSoundPreview Preview(UnitSoundInspection selection, UnitSoundSlot slot)
    {
        if (port.Inspect(selection.Row) is not { } current || current != selection)
        { return new(new(false, "stale_editor")); }
        if (!Enum.IsDefined(slot) || current.Choices[slot] is not { } effect)
        { return new(new(false, "sound_unavailable")); }
        string leaf = ClassicUnitSoundFile.FileName(effect);
        string PathIn(string directory) => directory.TrimEnd('/', '\\') + "\\SOUND\\" + leaf;
        try
        {
            string path = PathIn(current.ScenarioDirectory);
            byte[]? bytes = content is null || !content.Restored && content.Resources.Bases is null ? ReadPreview(path) : DesktopBases.Effect(content.Resources, current.ScenarioDirectory, leaf)?.ToArray();
            if (bytes is null && content is not null && !content.Restored && content.Resources.Bases is null)
            { path = PathIn(content.Resources.MediaHome); bytes = ReadPreview(path); }
            return bytes is null ? new(new(false, "preview_missing"))
                : new(new(true, ""), new(path, leaf, WaveAudio.Decode(bytes)));
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { return new(new(false, "preview_failed")); }
    }
    private byte[]? ReadPreview(string path)
    {
        if (content?.Resources.Waves.FirstOrDefault(w => w.Path == path) is { } captured)
        { return captured.Bytes?.ToArray(); }
        using var input = storage.OpenReadStream(storage.Working, path, out _);
        if (input is null)
        { return null; }
        if (input.Length > SinglePlayerReplayCodec.MaximumUnitSoundBytes)
        { throw new IOException("Preview WAV exceeds its byte limit"); }
        byte[] bytes = new byte[checked((int)input.Length)];
        input.ReadExactly(bytes);
        return bytes;
    }
    public byte[]? ReadAll(string path) => throw new InvalidOperationException("Sound publication never reads its destination");
    public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes)
        => throw new InvalidOperationException("Sound publication has no backup output");
    public void ReplaceAll(string path, ReadOnlySpan<byte> bytes)
    {
        if (content is null)
        { storage.ReplaceAll(path, bytes); return; }
        OpenCiv2.Platform.Native.ClassicGameplayWaveReplacement prepared;
        try
        { prepared = content.Resources.PrepareWaveReplacement(storage, path, new(bytes.ToArray())); }
        catch (InvalidDataException error) { throw new IOException("Sound resource capture exceeds its limits", error); }
        storage.ReplaceAll(path, bytes);
        content.PublishResources(prepared.Resources);
        content.PublishSound(new(path, prepared.Paths));
    }
}
