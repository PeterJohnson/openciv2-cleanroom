using OpenCiv2.Session;

namespace OpenCiv2.App;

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
}
