using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.IO;

namespace OpenCiv2.Formats.Classic;

public enum ClassicRuleFileKind { HomeBackup, NewScenario, ReplaceScenario }

/// <summary>Owned prepared output. HomeBackup must be reported even when publication fails.
/// Preparation and publication require an exclusive editor-owned file context.</summary>
public sealed class ClassicRuleFileWrite
{
    public ClassicRuleFileKind Kind { get; }
    public string Source { get; }
    public string Destination { get; }
    public string? Backup { get; }
    public OwnedList<byte> Bytes { get; }
    internal ClassicRuleFileWrite(ClassicRuleFileKind kind, string source, string destination, string? backup, byte[] bytes)
    { Kind = kind; Source = source; Destination = destination; Backup = backup; Bytes = new(bytes); }
}

/// <summary>S04 §8/X01. Explicit directories replace process-wide chdir. Accepted rule
/// edits precede this export for live-table editors. Cosmic exports only its draft;
/// preparation/publication failures never change live rules.</summary>
public static class ClassicRuleFile
{
    public static ClassicRuleFileWrite PrepareAdvances(IBackupFileStorage storage, RuleTables rules,
        string scenarioDirectory, string homeDirectory, string languageExtension = "TXT")
        => Prepare(storage, rules, scenarioDirectory, homeDirectory, languageExtension, ClassicRuleWriter.ReplaceAdvances);

    public static ClassicRuleFileWrite PrepareImprovements(IBackupFileStorage storage, RuleTables rules,
        string scenarioDirectory, string homeDirectory, string languageExtension = "TXT")
        => Prepare(storage, rules, scenarioDirectory, homeDirectory, languageExtension, ClassicRuleWriter.ReplaceImprovements);

    public static ClassicRuleFileWrite PrepareUnits(IBackupFileStorage storage, RuleTables rules,
        string scenarioDirectory, string homeDirectory, string languageExtension = "TXT")
        => Prepare(storage, rules, scenarioDirectory, homeDirectory, languageExtension, ClassicRuleWriter.ReplaceUnits);

    public static ClassicRuleFileWrite PrepareTerrain(IBackupFileStorage storage, RuleTables rules,
        string scenarioDirectory, string homeDirectory, string languageExtension = "TXT")
        => Prepare(storage, rules, scenarioDirectory, homeDirectory, languageExtension, ClassicRuleWriter.ReplaceTerrain);

    public static ClassicRuleFileWrite PrepareTribes(IBackupFileStorage storage, RuleState rules,
        string scenarioDirectory, string homeDirectory, string languageExtension = "TXT")
    {
        ArgumentNullException.ThrowIfNull(rules);
        return Prepare(storage, rules.Definitions, scenarioDirectory, homeDirectory, languageExtension,
            (source, _) => ClassicRuleWriter.ReplaceTribes(source, rules));
    }

    public static ClassicRuleFileWrite PrepareCosmic(IBackupFileStorage storage, CosmicRules staged,
        string scenarioDirectory, string homeDirectory, string languageExtension = "TXT")
    {
        ArgumentNullException.ThrowIfNull(staged);
        return Prepare(storage, scenarioDirectory, homeDirectory, languageExtension,
            source => ClassicRuleWriter.ReplaceCosmic(source, staged));
    }

    private static ClassicRuleFileWrite Prepare(IBackupFileStorage storage, RuleTables rules,
        string scenarioDirectory, string homeDirectory, string languageExtension, Func<byte[], RuleTables, byte[]> replace)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return Prepare(storage, scenarioDirectory, homeDirectory, languageExtension, source => replace(source, rules));
    }

    private static ClassicRuleFileWrite Prepare(IBackupFileStorage storage, string scenarioDirectory,
        string homeDirectory, string languageExtension, Func<byte[], byte[]> replace)
    {
        ArgumentNullException.ThrowIfNull(storage);
        Directory(scenarioDirectory);
        Directory(homeDirectory);
        ArgumentException.ThrowIfNullOrEmpty(languageExtension);
        if (languageExtension.IndexOfAny(['/', '\\', '\0', '.', ':']) >= 0
            || string.Equals(languageExtension, "BAK", StringComparison.OrdinalIgnoreCase))
        { throw new ArgumentException("Rule language extension must name a distinct local file", nameof(languageExtension)); }
        string name = "RULES." + languageExtension;
        string home = Join(homeDirectory, name), scenario = Join(scenarioDirectory, name);
        bool same = string.Equals(scenarioDirectory, homeDirectory, StringComparison.Ordinal);
        string source = same ? home : scenario;
        byte[]? previous = storage.ReadAll(source);
        var kind = same ? ClassicRuleFileKind.HomeBackup : ClassicRuleFileKind.ReplaceScenario;
        if (previous is null && !same)
        {
            source = home;
            previous = storage.ReadAll(source);
            kind = ClassicRuleFileKind.NewScenario;
        }
        if (previous is null)
        { throw new FileNotFoundException("No source RULES file is available", source); }
        string destination = same ? Join(homeDirectory, "RULES.BAK") : scenario;
        string? backup = kind == ClassicRuleFileKind.ReplaceScenario ? Join(scenarioDirectory, "RULES.BAK") : null;
        return new(kind, source, destination, backup, replace(previous));
    }

    public static void Publish(IExportFileStorage storage, ClassicRuleFileWrite prepared)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(prepared);
        if (prepared.Backup is { } backup)
        { storage.ReplaceWithBackup(prepared.Destination, backup, prepared.Bytes.ToArray()); }
        else
        { storage.ReplaceAll(prepared.Destination, prepared.Bytes.ToArray()); }
    }

    private static string Join(string directory, string name) => directory.EndsWith('\\') || directory.EndsWith('/')
        ? directory + name : directory + "\\" + name;
    private static void Directory(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (path.Contains('\0'))
        { throw new ArgumentException("Rule directories cannot contain NUL", nameof(path)); }
    }
}
