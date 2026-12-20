using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    void INetworkDecisions.CombatTreaty(CombatTreatyNotice warning) =>
        SendText(warning.Recipient, warning.Kind == CombatTreatyNoticeKind.BreakCeasefire ? 45 : 46,
            warning.Unit.Slot.Value, 0, [warning.AttackerName]);

    private void ReceiveCombatTreaty(ArgumentMessage message)
    {
        if (!ReadText(message, 1, false, out var text, out _))
        { return; }
        var kind = message.Arguments[0] == 45 ? CombatTreatyNoticeKind.BreakCeasefire : CombatTreatyNoticeKind.SneakAttack;
        QueuePopup(() => new EventText(new(Local,
            new([SinglePlayerCombatPresentation.TreatyText(Current(), kind, text[0])])), recipient));
    }

    private void CombatPacket(int viewer, uint kind, int[] fields, byte[]? payload = null)
    {
        int slot = lobby.Mappings[viewer];
        if (slot >= 0 && slot < lobby.Players.Count && lobby.Players[slot] is { Active: 1 } player &&
            player.Civilization == viewer)
        {
            inbox.Send(checked((ushort)player.Connection), Messages.EncodeArguments(kind, fields, payload ?? [], 0));
        }
    }

    void INetworkMovement.CombatFocus(int viewer, PreparedCombat combat)
    {
        CombatPacket(viewer, 113, [combat.Target.X, combat.Target.Y, viewer, 0, 0, 0]);
        CombatPacket(viewer, 114, [combat.Origin.X, combat.Origin.Y, 0, 0, 0, 0]);
    }

    void INetworkMovement.CombatRedraw(int viewer, MapPoint origin, MapPoint target) =>
        CombatPacket(viewer, 115, [target.X, target.Y, origin.X, origin.Y, 0, 0]);

    void INetworkMovement.CombatExplosion(int viewer, MapPoint position, int kind) =>
        CombatPacket(viewer, 124, [position.X, position.Y, kind, 0, 0, 0]);

    void INetworkMovement.CombatAudio(int viewer, CombatSound sound, int argument) =>
        CombatPacket(viewer, 122, [(int)sound, argument, 0, 0, 0, 0]);

    void INetworkMovement.CombatSlide(int viewer, PreparedCombat combat, int direction, CombatSoundCue? sound)
    {
        CombatPacket(viewer, 154, [sound == null ? -1 : (int)sound.Sound, sound?.Argument ?? 0, 0, 0, 0, 0]);
        CombatPacket(viewer, 112, [combat.Attacker.Value, combat.Origin.X, combat.Origin.Y, direction, combat.Defender.Value, 0],
            ClassicRecords.Encode(StateConversion.ToStored(World.Entities.Units.At(combat.Attacker))));
    }

    void INetworkMovement.Casualty(int viewer, UnitSlot loser, UnitSlot opponent, int year, MapPoint battle) =>
        CombatPacket(viewer, 100, [loser.Value, opponent.Value, year, battle.X, battle.Y, 0]);

    private void ReceiveCasualty(ArgumentMessage message)
    {
        var a = message.Arguments;
        var units = World.Entities.Units;
        if ((uint)a[0] >= units.End || (uint)a[1] >= units.End || units.Scanned[a[0]].Owner.Value != Local)
        {
            return;
        }
        var previous = current;
        current = runtime.NetworkContext();
        try
        {
            Gameplay.Combat.History.Record(new((ushort)a[0]), new((ushort)a[1]), new(a[3], a[4]), a[2]);
        }
        finally { current = previous; }
    }
}
