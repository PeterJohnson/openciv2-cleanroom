using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CivilizationEliminationState NativeEliminationRoundTrip(CivilizationEliminationState saved)
    {
        var bytes = NativeContactStateCodec.Encode(saved); var copy = NativeContactStateCodec.DecodeElimination(bytes);
        Equal(saved, copy); Sequence(bytes, NativeContactStateCodec.Encode(copy)); return copy;
    }
    private static WorldDestructionEditState NativeDestructionRoundTrip(WorldDestructionEditState saved)
    {
        var bytes = NativeContactStateCodec.Encode(saved); var copy = NativeContactStateCodec.DecodeDestruction(bytes);
        Equal(saved, copy); Sequence(bytes, NativeContactStateCodec.Encode(copy)); return copy;
    }
    private static WorldDestructionEditor CheckpointEditor(EliminationFixture life, IncidentFixture incidents) =>
        new(life.World, life.Data.Stacks, life.Loss, EliminationCities(life), life.Elimination, incidents.Incidents);

    // S03 §3: independent owned world/RNG restore through actual C01/U01/V01/V03 children.
    private static void DestructionCheckpointCore()
    {
        for (int kind = 0; kind < 3; ++kind)
        {
            var f = new RestartGrantFixture(); var life = new EliminationFixture(data: f.Data, random: f.Random, initialize: false) { Recreate = _ => f.Create() };
            var incidents = new IncidentFixture(f.Random, f.Data, initialize: false); var editor = CheckpointEditor(life, incidents);
            f.Data.AddUnit(0, 2, 0, new(18, 8)); f.World.Civilizations[2].UnitsActive[0] = 1;
            if (kind == 1)
            {
                f.Data.AddCity(1, 2, new(10, 8)); f.Data.AddCity(2, 2, new(14, 8)); f.Data.Unit(0).Home = new(2);
                f.World.Civilizations[2].CityCount = 2; f.World.Globals.HumanPlayers = f.World.Globals.HumanPlayers.With(2);
            }
            if (kind == 2)
            {
                f.Data.AddCity(1, 3, new(10, 8)); f.Data.Unit(0).Home = new(1); f.World.Civilizations[3].CityCount = 1;
                f.Data.AddUnit(1, 3, 9, new(20, 8)); f.World.Globals.HumanPlayers = f.World.Globals.HumanPlayers.With(3);
            }
            using var op = kind == 0 ? editor.BeginUnits(new(18, 8), "edit") : editor.BeginCivilization(new((byte)(kind == 1 ? 2 : 3)), "edit");
            using (var initial = editor.Restore(NativeDestructionRoundTrip(op.Capture()))) Equal(op.Capture(), initial.Capture());
            f.Pending(op.Resume()); var saved = NativeDestructionRoundTrip(op.Capture());
            Equal(kind == 0 ? WorldDestructionPhase.Stack : kind == 1 ? WorldDestructionPhase.Civilization : WorldDestructionPhase.City, saved.Phase);
            if (kind == 2)
            {
                // Beyond S03's captured bound; the final V01 check still sees this surviving city.
                f.Data.AddCity(2, 3, new(24, 8)); f.World.Civilizations[3].CityCount = 1;
            }
            life.Order.Clear(); var grants = RestoreGrantFixture(f.Research);
            var clone = new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false);
            var other = new IncidentFixture(clone.Random, clone.Data, initialize: false); var target = CheckpointEditor(clone, other);
            using var restored = target.Restore(saved, child =>
            { using var factory = Creation(clone.Data, child.Civilization, clone.Random, grants: grants.Grants); return factory.Restore(child); });
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending); Equal(op.Pending, restored.Resume()); EqualEliminationWorld(life, clone);
            Equal(null, op.Resume(new(0))); Equal(null, restored.Resume(new(0))); Equal(ObjectEditResult.Applied, restored.Result);
            EqualEliminationWorld(life, clone); Equal(0, clone.Restarts);
            if (kind == 2) { Equal(true, clone.World.Entities.Cities.Storage[2].Token.Occupied); Equal(true, clone.Data.Unit(1).Token.Occupied); }
            var done = NativeDestructionRoundTrip(restored.Capture()); using var terminal = target.Restore(done);
            terminal.Resume(new(1)); EqualEliminationWorld(life, clone); f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
        }
        var simple = new EliminationFixture(); var noIncident = new IncidentFixture(simple.Random, simple.Data); var empty = CheckpointEditor(simple, noIncident);
        foreach (bool civilization in new[] { false, true })
        {
            using var op = civilization ? empty.BeginCivilization(new(0), "empty") : empty.BeginUnits(new(-1, -1), "empty");
            op.Resume(); Equal(civilization ? ObjectEditResult.Unavailable : ObjectEditResult.Applied, op.Result);
            using var restored = empty.Restore(NativeDestructionRoundTrip(op.Capture())); Equal(null, restored.Resume());
        }
    }
    private static OperationContext DestructionContext(EliminationFixture life, Action effect) =>
        new(life.World, life.Data.Process, life.Random, new PresentationRandom(1, "destruction"), new(default, new(1)), default, (_, _) => effect(), () => { });
    private static void DestructionCheckpointPresentation()
    {
        foreach (var reply in new[] { new OperationInput(OperationInputKind.Choice, 1), new(OperationInputKind.Cancel), new(OperationInputKind.Timeout) })
        {
            var f = new RestartGrantFixture(); var life = new EliminationFixture(data: f.Data, random: f.Random, initialize: false) { Recreate = _ => f.Create() };
            var incidents = new IncidentFixture(f.Random, f.Data, initialize: false); var editor = CheckpointEditor(life, incidents);
            f.Data.AddUnit(0, 2, 0, new(18, 8)); f.World.Civilizations[2].UnitsActive[0] = 1;
            int effects = 0; var context = DestructionContext(life, () => ++effects);
            using var original = new WorldDestructionEditorOperation(editor.BeginUnits(new(18, 8), "prompt"), c => new((ulong)c));
            var shown = original.Resume(context, new()); Equal(CommandStatus.AwaitingInteraction, shown.Status);
            var saved = original.Capture(); saved = saved with { Edit = NativeDestructionRoundTrip(saved.Edit) }; original.Dispose();
            var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var rng = f.Random.Capture();
            WorldDestructionEditorOperation Restore(WorldDestructionEditorOperationState state, Func<int, ParticipantId>? recipient = null) =>
                WorldDestructionEditorOperation.Restore(editor, state, recipient ?? (c => new((ulong)c)), restoreCreation: child =>
                { using var factory = f.Create(); return factory.Restore(child); });
            Throws<ArgumentException>(() => Restore(saved with { Prepared = null }));
            Throws<ArgumentException>(() => Restore(saved with { Prepared = saved.Prepared! with { Choices = new([99]) } }));
            Throws<ArgumentException>(() => Restore(saved, _ => new(99)));
            using var restored = Restore(saved); Equal(saved, restored.Capture());
            Equal(shown, restored.Resume(context, new())); Equal(rng, f.Random.Capture());
            Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(1, life.Restarts);
            var done = restored.Resume(context, reply); Equal(CommandStatus.Completed, done.Status); Equal(1, effects);
            Equal(reply.Kind == OperationInputKind.Choice ? Government.Anarchy : Government.Despotism, f.World.Civilizations[1].Government);
            Equal(done, restored.Resume(context, reply)); Equal(1, effects); Equal(false, restored.CanCapture);
            Throws<InvalidOperationException>(() => restored.Capture()); f.Random.RequireChoicesConsumed();
        }
        var empty = new EliminationFixture(); var incidentsEmpty = new IncidentFixture(empty.Random, empty.Data); var editorEmpty = CheckpointEditor(empty, incidentsEmpty);
        using var initial = new WorldDestructionEditorOperation(editorEmpty.BeginUnits(new(10, 8), "cancel"), _ => new(1));
        using var cancelled = WorldDestructionEditorOperation.Restore(editorEmpty, initial.Capture(), _ => new(1));
        var image = NativeWorldCodec.Encode(empty.World, empty.Data.Process);
        Equal(CommandStatus.Cancelled, cancelled.Resume(DestructionContext(empty, () => throw new Exception("Unexpected effect")), new(OperationInputKind.Cancel)).Status);
        Sequence(image, NativeWorldCodec.Encode(empty.World, empty.Data.Process));
    }
    private static void DestructionCheckpointSearch()
    {
        var data = CreationFixture(); data.World.Globals.Turn = 20; data.World.Globals.CivsAlive = CivilizationSet.Only(1).With(2).With(3);
        data.Process.Rules.Leaders[2].Color = 2; data.World.Map.TileAt(new(10, 8)).Terrain = Terrain.Ocean;
        data.AddUnit(0, 2, 0, new(18, 8)); data.World.Civilizations[2].UnitsActive[0] = 1;
        var choices = CreationAttitudes(); CreationChoice(choices, "gender", 3, 1); CreationSiteChoices(choices, 2);
        choices[^2] = Choice.Create(new("F05.start-site.x", "create/site", 1), new SamplingLaw.PrimaryModulo(40), ChoiceCode.Primary(12));
        var random = CreationRandom(choices); var life = new EliminationFixture(data: data, random: random, initialize: false);
        var hints = new StartingPositions(); for (int i = 0; i < 21; ++i) hints.Positions[i] = new(i - 100, i + 100);
        life.Recreate = c => Creation(data, c, random, hints); var incidents = new IncidentFixture(random, data, initialize: false);
        using var op = new WorldDestructionEditorOperation(CheckpointEditor(life, incidents).BeginUnits(new(18, 8), "search", 1), c => new((ulong)c));
        int effects = 0; var context = DestructionContext(life, () => ++effects);
        var slice = op.Resume(context, new()); Equal(CommandStatus.Pending, slice.Status); Equal(true, slice.ReadyToContinue);
        var saved = op.Capture() with { Edit = NativeDestructionRoundTrip(op.Capture().Edit) }; Equal(null, saved.Prepared);
        var clone = CloneElimination(life); var other = new IncidentFixture(clone.Random, clone.Data, initialize: false); int copiedEffects = 0;
        using var restored = WorldDestructionEditorOperation.Restore(CheckpointEditor(clone, other), saved, c => new((ulong)c), restoreCreation: child =>
        { Equal(hints, child.Hints); using var factory = Creation(clone.Data, child.Civilization, clone.Random); return factory.Restore(child); });
        life.Order.Clear(); Equal(CommandStatus.Completed, op.Resume(context, new()).Status);
        Equal(CommandStatus.Completed, restored.Resume(DestructionContext(clone, () => ++copiedEffects), new()).Status);
        EqualEliminationWorld(life, clone); Equal(1, effects); Equal(1, copiedEffects); Equal(0, clone.Restarts);
        // The deleted slot was reused by recreation; the retained stack successor leaves the new unit alive.
        Equal(true, clone.Data.Unit(0).Token.Occupied); Equal(new MapPoint(12, 8), clone.Data.Unit(0).Position);
        random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
    }
    private static void NativeLifecycleCodecEnvelope()
    {
        var saved = new CivilizationEliminationState(64, new([new EliminationCheckFrame(0, -1, "")]), null, new([]));
        var expected = new ByteWriter(); expected.Append("OC2CON01"u8); expected.U8(4); expected.U8(1); expected.I32(64);
        expected.I32(1); expected.U8(1); expected.U8(1); expected.I32(0); expected.I32(-1); expected.I32(0);
        expected.I32(0); expected.I32(-1); expected.U8(0); expected.U8(0); expected.U8(0); expected.I32(0);
        Sequence(ContactEnvelope(expected.ToArray()), NativeContactStateCodec.Encode(saved)); NativeEliminationRoundTrip(saved);
        var edit = new WorldDestructionEditState(null, new(-1, -1), "x", 64);
        expected = new(); expected.Append("OC2CON01"u8); expected.U8(5); expected.U8(1); expected.U8(0);
        expected.I32(-1); expected.I32(-1); expected.I32(1); expected.U16('x'); expected.I32(64); expected.I32(0); expected.I32(-1);
        expected.U8(0); expected.U8(0); expected.I32(0);
        Sequence(ContactEnvelope(expected.ToArray()), NativeContactStateCodec.Encode(edit)); NativeDestructionRoundTrip(edit);
        NativeDestructionRoundTrip(edit with { Call = "世界\0\ud800" });
        Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeDestruction(NativeContactStateCodec.Encode(saved)));
        Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeContact(NativeContactStateCodec.Encode(saved)));
        Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeElimination(NativeContactStateCodec.Encode(edit)));
    }
    private static void DestructionCheckpointContactAndIncident()
    {
        var life = new EliminationFixture(); var w = life.World;
        life.Data.AddUnit(0, 1, 0, new(10, 8)); w.Civilizations[1].UnitsActive[0] = 1;
        life.Data.AddUnit(1, 2, 4, new(12, 8)); life.Data.Unit(1).Flags.SpyMission = true; life.Data.Unit(1).Counter = 1;
        DiplomaticRelations.Set(w, 2, 1, new() { Peace = true });
        var incidents = new IncidentFixture(life.Random, life.Data, initialize: false); var editor = CheckpointEditor(life, incidents);
        int effects = 0; var context = DestructionContext(life, () => ++effects);
        using var op = new WorldDestructionEditorOperation(editor.BeginUnits(new(10, 8), "incident"), c => new((ulong)c));
        var shown = op.Resume(context, new()); Equal(CommandStatus.AwaitingInteraction, shown.Status);
        var saved = op.Capture() with { Edit = NativeDestructionRoundTrip(op.Capture().Edit) }; op.Dispose();
        using var restored = WorldDestructionEditorOperation.Restore(editor, saved, c => new((ulong)c));
        Equal(shown, restored.Resume(context, new())); Equal(CommandStatus.Completed, restored.Resume(context, new(OperationInputKind.Choice, 1)).Status);
        Equal(true, w.Civilizations[2].Treaties[1].War); Equal(1, effects); Equal(0, life.Restarts); life.Random.RequireChoicesConsumed();

        foreach (bool intelligence in new[] { false, true })
        {
            var f = new PlacementContactFixture(); var parent = f.Contact.F.T.T.Damage.Lifecycle; parent.Recreate = _ => f.Create();
            var childIncidents = f.Contact.F.T.T.Damage.Incidents.Incidents;
            var contactEditor = new WorldDestructionEditor(f.World, f.Data.Stacks, parent.Loss, EliminationCities(parent), parent.Elimination, childIncidents);
            int reports = 0, completed = 0; var view = DestructionContext(parent, () => ++completed);
            InteractionSpec Report(EmissaryIntelligence request)
            { ++reports; return new("Retained report", new((ulong)request.Observer), null, new([0])); }
            using var original = new WorldDestructionEditorOperation(contactEditor.BeginCivilization(new(2), "contact"), c => new((ulong)c), Report);
            var prompt = original.Resume(view, new()); Equal(CommandStatus.AwaitingInteraction, prompt.Status);
            if (intelligence)
            {
                // Visit intelligence from the retained emissary reception, before accepting the audience.
                prompt = original.Resume(view, new(OperationInputKind.Choice, 2)); Equal(1, reports); Equal("Retained report", prompt.Interaction!.Prompt);
            }
            var held = original.Capture() with { Edit = NativeDestructionRoundTrip(original.Capture().Edit) }; original.Dispose();
            using var resumed = WorldDestructionEditorOperation.Restore(contactEditor, held, c => new((ulong)c), Report, child =>
            { using var factory = f.Create(); return factory.Restore(child); });
            Equal(prompt, resumed.Resume(view, new())); Equal(intelligence ? 1 : 0, reports); Equal(1, parent.Restarts);
            if (!intelligence)
            { Equal(CommandStatus.Completed, resumed.Resume(view, new(OperationInputKind.Choice, 1)).Status); Equal(1, completed); }
            f.Consumed();
        }
    }
    private static void NativeLifecycleCodecRejection()
    {
        var saved = new CivilizationEliminationState(64, new([new EliminationCheckFrame(0, -1, "")]), null, new([]));
        var bytes = NativeContactStateCodec.Encode(saved); var body = bytes[..^32];
        for (int i = 0; i < bytes.Length; ++i)
        { var altered = (byte[])bytes.Clone(); altered[i] ^= 1; Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeElimination(altered)); }
        for (int length = 0; length < body.Length; ++length)
            Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeElimination(ContactEnvelope(body[..length])));
        foreach (int offset in new[] { 8, 9, 14, 18, 19, 20, 28, 32, 40, 41, 42, 43 })
        { var altered = (byte[])body.Clone(); altered[offset] = 255; Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeElimination(ContactEnvelope(altered))); }
        var zeroBudget = (byte[])body.Clone(); Array.Clear(zeroBudget, 10, 4);
        Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeElimination(ContactEnvelope(zeroBudget)));
        var wrongCursor = (byte[])body.Clone(); wrongCursor[36] = 0;
        Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeElimination(ContactEnvelope(wrongCursor)));
        Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeElimination(ContactEnvelope([.. body, 0])));
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(saved with { Frames = new(Enumerable.Repeat(saved.Frames[0], NativeContactStateCodec.MaximumListItems + 1)) }));
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(new WorldDestructionEditState(null, default, new('x', NativeContactStateCodec.MaximumTextUnits + 1), 64)));
        var loss = new UnitLossState(UnitLossKind.Stack, 0, false);
        for (int i = 0; i < NativeContactStateCodec.MaximumDepth; ++i) loss = new(UnitLossKind.Destroy, 0, true, UnitLossPhase.DestroyCargo, Child: loss);
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(saved with { Frames = new([new EliminationLossFrame("deep", loss)]) }));
        var edit = new WorldDestructionEditState(new(2), default, "bad", 64, WorldDestructionPhase.City, 0, saved);
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(edit));
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(saved with { PresentationFailures = new([null!]) }));
    }
}
