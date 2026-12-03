using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Session;

public sealed partial class ForeignMinisterOperation
{
    // P07 §10's accepted attitude categories; these are not A08 appraisal results.
    private static readonly int[] AttitudeValues = [0, 5, 17, 31, 50, 68, 82, 95, 100];

    private void OpenAttitude(OperationContext context, int civilization)
    {
        var contact = RequireContact(civilization).Contact;
        target = civilization;
        if (!context.World.Globals.CivsAlive.Contains(civilization))
        { Unavailable(context); return; }
        view = ForeignMinisterView.Attitude;
        int stored = context.World.Civilizations[foreign!.Actor].Attitude[civilization];
        int current = stored == 0 ? 0 : DiplomaticAttitudes.Category(stored);
        List<InteractionOption> options = Enumerable.Range(0, AttitudeValues.Length).Select(category =>
            new InteractionOption(category, RuleText.Display(context.Process.Rules.Definitions.DiplomaticAttitudes[category].Name)
                + (category == current ? " (current)" : ""))).ToList();
        options.Add(new(-2, "Back to foreign report"));
        options.Add(new(-1, "Close"));
        prompt = Prompt(context, $"Your attitude toward {contact.Title} {contact.Leader} of the {contact.Name}", options);
    }

    private void SetAttitude(OperationContext context, int category)
    {
        int civilization = target!.Value;
        if (!context.World.Globals.CivsAlive.Contains(civilization))
        { Unavailable(context); return; }
        int value = AttitudeValues[category];
        DiplomaticAttitudes.Set(context.World, foreign!.Actor, civilization, value);
        context.Effect("diplomacy.attitude.set", new([new("civilization", new CommandValue.Integer(civilization)),
            new("attitude", new CommandValue.Integer(value))]));
        // This owner supports local games only; there is no network peer to notify.
        PrepareForeign(context);
    }

    private void Unavailable(OperationContext context)
    {
        view = ForeignMinisterView.Intelligence;
        embassy = null;
        embassyPrompt = advancesPrompt = null;
        prompt = Prompt(context, "This civilization is no longer available.", [new(0, "Back to foreign report"), new(-1, "Close")]);
    }

    private void OpenAdvances(OperationContext context)
    {
        var report = embassy ?? throw new InvalidOperationException("No prepared intelligence report");
        List<InteractionOption> options = report.Advances.Select(advance => new InteractionOption(100 + advance.Advance, advance.Name)
        {
            Illustration = (int)advance.Category is >= 0 and < 5 && (int)advance.Epoch is >= 0 and < 4
            ? new(RuleIllustrationKind.Technology, (int)advance.Category * 4 + (int)advance.Epoch) : null
        }).ToList();
        options.Add(new(0, "Back to intelligence"));
        options.Add(new(-1, "Close"));
        view = ForeignMinisterView.Advances;
        advancesPrompt = prompt = Prompt(context, "Known advances of the " + report.Contact.Name, options);
    }

    private void OpenAdvance(OperationContext context, int advance)
    {
        if (embassy is null || !embassy.Advances.Any(item => item.Advance == advance))
        {
            throw new InvalidOperationException("The advance was not in this intelligence report");
        }

        view = ForeignMinisterView.Advance;
        prompt = Prompt(context, ResearchReference.Text(context.Process.Rules.Definitions, ResearchTopic.Advance, advance),
            [new(0, "Back to advances"), new(-1, "Close")]) with
        { Target = new EncyclopediaSubject(EncyclopediaSubjectKind.Advance, advance).Target() };
    }
}
