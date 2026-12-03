using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>P07 private foreign-report and embassy navigation. Only opening or explicit
/// refresh prepares a report; returning to its captured contact list does not appraise again.</summary>
public sealed partial class ForeignMinisterOperation(DiplomaticReports reports, Func<int, string, ForeignContactOperation> contact) : IContinuation
{
    private ForeignMinisterReport? foreign;
    private InteractionSpec? chooser, prompt;
    private InteractionSpec? embassyPrompt, advancesPrompt;
    private EmbassyReport? embassy;
    private ForeignMinisterView view;
    private int? target;
    private int preparation;
    private OperationStep? completed;
    private ForeignContactOperation? meeting;
    private bool disposed, faulted, advancing;

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted || advancing)
        {
            throw new InvalidOperationException("A failed foreign report cannot resume");
        }

        if (completed is not null)
        {
            return completed;
        }

        advancing = true;
        try
        {
            if (meeting is not null)
            {
                return ResumeMeeting(context, input);
            }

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

                if (view == ForeignMinisterView.Attitude)
                {
                    if (choice == -2)
                    {
                        BackToForeign();
                    }
                    else
                    {
                        SetAttitude(context, choice);
                    }
                }
                else if (view == ForeignMinisterView.Advances)
                {
                    if (choice == 0)
                    { view = ForeignMinisterView.Intelligence; prompt = embassyPrompt; advancesPrompt = null; }
                    else
                    {
                        OpenAdvance(context, choice - 100);
                    }
                }
                else if (view == ForeignMinisterView.Advance)
                { view = ForeignMinisterView.Advances; prompt = advancesPrompt; }
                else if (view == ForeignMinisterView.Intelligence)
                {
                    if (choice == -2)
                    {
                        PrepareEmbassy(context, target!.Value);
                    }
                    else if (choice == 3)
                    {
                        OpenAdvances(context);
                    }
                    else
                    { BackToForeign(); }
                }
                else if (choice == 0)
                {
                    PrepareForeign(context);
                }
                else
                {
                    if (choice >= 2 * EntityLimits.Civilizations)
                    {
                        int civilization = choice - 2 * EntityLimits.Civilizations;
                        RequireContact(civilization);
                        meeting = contact(civilization, Call(context));
                        return ResumeMeeting(context, new());
                    }
                    else if (choice >= EntityLimits.Civilizations)
                    {
                        OpenAttitude(context, choice - EntityLimits.Civilizations);
                    }
                    else
                    {
                        PrepareEmbassy(context, choice);
                    }
                }
            }
            return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
        }
        catch { faulted = true; meeting?.Dispose(); context.Publish(); throw; }
        finally { advancing = false; }
    }

    private string Call(OperationContext context) => FormattableString.Invariant(
        $"foreign/{context.Correlation.Session.Value}/{context.Correlation.Command.Value}/{++preparation}");

    private void PrepareForeign(OperationContext context)
    {
        foreign = reports.PrepareForeignMinister(context.Actor.Civilization.Value, Call(context));
        view = ForeignMinisterView.Contacts;
        target = null;
        embassy = null;
        embassyPrompt = advancesPrompt = null;
        List<InteractionOption> options = foreign.Contacts.Select(row =>
            new InteractionOption(row.Contact.Civilization, "Intelligence: " + row.Contact.Name)).ToList();
        options.AddRange(foreign.Contacts.Select(row => new InteractionOption(row.Contact.Civilization + EntityLimits.Civilizations,
            "Set attitude toward " + row.Contact.Name)));
        options.AddRange(foreign.Contacts.Select(row => new InteractionOption(row.Contact.Civilization + 2 * EntityLimits.Civilizations,
            "Contact " + row.Contact.Name)));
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
        RequireContact(civilization);
        view = ForeignMinisterView.Intelligence;
        target = civilization;
        embassy = null;
        embassyPrompt = advancesPrompt = null;
        string? unavailable = !context.World.Globals.CivsAlive.Contains(civilization) ? "This civilization is no longer available."
            : !context.World.Civilizations[foreign!.Actor].Treaties[civilization].Embassy
                && !foreign.HasIntelligence && !context.World.Globals.Status.Scored ? "No intelligence is available for this civilization." : null;
        List<InteractionOption> options = [new(0, "Back to foreign report"), new(-1, "Close")];
        string text;
        if (unavailable is not null)
        {
            text = unavailable;
        }
        else
        {
            embassy = reports.PrepareEmbassy(foreign!.Actor, civilization, Call(context));
            text = SinglePlayerIntelligence.Text(embassy);
            options.Insert(0, new(-2, "Refresh intelligence"));
            if (embassy.Advances.Count != 0)
            {
                options.Insert(1, new(3, "Browse known advances"));
            }

            context.Publish();
        }
        embassyPrompt = prompt = Prompt(context, text, options);
    }

    private ForeignMinisterContact RequireContact(int civilization) => foreign?.Contacts.SingleOrDefault(row => row.Contact.Civilization == civilization)
        ?? throw new InvalidOperationException("The civilization was not in this foreign report");

    private void BackToForeign()
    {
        view = ForeignMinisterView.Contacts;
        target = null;
        prompt = chooser;
        embassy = null;
        embassyPrompt = advancesPrompt = null;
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

    private OperationStep ResumeMeeting(OperationContext context, OperationInput input)
    {
        var step = meeting!.Resume(context, input);
        if (!step.Status.Terminal())
        {
            return step;
        }

        meeting.Dispose();
        meeting = null;
        return completed = step with { Result = OwnedList<NamedValue>.Empty };
    }

    public void Dispose() { disposed = true; meeting?.Dispose(); }
}
