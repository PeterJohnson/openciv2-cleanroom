using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public sealed record RuleFileContext(string Scenario, string Home, string Language);

/// <summary>Observed bounded file inputs/outcomes; recorded paths do not confer storage authority.</summary>
public sealed record RuleFileRead(string Path, bool Succeeded, OwnedList<byte>? Bytes);
public sealed record RuleFileOutput(OwnedList<RuleFileRead> Reads, bool? WriteSucceeded,
    string? Destination, string? Backup, string? AttemptedSha256);
