using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    void INetworkDecisions.NuclearNotice(NuclearNotice notice) =>
        SendText(notice.Recipient, notice.Kind == NuclearNoticeKind.UseWeapons ? 41 : 42, 0, 0, [notice.Name]);

    void INetworkDecisions.ShowNuke(int viewer, MapPoint target) =>
        CombatPacket(viewer, 125, [target.X, target.Y, 0, 0, 0, 0]);

    private void ReceiveNuclearNotice(ArgumentMessage message)
    {
        if (!ReadText(message, 1, false, out var names, out _))
        { return; }
        var kind = message.Arguments[0] == 41 ? NuclearNoticeKind.UseWeapons : NuclearNoticeKind.Intercepted;
        QueuePopup(() => new EventText(new(Local,
            new([SinglePlayerCombatPresentation.NuclearText(Current(), kind, names[0])])), recipient));
    }

    private static readonly (CombatOpeningNoticeKind Kind, int Strings)[] combatAnnouncements =
    [
        (CombatOpeningNoticeKind.MissileAttack, 1),
        (CombatOpeningNoticeKind.PearlHarbor, 3),
        (CombatOpeningNoticeKind.BatteryWithSdi, 4),
        (CombatOpeningNoticeKind.Battery, 3),
        (CombatOpeningNoticeKind.Scramble, 3),
        (CombatOpeningNoticeKind.AmphibiousAttack, 3)
    ];

    void INetworkDecisions.CombatOpening(int viewer, CombatOpeningNotice notice)
    {
        int index = Array.FindIndex(combatAnnouncements, row => row.Kind == notice.Kind);
        if (index < 0 || notice.Arguments.Count != combatAnnouncements[index].Strings)
        { throw new InvalidOperationException("Invalid combat announcement"); }
        SendText(viewer, 47 + index, notice.Improvement ?? notice.Unit.Slot.Value, 0, notice.Arguments.ToArray());
    }

    void INetworkDecisions.Promotion(CombatPromotionNotice notice) =>
        SendText(notice.Owner, 32, notice.Unit.Slot.Value, 0, [notice.Name]);

    private void ReceiveAnnouncement(ArgumentMessage message)
    {
        int popup = message.Arguments[0];
        if (popup == 32)
        {
            if (ReadText(message, 1, false, out var name, out _))
            {
                QueuePopup(() => new EventText(new(Local,
                    new([SinglePlayerCombatPresentation.PromotionText(Current(), name[0])])), recipient));
            }
            return;
        }
        var entry = combatAnnouncements[popup - 47];
        if (ReadText(message, entry.Strings, false, out var text, out _))
        {
            QueuePopup(() => new EventText(new(Local,
                new([SinglePlayerCombatPresentation.OpeningText(Current(), entry.Kind, text)])), recipient));
        }
    }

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

    void INetworkDecisions.CombatAlert(CombatFinalNoticeKind kind, int viewer, string defender, string attacker)
    {
        int popup = kind switch
        {
            CombatFinalNoticeKind.CancelPeace => 58,
            CombatFinalNoticeKind.AllyUnderAttack => 59,
            CombatFinalNoticeKind.AllyAttacking => 60,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        SendText(viewer, popup, 0, 0, [defender, attacker]);
    }

    void INetworkDecisions.AskAlly(int viewer, int ally, int enemy) =>
        CombatPacket(viewer, 126, [ally, enemy, 0, 0, 0, 0]);

    private void ReceiveAllyHelp(ArgumentMessage message)
    {
        int ally = message.Arguments[0], enemy = message.Arguments[1];
        if ((uint)ally >= 8 || (uint)enemy >= 8 || ally == enemy)
        { return; }
        decisions.Enqueue(() => new AllyHelpOperation(Gameplay.Diplomacy.Allies.Begin(ally, enemy,
            Call + "/remote-help"), recipient, presentation.Intelligence));
    }

    private void ReceiveCombatAlert(ArgumentMessage message)
    {
        if (!ReadText(message, 2, false, out var names, out _))
        { return; }
        var kind = message.Arguments[0] switch
        {
            58 => CombatFinalNoticeKind.CancelPeace,
            59 => CombatFinalNoticeKind.AllyUnderAttack,
            _ => CombatFinalNoticeKind.AllyAttacking
        };
        QueuePopup(() => new EventText(new(Local, new([SinglePlayerCombatPresentation.AlertText(
            Current(), kind, names[0], names[1])])), recipient));
    }

    void INetworkDecisions.CombatLosses(int viewer, bool lost, int count) =>
        SendText(viewer, lost ? 53 : 54, 0, 0, [], count);

    void INetworkDecisions.Ransom(int viewer, int gold)
    {
        SendText(viewer, 55, 62, 0, [OpenCiv2.Session.MovementText.Number(gold)]);
        CombatPacket(viewer, 120);
    }

    private void ReceiveCombatResult(ArgumentMessage message)
    {
        int kind = message.Arguments[0];
        if (!ReadText(message, kind == 55 ? 1 : 0, kind != 55, out var text, out int count))
        { return; }
        // U06 transmits a count without participant names. Do not consult
        // local combat state for the identity of a remote battle.
        string line = kind switch
        {
            53 => $"You lost {count} units in battle.",
            54 => $"You defeated {count} units in battle.",
            _ => $"The ransom for the captured barbarian leader was {text[0]} gold."
        };
        QueuePopup(() => new EventText(new(Local, new([line])), recipient));
    }

    void INetworkDecisions.CombatReports()
    {
        RefreshReport(2);
        inbox.Send(255, Messages.EncodeArguments(127, [2, 0, 0, 0, 0, 0], [], 0));
    }

    void INetworkDecisions.EndCombat(int viewer, MapPoint origin)
    {
        CombatPacket(viewer, 163);
        CombatPacket(viewer, 117, [origin.X, origin.Y, 0, 0, 0, 0]);
    }

    private void CombatPacket(int viewer, uint kind, int[]? fields = null, byte[]? payload = null)
    {
        int slot = lobby.Mappings[viewer];
        if (slot >= 0 && slot < lobby.Players.Count && lobby.Players[slot] is { Active: 1 } player &&
            player.Civilization == viewer)
        {
            ushort destination = checked((ushort)player.Connection);
            if (fields == null)
            { inbox.Header(destination, kind); }
            else
            { inbox.Send(destination, Messages.EncodeArguments(kind, fields, payload ?? [], 0)); }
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
