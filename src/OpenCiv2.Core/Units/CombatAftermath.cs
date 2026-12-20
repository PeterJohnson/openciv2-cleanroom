using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public enum CombatFinalNoticeKind { MultipleLoss, MultipleWin, Ransom, CancelPeace, AllyUnderAttack, AllyAttacking }
public sealed record CombatFinalNotice(CombatFinalNoticeKind Kind, int Recipient, int Attacker, int Defender,
    string AttackerName, string DefenderName, int Count = 0, int Gold = 0);
public interface ICombatAftermathEffects
{
    void Notice(CombatFinalNotice notice);
    void Redraw(MapPoint origin, MapPoint target);
    void RefreshInfo();
    void RefreshMilitaryAdvisor();
}

/// <summary>U06 ordinary final effects before the returned movement result: publication,
/// multiple casualties, leader reward, actual V04 allies and V05 help, and advisor refresh.</summary>
public sealed partial class CombatAftermath(GameState world, RuleState ruleState, CombatWorkspace state, DiplomaticWar war, AllyHelp help,
    Action publish, ICombatAftermathEffects effects)
{
    private GameState World => world;
    public Operation Begin(PreparedCombat combat, ResolvedCombat resolved, bool forceWar, string call) => new(this, combat, resolved, forceWar, call);
    private void Notice(CombatFinalNoticeKind kind, PreparedCombat combat, int count = 0, int gold = 0) =>
        effects.Notice(new(kind, world.Multiplayer.LocalHuman, combat.AttackerOwner, combat.DefenderOwner,
            CivilizationText.Plural(world, ruleState, combat.AttackerOwner), CivilizationText.Plural(world, ruleState, combat.DefenderOwner), count, gold));

    private AllyHelp.Operation? Start(Operation operation, PreparedCombat combat, ResolvedCombat resolved, bool forceWar, string call)
    {
        publish();
        if (world.NetworkMovement is { } network)
        {
            network.Synchronize();
            for (int viewer = 1; viewer < EntityLimits.Civilizations; viewer++)
            {
                if (state.Seen[viewer] && viewer != world.Multiplayer.LocalHuman)
                { network.CombatRedraw(viewer, combat.Origin, combat.Target); }
            }
        }
        if (state.AnyViewer)
        { operation.Present(() => effects.Redraw(combat.Origin, combat.Target)); }
        if (!world.Multiplayer.Saved.AutoplayActive && state.KillCount > 1)
        {
            if (world.Multiplayer.LocalHuman == resolved.Loser)
            { Notice(CombatFinalNoticeKind.MultipleLoss, combat, state.KillCount); }
            else if (world.Multiplayer.LocalHuman == resolved.Winner)
            { Notice(CombatFinalNoticeKind.MultipleWin, combat, state.KillCount); }
        }
        if (resolved.Ransom)
        {
            int gold = world.Globals.BarbarianActivity * 100 / 2;
            world.Civilizations[combat.AttackerOwner].Gold = unchecked(world.Civilizations[combat.AttackerOwner].Gold + gold);
            if (world.Multiplayer.LocalHuman == combat.AttackerOwner && !world.Multiplayer.Saved.AutoplayActive)
            {
                Notice(CombatFinalNoticeKind.Ransom, combat, gold: gold);
                operation.Present(effects.RefreshInfo);
            }
        }
        if (forceWar)
        { war.ActivateAllies(combat.DefenderOwner, combat.AttackerOwner); }
        if (!world.Multiplayer.Saved.AutoplayActive)
        {
            if (state.AggregateTreatyNotice)
            { Notice(CombatFinalNoticeKind.CancelPeace, combat); }
            else if (state.AggregateAllyWarning == 1)
            {
                Notice(CombatFinalNoticeKind.AllyUnderAttack, combat);
                return help.Begin(combat.DefenderOwner, combat.AttackerOwner, call + "/help");
            }
            else if (state.AggregateAllyWarning == 2)
            { Notice(CombatFinalNoticeKind.AllyAttacking, combat); }
        }
        return null;
    }
    private CombatWorkspace Workspace => state;
    private AllyHelp Help => help;
    private void Finish(Operation operation) => operation.Present(effects.RefreshMilitaryAdvisor);
}
