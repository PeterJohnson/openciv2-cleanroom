using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal WorldEditorCivilizations? InspectEditorCivilizations()
    {
        var status = EditorStatus;
        if (!status.Available || !status.Enabled)
        { return null; }
        var world = state.World;
        var rules = state.Process.Rules;
        var offered = Enumerable.Range(1, EntityLimits.Civilizations - 1).Where(world.Globals.CivsAlive.Contains).ToArray();
        List<EditorCivilization> civilizations = [];
        foreach (int slot in offered)
        {
            ref readonly var civ = ref world.Civilizations[slot];
            List<EditorRelation> relations = [];
            foreach (int other in offered)
            {
                var treaty = civ.Treaties[other];
                relations.Add(new(new((byte)other), new(treaty.Contact, treaty.Ceasefire, treaty.Peace, treaty.Alliance,
                    treaty.War, treaty.Vendetta, treaty.Embassy), civ.LastContactTurn[other], civ.Attitude[other]));
            }
            string research = civ.Researching is >= 0 and < RuleLimits.Advances
                ? RuleText.Display(rules.Definitions.Advances[civ.Researching].Identity.Name) : "None";
            civilizations.Add(new(new((byte)slot), CivilizationText.Adjective(world, rules, slot),
                CivilizationText.Leader(world, rules, slot), civ.Gold, civ.Reputation, civ.DiploRequestCount,
                civ.ResearchProgress, Research.Cost(world, rules.Definitions, slot), research, civ.NumAdvances,
                civ.Flags.FemaleLeader, new(relations), new(world.Names[slot].Leader, world.Names[slot].Tribe, world.Names[slot].Adjective))
            {
                Government = (byte)civ.Government < RuleLimits.Governments
                    ? RuleText.Display(rules.Definitions.Governments[(byte)civ.Government].Identity.Name) : $"Unknown ({(byte)civ.Government})",
                Human = world.Globals.HumanPlayers.Contains(slot)
            });
        }
        return new(state.Revision, world.Globals.Turn, world.Globals.Year, new(civilizations));
    }

    internal InputReceipt ApplyEditor(CivilizationWorldEdit edit)
    {
        var status = EditorStatus;
        if (!status.Available)
        { return new(false, "editor_busy"); }
        if (!status.Enabled)
        { return new(false, "editor_disabled"); }
        if (!Enum.IsDefined(edit.Kind))
        { return new(false, "invalid_edit"); }
        if (state.Revision == ulong.MaxValue)
        { return new(false, "revision_exhausted"); }
        if (edit.Revision != state.Revision)
        { return new(false, "stale_target"); }
        bool turn = edit.Kind == CivilizationWorldEditKind.Turn;
        bool pair = edit.Kind is CivilizationWorldEditKind.Treaties or CivilizationWorldEditKind.LastContact
            or CivilizationWorldEditKind.Attitude or CivilizationWorldEditKind.CopyKnowledge;
        bool numeric = edit.Kind is CivilizationWorldEditKind.Treasury or CivilizationWorldEditKind.LastContact
            or CivilizationWorldEditKind.Attitude or CivilizationWorldEditKind.Reputation or CivilizationWorldEditKind.ResearchProgress
            or CivilizationWorldEditKind.Turn;
        if ((turn ? edit.Civilization is not null : edit.Civilization is null)
            || pair != (edit.Other is not null) || (edit.Kind == CivilizationWorldEditKind.Treaties) != (edit.Treaties is not null)
            || (edit.Kind == CivilizationWorldEditKind.Names) != (edit.Names is not null)
            || !numeric && edit.Value != 0)
        { return new(false, "invalid_edit"); }
        var mutations = new CivilizationEditor(state.World, state.Process.Rules);
        if (turn)
        {
            mutations.SetTurn(edit.Value, state.SinglePlayer!.EditorCalendar);
        }
        else
        {
            CivilizationEdit accepted = edit.Kind switch
            {
                CivilizationWorldEditKind.Treasury => new CivilizationEdit.Treasury(edit.Value),
                CivilizationWorldEditKind.Treaties => new CivilizationEdit.Treaties(edit.Other!.Value,
                    new(edit.Treaties!.Contact, edit.Treaties.Ceasefire, edit.Treaties.Peace, edit.Treaties.Alliance,
                        edit.Treaties.War, edit.Treaties.Vendetta, edit.Treaties.Embassy)),
                CivilizationWorldEditKind.LastContact => new CivilizationEdit.LastContact(edit.Other!.Value, edit.Value),
                CivilizationWorldEditKind.Attitude => new CivilizationEdit.Attitude(edit.Other!.Value, edit.Value),
                CivilizationWorldEditKind.Reputation => new CivilizationEdit.Reputation(edit.Value),
                CivilizationWorldEditKind.ClearAudienceRequests => new CivilizationEdit.ClearAudienceRequests(),
                CivilizationWorldEditKind.ResetContactClocks => new CivilizationEdit.ResetContactClocks(),
                CivilizationWorldEditKind.ResearchProgress => new CivilizationEdit.ResearchProgress(edit.Value),
                CivilizationWorldEditKind.ClearResearch => new CivilizationEdit.ClearResearch(),
                CivilizationWorldEditKind.CopyKnowledge => new CivilizationEdit.CopyKnowledge(edit.Other!.Value),
                CivilizationWorldEditKind.Gender => new CivilizationEdit.Gender(),
                CivilizationWorldEditKind.PrepareNames => new CivilizationEdit.PrepareNames(),
                CivilizationWorldEditKind.Names => new CivilizationEdit.Names(edit.Names!.Leader, edit.Names.Plural, edit.Names.Adjective),
                _ => throw new InvalidOperationException("Invalid civilization edit")
            };
            var result = mutations.Apply(edit.Civilization!.Value, accepted);
            if (result != ObjectEditResult.Applied)
            { return new(false, result == ObjectEditResult.Unavailable ? "edit_unavailable" : "invalid_choice"); }
        }
        state.Publish();
        return new(true, "");
    }
}
