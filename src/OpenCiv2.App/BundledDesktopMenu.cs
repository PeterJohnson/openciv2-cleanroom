using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.App;

/// <summary>The shipped English tree supplies the legacy supported-action contract.
/// Apply the P05 presentation only to that exact default. Even a single changed
/// label or reordered entry keeps the authored native tree and literal labels.</summary>
internal static class BundledDesktopMenu
{
    private static readonly Lazy<NativeMenuContent> shipped = new(() => new(ClassicContent.Builtin.Load()));
    internal static bool IsDefault(NativeMenuContent menu) => menu.Groups.Equals(shipped.Value.Groups);
    internal static ClassicMenuDocument Create() => ClassicMenuText.Create(section => section switch
    {
        "GAME" => "&Game",
        "KINGDOM" => "&Kingdom",
        "VIEW" => "&View",
        "ORDERS" => "&Orders",
        "ADVISORS" => "&Advisors",
        "WORLD" => "&World",
        "CHEAT" => "&Cheat",
        "EDITOR" => "&Editor",
        "PEDIA" => "Civilo&pedia",
        _ => throw new ArgumentOutOfRangeException(nameof(section))
    }, Label);

    // Use only the owned P05 labels for display of the working key. The
    // supplied suffix survives a round trip but never registers a shortcut.
    internal static string DisplayLabel(ClassicMenuItem item)
    {
        if (item.Command is 0 or 0x1f2 or 0x1f3 or 0x1f4)
        { return item.Label; }
        string standard = Label(item.Command);
        int divider = standard.IndexOf('|');
        string key = divider < 0 ? "" : standard[(divider + 1)..];
        int split = item.Label.IndexOfAny(['|', '\t']);
        if (split < 0)
        { return key.Length == 0 ? item.Label : item.Label + "\t" + key; }
        string supplied = item.Label[(split + 1)..].Trim();
        // Distinguish case-sensitive characters such as p/P and t/T.
        if (string.Equals(key, supplied, key.Length == 1 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase))
        {
            return item.Label;
        }

        string source = supplied.Length == 0 ? "" : $"  (file shows {supplied})";
        return item.Label[..split] + "\t" + (key.Length == 0 ? "Menu only" : key) + source;
    }

    private static string Label(int command) => command switch
    {
        0x101 => "Game &options…|Ctrl+O",
        0x102 => "&Graphics…|Ctrl+P",
        0x103 => "&City reports…|Ctrl+E",
        0x104 => "&Multiplayer options…|Ctrl+Y",
        0x105 => "Game pro&file…",
        0x106 => "Pick m&usic…",
        0x110 => "&Save game…|Ctrl+S",
        0x120 => "&Load game…|Ctrl+L",
        0x130 => "&Join game…|Ctrl+J",
        0x131 => "Pass&word…|Ctrl+W",
        0x132 => "Turn &timer…|Ctrl+T",
        0x1f0 => "&Retire…|Ctrl+R",
        0x1f1 => "&Quit game…|Ctrl+Q",
        0x201 => "&Tax rates…|T",
        0x205 => "T&hrone room|H",
        0x210 => "Find &city…|C",
        0x220 => "&Revolution…|R",
        0x301 => "&Move pieces|v",
        0x302 => "&View pieces|v",
        0x310 => "Zoom &in|z",
        0x311 => "Zoom &out|x",
        0x320 => "Ma&ximum zoom|Ctrl+Z",
        0x321 => "&Standard zoom|Z",
        0x322 => "M&edium zoom|X",
        0x324 => "Mi&nimum zoom|Ctrl+X",
        0x327 => "Map &grid|Ctrl+G",
        0x328 => "&Arrange windows",
        0x330 => "Show hidden &terrain|t",
        0x340 => "&Center map|c",
        0x401 => "&Build city|b",
        0x410 => "Build &road|r",
        0x411 => "&Irrigate|i",
        0x412 => "Build &mine|m",
        0x413 => "Transf&orm|o",
        0x417 => "Build airbas&e|e",
        0x418 => "Build for&tress|f",
        0x41b => "Automate wor&k|k",
        0x420 => "Clean &pollution|p",
        0x421 => "Pi&llage|P",
        0x430 => "&Unload|u",
        0x440 => "&Go to city…|g",
        0x441 => "Paradrop (&J)|p",
        0x442 => "Airli&ft…|l",
        0x445 => "&Home city|h",
        0x450 => "Fortif&y|f",
        0x451 => "&Sleep|s",
        0x460 => "&Disband…|D",
        0x468 => "&Activate unit…|a",
        0x470 => "&Wait|w",
        0x480 => "Skip mo&vement|Space",
        0x490 => "E&nd turn|Ctrl+N",
        0x507 => "&Chat|Ctrl+C",
        0x500 => "&High Council|Ctrl+Shift+T",
        0x501 => "City &status|F1",
        0x502 => "&Defense Minister|F2",
        0x503 => "&Foreign Minister|F3",
        0x504 => "&Attitude Advisor|F4",
        0x505 => "&Trade Advisor|F5",
        0x506 => "Science Ad&visor|F6",
        0x508 => "Cas&ualties|Ctrl+D",
        0x601 => "&Wonders of the World|F7",
        0x602 => "&Top Five Cities|F8",
        0x603 => "&Civilization score|F9",
        0x605 => "&Demographics|F11",
        0x606 => "&Spaceships|F12",
        0x701 => "Toggle &cheat mode|Ctrl+K",
        0x711 => "Create &unit…|Shift+F1",
        0x712 => "&Reveal map…|Shift+F2",
        0x713 => "&Human control…|Shift+F3",
        0x721 => "Set &year…|Shift+F4",
        0x722 => "&Eliminate civilization…|Shift+F5",
        0x731 => "Complete rese&arch…|Shift+F6",
        0x732 => "Edit tech&nologies…|Ctrl+Shift+F6",
        0x740 => "Force &government…|Shift+F7",
        0x748 => "Change &terrain…|Shift+F8",
        0x750 => "&Destroy units|Ctrl+Shift+D",
        0x752 => "Change &money…|Shift+F9",
        0x755 => "Ed&it unit…|Ctrl+Shift+U",
        0x760 => "Edit city (&B)…|Ctrl+Shift+C",
        0x765 => "Edit &king…|Ctrl+Shift+K",
        0x768 => "Scenario &parameters…|Ctrl+Shift+P",
        0x770 => "&Save scenario…|Ctrl+Shift+S",
        0x801 => "&Scenario mode|Ctrl+F",
        0x802 => "&Advances…|Ctrl+Shift+1",
        0x803 => "&Cities…|Ctrl+Shift+2",
        0x804 => "&Effects…|Ctrl+Shift+3",
        0x805 => "&Improvements…|Ctrl+Shift+4",
        0x806 => "&Terrain…|Ctrl+Shift+5",
        0x807 => "T&ribes…|Ctrl+Shift+6",
        0x808 => "&Units…|Ctrl+Shift+7",
        0x809 => "E&vents…|Ctrl+Shift+8",
        0x901 => "&Advances",
        0x903 => "&Improvements",
        0x905 => "&Wonders",
        0x907 => "&Units",
        0x909 => "&Governments",
        0x90b => "&Terrain",
        0x90d => "Game &concepts",
        0x9f0 => "A&bout…",
        _ => throw new ArgumentOutOfRangeException(nameof(command))
    };
}
