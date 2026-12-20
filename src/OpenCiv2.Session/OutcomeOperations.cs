using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class OutcomeText
{
    public static string Leader(OperationContext c, int owner) => CivilizationText.Leader(c.World, c.Process.Rules, owner);
    public static string Plural(OperationContext c, int owner) => CivilizationText.Plural(c.World, c.Process.Rules, owner);
    public static string Adjective(OperationContext c, int owner) => CivilizationText.Adjective(c.World, c.Process.Rules, owner);
    public static string Title(OperationContext c, int owner) => CivilizationText.Title(c.World, c.Process.Rules, owner);
    public static string Date(GameState world, int value) => world.Globals.Status.Scenario && world.Scenario.YearIncrement < 0
        ? $"Month {Math.Abs(value % 12) + 1}, year {Math.Abs(value / 12)}"
        : $"{Math.Abs((long)value)} {(value < 0 ? "BC" : "AD")}";
    public static InteractionSpec Notice(string text) => new(text, null, null, new([0]), Cancellable: false)
    { Options = new([new(0, "Continue")]) };
    public static bool Acknowledged(OperationInput input) => input.Kind is OperationInputKind.Choice or OperationInputKind.Cancel or OperationInputKind.Timeout;
}

/// <summary>V08 §5 equality check. No one-shot or autoplay suppression; completion follows the notice.</summary>
public sealed class ScheduledRetirementOperation(CalendarValues? calendar = null, Action<int>? announce = null) : IContinuation
{
    private readonly CalendarValues calendar = calendar ?? GameplayContent.Builtin.Values.Calendar;
    private bool checkedSchedule, ending;
    private InteractionSpec? notice;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        var world = context.World;
        if (!checkedSchedule)
        {
            if (world.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat) &&
                !(world.Globals.Multiplayer == GameMode.Tcp && world.Multiplayer.NetworkHost && announce != null))
            { return new(CommandStatus.Failed, Code: "local_game_required"); }
            checkedSchedule = true;
            if (world.Globals.Status.Won || world.PendingEndReason != EndReason.None)
            { return new(); }
            bool scenario = world.Globals.Status.Scenario && world.Scenario.MaximumTurns != 0;
            bool warning = scenario ? world.Globals.Turn == world.Scenario.MaximumTurns - calendar.ScenarioWarningLeadTurns : world.Globals.Year == calendar.WarningYear;
            ending = !warning && (scenario ? world.Globals.Turn == world.Scenario.MaximumTurns : world.Globals.Year == calendar.EndYear);
            if (!warning && !ending)
            { return new(); }
            if (world.Globals.Multiplayer == GameMode.Tcp)
            { announce!(scenario ? ending ? 8 : 7 : ending ? 10 : 9); }
            notice = Notice(context, scenario, ending, calendar);
            context.Effect(ending ? "game.retirement.notice" : "game.retirement.warning", OwnedList<NamedValue>.Empty);
        }
        else if (notice is not null && OutcomeText.Acknowledged(input))
        {
            if (ending)
            {
                world.Globals.Status.Won = true;
                world.PendingEndReason = EndReason.Retirement;
                context.Effect("game.retirement.posted", OwnedList<NamedValue>.Empty);
            }
            return new();
        }
        return notice is null ? new() : new(CommandStatus.AwaitingInteraction, Interaction: notice);
    }

    internal static InteractionSpec Notice(OperationContext context, bool scenario, bool ending, CalendarValues calendar)
    {
        int owner = context.World.Multiplayer.LocalHuman;
        string ruler = (OutcomeText.Title(context, owner) + " " + OutcomeText.Leader(context, owner)).Trim();
        string heading = ending ? scenario ? "Scenario ended" : "Scheduled retirement" : scenario ? "Scenario warning" : "Retirement warning";
        return OutcomeText.Notice(heading + "\n" + ruler + "\n" +
            (scenario ? ending ? "The scenario turn limit has been reached." : $"The scenario ends in {calendar.ScenarioWarningLeadTurns} turns."
                : ending ? $"The year is {calendar.EndYear}. Your civilization's final results are ready." : $"The year is {calendar.WarningYear}. Retirement is scheduled for {calendar.EndYear}."));
    }
}

/// <summary>F04 arrival notification before the final Won publication.</summary>
public sealed class SpaceshipArrivalOperation : IContinuation
{
    private bool started;
    private SpaceshipArrivalNotice? arrival;
    private InteractionSpec? notice;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (!started)
        {
            started = true;
            arrival = SpaceshipArrival.Begin(context.World);
            if (arrival is null)
            { return new(); }
            context.Effect("spaceship.arrived", new([new("civilization", new CommandValue.Integer(arrival.Civilization))]));
            if (arrival.ShowLanding)
            {
                notice = OutcomeText.Notice($"Spaceship landing\nThe {OutcomeText.Plural(context, arrival.Civilization)} spaceship has arrived.\n{OutcomeText.Date(context.World, context.World.Globals.Year)}");
                return new(CommandStatus.AwaitingInteraction, Interaction: notice);
            }
        }
        else if (notice is not null && !OutcomeText.Acknowledged(input))
        { return new(CommandStatus.AwaitingInteraction, Interaction: notice); }
        if (arrival is not null)
        { SpaceshipArrival.Complete(context.World); context.Publish(); }
        return new();
    }
}

/// <summary>Conqueror-filtered records belonging to a single P10 outcome.</summary>
public sealed record ConquestPortrait(byte Portrait, string People, string Year);

public sealed record EndingDisplay(OwnedList<ConquestPortrait> Conquests, string Caption)
{
    private static readonly ConditionalWeakTable<InteractionSpec, EndingDisplay> history = new();
    internal static void Attach(InteractionSpec spec, EndingDisplay entries) => history.Add(spec, entries);
    public static EndingDisplay? Read(InteractionSpec spec) => history.TryGetValue(spec, out var entries) ? entries : null;
}

/// <summary>P10 semantic ending information and selected authored captions; V08 retains all game effects.</summary>
public sealed class OutcomePresentationOperation(EndReason reason, int owner, bool competing = false,
    CalendarValues? calendar = null,
    Func<EndingKind, OwnedList<ClassicEndingCaption>>? endingText = null,
    Func<EndingKind, EndingTextValues, string>? nativeEndingText = null,
    Func<int, bool, string>? formatCalendar = null) : IContinuation
{
    private OperationStep? completed;
    private InteractionSpec? notice;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (completed is not null)
        {
            return completed;
        }

        if (notice is null)
        {
            try
            {
                var world = context.World;
                string Date(int value) => formatCalendar?.Invoke(value, world.Globals.Status.Scenario && world.Scenario.YearIncrement < 0)
                    ?? CalendarText.Format(value, world.Globals.Status.Scenario && world.Scenario.YearIncrement < 0, context.Process.Rules.Labels)
                    ?? OutcomeText.Date(world, value);
                string text;
                var portraits = new List<ConquestPortrait>();
                if (reason is EndReason.LocalSpace or EndReason.OtherSpace)
                {
                    ref var ship = ref world.Civilizations[owner];
                    string leader = OutcomeText.Leader(context, competing ? world.Multiplayer.LocalHuman : owner);
                    text = (competing ? "Another civilization reaches Alpha Centauri" : "Arrival at Alpha Centauri")
                        + $"\n{OutcomeText.Adjective(context, owner)} spaceship\nLaunched {Date(ship.SpaceshipLaunchYear)}"
                        + $"\nPopulation {(long)ship.SpaceshipPopulation * 10000:N0}\nArrival {Date(ship.SpaceshipArrivalYear)}\n{leader}";
                }
                else if (reason == EndReason.Conquest)
                {
                    var history = world.Eliminations;
                    var lines = new List<string>();
                    for (int i = 0; i < EliminationHistory.Capacity; ++i)
                    {
                        if (history.Killers[i] == owner)
                        {
                            int year = Calendar.Year(history.Turns[i], world.Globals, world.Scenario, calendar ?? GameplayContent.Builtin.Values.Calendar);
                            string date = Date(year);
                            portraits.Add(new(history.Portraits[i], history.Names[i], date));
                            lines.Add($"{history.Names[i]} · {date}");
                        }
                    }
                    text = "Conquered civilizations\n" + (lines.Count == 0 ? "No recorded conquests." : string.Join("\n", lines));
                }
                else
                {
                    int advance = Enumerable.Range(0, RuleLimits.Advances).FirstOrDefault(i => world.Civilizations[owner].Advances.Contains(i), -1);
                    text = $"Defeat\n{OutcomeText.Leader(context, owner)} · {OutcomeText.Plural(context, owner)}"
                        + (advance < 0 ? "" : $"\nKnown advance: {context.Process.Rules.Definitions.Advances[advance].Identity.Name}");
                }
                string? narrative = PrepareNarrative(context);
                string prompt = text + (narrative is null ? "\nNo additional narrative is available." : "\n\n" + narrative);
                if (prompt.Length > ClassicEndingText.MaximumCharacters)
                {
                    throw new InvalidDataException("Ending text exceeds the supported message bound");
                }

                notice = OutcomeText.Notice(prompt) with { Ending = Kind };
                string summary = portraits.Count == 0 ? text[(text.IndexOf('\n') + 1)..] : "";
                EndingDisplay.Attach(notice, new(new(portraits), string.IsNullOrEmpty(narrative) ? summary :
                    summary.Length == 0 ? narrative : summary + "\n\n" + narrative));
            }
            catch (Exception error) when (error is InvalidDataException or IOException or TextException or ContentException)
            { return completed = new(CommandStatus.Failed, Code: "ending_text_unavailable"); }
        }
        else if (OutcomeText.Acknowledged(input))
        { return completed = new(); }
        return new(CommandStatus.AwaitingInteraction, Interaction: notice);
    }

    private EndingKind Kind => reason == EndReason.Conquest ? EndingKind.Conquest : reason == EndReason.Defeat ? EndingKind.Defeat
        : competing ? EndingKind.CompetingArrival : EndingKind.Arrival;

    private string? PrepareNarrative(OperationContext context)
    {
        var kind = Kind;
        if (nativeEndingText is not null)
        {
            var state = context.World;
            int ruler = competing && kind == EndingKind.CompetingArrival ? state.Multiplayer.LocalHuman : owner;
            string? advance = null, launch = null, arrival = null, population = null, civilization = null;
            if (kind == EndingKind.Defeat)
            {
                int index = Enumerable.Range(0, RuleLimits.Advances).FirstOrDefault(i => state.Civilizations[owner].Advances.Contains(i), -1);
                if (index >= 0)
                {
                    advance = context.Process.Rules.Definitions.Advances[index].Identity.Name.ToLowerInvariant();
                }
            }
            else if (kind is EndingKind.Arrival or EndingKind.CompetingArrival)
            {
                bool monthly = state.Globals.Status.Scenario && state.Scenario.YearIncrement < 0;
                string Date(int year) => formatCalendar?.Invoke(year, monthly)
                    ?? throw new InvalidDataException("Native ending date formatter is unavailable");
                ref var ship = ref state.Civilizations[owner];
                launch = Date(ship.SpaceshipLaunchYear);
                arrival = Date(ship.SpaceshipArrivalYear);
                population = ship.SpaceshipPopulation.ToString(System.Globalization.CultureInfo.InvariantCulture) + "0,000";
                civilization = OutcomeText.Adjective(context, owner);
            }
            return nativeEndingText(kind, new(OutcomeText.Leader(context, ruler), advance, launch, arrival, population, civilization));
        }
        var captions = endingText?.Invoke(kind);
        if (captions is null || captions.Count == 0)
        {
            return null;
        }

        var world = context.World;
        string[] strings = context.Process.TextParameters.Strings.ToArray();
        if (kind == EndingKind.Defeat)
        {
            int advance = Enumerable.Range(0, RuleLimits.Advances).FirstOrDefault(i => world.Civilizations[owner].Advances.Contains(i), -1);
            if (advance < 0)
            {
                throw new InvalidDataException("Defeat ending has no supplied advance-name backing");
            }

            strings[0] = context.Process.Rules.Definitions.Advances[advance].Identity.Name.ToLowerInvariant();
            strings[1] = OutcomeText.Leader(context, owner);
        }
        else if (kind == EndingKind.Conquest)
        {
            if (!Enumerable.Range(0, EliminationHistory.Capacity).Any(i => world.Eliminations.Killers[i] == owner))
            {
                throw new InvalidDataException("Conquest ending has no supplied history tail input");
            }
        }
        else
        {
            ref var ship = ref world.Civilizations[owner];
            string Date(int year) => CalendarText.Format(year, world.Globals.Status.Scenario && world.Scenario.YearIncrement < 0, context.Process.Rules.Labels)
                ?? throw new InvalidDataException("Ending date labels are unavailable");
            strings[0] = Date(ship.SpaceshipLaunchYear);
            strings[1] = ship.SpaceshipPopulation.ToString(System.Globalization.CultureInfo.InvariantCulture) + "0,000";
            strings[2] = OutcomeText.Adjective(context, owner);
            strings[3] = Date(ship.SpaceshipArrivalYear);
            strings[4] = OutcomeText.Leader(context, competing ? world.Multiplayer.LocalHuman : owner);
        }
        var parameters = new ClassicTextExpansion(new(Enumerable.Range(0, 6).Select(i => context.Process.TextParameters.Numbers[i])), new(strings));
        return string.Join("\n\n", captions.Select(caption => caption.Expand(parameters)));
    }
}

/// <summary>V08 §6 pending-outcome dispatch. The caller acts on Quit; this operation clears only the pending reason.</summary>
public sealed class PendingOutcomeOperation(HallOfFame hall, GameReportServices? services = null) : IContinuation
{
    private IContinuation? child;
    private int stage;
    private InteractionSpec? continuation;
    private string failure = "";
    public bool Quit { get; private set; }
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        services ??= GameReportServices.Classic(context);
        while (stage < 2 || child is not null)
        {
            if (child is null)
            {
                var world = context.World;
                var reason = world.PendingEndReason;
                int winner = world.SpaceshipWinner, local = world.Multiplayer.LocalHuman;
                child = stage++ == 0 ? reason switch
                {
                    EndReason.LocalSpace or EndReason.OtherSpace => new OutcomePresentationOperation(reason, winner, winner != 0 && winner != local, services.Calendar, services.EndingText, services.NativeEndingText, services.FormatCalendar),
                    EndReason.Conquest or EndReason.Defeat => new OutcomePresentationOperation(reason, local, calendar: services.Calendar, endingText: services.EndingText, nativeEndingText: services.NativeEndingText, formatCalendar: services.FormatCalendar),
                    _ => null
                } : new EndGameReports(hall, services);
                input = new();
                if (child is null)
                { continue; }
            }
            var result = child.Resume(context, input);
            if (!result.Status.Terminal())
            { return result; }
            if (result.Status == CommandStatus.Failed && failure.Length == 0)
            { failure = result.Code; }
            child.Dispose();
            child = null;
        }
        if (continuation is not null)
        {
            if (!OutcomeText.Acknowledged(input))
            { return new(CommandStatus.AwaitingInteraction, Interaction: continuation); }
            Quit = input.Choice is null or 0;
            context.World.Globals.Status.Scored = true;
        }
        else
        {
            var world = context.World;
            var reason = world.PendingEndReason;
            if (world.Globals.Multiplayer != GameMode.SinglePlayer)
            { Quit = true; }
            else if (reason is EndReason.LocalSpace or EndReason.OtherSpace or EndReason.Conquest or EndReason.Defeat
                || reason == EndReason.Retirement && world.Globals.Year == services.Calendar.EndYear)
            {
                if (reason == EndReason.Defeat)
                { Quit = world.Globals.Status.Scored = true; }
                else
                {
                    continuation = new("Keep playing?", null, null, new([0, 1]), Cancellable: false)
                    { Options = new([new(0, "End game"), new(1, "Keep playing")]) };
                    return new(CommandStatus.AwaitingInteraction, Interaction: continuation);
                }
            }
        }
        context.World.PendingEndReason = EndReason.None;
        var values = new OwnedList<NamedValue>([new("quit", new CommandValue.Boolean(Quit))]);
        context.Effect("game.outcome.handled", values);
        return new(failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed, values, failure);
    }
    public void Dispose() { child?.Dispose(); child = null; }
}

/// <summary>Post-global retirement/outcome presentation. F04 global advancement owns
/// arrival processing; scanning again here would admit two ships in the same turn.</summary>
public sealed class TurnOpeningOperation(HallOfFame hall, GameReportServices? services = null) : IContinuation
{
    private IContinuation? child;
    private int stage;
    private string failure = "";
    public bool Quit { get; private set; }
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        services ??= GameReportServices.Classic(context);
        while (true)
        {
            if (child is null)
            {
                child = stage++ switch
                {
                    0 => new ScheduledRetirementOperation(services.Calendar),
                    1 when context.World.PendingEndReason != EndReason.None => new PendingOutcomeOperation(hall, services),
                    _ => null
                };
                input = new();
                if (child is null)
                { return new(failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed, Code: failure); }
            }
            var result = child.Resume(context, input);
            if (!result.Status.Terminal())
            { return result; }
            if (result.Status == CommandStatus.Failed && failure.Length == 0)
            { failure = result.Code; }
            if (child is PendingOutcomeOperation outcome)
            { Quit = outcome.Quit; }
            child.Dispose();
            child = null;
        }
    }
    public void Dispose() { child?.Dispose(); child = null; }
}
