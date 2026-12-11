using OpenCiv2.Base;

namespace OpenCiv2.Formats.Content;

public enum MenuEntryKind { Action, Submenu, Separator }
public sealed record MenuEntry(string Id, MenuEntryKind Kind, string? Action, string Label, OwnedList<MenuEntry> Items);
public sealed record MenuGroup(string Id, string Label, OwnedList<MenuEntry> Items);

/// <summary>Native menus §6.3 / P05. Labels and ordering carry no execution authority.</summary>
public sealed class NativeMenuContent
{
    public ResolvedFile Source { get; }
    public OwnedList<MenuGroup> Groups { get; }
    public OwnedList<string> Actions { get; }

    public NativeMenuContent(ResolvedPack pack)
    {
        var selected = pack.Localized["menus"][pack.SelectedLocale];
        Source = selected.File;
        var root = new ContentReader(selected.Read(), Source.Receipt.Path);
        root.Fields(["format", "locale", "menus"], extensions: true);
        root.At("format").Constant("openciv2-menus/1");
        root.At("locale").Constant(pack.SelectedLocale);
        var rows = root.At("menus");
        List<MenuGroup> groups = [];
        HashSet<string> groupIds = new(StringComparer.Ordinal), labels = new(StringComparer.Ordinal), actions = new(StringComparer.Ordinal);
        int count = 0;
        string Label(ContentReader row)
        { string id = row.At("label").Id(); labels.Add(id); return id; }
        OwnedList<MenuEntry> ReadItems(ContentReader items, HashSet<string> ids, int depth)
        {
            if (depth > 16)
            {
                items.Error("menu nesting exceeds the reader limit");
            }

            List<MenuEntry> entries = [];
            for (int i = 0; i < items.ArraySize(); ++i)
            {
                var row = items.Element(i);
                if (++count > 4096)
                {
                    row.Error("menu entry count exceeds the reader limit");
                }

                string id = row.At("id").Id(), kind = row.At("kind").Text();
                if (!ids.Add(id))
                {
                    row.Error("duplicate entry identity within menu");
                }

                switch (kind)
                {
                    case "separator":
                        row.Fields(["id", "kind"]);
                        entries.Add(new(id, MenuEntryKind.Separator, null, "", OwnedList<MenuEntry>.Empty));
                        break;
                    case "action":
                        row.Fields(["id", "kind", "action", "label"]);
                        string action = row.At("action").Id();
                        actions.Add(action);
                        entries.Add(new(id, MenuEntryKind.Action, action, Label(row), OwnedList<MenuEntry>.Empty));
                        break;
                    case "submenu":
                        row.Fields(["id", "kind", "label", "items"]);
                        entries.Add(new(id, MenuEntryKind.Submenu, null, Label(row), ReadItems(row.At("items"), ids, depth + 1)));
                        break;
                    default:
                        row.Error("unknown menu entry kind");
                        break;
                }
            }
            return new(entries);
        }
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            row.Fields(["id", "label", "items"]);
            if (++count > 4096)
            {
                row.Error("menu entry count exceeds the reader limit");
            }

            string id = row.At("id").Id();
            if (!groupIds.Add(id))
            {
                row.Error("duplicate menu identity");
            }

            groups.Add(new(id, Label(row), ReadItems(row.At("items"), new(StringComparer.Ordinal), 0)));
        }
        var text = NativeLiteralLabels.Read(pack, labels.ToArray());
        OwnedList<MenuEntry> Resolve(OwnedList<MenuEntry> items) => new(items.Select(entry => entry with
        { Label = entry.Kind == MenuEntryKind.Separator ? "" : text[entry.Label], Items = Resolve(entry.Items) }));
        Groups = new(groups.Select(group => group with { Label = text[group.Label], Items = Resolve(group.Items) }));
        Actions = new(actions.Order(StringComparer.Ordinal));
    }

    public void RequireActions(IEnumerable<string> registered, IEnumerable<string> required)
    {
        var allowed = registered.ToHashSet(StringComparer.Ordinal);
        foreach (string action in Actions)
        {
            if (!allowed.Contains(action))
            {
                throw new ContentException("invalid-content", Source.Receipt.Path, "unknown menu action: " + action);
            }
        }

        foreach (string action in required)
        {
            if (!Actions.Contains(action, StringComparer.Ordinal))
            {
                throw new ContentException("invalid-content", Source.Receipt.Path, "missing required menu action: " + action);
            }
        }
    }
}
