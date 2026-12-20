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
            if (world.NetworkDecisions is { } decisions)
            {
                bool Remote(int owner) => owner != world.Multiplayer.LocalHuman && world.Globals.HumanPlayers.Contains(owner);
                if (Remote(resolved.Loser))
                { decisions.CombatLosses(resolved.Loser, true, state.KillCount); }
                else if (Remote(resolved.Winner))
                { decisions.CombatLosses(resolved.Winner, false, state.KillCount); }
            }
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
            else if (!world.Multiplayer.Saved.AutoplayActive && world.NetworkDecisions is { } reward)
            {
                world.NetworkMovement!.Synchronize();
                for (int viewer = 1; viewer < EntityLimits.Civilizations; viewer++)
                {
                    if (viewer != world.Multiplayer.LocalHuman && state.Seen[viewer])
                    { reward.Ransom(viewer, gold); }
                }
            }
        }
        if (forceWar)
        { war.ActivateAllies(combat.DefenderOwner, combat.AttackerOwner); }
        if (!world.Multiplayer.Saved.AutoplayActive)
        {
            if (world.NetworkDecisions != null)
            {
                if (state.AggregateTreatyNotice || state.AggregateAllyWarning != 0)
                { operation.NextViewer = 1; }
                return null;
            }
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
    // U06. Each viewer can receive both notices. Continue after a local
    // ally decision using the live workspace and the next viewer.
    private AllyHelp.Operation? NetworkNotices(PreparedCombat combat, string call, ref int next)
    {
        while (next < EntityLimits.Civilizations)
        {
            int viewer = next++;
            if (state.TreatyNotices[viewer])
            { Alert(viewer, CombatFinalNoticeKind.CancelPeace, combat); }
            if (world.Multiplayer.Saved.AutoplayActive)
            { continue; }
            if (state.AllyWarnings[viewer] == 1)
            {
                Alert(viewer, CombatFinalNoticeKind.AllyUnderAttack, combat);
                if (viewer == world.Multiplayer.LocalHuman)
                { return help.Begin(combat.DefenderOwner, combat.AttackerOwner, call + "/help"); }
                if (!world.Globals.HumanPlayers.Contains(combat.DefenderOwner))
                { world.NetworkDecisions!.AskAlly(viewer, combat.DefenderOwner, combat.AttackerOwner); }
            }
            else if (state.AllyWarnings[viewer] == 2)
            { Alert(viewer, CombatFinalNoticeKind.AllyAttacking, combat); }
        }
        return null;
    }

    private void Alert(int viewer, CombatFinalNoticeKind kind, PreparedCombat combat)
    {
        if (viewer == world.Multiplayer.LocalHuman)
        { Notice(kind, combat); }
        else
        {
            world.NetworkDecisions!.CombatAlert(kind, viewer, CivilizationText.Plural(world, ruleState, combat.DefenderOwner),
            CivilizationText.Plural(world, ruleState, combat.AttackerOwner));
        }
    }

    private CombatWorkspace Workspace => state;
    private AllyHelp Help => help;
    private void Finish(Operation operation)
    {
        operation.Present(effects.RefreshMilitaryAdvisor);
        world.NetworkDecisions?.CombatReports();
    }
}
