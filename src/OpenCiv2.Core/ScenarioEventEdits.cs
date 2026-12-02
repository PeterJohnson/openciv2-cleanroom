using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

/// <summary>Owned Core inspection. Host ports translate retained fields into contract drafts.</summary>
public sealed record EventEditorEntry(ulong Identity, EventInput Input);
