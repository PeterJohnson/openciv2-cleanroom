using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

/// <summary>S03 §6's seven accepted treaty checkboxes, independent of file masks.</summary>
public sealed record EditorTreaties(bool Contact, bool Ceasefire, bool Peace, bool Alliance,
    bool War, bool Vendetta, bool Embassy);

/// <summary>S03 §§3,6 accepted direct civilization edits. Research choice/grants have
/// separate owning workflows; name preparation is an explicitly accepted prefix.</summary>
public abstract record CivilizationEdit
{
    public sealed record Treasury(int Value) : CivilizationEdit;
    public sealed record Treaties(CivilizationSlot Other, EditorTreaties Choices) : CivilizationEdit;
    public sealed record LastContact(CivilizationSlot Other, int Value) : CivilizationEdit;
    public sealed record Attitude(CivilizationSlot Other, int Value) : CivilizationEdit;
    public sealed record Reputation(int Value) : CivilizationEdit;
    public sealed record ClearAudienceRequests : CivilizationEdit;
    public sealed record ResetContactClocks : CivilizationEdit;
    public sealed record ResearchProgress(int Value) : CivilizationEdit;
    public sealed record ClearResearch : CivilizationEdit;
    public sealed record CopyKnowledge(CivilizationSlot Other) : CivilizationEdit;
    public sealed record Gender : CivilizationEdit;
    public sealed record PrepareNames : CivilizationEdit;
    public sealed record Names(string Leader, string Plural, string Adjective) : CivilizationEdit;
}

/// <summary>S03 direct civilization/turn mutation owner. The caller owns editor authority,
/// retained draft identity/revision checks, Apply/Cancel and presentation. No normal grant,
/// diplomacy audience, government, naming or turn-processing child runs implicitly.</summary>
public sealed class CivilizationEditor(GameState world, RuleState rules)
{
    private bool Offered(CivilizationSlot civilization) => civilization.Value is > 0 and < EntityLimits.Civilizations
        && world.Globals.CivsAlive.Contains(civilization.Value);

    public ObjectEditResult Apply(CivilizationSlot selected, CivilizationEdit edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (!Offered(selected))
        {
            return ObjectEditResult.Unavailable;
        }
        var other = edit switch
        {
            CivilizationEdit.Treaties t => (CivilizationSlot?)t.Other,
            CivilizationEdit.LastContact c => c.Other,
            CivilizationEdit.Attitude a => a.Other,
            CivilizationEdit.CopyKnowledge k => k.Other,
            _ => null
        };
        if (other is { } target && !Offered(target))
        {
            return ObjectEditResult.InvalidChoice;
        }
        int owner = selected.Value;
        ref var civilization = ref world.Civilizations[owner];
        switch (edit)
        {
            case CivilizationEdit.Treasury treasury:
                civilization.Gold = Math.Clamp(treasury.Value, 0, 30000);
                break;
            case CivilizationEdit.Treaties treaties:
                if (treaties.Choices is null)
                {
                    return ObjectEditResult.InvalidChoice;
                }
                SetTreaties(owner, treaties.Other.Value, treaties.Choices);
                break;
            case CivilizationEdit.LastContact contact:
                civilization.LastContactTurn[contact.Other.Value] = unchecked((short)contact.Value);
                break;
            case CivilizationEdit.Attitude attitude:
                civilization.Attitude[attitude.Other.Value] = unchecked((byte)attitude.Value);
                break;
            case CivilizationEdit.Reputation reputation:
                civilization.Reputation = unchecked((byte)reputation.Value);
                break;
            case CivilizationEdit.ClearAudienceRequests:
                civilization.DiploRequestCount = 0;
                break;
            case CivilizationEdit.ResetContactClocks:
                for (int to = 0; to < EntityLimits.Civilizations; ++to)
                {
                    for (int from = 0; from < EntityLimits.Civilizations; ++from)
                    {
                        world.Civilizations[from].LastContactTurn[to] = world.Globals.Turn;
                    }
                }
                break;
            case CivilizationEdit.ResearchProgress progress:
                civilization.ResearchProgress = unchecked((short)progress.Value);
                break;
            case CivilizationEdit.ClearResearch:
                civilization.Researching = -1;
                break;
            case CivilizationEdit.CopyKnowledge knowledge:
                civilization.Advances = world.Civilizations[knowledge.Other.Value].Advances;
                civilization.NumAdvances = 0;
                for (int advance = 0; advance < RuleLimits.Advances; ++advance)
                {
                    if (CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, advance))
                    {
                        civilization.NumAdvances = unchecked((byte)(civilization.NumAdvances + 1));
                    }
                }
                break;
            case CivilizationEdit.Gender:
                int tribe = civilization.Tribe;
                if (tribe < 0 || tribe >= rules.Leaders.Length)
                {
                    return ObjectEditResult.Unavailable;
                }
                civilization.Flags.FemaleLeader = !civilization.Flags.FemaleLeader;
                rules.Leaders[tribe].Female = civilization.Flags.FemaleLeader;
                civilization.LeaderPortrait = unchecked((byte)(tribe + (civilization.Flags.FemaleLeader ? 21 : 0)));
                break;
            case CivilizationEdit.PrepareNames:
                return PrepareNames(owner);
            case CivilizationEdit.Names names:
                if (!ValidName(names.Leader) || !ValidName(names.Plural) || !ValidName(names.Adjective))
                { return ObjectEditResult.InvalidChoice; }
                var prepared = PrepareNames(owner);
                if (prepared != ObjectEditResult.Applied)
                { return prepared; }
                world.Names[owner].Leader = names.Leader;
                world.Names[owner].Tribe = names.Plural;
                world.Names[owner].Adjective = names.Adjective;
                break;
            default:
                return ObjectEditResult.InvalidChoice;
        }
        return ObjectEditResult.Applied;
    }

    private static bool ValidName(string? value) => value is not null && !value.Contains('\0') && value.EnumerateRunes().Count() <= 23;

    // S03 §6: explicit preparation survives cancelling the subsequent name draft.
    // Architecture's logical custom flags replace native pool signs (including zero).
    private ObjectEditResult PrepareNames(int owner)
    {
        int tribe = world.Civilizations[owner].Tribe;
        if (tribe < 0 || tribe >= rules.Leaders.Length)
        { return ObjectEditResult.Unavailable; }
        var leader = rules.Leaders[tribe];
        if (!leader.LeaderName.Custom && !ValidName(leader.LeaderName.Text)
            || !leader.Plural.Custom && !ValidName(leader.Plural.Text)
            || !leader.Adjective.Custom && !ValidName(leader.Adjective.Text))
        { return ObjectEditResult.Unavailable; }
        if (!leader.LeaderName.Custom)
        {
            world.Names[owner].Leader = leader.LeaderName.Text;
            leader.LeaderName = leader.LeaderName with { Custom = true };
        }
        if (!leader.Plural.Custom)
        {
            world.Names[owner].Tribe = leader.Plural.Text;
            leader.Plural = leader.Plural with { Custom = true };
        }
        if (!leader.Adjective.Custom)
        {
            world.Names[owner].Adjective = leader.Adjective.Text;
            leader.Adjective = leader.Adjective with { Custom = true };
        }
        for (int government = 0; government < RuleLimits.Governments; ++government)
        {
            var titles = rules.Definitions.Governments[government].Titles;
            leader.Titles[government][0] = new(RuleText.Display(titles.Male));
            leader.Titles[government][1] = new(RuleText.Display(titles.Female));
        }
        return ObjectEditResult.Applied;
    }

    private void SetTreaties(int from, int to, EditorTreaties choices)
    {
        DiplomaticRelations.Clear(world, from, to, new() { HostileIntent = true, BrokenTreaty = true });
        if (choices.Contact)
        {
            DiplomaticRelations.Set(world, from, to, new() { Contact = true });
        }
        else
        {
            DiplomaticRelations.Clear(world, from, to, new() { Contact = true });
        }
        if (choices.War)
        {
            DiplomaticRelations.Set(world, from, to, new() { War = true });
        }
        else
        {
            DiplomaticRelations.Clear(world, from, to, new() { War = true, Ceasefire = true, Peace = true, Alliance = true });
            if (choices.Ceasefire)
            {
                DiplomaticRelations.Set(world, from, to, new() { Ceasefire = true });
            }
            if (choices.Peace)
            {
                DiplomaticRelations.Set(world, from, to, new() { Peace = true });
            }
            if (choices.Alliance)
            {
                DiplomaticRelations.Set(world, from, to, new() { Alliance = true });
            }
        }
        // These final two fields are deliberately unilateral, unlike the primitive calls above.
        ref var relation = ref world.Civilizations[from].Treaties[to];
        relation.Vendetta = false;
        relation.Embassy = false;
        if (choices.Vendetta)
        {
            relation.Vendetta = true;
        }
        if (choices.Embassy)
        {
            relation.Embassy = true;
        }
    }

    /// <summary>S03 §3 stores a turn, not a requested calendar year. F04 consumes the narrowed
    /// turn and live scenario/launch state; its result is then narrowed into the saved year.</summary>
    public void SetTurn(int value, CalendarValues calendar)
    {
        ArgumentNullException.ThrowIfNull(calendar);
        world.Globals.Turn = unchecked((short)value);
        world.Globals.Year = unchecked((short)Calendar.Year(world.Globals.Turn, world.Globals, world.Scenario, calendar));
    }
}
