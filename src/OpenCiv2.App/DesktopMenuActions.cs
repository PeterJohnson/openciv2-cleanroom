using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal enum DesktopEditorSection { Advances, Cities, Effects, Improvements, Terrain, Tribes, Units, Events }
internal enum DesktopWorldEditorAction
{
    Toggle, CreateUnit, Reveal, Human, Turn, DestroyCivilization, CompleteResearch, Technologies,
    Government, Terrain, DestroyUnits, Money, Unit, City, Civilization, ScenarioParameters, SaveScenario, ScenarioMode
}

/// <summary>The main desktop menu surface. IDs select existing handlers, never authored code.</summary>
internal static class DesktopMenuActions
{
    public static IReadOnlyList<(string Group, string[] Controls)> Groups { get; } =
    [
        ("Game", ["save", "save-native", "new-game", "password", "end", SinglePlayerSession.Retire, SinglePlayerSession.Quit]),
        ("Orders", [SinglePlayerSession.Found, SinglePlayerSession.Wait, SinglePlayerSession.Fortify, SinglePlayerSession.Sleep,
            SinglePlayerSession.Home, SinglePlayerSession.Automate, SinglePlayerSession.Pillage, SinglePlayerSession.Disband,
            SinglePlayerSession.Unload, SinglePlayerSession.Airlift, "goto", "paradrop", "locate"]),
        ("Movement", Enumerable.Range(0, 8).Select(i => "move." + i).ToArray()),
        ("Terrain", LocalPlayCommands.WorkJobs.Select(job => "work." + job.Id).ToArray()),
        ("City", ["city.manage", "city.prepare", SinglePlayerSession.ChooseProduction, SinglePlayerSession.Buy, SinglePlayerSession.ProductionAdvice]),
        ("Reports", [SinglePlayerSession.EditRates, SinglePlayerSession.Revolution, SinglePlayerSession.ResearchGoal,
            SinglePlayerSession.ViewScore, SinglePlayerSession.History, SinglePlayerSession.Hall, SinglePlayerSession.Foreign,
            SinglePlayerSession.Council, SinglePlayerSession.Spaceship, SinglePlayerSession.Commodities, "advisors", "throne"]),
        ("Tools", ["editor", "cancel-control-pause", "script.start", "script.pause", "script.cancel", "scenario-script.pause", "scenario-script.cancel"]),
        ("Help", ["encyclopedia", "media", "credits"])
    ];
    public static string Identity(string control) => "desktop." + control;
    public static IEnumerable<string> Controls => Groups.SelectMany(group => group.Controls);
    public static IEnumerable<string> Registered => Controls.Select(Identity);

    // P05 Appendix B. Unmapped commands have no handler and remain disabled;
    // similar-looking report/editor commands must not alias a different operation.
    public static string? ClassicControl(int command) => command switch
    {
        0x101 => "options.game",
        0x102 => "options.graphics",
        0x103 => "options.messages",
        0x104 => "options.multiplayer",
        0x105 => "profile",
        0x106 => "music.pick",
        0x110 => "save",
        0x120 => "load-game",
        0x130 => "join",
        0x131 => "password",
        0x132 => "timer",
        0x1f0 => SinglePlayerSession.Retire,
        0x1f1 => SinglePlayerSession.Quit,
        0x1f2 => "exit-hotseat",
        0x201 => SinglePlayerSession.EditRates,
        0x205 => "throne",
        0x210 => "find",
        0x301 => LocalGameplaySession.FocusPieces,
        0x302 => LocalGameplaySession.ViewPieces,
        0x328 => "map.arrange",
        0x310 => "map.in",
        0x311 => "map.out",
        0x320 => "map.max",
        0x321 => "map.standard",
        0x322 => "map.medium",
        0x324 => "map.min",
        0x327 => "map.grid",
        0x330 => "map.bare",
        0x340 => "map.center",
        0x220 => SinglePlayerSession.Revolution,
        0x401 => SinglePlayerSession.Found,
        0x410 => "work.5",
        0x411 => "work.6",
        0x412 => "work.7",
        0x413 => "work.8",
        0x417 => "work.10",
        0x418 => "work.4",
        0x420 => "work.9",
        0x41b => SinglePlayerSession.Automate,
        0x421 => SinglePlayerSession.Pillage,
        0x430 => SinglePlayerSession.Unload,
        0x440 => "goto",
        0x441 => "paradrop",
        0x442 => SinglePlayerSession.Airlift,
        0x445 => SinglePlayerSession.Home,
        0x450 => SinglePlayerSession.Fortify,
        0x451 => SinglePlayerSession.Sleep,
        0x460 => SinglePlayerSession.Disband,
        0x468 => SinglePlayerSession.Select,
        0x470 => SinglePlayerSession.Wait,
        0x480 => PlayerMovementCommands.Skip,
        0x490 => "end",
        0x500 => SinglePlayerSession.Council,
        0x503 => SinglePlayerSession.Foreign,
        0x603 => SinglePlayerSession.ViewScore,
        0x606 => SinglePlayerSession.Spaceship,
        0x9f0 => "credits",
        _ when ClassicAdvisor(command) is not null => "advisors",
        _ when ClassicEncyclopedia(command) is not null => "encyclopedia",
        _ when ClassicEditor(command) is not null => "editor",
        _ when ClassicWorldEditor(command) is not null => "editor",
        _ => null
    };

    public static DesktopEditorSection? ClassicEditor(int command) => command switch
    {
        0x802 => DesktopEditorSection.Advances,
        0x803 => DesktopEditorSection.Cities,
        0x804 => DesktopEditorSection.Effects,
        0x805 => DesktopEditorSection.Improvements,
        0x806 => DesktopEditorSection.Terrain,
        0x807 => DesktopEditorSection.Tribes,
        0x808 => DesktopEditorSection.Units,
        0x809 => DesktopEditorSection.Events,
        _ => null
    };

    public static DesktopWorldEditorAction? ClassicWorldEditor(int command) => command switch
    {
        0x701 => DesktopWorldEditorAction.Toggle,
        0x711 => DesktopWorldEditorAction.CreateUnit,
        0x712 => DesktopWorldEditorAction.Reveal,
        0x713 => DesktopWorldEditorAction.Human,
        0x721 => DesktopWorldEditorAction.Turn,
        0x722 => DesktopWorldEditorAction.DestroyCivilization,
        0x731 => DesktopWorldEditorAction.CompleteResearch,
        0x732 => DesktopWorldEditorAction.Technologies,
        0x740 => DesktopWorldEditorAction.Government,
        0x748 => DesktopWorldEditorAction.Terrain,
        0x750 => DesktopWorldEditorAction.DestroyUnits,
        0x752 => DesktopWorldEditorAction.Money,
        0x755 => DesktopWorldEditorAction.Unit,
        0x760 => DesktopWorldEditorAction.City,
        0x765 => DesktopWorldEditorAction.Civilization,
        0x768 => DesktopWorldEditorAction.ScenarioParameters,
        0x770 => DesktopWorldEditorAction.SaveScenario,
        0x801 => DesktopWorldEditorAction.ScenarioMode,
        _ => null
    };

    public static AdvisorKind? ClassicAdvisor(int command) => command switch
    {
        0x501 => AdvisorKind.CityStatus,
        0x502 => AdvisorKind.Military,
        0x504 => AdvisorKind.Attitudes,
        0x505 => AdvisorKind.Trade,
        0x506 => AdvisorKind.Science,
        0x508 => AdvisorKind.Casualties,
        0x601 => AdvisorKind.Wonders,
        0x602 => AdvisorKind.TopCities,
        0x605 => AdvisorKind.Demographics,
        _ => null
    };

    public static EncyclopediaKind? ClassicEncyclopedia(int command) => command switch
    {
        0x901 => EncyclopediaKind.Advance,
        0x903 => EncyclopediaKind.Improvement,
        0x905 => EncyclopediaKind.Wonder,
        0x907 => EncyclopediaKind.Unit,
        0x909 => EncyclopediaKind.Government,
        0x90b => EncyclopediaKind.Terrain,
        0x90d => EncyclopediaKind.Concept,
        _ => null
    };
}
