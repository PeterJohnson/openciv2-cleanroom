using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

public sealed class RateDecisionPreferences
{
    public RateHolds Holds { get; set; }
}

/// <summary>V02 decisions stay on the session lane. Presentation renders owned choices;
/// preview and normalization effects survive cancellation of the draft. Supplying a civilization
/// and recipient is a trusted parent workflow; the legacy constructor keeps player-phase admission.</summary>
public sealed partial class CivilizationRateDecision(IPreferenceWriter preferences, RateDecisionPreferences choices, bool duringTurn = false,
    int? civilization = null, ParticipantId? recipient = null) : IContinuation
{
    private RateDraft? draft;
    private InteractionSpec? prepared;
    private RateReport report;
    private int menu;
    private int government, liveTax, liveScience;
    private OperationStep? completed;
    private bool disposed, faulted, advancing;

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted || advancing)
        { throw new InvalidOperationException("A failed or advancing rate decision cannot resume"); }
        if (completed is not null)
        { return completed; }
        advancing = true;
        try
        {
            var result = ResumeStep(context, input);
            if (result.Status.Terminal())
            { completed = result; }
            return result;
        }
        catch { faulted = true; context.Publish(); throw; }
        finally { advancing = false; }
    }
    public void Dispose() => disposed = true;
    private OperationStep ResumeStep(OperationContext context, OperationInput input)
    {
        if (civilization.HasValue != recipient.HasValue)
        { throw new ArgumentException("An explicit rate civilization and recipient must be supplied together"); }
        if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
        {
            return new(CommandStatus.Cancelled, Code: "cancelled");
        }
        string? error = civilization is null ? LocalPlayCommands.ValidatePhase(context.Actor, context.World, !duringTurn)
            : context.World.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat) ? "local_game_required" : null;
        if (error is not null)
        {
            return new(CommandStatus.Failed, Code: error);
        }
        int owner = civilization ?? context.Actor.Civilization.Value;
        if (owner < 0 || owner >= EntityLimits.Civilizations)
        { throw new ArgumentOutOfRangeException(nameof(civilization)); }
        ref var civ = ref context.World.Civilizations[owner];
        var rates = new CivilizationRates(context.World, context.Process,
            new StackOperations(context.World, new(5_000_000, 64)));
        if (draft is null)
        {
            int oldTax = civ.TaxRate, oldScience = civ.ScienceRate;
            draft = rates.Prepare(owner, choices.Holds);
            government = (byte)civ.Government;
            liveTax = civ.TaxRate;
            liveScience = civ.ScienceRate;
            if (oldTax != liveTax || oldScience != liveScience)
            {
                context.Effect("civilization.rates.normalized", Values(draft.Selected));
            }
            Preview(context, rates, owner);
        }
        else
        {
            if ((byte)civ.Government != government || civ.TaxRate != liveTax || civ.ScienceRate != liveScience)
            {
                return new(CommandStatus.Failed, Code: "rates_changed");
            }
            if (input.Kind != OperationInputKind.Choice || input.Choice is not int value)
            {
                return Decision();
            }
            if (!Decision().Interaction!.Choices.Contains(value))
            { return Decision(); }
            prepared = null;
            if (menu == 0)
            {
                if (value == 1)
                {
                    return Accept(context, owner, draft.Selected, preferences);
                }
                menu = value;
            }
            else
            {
                if (menu == 5)
                {
                    foreach (var kind in new[] { RateKind.Tax, RateKind.Science, RateKind.Luxury })
                    {
                        draft.Hold(kind, value == (int)kind + 1 ? 1 : 0);
                    }
                    choices.Holds = draft.Holds;
                }
                else
                {
                    draft.Adjust((RateKind)(menu - 2), value);
                    Preview(context, rates, owner);
                }
                menu = 0;
            }
        }
        return Decision();
    }

    private void Preview(OperationContext context, CivilizationRates rates, int owner)
    {
        var preview = rates.Preview(owner, draft!);
        report = rates.Report(owner, preview);
        context.Effect("civilization.rates.previewed", Values(draft!.Selected));
    }

    private static OwnedList<NamedValue> Values(RateValues values) => new([
        new("tax", new CommandValue.Integer(values.Tax)), new("science", new CommandValue.Integer(values.Science)),
        new("luxury", new CommandValue.Integer(values.Luxury))]);

    private OperationStep Decision()
    {
        if (prepared is not null)
        { return new(CommandStatus.AwaitingInteraction, Interaction: prepared); }
        var selected = draft!.Selected;
        var held = draft.Holds;
        string hold = held.Tax != 0 ? "Tax" : held.Science != 0 ? "Science" : held.Luxury != 0 ? "Luxury" : "None";
        string prompt = $"Tax {selected.Tax * 10}% · Science {selected.Science * 10}% · Luxury {selected.Luxury * 10}%\n"
            + $"Income {report.Preview.Tax}, upkeep {report.Preview.Upkeep}, science {report.Preview.Science}. "
            + $"Discovery in {report.DiscoveryTurns} turns.\nMaximum {draft.Cap * 10}% · Hold: {hold}.";
        InteractionOption[] options;
        if (menu == 0)
        {
            options = [new(1, "Apply rates"), new(2, "Adjust tax"), new(3, "Adjust science"),
                new(4, "Adjust luxury"), new(5, "Choose a hold")];
        }
        else if (menu == 5)
        {
            prompt += "\nChoose a rate to hold while adjusting another rate.";
            options = [new(0, "No hold"), new(1, "Hold tax"), new(2, "Hold science"), new(3, "Hold luxury")];
        }
        else
        {
            prompt += $"\nChoose {(RateKind)(menu - 2)}; the other rates will balance to 100%.";
            options = Enumerable.Range(0, draft.Cap + 1).Select(value => new InteractionOption(value, $"{value * 10}%")).ToArray();
        }
        prepared = new(prompt, recipient, null, new(options.Select(option => option.Value))) { Options = new(options) };
        return new(CommandStatus.AwaitingInteraction, Interaction: prepared);
    }

    internal static OperationStep Accept(OperationContext context, int owner, RateValues values, IPreferenceWriter preferences)
    {
        if (!CivilizationRates.Allowed(context.World, owner, values.Tax, values.Science))
        { return new(CommandStatus.Failed, Code: "rates_not_available"); }
        var rates = new CivilizationRates(context.World, context.Process, new StackOperations(context.World, new(5_000_000, 64)));
        bool saved = rates.Accept(owner, values, () => preferences.Write(PreferenceFiles.Capture(context.Process)));
        var result = Values(values);
        context.Effect("civilization.rates", result);
        return new(saved ? CommandStatus.Completed : CommandStatus.Failed, result, saved ? "" : "preferences_output_failed");
    }
}
