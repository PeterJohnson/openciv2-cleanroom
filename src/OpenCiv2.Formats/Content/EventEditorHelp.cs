namespace OpenCiv2.Formats.Content;

/// <summary>S03 help subjects for the nine triggers and twelve editable actions.</summary>
public static class EventEditorHelp
{
    private static readonly string[] Triggers = ["UNITKILLED", "CITYTAKEN", "TURN", "TURNINTERVAL", "NEGOTIATION", "SCENARIOLOADED", "RANDOMTURN", "NOSCHISM", "RECEIVEDTECHNOLOGY"];
    private static readonly string[] Actions = ["TEXT", "MOVEUNIT", "CREATEUNIT", "CHANGEMONEY", "PLAYWAVEFILE", "MAKEAGGRESSION", "JUSTONCE", "PLAYCDTRACK", "DONTPLAYWONDERS", "CHANGETERRAIN", "DESTROYACIVILIZATION", "GIVETECHNOLOGY"];
    public static string? Topic(bool action, int index)
    {
        var words = action ? Actions : Triggers;
        return index == -1 && !action ? "EVENTS" : (uint)index < words.Length ? words[index] : null;
    }
    public static Dictionary<string, string> Read(ResolvedPack pack, bool complete = false)
    {
        var subjects = Triggers.Concat(Actions).Append("EVENTS").ToDictionary(word => "events." + word.ToLowerInvariant());
        var rows = NativeTextFragments.Catalog(pack).At("helpTopics");
        Dictionary<string, string> result = [];
        for (int i = 0; i < rows.ArraySize(); i++)
        {
            var row = rows.Element(i);
            var subject = row.At("subject");
            if (!subject.Has("interaction") || !subjects.TryGetValue(subject.At("interaction").Id(), out string? word))
            { continue; }
            subject.Fields(["interaction"]);
            row.At("parameters").Fields([]);
            var body = row.At("body");
            var text = new System.Text.StringBuilder();
            for (int n = 0; n < body.ArraySize(); n++)
            {
                var run = body.Element(n);
                run.Fields(["text"]);
                text.Append(run.At("text").Text(false));
            }
            if (text.Length > 65536 || string.IsNullOrWhiteSpace(text.ToString()) || !result.TryAdd(word, text.ToString()))
            { row.Error("Expected one nonempty description per event topic"); }
        }
        if (complete && result.Count != subjects.Count)
        { rows.Error("Missing bundled event editor topics"); }
        return result;
    }
}
