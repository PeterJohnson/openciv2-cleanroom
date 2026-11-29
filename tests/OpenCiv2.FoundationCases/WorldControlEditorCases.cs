using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §§2–3 / X01: accepted semantic choices, not unchecked native modal returns.
    private static RevelationFixture ControlEditorFixture()
    {
        var f = new RevelationFixture(); var w = f.World;
        w.Globals.CivsAlive = CivilizationSet.Only(1).With(3).With(7);
        w.Globals.HumanPlayers = CivilizationSet.Only(1).With(7);
        w.Globals.PlayerCiv = 2; w.Globals.TurnCiv = 3; w.Globals.SavedCurrentCiv = 4;
        w.Globals.ViewCiv = 5; w.Globals.RevealMap = 1;
        w.Globals.Turn = 42; w.Globals.Year = -1000;
        w.Multiplayer.LocalHuman = 7; w.Multiplayer.ResumeCiv = 6;
        w.PlayerPhaseActive = true; w.TurnLoopActive = true; w.UnitMovementActive = true;
        w.Multiplayer.ResumeEvent = 2; w.MovementMode = MovementMode.MoveUnits;
        f.AddUnit(0, 1, 0, new(8, 8)); f.AddCity(0, 3, new(12, 8));
        w.Globals.ActiveUnit = new(0); w.Globals.MovingUnit = new(0);
        w.Civilizations[1].Gold = 127; w.Civilizations[3].ResearchProgress = 19;
        var point = new MapPoint(14, 8);
        w.Map.TileAt(point).RevealedTo = CivilizationSet.Only(1).With(3);
        w.Map.TileAt(point).Features = MapFeatures.Road;
        for (int owner = 1; owner < 8; ++owner)
            w.Map.Remembered(owner, point) = owner % 2 == 0 ? MapFeatures.Mine : MapFeatures.Irrigation;
        return f;
    }

    private static void ControlEditorChoices()
    {
        var f = ControlEditorFixture(); var w = f.World; var editor = new WorldControlEditor(w);
        var retained = editor.Humans;
        Sequence(new byte[] { 1, 3, 7 }, retained.Select(c => c.Value));
        for (int mask = 0; mask < 256; ++mask)
        {
            CivilizationSet alive = default;
            for (int owner = 0; owner < 8; ++owner)
                if ((mask & (1 << owner)) != 0) alive = alive.With(owner);
            w.Globals.CivsAlive = alive;
            byte[] before = NativeWorldCodec.Encode(w, f.Process);
            Sequence(Enumerable.Range(1, 7).Where(owner => (mask & (1 << owner)) != 0).Select(owner => (byte)owner),
                editor.Humans.Select(c => c.Value));
            BytesEqual(before, NativeWorldCodec.Encode(w, f.Process));
        }
        Sequence(new byte[] { 1, 3, 7 }, retained.Select(c => c.Value));
        foreach (sbyte view in new sbyte[] { -128, -1, 0, 7, 127 })
            foreach (byte reveal in new byte[] { 0, 1, 255 })
            {
                w.Globals.ViewCiv = view; w.Globals.RevealMap = reveal;
                byte[] before = NativeWorldCodec.Encode(w, f.Process);
                Equal(reveal == 0 && view < 0, editor.DefaultView is EditorMapView.All);
                BytesEqual(before, NativeWorldCodec.Encode(w, f.Process));
            }
        // Selection is revalidated when accepted, including a previously offered civilization.
        w.Globals.CivsAlive = CivilizationSet.Only(1);
        byte[] invalidBefore = NativeWorldCodec.Encode(w, f.Process);
        Equal(ObjectEditResult.Unavailable, editor.SetHuman(retained[1]));
        foreach (byte invalid in new byte[] { 0, 8, 128, 255 })
            Equal(ObjectEditResult.InvalidChoice, editor.SetHuman(new(invalid)));
        foreach (byte invalid in new byte[] { 8, 128, 255 })
            Equal(ObjectEditResult.InvalidChoice, editor.SetView(new EditorMapView.Civilization(new(invalid))));
        BytesEqual(invalidBefore, NativeWorldCodec.Encode(w, f.Process));
    }

    private static void ControlEditorHuman()
    {
        foreach (byte owner in Enumerable.Range(1, 7).Select(i => (byte)i))
            foreach (bool active in new[] { false, true })
            {
                var f = ControlEditorFixture(); var w = f.World; var editor = new WorldControlEditor(w);
                w.Globals.CivsAlive = w.Globals.CivsAlive.With(owner); w.PlayerPhaseActive = active;
                var globals = w.Globals; int local = w.Multiplayer.LocalHuman;
                byte[] before = NativeWorldCodec.Encode(w, f.Process);
                Equal(ObjectEditResult.Applied, editor.SetHuman(new(owner)));
                Equal(CivilizationSet.Only(owner), w.Globals.HumanPlayers);
                Equal((sbyte)owner, w.Globals.PlayerCiv); Equal((sbyte)owner, w.Globals.TurnCiv);
                Equal((int)owner, w.Multiplayer.LocalHuman);
                Equal(active, w.PlayerPhaseActive);
                // Only the four specified fields change; turn work, selections and all knowledge remain.
                w.Globals.HumanPlayers = globals.HumanPlayers; w.Globals.PlayerCiv = globals.PlayerCiv;
                w.Globals.TurnCiv = globals.TurnCiv; w.Multiplayer.LocalHuman = local;
                BytesEqual(before, NativeWorldCodec.Encode(w, f.Process));
                Equal(ObjectEditResult.Applied, editor.SetHuman(null));
                Equal(default(CivilizationSet), w.Globals.HumanPlayers); Equal(false, w.PlayerPhaseActive);
                w.Globals.HumanPlayers = globals.HumanPlayers; w.PlayerPhaseActive = active;
                BytesEqual(before, NativeWorldCodec.Encode(w, f.Process));
            }
    }

    private static void ControlEditorViews()
    {
        // Reveal may select barbarian/dead slots and changes control without changing the turn owner.
        for (byte owner = 0; owner < 8; ++owner)
        {
            var f = ControlEditorFixture(); var w = f.World; var editor = new WorldControlEditor(w);
            w.Globals.CivsAlive = CivilizationSet.Only(1);
            var globals = w.Globals; int local = w.Multiplayer.LocalHuman;
            byte[] before = NativeWorldCodec.Encode(w, f.Process);
            Equal(ObjectEditResult.Applied, editor.SetView(new EditorMapView.Civilization(new(owner))));
            Equal((byte)0, w.Globals.RevealMap); Equal((sbyte)owner, w.Globals.ViewCiv);
            Equal((int)owner, w.Multiplayer.LocalHuman); Equal(CivilizationSet.Only(owner), w.Globals.HumanPlayers);
            w.Globals.RevealMap = globals.RevealMap; w.Globals.ViewCiv = globals.ViewCiv;
            w.Globals.HumanPlayers = globals.HumanPlayers; w.Multiplayer.LocalHuman = local;
            BytesEqual(before, NativeWorldCodec.Encode(w, f.Process));
        }
        foreach (bool human in new[] { false, true })
            foreach (bool all in new[] { false, true })
            {
                var f = ControlEditorFixture(); var w = f.World; var editor = new WorldControlEditor(w);
                if (!human) { w.Globals.HumanPlayers = default; w.PlayerPhaseActive = false; }
                var globals = w.Globals;
                byte[] before = NativeWorldCodec.Encode(w, f.Process);
                Equal(ObjectEditResult.Applied, editor.SetView(all ? new EditorMapView.All() : new EditorMapView.Normal()));
                Equal(all ? (byte)1 : (byte)0, w.Globals.RevealMap); Equal((sbyte)-1, w.Globals.ViewCiv);
                Equal(globals.HumanPlayers, w.Globals.HumanPlayers); Equal(7, w.Multiplayer.LocalHuman);
                Equal(!all, editor.DefaultView is EditorMapView.All);
                byte[] applied = NativeWorldCodec.Encode(w, f.Process);
                var restored = NativeWorldCodec.Decode(applied);
                BytesEqual(applied, NativeWorldCodec.Encode(restored.World, restored.Process));
                var resumed = new WorldControlEditor(restored.World);
                Equal(ObjectEditResult.Applied, resumed.SetView(new EditorMapView.Civilization(new(0))));
                Equal(ObjectEditResult.Applied, editor.SetView(new EditorMapView.Civilization(new(0))));
                BytesEqual(NativeWorldCodec.Encode(w, f.Process), NativeWorldCodec.Encode(restored.World, restored.Process));
                // Return only the declared fields to their originals for the full noninterference check.
                w.Globals.RevealMap = globals.RevealMap; w.Globals.ViewCiv = globals.ViewCiv;
                w.Globals.HumanPlayers = globals.HumanPlayers; w.Multiplayer.LocalHuman = 7;
                BytesEqual(before, NativeWorldCodec.Encode(w, f.Process));
            }
    }

    private static void ControlEditorRevealShortcut()
    {
        foreach (byte initial in new byte[] { 0, 1, 2, 255 })
        {
            var f = ControlEditorFixture(); var w = f.World; var editor = new WorldControlEditor(w);
            w.Globals.RevealMap = initial;
            byte[] before = NativeWorldCodec.Encode(w, f.Process);
            editor.ToggleReveal(); Equal(initial == 0 ? (byte)1 : (byte)0, w.Globals.RevealMap);
            w.Globals.RevealMap = initial;
            BytesEqual(before, NativeWorldCodec.Encode(w, f.Process));
        }
    }
}
