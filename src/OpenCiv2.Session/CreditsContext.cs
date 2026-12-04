using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>P10 selected public authored content, with the active desktop binding.
/// Null Native means classic resources; an empty native catalog never falls back.</summary>
public sealed record CreditsContext(ClientIdentity Observer, NativeCreditsContent? Native);
