using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>V07 §7 graphical and fallback report, with confirmation on the text path. The modal's accepted extra
/// result uses live shared success and does not revalidate launch eligibility.</summary>
public sealed class SpaceshipStatusOperation(int owner, bool allowLaunch,
    Func<OperationContext, SpaceshipConstruction> construction, ParticipantId? recipient = null,
    SpaceshipValues? values = null, CalendarValues? calendar = null, OwnedList<short>? graphicalParts = null, Action? release = null, bool automatic = false) : ISpaceshipWindowOperation
{
    public bool Opened => graphicalParts is not null;
    private InteractionSpec? prompt;
    private bool confirming, launching, disposed, faulted;
    private OperationStep? completed;
    public SpaceshipReport? Report { get; private set; }

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        { throw new InvalidOperationException("A failed spaceship report cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            if (launching)
            {
                if (input.Kind is OperationInputKind.Choice or OperationInputKind.Cancel or OperationInputKind.Timeout)
                {
                    if (!automatic)
                    {
                        construction(context).Launch(owner);
                        context.Effect("spaceship.launched", new([new("civilization", new CommandValue.Integer(owner))]));
                    }
                    if (!Opened || input.Kind == OperationInputKind.Timeout)
                    {
                        return completed = new();
                    }

                    launching = false;
                    prompt = null;
                    if (!automatic)
                    {
                        Report = null;
                    }

                    input = new();
                }
                else
                {
                    return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
                }
            }
            if (prompt is null)
            {
                // AI launches are already committed. Play once and keep the original
                // prepared report across the movie, without calling Launch again.
                bool showLaunch = automatic && Report is null;
                if (showLaunch && !context.World.Civilizations[owner].SpaceshipFlags.Launched)
                {
                    return completed = new();
                }

                Report ??= SpaceshipReport.Prepare(context.World, context.Process.Rules.Definitions,
                    values ?? GameplayContent.Builtin.Values.Spaceship, calendar ?? GameplayContent.Builtin.Values.Calendar,
                    owner, allowLaunch);
                if (showLaunch)
                {
                    return Movie(context);
                }

                var options = new List<InteractionOption> { new(0, SpaceshipText.Read(context, SpaceshipTextKind.CloseReport, "Close report")) };
                if (Report.CanLaunch)
                { options.Add(new(1, SpaceshipText.Read(context, SpaceshipTextKind.LaunchSpaceship, "Launch spaceship"))); }
                prompt = new(Text(context, Report), recipient, null, new(options.Select(o => o.Value)))
                { Options = new(options) };
                if (graphicalParts is not null)
                {
                    SpaceshipDisplay.Attach(context, prompt, Report, graphicalParts);
                }

                context.Publish();
            }
            else if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout
                || input.Kind == OperationInputKind.Choice && input.Choice == 0)
            { return completed = new(); }
            else if (input.Kind == OperationInputKind.Choice && input.Choice is not null)
            {
                if (confirming || Opened)
                {
                    return Movie(context);
                }
                // Session validates normal offered choices. A trusted custom modal's extra result
                // may be any nonzero value, even when callbacks changed the report's eligibility.
                int success = context.World.Spaceship.Success;
                prompt = new(SpaceshipText.Read(context, SpaceshipTextKind.Confirm, $"Launch spaceship?\nSuccess probability: {success.ToString(CultureInfo.InvariantCulture)}%", new(Number: SpaceshipText.Number(success))),
                    recipient, null, new([0, 1]))
                { Options = new([new(0, SpaceshipText.Read(context, SpaceshipTextKind.KeepBuilding, "Keep building")), new(1, SpaceshipText.Read(context, SpaceshipTextKind.Launch, "Launch"))]) };
                confirming = true;
            }
            return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
        }
        catch { faulted = true; context.Publish(); throw; }
    }

    private OperationStep Movie(OperationContext context)
    {
        launching = true;
        prompt = new(SpaceshipText.Read(context, SpaceshipTextKind.Launching, $"Launching the {OutcomeText.Adjective(context, owner)} spaceship", new(Adjective: OutcomeText.Adjective(context, owner))), recipient,
                        null, new([0]), Cancellable: false)
        {
            Options = new([new(0, SpaceshipText.Read(context, SpaceshipTextKind.Continue, "Continue"))]),
            SpaceshipLaunch = new((byte)owner)
        };
        return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
    }

    private static string Text(OperationContext context, SpaceshipReport report)
    {
        string Read(SpaceshipTextKind kind, string stock, SpaceshipTextValues? values = null) => SpaceshipText.Read(context, kind, stock, values);
        string Count(SpaceshipTextKind kind, string stock, long number) => Read(kind, stock, new(Number: SpaceshipText.Number(number)));
        var lines = new List<string>
        {
            Read(SpaceshipTextKind.Heading, $"{OutcomeText.Adjective(context, report.Civilization)} spaceship", new(Adjective: OutcomeText.Adjective(context, report.Civilization))),
            Read(SpaceshipTextKind.Ruler, $"{OutcomeText.Leader(context, report.Civilization)} · {OutcomeText.Plural(context, report.Civilization)}", new(Leader: OutcomeText.Leader(context, report.Civilization), Plural: OutcomeText.Plural(context, report.Civilization)))
        };
        SpaceshipTextKind[] parts = [report.OverCapacity ? SpaceshipTextKind.StructuralOverCapacity : SpaceshipTextKind.Structural,
            SpaceshipTextKind.Propulsion, SpaceshipTextKind.FuelParts, SpaceshipTextKind.Habitation, SpaceshipTextKind.LifeSupport, SpaceshipTextKind.SolarEnergy];
        string[] names = ["Structural", "Propulsion", "Fuel", "Habitation", "Life support", "Solar energy"];
        for (int i = 0; i < 6; ++i)
        { lines.Add(Count(parts[i], $"{names[i]}: {report.Parts[i]}{(i == 0 && report.OverCapacity ? "*" : "")}", report.Parts[i])); }
        lines.AddRange(["", Count(SpaceshipTextKind.Population, $"Population: {(long)report.Population * 10000}", (long)report.Population * 10000),
            Count(SpaceshipTextKind.Support, $"Support: {report.Support}%", report.Support), Count(SpaceshipTextKind.Energy, $"Energy: {report.Energy}%", report.Energy),
            Count(SpaceshipTextKind.Mass, $"Mass: {(long)report.Mass * 100} tons", (long)report.Mass * 100),
            Count(report.Fusion ? SpaceshipTextKind.FusionFuel : SpaceshipTextKind.Fuel, $"Fuel: {report.Fuel}%{(report.Fusion ? " (Fusion power)" : "")}", report.Fuel),
            Read(SpaceshipTextKind.Flight, $"Flight time: {(report.FlightTime / 10m).ToString("0.0", CultureInfo.InvariantCulture)} years", new(Number: (report.FlightTime / 10m).ToString("0.0", CultureInfo.InvariantCulture))),
            Count(SpaceshipTextKind.Success, $"Success: {report.Success}%", report.Success)]);
        if (report.Launched)
        {
            lines.Add(report.Arrived ? Read(SpaceshipTextKind.Arrived, "Arrived")
                : Read(SpaceshipTextKind.InFlight, $"In flight · Arrival {OutcomeText.Date(context.World, report.ArrivalYear)}",
                    new(ArrivalYear: report.ArrivalYear, Monthly: context.World.Globals.Status.Scenario && context.World.Scenario.YearIncrement < 0)));
        }
        return SpaceshipText.Bound(context, string.Join("\n", lines));
    }

    public void Dispose() { if (disposed) { return; } disposed = true; release?.Invoke(); }
}
