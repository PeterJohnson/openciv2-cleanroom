using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Query;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal MapObservation? ObserveEditorMap(IPlayerClient frontend)
    {
        state.RequireActive();
        var identity = frontend.Identity;
        if (!state.Leases.TryGetValue(identity.Controller.Value, out var lease) || !lease.Active || lease.Identity != identity
            || identity.Kind != ControllerKind.Frontend || identity.Access != AccessClass.Player
            || identity.Observer.Value != state.World.Multiplayer.LocalHuman)
        { throw new InvalidOperationException("Editor map requires the current owner frontend"); }
        return state.World.Globals.RevealMap != 0
            ? MapProjection.ObserveRevealed(state.World, identity, state.Revision, state.Process.Rules)
            : MapProjection.Observe(state.World, identity, state.Revision, state.Process.Rules);
    }

    internal WorldEditorControl? InspectEditorControl()
    {
        var status = EditorStatus;
        if (!status.ControlAvailable || !status.Enabled)
        { return null; }
        var world = state.World;
        return new(state.Revision, world.Multiplayer.LocalHuman, world.PlayerPhaseActive,
            world.Globals.RevealMap != 0, world.Globals.ViewCiv < 0 ? null : world.Globals.ViewCiv,
            new WorldControlEditor(world).DefaultView is EditorMapView.All,
            new(Enumerable.Range(0, EntityLimits.Civilizations).Select(c => new EditorControlCivilization(new((byte)c),
                CivilizationText.Adjective(world, state.Process.Rules, c), world.Globals.CivsAlive.Contains(c), world.Globals.HumanPlayers.Contains(c)))));
    }

    internal InputReceipt ApplyEditorControl(ControlWorldEdit edit, IPlayerClient frontend, out IPlayerClient current)
    {
        current = frontend;
        var status = EditorStatus;
        if (!status.ControlAvailable)
        { return new(false, "editor_busy"); }
        if (!status.Enabled)
        { return new(false, "editor_disabled"); }
        if (!Enum.IsDefined(edit.Kind) || (edit.Kind is ControlWorldEditKind.SetHuman or ControlWorldEditKind.CivilizationView)
            != (edit.Civilization is not null) || edit.Civilization is { Value: >= EntityLimits.Civilizations }
            || edit.Kind == ControlWorldEditKind.SetHuman && edit.Civilization is { Value: 0 })
        { return new(false, "invalid_edit"); }
        if (edit.Revision != state.Revision)
        { return new(false, "stale_target"); }
        if (state.Revision == ulong.MaxValue)
        { return new(false, "revision_exhausted"); }
        var identity = frontend.Identity;
        if (!state.Leases.TryGetValue(identity.Controller.Value, out var existing) || !existing.Active || existing.Identity != identity
            || identity.Kind != ControllerKind.Frontend || identity.Access != AccessClass.Player
            || identity.Observer.Value != state.World.Multiplayer.LocalHuman)
        { return new(false, "editor_owner_required"); }
        var world = state.World;
        var humans = world.Globals.HumanPlayers;
        bool changesControl = edit.Kind switch
        {
            ControlWorldEditKind.SetHuman or ControlWorldEditKind.CivilizationView => edit.Civilization != identity.Observer
                || humans != CivilizationSet.Only(edit.Civilization!.Value.Value),
            ControlWorldEditKind.NoHuman => humans.Count != 0,
            _ => false
        };
        if (changesControl && state.NextController == ulong.MaxValue)
        { return new(false, "controller_exhausted"); }
        var mutations = new WorldControlEditor(world);
        ObjectEditResult result;
        switch (edit.Kind)
        {
            case ControlWorldEditKind.SetHuman:
                result = mutations.SetHuman(edit.Civilization);
                break;
            case ControlWorldEditKind.NoHuman:
                result = mutations.SetHuman(null);
                break;
            case ControlWorldEditKind.CivilizationView:
                result = mutations.SetView(new EditorMapView.Civilization(edit.Civilization!.Value));
                break;
            case ControlWorldEditKind.RevealAll:
                result = mutations.SetView(new EditorMapView.All());
                break;
            case ControlWorldEditKind.NormalView:
                result = mutations.SetView(new EditorMapView.Normal());
                break;
            case ControlWorldEditKind.ToggleReveal:
                mutations.ToggleReveal();
                result = ObjectEditResult.Applied;
                break;
            default:
                return new(false, "invalid_edit");
        }
        if (result != ObjectEditResult.Applied)
        { return new(false, "edit_unavailable"); }
        if (state.SinglePlayer!.NeedsInput && edit.Kind is (ControlWorldEditKind.SetHuman or ControlWorldEditKind.NoHuman or ControlWorldEditKind.CivilizationView))
        { state.SinglePlayer!.AcceptEditorControlInput(); }
        if (world.Multiplayer.LocalHuman != identity.Observer.Value || world.Globals.HumanPlayers != humans)
        {
            // One accepted editor operation owns this authority transition. Do not emit a
            // separate Bind replay input or restart the retained human movement operation.
            var observer = new CivilizationSlot((byte)world.Multiplayer.LocalHuman);
            ReassignParticipant(identity.Participant, observer);
            var controller = new ControllerId(RuntimeState.Assign(ref state.NextController));
            var lease = new Lease(identity with { Controller = controller, Observer = observer });
            RestorePendingUpdates(state, lease);
            state.Leases.Add(controller.Value, lease);
            current = new PlayerClient(state, lease);
        }
        state.Publish();
        return new(true, "");
    }
}

public sealed partial class SinglePlayerSession
{
    // Let the retained movement operation consume this accepted input on the next pump,
    // including No Human's cleared player-active flag. Do not recreate its phase or round.
    internal void AcceptEditorControlInput() => inputHandled = true;
}
