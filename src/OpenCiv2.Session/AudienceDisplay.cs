using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

/// <summary>V05 presentation facts bound to an issued question. Never runs an appraisal.</summary>
public sealed record AudienceDisplay(string Heading, string Actor, string Nation, string Ruler, byte Portrait, string Attitude, string Agreement,
    int Requests, int Patience, string Statement, bool Menu, OwnedList<InteractionOption> Advances)
{
    private static readonly ConditionalWeakTable<InteractionSpec, AudienceDisplay> displays = new();
    public static AudienceDisplay? Read(InteractionSpec? spec) => spec is not null && displays.TryGetValue(spec, out var result) ? result : null;
    internal static void Restore(InteractionSpec prompt, GameState world, RuleState rules, DiplomaticConversationState saved)
    {
        if (saved.Menu is not null)
        {
            Bind(prompt, world, rules, saved.Actor, saved.Other, "Diplomatic audience", true, null);
        }
        else if (saved.Gift?.Choice is { } gift)
        {
            Gift(prompt, world, rules, saved.Other, gift, null);
        }
        else if (saved.Favor?.Choice is { } favor)
        {
            Favor(prompt, world, rules, saved.Other, favor, null);
        }
    }
    internal static void Present(InteractionSpec prompt, OperationContext context, DiplomaticConversationDecision decision)
    {
        switch (decision)
        {
            case DiplomaticConversationDecision.Menu menu:
                Bind(prompt, context.World, context.Process.Rules, menu.Recipient, menu.Partner.Civilization, "Diplomatic audience", true, context.Statements);
                break;
            case DiplomaticConversationDecision.Gift { Partner: int partner } gift:
                Gift(prompt, context.World, context.Process.Rules, partner, gift.Decision, context.Statements);
                break;
            case DiplomaticConversationDecision.Favor { Partner: int other } favor:
                Favor(prompt, context.World, context.Process.Rules, other, favor.Decision, context.Statements);
                break;
        }
    }
    private static void Gift(InteractionSpec prompt, GameState world, RuleState rules, int other, DiplomaticGiftDecision choice, List<(int Recipient, string Text)>? messages)
    {
        int actor = choice switch
        {
            DiplomaticGiftDecision.Menu m => m.Recipient,
            DiplomaticGiftDecision.Technology t => t.Recipient,
            DiplomaticGiftDecision.Gold g => g.Recipient,
            DiplomaticGiftDecision.City c => c.Recipient,
            DiplomaticGiftDecision.Unit u => u.Recipient,
            _ => -1
        };
        if (actor < 0)
        {
            return;
        }

        if (choice is DiplomaticGiftDecision.Technology science)
        {
            Bind(prompt, world, rules, actor, other, "Offer a gift", false, messages, science.Best, science.Second);
        }
        else
        {
            Bind(prompt, world, rules, actor, other, "Offer a gift", false, messages);
        }
    }
    private static void Favor(InteractionSpec prompt, GameState world, RuleState rules, int other, DiplomaticFavorDecision choice, List<(int Recipient, string Text)>? messages)
    {
        if (choice is DiplomaticFavorDecision.War war)
        {
            Bind(prompt, world, rules, war.Offer.Recipient, other, "Terms of intervention", false, messages, war.Offer.First, war.Offer.Second);
        }
        else if (choice is DiplomaticFavorDecision.Menu menu)
        {
            Bind(prompt, world, rules, menu.Recipient, other, "Request a favor", false, messages);
        }
        else if (choice is DiplomaticFavorDecision.Target target)
        {
            Bind(prompt, world, rules, target.Recipient, other, "Choose a rival", false, messages);
        }
    }
    internal static void Bind(InteractionSpec prompt, GameState world, RuleState rules, int actor, int other, string heading, bool menu,
        List<(int Recipient, string Text)>? messages, params ResearchOption?[] advances)
    {
        var treaty = world.Civilizations[actor].Treaties[other];
        string agreement = treaty.War ? "At war" : treaty.Alliance ? "Alliance" : treaty.Peace ? "Peace" : treaty.Ceasefire ? "Ceasefire" : "No treaty";
        int category = DiplomaticAttitudes.Category(world.Diplomacy.Attitude);
        var lines = messages?.Where(line => line.Recipient == actor).Select(line => line.Text).TakeLast(3) ?? [];
        string name = CivilizationText.Plural(world, rules, actor);
        string nation = CivilizationText.Plural(world, rules, other);
        displays.GetValue(prompt, _ => new(heading, string.IsNullOrWhiteSpace(name) ? "You" : name, string.IsNullOrWhiteSpace(nation) ? $"Civilization {other}" : nation,
            CivilizationText.Title(world, rules, other) + " " + CivilizationText.Leader(world, rules, other),
            unchecked((byte)world.Civilizations[other].Tribe), RuleText.Display(rules.Definitions.DiplomaticAttitudes[category].Name), agreement,
            world.Civilizations[other].DiploRequestCount, DiplomaticStance.Patience(world, rules, actor, other), string.Join("\n", lines), menu, new(advances.OfType<ResearchOption>().Select(a => new InteractionOption(a.Identity, a.Name)))));
    }
}
