using OpenCiv2.Base;

namespace OpenCiv2.Formats.Content;

public enum CreditBlockKind { Text, Heading, Blank }
public sealed record CreditBlock(CreditBlockKind Kind, string Text);
public sealed record CreditsDocument(string Id, OwnedList<CreditBlock> Blocks);

/// <summary>P10 §16 / native documents §6.4. Literal ordered credits, independent of
/// briefing messages and gameplay. An absent record is distinct from empty blocks.</summary>
public sealed class NativeCreditsContent
{
    public static OwnedList<string> StandardIds { get; } = new(["base", "multiplayer", "fantastic-worlds", "scenarios"]);
    public ResolvedFile Source { get; }
    public OwnedList<CreditsDocument> Entries { get; }
    public CreditsDocument? Find(string id) => Entries.FirstOrDefault(e => e.Id == id);

    public NativeCreditsContent(ResolvedPack pack)
    {
        var selected = pack.Localized["documents"][pack.SelectedLocale];
        Source = selected.File;
        var doc = new ContentReader(selected.Read(), Source.Receipt.Path);
        doc.Fields(["format", "locale", "briefings", "credits"], extensions: true);
        doc.At("format").Constant("openciv2-documents/1");
        doc.At("locale").Constant(pack.SelectedLocale);
        _ = doc.At("briefings").ArraySize(); // S01 owns briefing/message association admission.
        var rows = doc.At("credits");
        HashSet<string> ids = new(StringComparer.Ordinal);
        List<CreditsDocument> entries = [];
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            row.Fields(["id", "blocks"]);
            string id = row.At("id").Id();
            if (!ids.Add(id))
            { row.Error("duplicate credits identity"); }
            var blocks = row.At("blocks");
            List<CreditBlock> values = [];
            for (int j = 0; j < blocks.ArraySize(); ++j)
            {
                var block = blocks.Element(j);
                string kind = block.At("kind").Text();
                if (kind == "blank")
                { block.Fields(["kind"]); values.Add(new(CreditBlockKind.Blank, "")); }
                else
                {
                    block.Fields(["kind", "text"]);
                    if (kind is not ("text" or "heading"))
                    { block.Error("unknown credits block kind"); }
                    values.Add(new(kind == "heading" ? CreditBlockKind.Heading : CreditBlockKind.Text, block.At("text").Text(false)));
                }
            }
            entries.Add(new(id, new(values)));
        }
        Entries = new(entries);
    }
}
