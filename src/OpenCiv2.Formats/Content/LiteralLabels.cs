namespace OpenCiv2.Formats.Content;

/// <summary>Strict selected labels; unused payloads remain opaque, IDs remain unique.</summary>
internal static class NativeLiteralLabels
{
    public static Dictionary<string, string> Read(ResolvedPack pack, string[] required)
    {
        var rows = NativeTextFragments.Catalog(pack).At("labels");
        Dictionary<string, string> labels = new(StringComparer.Ordinal);
        HashSet<string> ids = new(StringComparer.Ordinal);
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            string id = row.At("id").Id();
            if (!ids.Add(id))
            { row.Error("duplicate label identity"); }
            if (!required.Contains(id, StringComparer.Ordinal))
            { continue; }
            row.Fields(["id", "text"]);
            labels.Add(id, row.At("text").Text(false));
        }
        foreach (string id in required)
        {
            if (!labels.ContainsKey(id))
            { rows.Error("missing required label: " + id); }
        }

        return labels;
    }
}
