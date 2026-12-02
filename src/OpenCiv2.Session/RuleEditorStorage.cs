using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

internal sealed class RuleEditorObservedStorage(IBackupFileStorage target) : IExportFileStorage
{
    private readonly List<RuleFileRead> reads = [];
    private bool? written;
    private string? destination, backup, attempted;
    internal RuleFileOutput Capture() => new(new(reads), written, destination, backup, attempted);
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
        { ((IExportFileStorage)target).ReplaceAll(path, bytes); }
        else
        { target.ReplaceWithBackup(path, backupPath, bytes); }
        written = true;
    }
}

/// <summary>Recorded rule file inputs drive real editor ports without external file access.</summary>
internal sealed class RuleEditorReplayStorage : IExportFileStorage
{
    private RuleFileOutput? current;
    private int read;
    private bool written;
    internal void Apply(RuleFileOutput output, Action apply)
    {
        current = output;
        read = 0;
        written = false;
        try
        {
            apply();
            if (read != output.Reads.Count || written != output.WriteSucceeded.HasValue)
            { throw new InvalidDataException("Rule editor replay did not consume its recorded external outcomes"); }
        }
        finally { current = null; }
    }
    public byte[]? ReadAll(string path)
    {
        if (current is null || read >= current.Reads.Count || current.Reads[read].Path != path)
        { throw new InvalidDataException("Unrecorded RULES read"); }
        var result = current.Reads[read++];
        if (!result.Succeeded)
        { throw new IOException("Recorded RULES read failure"); }
        return result.Bytes?.ToArray();
    }
    public void ReplaceAll(string path, ReadOnlySpan<byte> bytes) => Write(path, null);
    public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes) => Write(path, backupPath);
    private void Write(string path, string? backup)
    {
        if (written || current?.WriteSucceeded is null || current.Destination != path || current.Backup != backup)
        { throw new InvalidDataException("Unrecorded RULES publication"); }
        written = true;
        if (current.WriteSucceeded != true)
        { throw new IOException("Recorded RULES publication failure"); }
    }
}

internal sealed class AdvanceRuleEditorReplay
{
    private readonly RuleEditorReplayStorage storage = new();
    private readonly IAdvanceRuleEditor editor;
    internal AdvanceRuleEditorReplay(SinglePlayerGame game) => editor = game.AdvanceRuleEditor(new(storage));
    internal void Apply(SinglePlayerReplayInput.AdvanceRules input) => storage.Apply(input.Output, () => editor.Apply(input.Edit));
}

internal sealed class ImprovementRuleEditorReplay
{
    private readonly RuleEditorReplayStorage storage = new();
    private readonly IImprovementRuleEditor editor;
    internal ImprovementRuleEditorReplay(SinglePlayerGame game) => editor = game.ImprovementRuleEditor(new(storage));
    internal void Apply(SinglePlayerReplayInput.ImprovementRules input) => storage.Apply(input.Output, () => editor.Apply(input.Edit));
}

internal sealed class UnitRuleEditorReplay
{
    private readonly RuleEditorReplayStorage rules = new(), events = new();
    private readonly IUnitRuleEditor editor;
    internal UnitRuleEditorReplay(SinglePlayerGame game) => editor = game.UnitRuleEditor(new(rules, events));
    internal void Apply(SinglePlayerReplayInput.UnitRules input) => events.Apply(input.EventsOutput,
        () => rules.Apply(input.Output, () => editor.Apply(input.Edit)));
}
internal sealed class TerrainRuleEditorReplay
{
    private readonly RuleEditorReplayStorage storage = new();
    private readonly ITerrainRuleEditor editor;
    internal TerrainRuleEditorReplay(SinglePlayerGame game) => editor = game.TerrainRuleEditor(new(storage));
    internal void Apply(SinglePlayerReplayInput.TerrainRules input) => storage.Apply(input.Output, () => editor.Apply(input.Edit));
}

internal sealed class TribeRuleEditorReplay
{
    private readonly RuleEditorReplayStorage rules = new(), city = new();
    private readonly ITribeRuleEditor editor;
    internal TribeRuleEditorReplay(SinglePlayerGame game) => editor = game.TribeRuleEditor(new(rules, city));
    internal void Apply(SinglePlayerReplayInput.TribeRules input) => city.Apply(input.CityOutput,
        () => rules.Apply(input.Output, () => editor.Apply(input.Edit)));
}

internal sealed class CosmicRuleEditorReplay
{
    private readonly RuleEditorReplayStorage storage = new();
    private readonly ICosmicRuleEditor editor;
    internal CosmicRuleEditorReplay(SinglePlayerGame game) => editor = game.CosmicRuleEditor(new(storage));
    internal void Apply(SinglePlayerReplayInput.CosmicRules input) => storage.Apply(input.Output, () => editor.Apply(input.Edit));
}
