using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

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
            if (view is ForeignMinisterView.Attitude or ForeignMinisterView.Advances or ForeignMinisterView.Advance || view == ForeignMinisterView.Intelligence && embassy is null)
            {
                ForeignDisplay.Notice(prompt, view);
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
            new InteractionOption(row.Contact.Civilization, ForeignText.Read(context, ForeignTextKind.IntelligenceOption, "Intelligence: " + row.Contact.Name, new(Name: row.Contact.Name)))).ToList();
        options.AddRange(foreign.Contacts.Select(row => new InteractionOption(row.Contact.Civilization + EntityLimits.Civilizations,
            ForeignText.Read(context, ForeignTextKind.AttitudeOption, "Set attitude toward " + row.Contact.Name, new(Name: row.Contact.Name)))));
        options.AddRange(foreign.Contacts.Select(row => new InteractionOption(row.Contact.Civilization + 2 * EntityLimits.Civilizations,
            ForeignText.Read(context, ForeignTextKind.ContactOption, "Contact " + row.Contact.Name, new(Name: row.Contact.Name)))));
        options.Add(new(0, ForeignText.Read(context, ForeignTextKind.RefreshForeign, "Refresh foreign report")));
        options.Add(new(-1, ForeignText.Read(context, ForeignTextKind.Close, "Close")));
        string text = ForeignText.Read(context, ForeignTextKind.Heading, "Foreign Minister") + "\n";
        int actor = foreign.Actor;
        var labels = context.Process.Rules.Labels.Entries;
        int power = Math.Clamp((int)context.World.Globals.PowerRank[actor], 1, 7) + 227;
        int reputation = Math.Clamp((int)context.World.Civilizations[actor].Reputation, 0, 7) + 220;
        if (context.ForeignText is not null)
        {
            text += ForeignText.Read(context, ForeignTextKind.Power, "", new(Number: ForeignText.Number(power - 227))) + "\n";
            text += ForeignText.Read(context, ForeignTextKind.Reputation, "", new(Number: ForeignText.Number(reputation - 220))) + "\n";
        }
        else
        {
            if (power < labels.Count && labels[power] is { Length: > 0 } rank)
            {
                text += "Power: " + rank + "\n";
            }

            else
            { text += $"Power rank: {power - 227}\n"; }
            if (reputation < labels.Count && labels[reputation] is { Length: > 0 } standing)
            {
                text += "Reputation: " + standing + "\n";
            }
            else
            { text += $"Reputation level: {reputation - 220}\n"; }
        }
        text += foreign.Contacts.Count == 0 ? ForeignText.Read(context, ForeignTextKind.NoContacts, "No known foreign civilizations.")
            : string.Join('\n', foreign.Contacts.Select(row => Row(context, row)));
        chooser = prompt = Prompt(context, text, options);
        ForeignDisplay.Attach(chooser, foreign, null);
        context.Publish();
    }

    private void PrepareEmbassy(OperationContext context, int civilization)
    {
        RequireContact(civilization);
        view = ForeignMinisterView.Intelligence;
        target = civilization;
        embassy = null;
        embassyPrompt = advancesPrompt = null;
        string? unavailable = !context.World.Globals.CivsAlive.Contains(civilization) ? ForeignText.Read(context, ForeignTextKind.Unavailable, "This civilization is no longer available.")
            : !context.World.Civilizations[foreign!.Actor].Treaties[civilization].Embassy
                && !foreign.HasIntelligence && !context.World.Globals.Status.Scored ? ForeignText.Read(context, ForeignTextKind.NoIntelligence, "No intelligence is available for this civilization.") : null;
        List<InteractionOption> options = [new(0, ForeignText.Read(context, ForeignTextKind.BackForeign, "Back to foreign report")), new(-1, ForeignText.Read(context, ForeignTextKind.Close, "Close"))];
        string text;
        if (unavailable is not null)
        {
            text = unavailable;
        }
        else
        {
            embassy = reports.PrepareEmbassy(foreign!.Actor, civilization, Call(context));
            text = SinglePlayerIntelligence.Text(embassy, context.ForeignText);
            options.Insert(0, new(-2, ForeignText.Read(context, ForeignTextKind.RefreshIntelligence, "Refresh intelligence")));
            if (embassy.Advances.Count != 0)
            {
                options.Insert(1, new(3, ForeignText.Read(context, ForeignTextKind.BrowseAdvances, "Browse known advances")));
            }

            context.Publish();
        }
        embassyPrompt = prompt = Prompt(context, text, options);
        if (embassy is not null)
        {
            ForeignDisplay.Attach(embassyPrompt, null, embassy);
        }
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
        new(context.ForeignText is null ? text : ForeignText.Bound(text), context.Actor.Participant, null, new(options.Select(option => option.Value))) { Options = new(options) };

    private static string Row(OperationContext context, ForeignMinisterContact row)
    {
        var contact = row.Contact;
        string treaty = ForeignText.Treaty(context.ForeignText, contact.Treaty);
        return ForeignText.Read(context, ForeignTextKind.ContactRow, $"{contact.Title} {contact.Leader} of the {contact.Name}: {contact.Attitude}; {treaty}.",
                new(Title: contact.Title, Leader: contact.Leader, Name: contact.Name, Attitude: contact.Attitude, Treaty: treaty)) + " "
            + (row.Gold is { } gold ? ForeignText.Read(context, ForeignTextKind.Treasury, $"Treasury: {gold}.", new(Number: ForeignText.Number(gold)))
                : ForeignText.Read(context, ForeignTextKind.NoEmbassy, "No embassy."))
            + (row.MilitaryCount is { } military ? " " + ForeignText.Read(context, ForeignTextKind.Military, $"Military units: {military}.", new(Number: ForeignText.Number(military))) : "");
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
