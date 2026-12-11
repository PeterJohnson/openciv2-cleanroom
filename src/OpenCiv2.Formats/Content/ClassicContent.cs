using OpenCiv2.Base;

namespace OpenCiv2.Formats.Content;

/// <summary>Bundled English presentation plus the separately approved stock data.
/// Mounting uses immutable embedded bytes and never opens an installation directory.</summary>
public static partial class ClassicContent
{
    public const string ScenarioId = "generated.classic";
    private static readonly Lazy<ContentArchive> BuiltinValue = new(Load);
    public static ContentArchive Builtin => BuiltinValue.Value;

    private static ContentArchive Load()
    {
        var sources = ClassicRulesContent.Builtin.Sources.ToDictionary(s => s.Receipt.Path,
            s => new ContentSource(s.Receipt.Identity, s.Bytes), StringComparer.Ordinal);
        foreach (string name in new[] { "text.en.json", "encyclopedia.en.json", "menus.en.json",
            "documents.en.json", "council.en.json", "events.json" })
        { sources.Add(name, Source(name)); }
        var archive = ContentArchive.Capture(new(Source("content.json"), (directory, path) =>
            directory.Length == 0 && sources.TryGetValue(path, out var source) ? source
            : throw new ContentException("missing-source", path, "Unknown bundled component")));
        Validate(archive.Load());
        return archive;
    }

    private static ContentSource Source(string name)
    {
        using var stream = typeof(ClassicContent).Assembly.GetManifestResourceStream("OpenCiv2.ClassicContent." + name)
            ?? throw new InvalidOperationException("Missing bundled presentation component: " + name);
        using var output = new MemoryStream();
        stream.CopyTo(output);
        return new("builtin:openciv2.classic.en/1/" + name, new(output.ToArray()));
    }
}
