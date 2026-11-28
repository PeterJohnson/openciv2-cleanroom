using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using GameCalendar = OpenCiv2.Core.Calendar;

namespace OpenCiv2.Session;

public sealed record ScenarioBriefingServices(
    Func<int, string> FormatCalendar,
    Func<string, ScenarioBriefingArguments, bool> LoadBriefing,
    Func<ScenarioBriefing, int> ShowBriefing);

/// <summary>S01 §3 single-player/local post-load options and briefing. Requires an inactive
/// candidate after F06 completion; a negative reply requests file selection.</summary>
public static class ScenarioBriefingSetup
{
    public static bool Show(SessionRuntime runtime, string selectedPath, string languageExtension,
        CalendarValues calendar, ScenarioBriefingServices services)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.FormatCalendar);
        ArgumentNullException.ThrowIfNull(services.LoadBriefing);
        ArgumentNullException.ThrowIfNull(services.ShowBriefing);
        if (runtime.Active)
        { throw new InvalidOperationException("Scenario briefing requires an inactive candidate"); }
        using var pin = runtime.PinWorld();
        ArgumentException.ThrowIfNullOrEmpty(selectedPath);
        ArgumentException.ThrowIfNullOrEmpty(languageExtension);
        if (selectedPath.Contains('\0') || languageExtension.Any(c => c is '\0' or '\\' or '/' or '.'))
        { throw new ArgumentException("Scenario briefing requires a selected path and a bare language extension"); }
        int separator = Math.Max(selectedPath.LastIndexOf('\\'), selectedPath.LastIndexOf('/'));
        int dot = selectedPath.LastIndexOf('.');
        string resource = (dot > separator ? selectedPath[..dot] : selectedPath) + "." + languageExtension;
        var world = runtime.World;
        world.Globals.GameOptions = runtime.Process.OrdinaryPreferences.GameOptions;
        world.Globals.GameOptions.CheatMode = false;
        world.Globals.MessageOptions = runtime.Process.OrdinaryPreferences.DisabledMessages;
        string name = world.Scenario.Name;
        int paradigm = world.Scenario.TechnologyParadigm;
        string start = services.FormatCalendar(GameCalendar.Year(world.Globals.Turn, world.Globals, world.Scenario, calendar));
        int endYear = world.Scenario.MaximumTurns == 0 ? 2000
            : GameCalendar.Year(world.Scenario.MaximumTurns, world.Globals, world.Scenario, calendar);
        string end = services.FormatCalendar(endYear);
        var arguments = new ScenarioBriefingArguments(name, paradigm, start, end);
        bool authored = services.LoadBriefing(resource, arguments);
        int? sprite = null;
        if (authored && world.Globals.ActiveUnit is { } active && active.Value < world.Entities.Units.End)
        {
            ref var unit = ref world.Entities.Units.At(active);
            if (unit.Token.Occupied && unit.Owner.Value == world.Scenario.ObjectiveCiv)
            { sprite = unit.Type.Value; }
        }
        return services.ShowBriefing(new(resource, arguments, authored, sprite)) >= 0;
    }
}
