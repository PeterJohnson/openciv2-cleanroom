using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>P07 private foreign-report and embassy navigation. Only opening or explicit
/// refresh prepares a report; returning to its captured contact list does not appraise again.</summary>
public sealed class ForeignMinisterOperation(DiplomaticReports reports) : IContinuation
{
    private ForeignMinisterReport? foreign;
    private InteractionSpec? chooser, prompt;
    private int? target;
    private int preparation;
    private OperationStep? completed;
    private bool disposed, faulted;

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        {
            throw new InvalidOperationException("A failed foreign report cannot resume");
        }

        if (completed is not null)
        {
            return completed;
        }

        try
        {
            if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout
                || input.Kind == OperationInputKind.Choice && input.Choice == -1)
            {
                return completed = new();
            }

            if (prompt is null)
            {
                PrepareForeign(context);
            }
            else if (input.Kind == OperationInputKind.Choice)
            {
                if (input.Choice is not { } choice || !prompt.Choices.Contains(choice))
                {
                    throw new ArgumentException("The foreign report did not offer that choice");
                }

                if (target is not null)
                {
                    if (choice == -2)
                    {
                        PrepareEmbassy(context, target.Value);
                    }
                    else
                    { target = null; prompt = chooser; }
                }
                else if (choice == 0)
                {
                    PrepareForeign(context);
                }
                else
                {
                    PrepareEmbassy(context, choice);
                }
            }
            return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
        }
        catch { faulted = true; context.Publish(); throw; }
    }

    private string Call(OperationContext context) => FormattableString.Invariant(
        $"foreign/{context.Correlation.Session.Value}/{context.Correlation.Command.Value}/{++preparation}");

    private void PrepareForeign(OperationContext context)
    {
        foreign = reports.PrepareForeignMinister(context.Actor.Civilization.Value, Call(context));
        target = null;
        List<InteractionOption> options = foreign.Contacts.Select(row =>
            new InteractionOption(row.Contact.Civilization, "Intelligence: " + row.Contact.Name)).ToList();
        options.Add(new(0, "Refresh foreign report"));
        options.Add(new(-1, "Close"));
        string text = "Foreign Minister\n";
        int actor = foreign.Actor;
        var labels = context.Process.Rules.Labels.Entries;
        int power = Math.Clamp((int)context.World.Globals.PowerRank[actor], 1, 7) + 227;
        int reputation = Math.Clamp((int)context.World.Civilizations[actor].Reputation, 0, 7) + 220;
        if (power < labels.Count && labels[power] is { } rank)
        {
            text += "Power: " + rank + "\n";
        }

        if (reputation < labels.Count && labels[reputation] is { } standing)
        {
            text += "Reputation: " + standing + "\n";
        }

        text += foreign.Contacts.Count == 0 ? "No known foreign civilizations." : string.Join('\n', foreign.Contacts.Select(Row));
        chooser = prompt = Prompt(context, text, options);
        context.Publish();
    }

    private void PrepareEmbassy(OperationContext context, int civilization)
    {
        if (foreign is null || !foreign.Contacts.Any(row => row.Contact.Civilization == civilization))
        {
            throw new InvalidOperationException("The civilization was not in this foreign report");
        }

        target = civilization;
        string? unavailable = !context.World.Globals.CivsAlive.Contains(civilization) ? "This civilization is no longer available."
            : !context.World.Civilizations[foreign.Actor].Treaties[civilization].Embassy
                && !foreign.HasIntelligence && !context.World.Globals.Status.Scored ? "No intelligence is available for this civilization." : null;
        List<InteractionOption> options = [new(0, "Back to foreign report"), new(-1, "Close")];
        string text;
        if (unavailable is not null)
        {
            text = unavailable;
        }
        else
        {
            var embassy = reports.PrepareEmbassy(foreign.Actor, civilization, Call(context));
            text = SinglePlayerIntelligence.Text(embassy);
            options.Insert(0, new(-2, "Refresh intelligence"));
            context.Publish();
        }
        prompt = Prompt(context, text, options);
    }

    private static InteractionSpec Prompt(OperationContext context, string text, List<InteractionOption> options) =>
        new(text, context.Actor.Participant, null, new(options.Select(option => option.Value))) { Options = new(options) };

    private static string Row(ForeignMinisterContact row)
    {
        var contact = row.Contact;
        return $"{contact.Title} {contact.Leader} of the {contact.Name}: {contact.Attitude}; {contact.Treaty}. "
            + (row.Gold is { } gold ? $"Treasury: {gold}." : "No embassy.")
            + (row.MilitaryCount is { } military ? $" Military units: {military}." : "");
    }

    public void Dispose() => disposed = true;
}
