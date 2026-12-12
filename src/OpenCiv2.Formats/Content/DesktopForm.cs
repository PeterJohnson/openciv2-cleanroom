using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats.Content;

/// <summary>Native text §6.1. Operation-owned inputs and response identities.
/// Only unsubmitted drafts receive authored initials. Rendering never runs a command.</summary>
public sealed record DesktopForm(string Title, string Body, string Accept, string Cancel, string? Default,
    OwnedList<DesktopField> Fields)
{
    public static DesktopForm? Leader(ResolvedPack pack, string leader) =>
        Read(pack, "hotseat.join-name", [("leader", leader)], 23);

    public static DesktopForm? Graphics(ResolvedPack pack, GraphicsOptionChoices value) =>
        Read(pack, "options.graphics", [("throne", value.Throne), ("diplomacy", value.Diplomacy),
            ("heralds", value.Heralds), ("advances", value.AdvanceCivilopedia), ("council", value.Council),
            ("wonders", value.WonderMovies)], null);

    private static DesktopForm? Read(ResolvedPack pack, string operation, (string Id, object Value)[] bindings, int? limit)
    {
        var document = pack.Localized["text"][pack.SelectedLocale];
        var root = new ContentReader(document.Read(), document.File.Receipt.Path);
        if (!root.Has("messages"))
        { return null; }
        var messages = root.At("messages");
        ContentReader? selected = null;
        for (int i = 0; i < messages.ArraySize(); i++)
        {
            var message = messages.Element(i);
            if (message.At("id").Id() != operation)
            { continue; }
            if (selected is not null)
            { message.Error("duplicate desktop interaction"); }
            selected = message;
        }
        if (selected is null)
        { return null; }
        var row = selected;
        row.Members(["id", "parameters", "body", "choices", "inputs"], ["title", "defaults"]);
        var parameters = row.At("parameters");
        parameters.Fields(bindings.Select(b => b.Id).ToArray());
        string kind = limit.HasValue ? "text" : "checkbox";
        foreach (var binding in bindings)
        { parameters.At(binding.Id).Constant(limit.HasValue ? "text" : "boolean"); }

        string Render(ContentReader runs)
        {
            var result = new StringBuilder();
            for (int i = 0; i < runs.ArraySize(); i++)
            {
                var run = runs.Element(i);
                if (run.Has("text"))
                { run.Fields(["text"]); result.Append(run.At("text").Text(false)); }
                else
                {
                    run.Fields(["parameter"]);
                    if (!limit.HasValue)
                    { run.Error("checkbox values cannot be interpolated"); }
                    run.At("parameter").Constant("leader");
                    result.Append(bindings[0].Value);
                }
                if (result.Length > 65536)
                { run.Error("desktop form text is too long"); }
            }
            return result.ToString();
        }
        string Label(ContentReader reader)
        {
            string label = Render(reader.At("label"));
            if (string.IsNullOrWhiteSpace(label))
            { reader.Error("expected a visible form label"); }
            return label;
        }

        var choices = row.At("choices");
        Dictionary<string, string> actions = [];
        for (int i = 0; i < choices.ArraySize(); i++)
        {
            var choice = choices.Element(i);
            choice.Fields(["id", "label"]);
            string id = choice.At("id").Id();
            if (id is not ("accept" or "cancel") || !actions.TryAdd(id, Label(choice)))
            { choice.Error("invalid or duplicate form choice"); }
        }
        if (actions.Count != 2)
        { choices.Error("accept and cancel are required"); }
        string? preferred = "accept";
        if (row.Has("defaults"))
        {
            var defaults = row.At("defaults");
            defaults.Fields(["choice"]);
            preferred = defaults.At("choice").Value is null ? null : defaults.At("choice").Id();
            if (preferred is not null && !actions.ContainsKey(preferred))
            { defaults.Error("unknown default choice"); }
        }

        var inputs = row.At("inputs");
        Dictionary<string, DesktopField> fields = [];
        for (int i = 0; i < inputs.ArraySize(); i++)
        {
            var field = inputs.Element(i);
            field.Members(["id", "kind", "label"], ["initial", "maxLength"]);
            string id = field.At("id").Id();
            if (!parameters.Has(id) || fields.ContainsKey(id))
            { field.Error("unknown or duplicate form input"); }
            field.At("kind").Constant(kind);
            int? maximum = limit;
            if (field.Has("maxLength"))
            {
                if (!limit.HasValue)
                { field.Error("only text fields have a length"); }
                maximum = field.At("maxLength").Integer(1, limit.GetValueOrDefault());
            }
            object value = bindings.Single(b => b.Id == id).Value;
            if (field.Has("initial"))
            {
                var initial = field.At("initial");
                if (initial.Has("parameter"))
                {
                    initial.Fields(["parameter"]);
                    initial.At("parameter").Constant(id);
                }
                else
                {
                    initial.Fields(["literal"]);
                    var literal = initial.At("literal");
                    if (limit.HasValue)
                    { value = literal.Text(false); }
                    else if (literal.Value is JsonValue node && node.TryGetValue<bool>(out bool flag))
                    { value = flag; }
                    else
                    { literal.Error("expected a boolean initial"); }
                }
            }
            if (value is string text && (text.Contains('\0') || text.EnumerateRunes().Count() > maximum))
            { field.Error("initial name exceeds the text domain"); }
            fields.Add(id, new(id, Label(field), value as string, value is true, maximum));
        }
        if (fields.Count != bindings.Length)
        { inputs.Error("missing required form input"); }
        return new(row.Has("title") ? Render(row.At("title")) : "", Render(row.At("body")), actions["accept"],
            actions["cancel"], preferred, new(bindings.Select(b => fields[b.Id])));
    }
}

public sealed record DesktopField(string Id, string Label, string? Text, bool Checked, int? Maximum);
