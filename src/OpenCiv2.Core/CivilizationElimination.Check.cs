using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public sealed partial class CivilizationElimination
{
    public sealed partial class Operation
    {
        private sealed class CheckFrame(EliminationCheckFrame saved, CivilizationCreation? creation = null) : Frame(saved.Call)
        {
            private EliminationCheckFrame state = saved with { Creation = null };
            public int Civilization => state.Civilization;
            public override int? Result => state.Result;
            public override LifecycleDecision? Pending => creation?.Pending;
            public override bool CanCapture => creation?.CanCapture ?? true;
            public override CivilizationEliminationFrame Capture() => state with { Creation = creation?.Capture() };
            public override Step Advance(Operation owner, ResearchReply? reply)
            {
                var parent = owner.parent;
                var world = parent.World;
                int civilization = Civilization;
                if (state.Phase == EliminationCheckPhase.Initial)
                {
                    if (civilization == 0)
                    { Finish(0); return default; }
                    parent.RequireLocal();
                    if (world.RemoteEntities is { } client)
                    {
                        if (client.CheckCivilization(civilization, state.Killer) is not { } result)
                        { return new(Yield: true); }
                        Finish(result);
                        return default;
                    }
                    ArgumentOutOfRangeException.ThrowIfNegative(civilization);
                    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(civilization, EntityLimits.Civilizations);
                    ArgumentException.ThrowIfNullOrEmpty(Call);
                    for (int i = 0; i < world.Entities.Cities.End; ++i)
                    {
                        ref readonly var city = ref world.Entities.Cities.Storage[i];
                        if (city.Token.Occupied && unchecked((sbyte)city.Owner.Value) == civilization)
                        { Finish(0); return default; }
                    }
                    if (state.Killer == -1)
                    {
                        SpaceshipLifecycle.Reset(world, civilization);
                    }
                    else
                    {
                        parent.RecordDestruction(civilization, state.Killer);
                    }

                    state = state with { Phase = EliminationCheckPhase.Units, Next = world.Entities.Units.End - 1 };
                }
                if (state.Phase is EliminationCheckPhase.OwnUnit or EliminationCheckPhase.ForeignSpy)
                {
                    state = state with { Phase = EliminationCheckPhase.Units };
                }

                if (state.Phase == EliminationCheckPhase.Units)
                {
                    while (state.Next >= 0)
                    {
                        int slot = state.Next;
                        state = state with { Next = slot - 1 };
                        ref var unit = ref world.Entities.Units.Storage[slot];
                        if (!unit.Token.Occupied)
                        {
                            continue;
                        }

                        if (unchecked((sbyte)unit.Owner.Value) == civilization)
                        {
                            state = state with { Phase = EliminationCheckPhase.OwnUnit };
                            return new(new DeletionFrame(Call, parent.Deletion.BeginErase(slot, true)));
                        }
                        if (unit.Flags.SpyMission && unchecked((sbyte)unit.Counter) == civilization)
                        {
                            unit.Flags.SpyMission = false;
                            world.Civilizations[civilization].Treaties[unchecked((sbyte)unit.Counter)].SpyChat = false;
                            string call = Call + "/spy/" + slot;
                            state = state with { Phase = EliminationCheckPhase.ForeignSpy };
                            return new(new EscapeFrame(call, parent.Escape.BeginResolve(slot, 0, unchecked((sbyte)unit.Counter), call)));
                        }
                    }
                    if (world.Globals.HumanPlayers.Contains(civilization))
                    {
                        if (civilization == world.Multiplayer.LocalHuman)
                        {
                            world.PendingEndReason = EndReason.Defeat;
                        }
                        else
                        { world.NetworkDecisions?.Defeat(civilization); }

                        var passwords = world.Multiplayer.Saved.Passwords.ToArray();
                        passwords[civilization] = string.Empty;
                        world.Multiplayer.Saved.Passwords = new(passwords);
                        if (world.Globals.HumanPlayers.With(civilization, false).Count == 0)
                        { Finish(0); return default; }
                    }
                    var formerOwner = CivilizationSet.Only(civilization);
                    for (int x = 0; x < world.Map.Geometry.Width; ++x)
                    {
                        for (int y = 0; y < world.Map.Geometry.Height; ++y)
                        {
                            world.Map.Mutate(new TileChange.Revelation(new(x, y), formerOwner, false));
                        }
                    }

                    world.FlushTileBatch?.Invoke();
                    if (world.Globals.Multiplayer is GameMode.Hotseat or GameMode.Tcp)
                    {
                        world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(civilization, false);
                        world.NetworkDecisions?.UnlockNation(civilization);
                    }

                    creation = parent.Recreate(civilization, Call + "/creation");
                    state = state with { Phase = EliminationCheckPhase.Creation };
                    reply = null;
                }
                if (state.Phase == EliminationCheckPhase.Creation)
                {
                    if (creation!.AdvanceDecision(owner.candidateBudget, reply) is null)
                    {
                        return new(Yield: true);
                    }

                    owner.presentationFailures.AddRange(creation.PresentationFailures);
                    creation.Dispose();
                    creation = null;
                    world.NetworkDecisions?.PublishMap();
                    if (world.Globals.Multiplayer != GameMode.Hotseat || world.Globals.CivsAlive.Contains(world.Multiplayer.LocalHuman))
                    {
                        parent.RedrawMaps();
                    }

                    Finish(1);
                }
                return default;
            }
            private void Finish(int result) => state = state with { Phase = EliminationCheckPhase.Completed, Next = -1, Result = result };
            public override void Dispose() => creation?.Dispose();
        }
    }
}
