using System.Text;
using OpenCiv2.Base;

namespace OpenCiv2.Formats.Classic;

public sealed record ClassicMenuItem(int Command, string Label);
public sealed record ClassicMenuGroup(string Section, string Label, OwnedList<ClassicMenuItem> Items);
public sealed record ClassicMenuDocument(OwnedList<ClassicMenuGroup> Groups, string? MissingSection);

/// <summary>P05 Appendix B / D: fixed MENU section order and IDs; separators consume no row.
/// Text remains literal. Shortcut suffixes never grant command bindings.</summary>
public static class ClassicMenuText
{
    private static readonly (string Section, int[] Commands)[] Sections =
    [
        ("GAME", [0x101, 0x102, 0x103, 0x104, 0x105, 0, 0x106, 0, 0x110, 0x120, 0x130, 0, 0x131, 0x132, 0, 0x1f0, 0x1f1]),
        ("KINGDOM", [0x201, 0, 0x205, 0x210, 0, 0x220]),
        ("VIEW", [0x301, 0x302, 0, 0x310, 0x311, 0, 0x320, 0x321, 0x322, 0x324, 0, 0x327, 0x328, 0x330, 0x340]),
        ("ORDERS", [0x401, 0x410, 0x411, 0x412, 0x413, 0, 0x417, 0x418, 0x41b, 0x420, 0x421, 0, 0x430, 0x440, 0x441, 0x442, 0x445, 0, 0x450, 0x451, 0, 0x460, 0x468, 0x470, 0x480, 0, 0x490]),
        ("ADVISORS", [0x507, 0x500, 0, 0x501, 0x502, 0x503, 0, 0x504, 0x505, 0x506, 0, 0x508]),
        ("WORLD", [0x601, 0x602, 0x603, 0, 0x605, 0x606]),
        ("CHEAT", [0x701, 0, 0x711, 0x712, 0x713, 0, 0x721, 0x722, 0, 0x731, 0x732, 0x740, 0x748, 0x750, 0x752, 0, 0x755, 0x760, 0x765, 0, 0x768, 0x770]),
        ("EDITOR", [0x801, 0, 0x802, 0x803, 0x804, 0x805, 0x806, 0x807, 0x808, 0x809]),
        ("PEDIA", [0x901, 0x903, 0x905, 0x907, 0, 0x909, 0x90b, 0, 0x90d, 0, 0x9f0])
    ];

    /// <summary>Apply owned captions to the fixed P05 order without reading a MENU file.</summary>
    public static ClassicMenuDocument Create(Func<string, string> group, Func<int, string> item) =>
        new(new(Sections.Select(section => new ClassicMenuGroup(section.Section, group(section.Section),
            new(section.Commands.Select(id => new ClassicMenuItem(id, id == 0 ? "" : item(id))))))), null);

    public static ClassicMenuDocument Read(TextReader reader)
    {
        List<ClassicMenuGroup> groups = [];
        try
        {
            foreach (var (section, commands) in Sections)
            {
                byte[] key = Encoding.ASCII.GetBytes(section);
                // Reuse the selected stream, including rewind; do not independently select
                // home sections after an override has supplied GAME.
                bool found = groups.Count == 0 ? reader.Open("MENU", key) : reader.OpenLow(null, key);
                if (!found)
                { return new(new(groups), section); }
                string title = Row();
                List<ClassicMenuItem> items = [];
                foreach (int command in commands)
                { items.Add(new(command, command == 0 ? "" : Row())); }
                groups.Add(new(section, title, new(items)));
            }
            return new(new(groups), null);
        }
        finally { reader.Close(); }

        string Row()
        {
            if (reader.NextLineStatus() != TextReadStatus.Line)
            { throw new InvalidDataException("MENU ended before its declared rows were read"); }
            return ClassicText.DecodeWindows1252(reader.Line, "menu");
        }
    }
}
