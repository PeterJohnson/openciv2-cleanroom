using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

/// <summary>Remote drawing has no gameplay target or writable entity.</summary>
public sealed record NetworkDrawing(uint Kind, MapPoint Point, MapPoint Destination = default, ObservedMapUnit? Unit = null, UnitSoundEffect? Sound = null);

public sealed partial class NetworkTurns
{
    public event Action? ExpulsionSound;
    public event Action<MovementLossSound>? LossSound;

    void INetworkMovement.LossSound(MovementLossSound sound) => LossSound?.Invoke(sound);

    void INetworkMovement.Expulsion(ExpulsionNotice notice)
    {
        if (notice.Recipient == Local)
        {
            ExpulsionSound?.Invoke();
            return;
        }
        int kind = notice.Kind switch
        {
            ExpulsionNoticeKind.VictimReturned => 95,
            ExpulsionNoticeKind.Expelled => 96,
            ExpulsionNoticeKind.AlliedReturn => 97,
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        };
        var offer = notice.Offer;
        SendText(notice.Recipient, kind, offer.Target.Slot.Value, 0,
            [offer.VictimAdjective, offer.TargetName, offer.ActorPlural, notice.CityName]);
    }

    private void ReceiveExpulsion(ArgumentMessage packet)
    {
        if (!ReadText(packet, 4, false, out var names, out _))
        { return; }
        var kind = packet.Arguments[0] switch
        {
            95 => ExpulsionNoticeKind.VictimReturned,
            96 => ExpulsionNoticeKind.Expelled,
            _ => ExpulsionNoticeKind.AlliedReturn
        };
        QueuePopup(() =>
        {
            ExpulsionSound?.Invoke();
            return new EventText(new(Local, new([SinglePlayerMovementPresentation.ExpulsionText(
                Current(), kind, names[0], names[1], names[2], names[3])])), recipient);
        });
    }

    void INetworkMovement.AnnounceDrop(int viewer, ParadropAnnouncement announcement)
    {
        if (announcement.CityName is { } city)
        {
            SendText(viewer, 21, announcement.Unit.Value, 0,
                [announcement.Adjective, announcement.UnitName, city]);
        }
    }

    void INetworkMovement.SlideDrop(int viewer, UnitSlot actor, MapPoint target, int direction) =>
        CombatPacket(viewer, 112, [actor.Value, target.X, target.Y, direction, -1, 0],
            ClassicRecords.Encode(StateConversion.ToStored(World.Entities.Units.At(actor))));

    void INetworkMovement.ShowMove(int viewer, UnitSlot slot, MovementStep step, bool animate)
    {
        if (animate)
        {
            CombatPacket(viewer, 112, [slot.Value, step.From.X, step.From.Y, step.Direction, -1, 1],
                ClassicRecords.Encode(StateConversion.ToStored(World.Entities.Units.At(slot))));
        }
        else
        { CombatPacket(viewer, 114, [step.From.X, step.From.Y, 0, 0, 0, 0]); }
    }

    private readonly Queue<Message> drawings = new(100);
    private bool drawing;
    private int slideSound = -1;
    public event Action? SpySound;
    public event Action? BarracksSound;
    public event Action<NetworkDrawing>? Draw;
    public int PendingDrawings => drawings.Count;

    private void ReceiveDrawing(Message packet)
    {
        if (packet.Header.Kind is 122 or 154)
        {
            var cue = Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0];
            if (packet.Header.Kind == 154)
            { slideSound = cue; }
            else if (cue == 5)
            { BarracksSound?.Invoke(); }
            else if (cue == 68)
            { SpySound?.Invoke(); }
            else if (Effect(cue) is { } sound)
            { Draw?.Invoke(new(122, default, Sound: sound)); }
            return;
        }
        // N02 §9. Keep the original receipt counter but queue the action
        // selected by the visibility and enemy-move settings at receipt.
        if (packet.Header.Kind == 112 && !World.Globals.GameOptions.EnemyMoves)
        {
            var args = Messages.DecodeArguments(Messages.Encode(packet)).Arguments;
            var source = new MapPoint(args[1], args[2]);
            if (args[5] != 0 && args[3] is >= 0 and < 8 && World.Map.Geometry.InBounds(source))
            {
                var destination = MovementRelocation.Destination(World, source, args[3]);
                if (!World.Map.Geometry.InBounds(destination) || World.Map.CityOwner(destination) == null)
                {
                    packet = Messages.Decode(Messages.EncodeArguments(114, [source.X, source.Y, 0, 0, 0, 0], [], 0));
                }
            }
        }
        if (packet.Header.Kind is 114 or 115 or 117 or 118)
        {
            var args = Messages.DecodeArguments(Messages.Encode(packet)).Arguments;
            if (!Visible(new(args[0], args[1])) && (packet.Header.Kind != 115 || !Visible(new(args[2], args[3]))))
            { return; }
        }
        if (drawings.Count == 100)
        {
            ResetDrawings();
            return;
        }
        drawings.Enqueue(packet);
    }

    // N02 §§4,9. StartWhoseTurn and overflow both preserve a drawing
    // in progress and supersede every waiting animation.
    private void ResetDrawings()
    {
        var active = drawing ? drawings.Peek() : null;
        drawings.Clear();
        if (active != null)
        { drawings.Enqueue(active); }
        drawings.Enqueue(new(new(163), new([])));
        drawings.Enqueue(new(new(116), new([])));
    }

    private UnitSoundEffect? Effect(int cue)
    {
        if (!World.Globals.GameOptions.Sound || !Enum.IsDefined((CombatSound)cue))
        { return null; }
        if ((CombatSound)cue == CombatSound.Helicopter)
        { return UnitSoundEffect.HelicopterShot; }
        return Enum.TryParse<UnitSoundEffect>(((CombatSound)cue).ToString(), out var effect) ? effect : null;
    }

    private bool Visible(MapPoint point) => World.Map.Geometry.InBounds(point) &&
        (World.Map.IsRevealedTo(point, Local) || World.Globals.RevealMap != 0);

    private void DrawNext()
    {
        if (drawing || !drawings.TryPeek(out var packet))
        { return; }
        drawing = true;
        try
        {
            uint kind = packet.Header.Kind;
            if (kind == 163)
            { inbox.Increment(163); Draw?.Invoke(new(kind, default)); return; }
            if (kind == 116)
            { runtime.Publish(); return; }
            var request = Messages.DecodeArguments(Messages.Encode(packet));
            var a = request.Arguments;
            if (kind == 112)
            {
                var from = new MapPoint(a[1], a[2]);
                if (a[3] is < 0 or >= 8 || !Visible(from) || request.Payload.Count != 32 ||
                    (uint)a[0] >= World.Entities.Units.End)
                { return; }
                var to = MovementRelocation.Destination(World, from, a[3]);
                if (a[4] == -1 && a[5] == 0)
                {
                    // U05 sends the landing tile and the inbound heading.
                    to = from;
                    from = MovementRelocation.Destination(World, to, a[3] ^ 4);
                    if (!Visible(from))
                    { return; }
                }
                if (!Visible(to))
                { return; }
                var unit = StateConversion.ToLive(ClassicRecords.DecodeStoredUnit(request.Payload.ToArray()));
                if (!unit.Token.Occupied || unit.Owner.Value >= 8 || unit.Type.Value >= runtime.Process.Rules.Definitions.Units.Length ||
                    unit.Token != World.Entities.Units.Scanned[a[0]].Token)
                { return; }
                Draw?.Invoke(new(kind, from, to, new(from, unit.Type, unit.Owner, null, MapUnitDetails.Withheld),
                    a[4] == -1 ? null : Effect(slideSound)));
                return;
            }
            var point = new MapPoint(a[0], a[1]);
            if (kind is 113 or 124 or 125)
            {
                if (Visible(point))
                { Draw?.Invoke(new(kind, point)); }
                return;
            }
            runtime.Publish();
        }
        finally { drawings.Dequeue(); drawing = false; }
    }
}
