using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Recorded CITY answers and file images drive the actual editor without opening paths.</summary>
internal sealed class EventEditorReplay : IBackupFileStorage
{
    private readonly IEventWorldEditor editor;
    private SinglePlayerReplayInput.EventEditor? current;
    private int name;
    private bool read, written;
    internal EventEditorReplay(SinglePlayerGame game) => editor = game.EventEditor(new(KnownCity, this));
    internal void Apply(SinglePlayerReplayInput.EventEditor input)
    {
        current = input;
        name = 0;
        read = written = false;
        _ = editor.Apply(input.Edit);
        if (name != input.Output.CityNames.Count || read != input.Output.ReadSucceeded.HasValue || written != input.Output.WriteSucceeded.HasValue)
        { throw new InvalidDataException("Event editor replay did not consume the recorded external outcomes"); }
    }
    private bool KnownCity(string value)
    {
        var names = current!.Output.CityNames;
        if (name >= names.Count || names[name].Name != value)
        { throw new InvalidDataException("Unrecorded CITY lookup"); }
        return names[name++].Known;
    }
    public byte[]? ReadAll(string path)
    {
        if (read || current?.Output.ReadSucceeded is null)
        { throw new InvalidDataException("Unrecorded EVENTS read"); }
        read = true;
        if (current.Output.ReadSucceeded != true)
        { throw new IOException("Recorded EVENTS read failure"); }
        return current.Output.Previous?.ToArray();
    }
    public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes)
    {
        if (written || current?.Output.WriteSucceeded is null)
        { throw new InvalidDataException("Unrecorded EVENTS publication"); }
        written = true;
        if (current.Output.WriteSucceeded != true)
        { throw new IOException("Recorded EVENTS publication failure"); }
    }
}
