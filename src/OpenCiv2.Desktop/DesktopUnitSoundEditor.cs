using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

internal sealed record DesktopSoundPublication(string Destination, OwnedList<string> Paths);

/// <summary>S04 independent sound output. Preflight captured media before the atomic write,
/// then publish accepted bytes even if the enclosing unit-rule draft is later cancelled.</summary>
internal sealed class DesktopUnitSoundEditor : IExportFileStorage
{
    private readonly ClassicStorage storage = new(Directory.GetCurrentDirectory());
    private readonly DesktopClassicGameplayContent? content;
    private DesktopUnitSoundEditor(DesktopClassicGameplayContent? content) => this.content = content;
    internal static IUnitSoundEditor Bind(SinglePlayerGame game, DesktopClassicGameplayContent? content)
    {
        var adapter = new DesktopUnitSoundEditor(content);
        return game.UnitSoundEditor(new(adapter, adapter.storage.EntryExists));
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
