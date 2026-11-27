using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using GameCalendar = OpenCiv2.Core.Calendar;

namespace OpenCiv2.Session;

public sealed record ScenarioBriefingArguments(string Name, int TechnologyParadigm, string Start, string End);
public sealed record ScenarioBriefing(string Resource, ScenarioBriefingArguments Arguments, bool Authored, int? UnitType);
public sealed record ScenarioCivilizationOption(int Civilization, string Plural, string Leader);
public sealed record ScenarioLeaderResponse(bool Accepted, string Name);

/// <summary>S01 semantic setup choices on the host's serialized candidate lane.
/// LoadBriefing selects the authored resource (or reports absence for the generic message).
/// A civilization reply is one of the offered civilization identities, not a UI row index.
/// Presentation owns text formatting, supported assets and menu audio.</summary>
public sealed record ScenarioPlayerSetupServices(
    Func<int, string> FormatCalendar,
    Func<string, ScenarioBriefingArguments, bool> LoadBriefing,
    Func<ScenarioBriefing, int> ShowBriefing,
    Func<OwnedList<ScenarioCivilizationOption>, int> ChooseCivilization,
    Func<Difficulty, int> ChooseDifficulty,
    Func<Gender, int> ChooseGender,
    Func<string, ScenarioLeaderResponse> ChooseLeader)
{
    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(FormatCalendar);
        ArgumentNullException.ThrowIfNull(LoadBriefing);
        ArgumentNullException.ThrowIfNull(ShowBriefing);
        ArgumentNullException.ThrowIfNull(ChooseCivilization);
        ArgumentNullException.ThrowIfNull(ChooseDifficulty);
        ArgumentNullException.ThrowIfNull(ChooseGender);
        ArgumentNullException.ThrowIfNull(ChooseLeader);
    }
}

/// <summary>S01 §§3–4 after successful complete F06 loading. Requires an inactive candidate;
/// no player lease may survive human selection. Returns false to request file selection/reload,
/// retaining accepted setup effects. The caller owns F06, candidate isolation and installation.
/// Admits nominal difficulty/gender choices, Unicode names of at most 23 characters and no NUL.</summary>
public static class ScenarioPlayerSetup
{
    public static bool Select(SessionRuntime runtime, string selectedPath, string languageExtension,
        CalendarValues calendar, ScenarioPlayerSetupServices services)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(calendar);
        ArgumentNullException.ThrowIfNull(services);
        services.Validate();
        if (runtime.Active)
        { throw new InvalidOperationException("Scenario human selection requires an inactive candidate"); }
        if (runtime.World.Globals.Multiplayer != GameMode.SinglePlayer)
        { throw new NotSupportedException("This scenario setup selects one local human"); }
        ArgumentException.ThrowIfNullOrEmpty(selectedPath);
        ArgumentException.ThrowIfNullOrEmpty(languageExtension);
        if (selectedPath.Contains('\0') || languageExtension.Any(c => c is '\0' or '\\' or '/' or '.'))
        { throw new ArgumentException("Scenario briefing requires a selected path and a bare language extension"); }
        int separator = Math.Max(selectedPath.LastIndexOf('\\'), selectedPath.LastIndexOf('/'));
        int dot = selectedPath.LastIndexOf('.');
        string resource = (dot > separator ? selectedPath[..dot] : selectedPath) + "." + languageExtension;
        using var pin = runtime.PinWorld();
        var world = runtime.World;
        var rules = runtime.Process.Rules;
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
        if (services.ShowBriefing(new(resource, arguments, authored, sprite)) < 0)
        { return false; }
        var options = new OwnedList<ScenarioCivilizationOption>(Enumerable.Range(1, EntityLimits.PlayerCivilizations)
            .Where(c => world.Globals.CivsAlive.Contains(c))
            .Select(c => new ScenarioCivilizationOption(c, CivilizationText.Plural(world, rules, c), CivilizationText.Leader(world, rules, c))));
        int human = services.ChooseCivilization(options);
        if (human < 0)
        { return false; }
        if (!options.Any(o => o.Civilization == human))
        { throw new ArgumentOutOfRangeException(nameof(human), "Scenario civilization was not offered"); }
        world.Multiplayer.Saved.ResumeCiv = unchecked((byte)world.Multiplayer.LocalHuman);
        world.Multiplayer.ResumeCiv = world.Multiplayer.Saved.ResumeCiv;
        world.Globals.HumanPlayers = CivilizationSet.Only(human);
        world.Globals.PlayerCiv = unchecked((sbyte)(byte)human);
        world.Multiplayer.LocalHuman = human;
        world.Globals.TurnCiv = unchecked((sbyte)(byte)human);
        world.Globals.GameOptions.Tutorial = false;
        for (; ; )
        {
            int level = services.ChooseDifficulty(world.Globals.Difficulty);
            if (level < 0)
            { return false; }
            if (level >= RuleLimits.Difficulties)
            { throw new ArgumentOutOfRangeException(nameof(level), "Scenario difficulty requires an offered level"); }
            world.Globals.Difficulty = (Difficulty)level;
            world.Globals.GameOptions.Tutorial = level == 0;
            var leader = rules.Leaders[world.Civilizations[world.Multiplayer.LocalHuman].Tribe];
            int gender = services.ChooseGender(leader.Female ? Gender.Female : Gender.Male);
            if (gender < 0)
            { continue; }
            if (gender > 1)
            { throw new ArgumentOutOfRangeException(nameof(gender), "Scenario gender requires an offered choice"); }
            // A choice can expose a different live player/tribe; apply to the current target.
            int current = world.Multiplayer.LocalHuman;
            leader = rules.Leaders[world.Civilizations[current].Tribe];
            leader.Female = gender != 0;
            world.Civilizations[current].Flags.FemaleLeader = gender != 0;
            for (int government = 0; government < RuleLimits.Governments; ++government)
            {
                var defaults = rules.Definitions.Governments[government].Titles;
                leader.Titles[government][0] = new(RuleText.Display(defaults.Male));
                leader.Titles[government][1] = new(RuleText.Display(defaults.Female));
            }
            var response = services.ChooseLeader(CivilizationText.Leader(world, rules, world.Multiplayer.LocalHuman));
            if (!response.Accepted)
            { continue; }
            if (response.Name is null || response.Name.Contains('\0') || response.Name.EnumerateRunes().Count() > 23)
            { throw new ArgumentOutOfRangeException(nameof(response), "Scenario leader requires at most 23 characters without NUL"); }
            current = world.Multiplayer.LocalHuman;
            world.Names[current].Leader = response.Name;
            rules.Leaders[world.Civilizations[current].Tribe].LeaderName = new(response.Name, Custom: true);
            world.Multiplayer.Saved.ResumeEvent = 1;
            world.Multiplayer.ResumeEvent = 1;
            return true;
        }
    }
}
