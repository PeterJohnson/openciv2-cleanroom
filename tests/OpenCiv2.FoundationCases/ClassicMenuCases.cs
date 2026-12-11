using System.Text;
using OpenCiv2.Formats.Classic;
using Reader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Authored rows, independently counted from P05 Appendix B; no stock text payload.
    public static string ClassicMenuFixture() => string.Concat(new (string Section, int Rows)[]
    {
        ("GAME", 13), ("KINGDOM", 4), ("VIEW", 12), ("ORDERS", 22), ("ADVISORS", 9),
        ("WORLD", 5), ("CHEAT", 17), ("EDITOR", 9), ("PEDIA", 8)
    }.Select(section => "@" + section.Section + "\n_" + section.Section + " café\n"
        + string.Concat(Enumerable.Range(1, section.Rows).Select(i => section.Section + " row " + i + "\tCtrl+Q\n"))));

    private static void ClassicMenuRows()
    {
        using var reader = new Reader(new(), new("", "", ""), new((_, _) => new("MENU.TXT", new MemoryTextStream(Encoding.Latin1.GetBytes(ClassicMenuFixture())))), TextCase.Ascii);
        var menus = ClassicMenuText.Read(reader);
        Equal(null, menus.MissingSection); Equal(false, reader.IsOpen);
        Sequence(new[] { "GAME", "KINGDOM", "VIEW", "ORDERS", "ADVISORS", "WORLD", "CHEAT", "EDITOR", "PEDIA" }, menus.Groups.Select(g => g.Section));
        Equal("_GAME café", menus.Groups[0].Label);
        Equal(99, menus.Groups.Sum(g => g.Items.Count(i => i.Command != 0)));
        Equal(27, menus.Groups.Sum(g => g.Items.Count(i => i.Command == 0)));
        Equal(99, menus.Groups.SelectMany(g => g.Items).Where(i => i.Command != 0).Select(i => i.Command).Distinct().Count());
        Equal("GAME row 7\tCtrl+Q", menus.Groups[0].Items.Single(i => i.Command == 0x110).Label);
        Equal("ORDERS row 22\tCtrl+Q", menus.Groups[3].Items.Single(i => i.Command == 0x490).Label);
        Equal("PEDIA row 8\tCtrl+Q", menus.Groups[8].Items.Single(i => i.Command == 0x9f0).Label);
        Sequence(new[] { 0x401, 0x410, 0x411, 0x412, 0x413, 0, 0x417, 0x418, 0x41b, 0x420, 0x421, 0, 0x430, 0x440, 0x441, 0x442, 0x445, 0, 0x450, 0x451, 0, 0x460, 0x468, 0x470, 0x480, 0, 0x490 }, menus.Groups[3].Items.Select(i => i.Command));
    }
    private static void ClassicMenuSelection()
    {
        var opens = new List<string>();
        string complete = ClassicMenuFixture();
        string game = complete[..complete.IndexOf("@KINGDOM", StringComparison.Ordinal)];
        using var reader = new Reader(new(), new("working", "scenario", "home", "FRE"), new((directory, name) =>
        {
            opens.Add(directory + "/" + name);
            return new(name, new MemoryTextStream(Encoding.Latin1.GetBytes(directory == "scenario" ? game : complete)));
        }), TextCase.Ascii);
        var partial = ClassicMenuText.Read(reader);
        Equal(1, partial.Groups.Count); Equal("KINGDOM", partial.MissingSection);
        Sequence(new[] { "scenario/MENU.FRE" }, opens); Equal(false, reader.IsOpen);
        opens.Clear();
        using var fallback = new Reader(new(), new("working", "scenario", "home", "FRE"), new((directory, name) =>
        {
            opens.Add(directory + "/" + name);
            return directory == "home" ? new(name, new MemoryTextStream(Encoding.Latin1.GetBytes(complete))) : new();
        }), TextCase.Ascii);
        Equal(9, ClassicMenuText.Read(fallback).Groups.Count);
        Sequence(new[] { "scenario/MENU.FRE", "home/MENU.FRE" }, opens);
        // Once selected, sections can rewind within that stream.
        string reordered = complete[game.Length..] + game;
        using var rewind = new Reader(new(), new("", "", ""), new((_, _) => new("MENU.TXT", new MemoryTextStream(Encoding.Latin1.GetBytes(reordered)))), TextCase.Ascii);
        Equal(9, ClassicMenuText.Read(rewind).Groups.Count);
    }
    private static void ClassicMenuFailures()
    {
        using var absent = new Reader(new(), new("", "", ""), new((_, _) => new()), TextCase.Ascii);
        var missing = ClassicMenuText.Read(absent); Equal(0, missing.Groups.Count); Equal("GAME", missing.MissingSection);
        using var truncated = new Reader(new(), new("", "", ""), new((_, _) => new("MENU.TXT", new MemoryTextStream("@GAME\nGame\n"u8))), TextCase.Ascii);
        bool rejected = false;
        try { ClassicMenuText.Read(truncated); } catch (InvalidDataException) { rejected = true; }
        Equal(true, rejected); Equal(false, truncated.IsOpen);
    }
}
