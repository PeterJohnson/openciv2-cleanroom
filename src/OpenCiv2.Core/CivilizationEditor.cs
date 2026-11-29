using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

/// <summary>S03 §6's seven accepted treaty checkboxes, independent of file masks.</summary>
public sealed record EditorTreaties(bool Contact, bool Ceasefire, bool Peace, bool Alliance,
    bool War, bool Vendetta, bool Embassy);

/// <summary>S03 §§3,6 accepted direct civilization edits. Research choice/grants and
/// name materialization have separate owning workflows.</summary>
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
            default:
                return ObjectEditResult.InvalidChoice;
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
