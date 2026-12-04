using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.App;

/// <summary>One owned text source for the lifetime of an About view.</summary>
public sealed record CreditsPages(ClientIdentity Observer, OwnedList<string> Ids, Func<string, CreditsDocument?> Read);
