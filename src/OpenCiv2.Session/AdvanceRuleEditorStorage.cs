using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

internal sealed class AdvanceRuleObservedStorage(IExportFileStorage target) : IExportFileStorage
{
    private readonly List<AdvanceRuleRead> reads = [];
    private bool? written;
    private string? destination, backup, attempted;
    internal AdvanceRuleOutput Capture() => new(new(reads), written, destination, backup, attempted);
    public byte[]? ReadAll(string path)
    {
        try
        {
            var bytes = target.ReadAll(path);
            if (bytes is { Length: > 16 * 1024 * 1024 })
            { throw new IOException("Rule source exceeds the editor file budget"); }
            reads.Add(new(path, true, bytes is null ? null : new(bytes)));
            return bytes;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { reads.Add(new(path, false, null)); throw new IOException("Rule input failed", error); }
    }
    public void ReplaceAll(string path, ReadOnlySpan<byte> bytes) => Write(path, null, bytes);
    public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes) => Write(path, backupPath, bytes);
    private void Write(string path, string? backupPath, ReadOnlySpan<byte> bytes)
    {
        destination = path;
        backup = backupPath;
        attempted = Convert.ToHexStringLower(SHA256.HashData(bytes));
        written = false;
        if (backupPath is null)
        { target.ReplaceAll(path, bytes); }
        else
        { target.ReplaceWithBackup(path, backupPath, bytes); }
        written = true;
    }
}

/// <summary>Recorded rule file inputs drive the real host port without accessing external files.</summary>
internal sealed class AdvanceRuleEditorReplay : IExportFileStorage
{
    private readonly IAdvanceRuleEditor editor;
    private SinglePlayerReplayInput.AdvanceRules? current;
    private int read;
    private bool written;
    internal AdvanceRuleEditorReplay(SinglePlayerGame game) => editor = game.AdvanceRuleEditor(new(this));
    internal void Apply(SinglePlayerReplayInput.AdvanceRules input)
    {
        current = input;
        read = 0;
        written = false;
        _ = editor.Apply(input.Edit);
        if (read != input.Output.Reads.Count || written != input.Output.WriteSucceeded.HasValue)
        { throw new InvalidDataException("Rule editor replay did not consume its recorded external outcomes"); }
    }
    public byte[]? ReadAll(string path)
    {
        if (current is null || read >= current.Output.Reads.Count || current.Output.Reads[read].Path != path)
        { throw new InvalidDataException("Unrecorded RULES read"); }
        var result = current.Output.Reads[read++];
        if (!result.Succeeded)
        { throw new IOException("Recorded RULES read failure"); }
        return result.Bytes?.ToArray();
    }
    public void ReplaceAll(string path, ReadOnlySpan<byte> bytes) => Write(path, null);
    public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes) => Write(path, backupPath);
    private void Write(string path, string? backup)
    {
        if (written || current?.Output.WriteSucceeded is null || current.Output.Destination != path || current.Output.Backup != backup)
        { throw new InvalidDataException("Unrecorded RULES publication"); }
        written = true;
        if (current.Output.WriteSucceeded != true)
        { throw new IOException("Recorded RULES publication failure"); }
    }
}
