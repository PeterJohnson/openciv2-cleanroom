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
            var map = World.Map;
            bool Visible(MapPoint point) => map.Geometry.InBounds(point) && (map.IsRevealedTo(point, Local) || World.Globals.RevealMap != 0);
            if (kind == 112)
            {
                var from = new MapPoint(a[1], a[2]);
                if (a[3] is < 0 or >= 8 || !Visible(from) || request.Payload.Count != 32 ||
                    (uint)a[0] >= World.Entities.Units.End)
                { return; }
                var to = MovementRelocation.Destination(World, from, a[3]);
                if (!Visible(to))
                { return; }
                if (a[5] != 0 && map.CityOwner(to) == null && !World.Globals.GameOptions.EnemyMoves)
                { runtime.Publish(); return; }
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
            if (Visible(point) || kind == 115 && Visible(new(a[2], a[3])))
            { runtime.Publish(); }
        }
        finally { drawings.Dequeue(); drawing = false; }
    }
}
