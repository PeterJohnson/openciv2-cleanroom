using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class TechnologyEditorEffects : ITechnologyEditorEffects
    {
        public List<(int Civilization, bool Granted)> Notices { get; } = [];
        public int Refreshes;
        public bool Fail;
        public void AllKnowledge(int civilization, bool granted)
        { Notices.Add((civilization, granted)); if (Fail) { throw new IOException("notice failed"); } }
        public void RefreshCities() { ++Refreshes; if (Fail) { throw new IOException("refresh failed"); } }
    }
    private static void CompleteTechnologyEdit(TechnologyEditor.Operation operation)
    {
        for (int i = 0; i < 200 && operation.Result is null; ++i)
        { operation.Resume(operation.Pending is null ? null : 0); }
        Equal(ObjectEditResult.Applied, operation.Result);
    }

    // S03 §3: the editor offers enabled identities even without their prerequisites.
    private static void TechnologyEditorOptions()
    {
        var f = new GrantFixture(); var effects = new TechnologyEditorEffects();
        var editor = new TechnologyEditor(f.World, f.Data.Process.Rules, f.Grants, effects);
        for (int a = 0; a < 100; ++a)
        { f.Rules.Advances[a] = f.Rules.Advances[a] with { Enabled = a is 4 or 5 or 89 or 99 }; }
        f.Rules.Advances[5] = f.Rules.Advances[5] with { Prerequisites = new([AdvanceReference.None, AdvanceReference.None]) };
        f.World.Civilizations[1].Advances = default(AdvanceSet).With(4).With(89);
        var world = NativeWorldRecordCodec.Encode(f.World); var random = f.Random.Capture();
        var options = editor.Options(new(1));
        Sequence(new[] { 4, 5, 89, 99 }, options.Select(o => o.Advance));
        Equal(true, options[0].Known); Equal(false, options[0].MissingPrerequisites);
        Equal(false, options[1].Known); Equal(false, options[1].MissingPrerequisites);
        Equal(false, options[2].Known); Equal(true, options[2].MissingPrerequisites);
        Equal(true, options[3].MissingPrerequisites);
        foreach (byte invalid in new byte[] { 0, 2, 8, 255 })
        { Equal(0, editor.Options(new(invalid)).Count); Equal(null, editor.Begin(new(invalid), 5, false, "invalid")); }
        foreach (int invalid in new[] { -1, 6, 100, int.MaxValue })
        { Equal(null, editor.Begin(new(1), invalid, false, "invalid")); Equal(null, editor.Begin(new(1), invalid, true, "invalid")); }
        BytesEqual(world, NativeWorldRecordCodec.Encode(f.World)); Equal(random, f.Random.Capture());
        using var pending = editor.Begin(new(1), 5, false, "edit")!;
        f.Rules.Advances[5] = f.Rules.Advances[5] with { Enabled = false };
        Equal(null, pending.Resume()); Equal(ObjectEditResult.InvalidChoice, pending.Result);
        Equal(0, effects.Refreshes); Equal(true, pending.CanCapture);
        using var dead = editor.Begin(new(1), 4, false, "dead")!;
        f.World.Globals.CivsAlive = default;
        Equal(null, dead.Resume()); Equal(ObjectEditResult.Unavailable, dead.Result);
    }

    private static void TechnologyEditorSingle()
    {
        var f = new GrantFixture(); var w = f.World; var effects = new TechnologyEditorEffects();
        var editor = new TechnologyEditor(w, f.Data.Process.Rules, f.Grants, effects);
        int advance = AdvanceIds.Gunpowder;
        f.Rules.Advances[advance] = f.Rules.Advances[advance] with { Enabled = true };
        f.Data.AddCity(0, 1, new(10, 10)); w.Civilizations[1].CityCount = 1;
        w.Entities.Cities.Storage[0].Improvements = default(ImprovementSet).With(BuildingIds.Barracks);
        w.Civilizations[1].Researching = (short)advance; w.Civilizations[1].NumAdvances = 200;
        w.Civilizations[1].Advances = default(AdvanceSet).With(63).With(89); w.Civilizations[1].FutureTechs = 3;
        using (var grant = editor.Begin(new(1), advance, false, "edit")!) { CompleteTechnologyEdit(grant); }
        Equal(false, w.Entities.Cities.Storage[0].Improvements.Contains(BuildingIds.Barracks));
        Equal(30, w.Civilizations[1].Gold); Equal(1, f.Sales.Count);
        Equal((byte)2, w.Civilizations[1].NumAdvances); Equal((byte)3, w.Civilizations[1].FutureTechs);
        Equal((short)-1, w.Civilizations[1].Researching); Equal((byte)0, w.Civilizations[1].AdvanceSource[advance]);
        Equal(0, f.Prompts.Count); Equal(0, effects.Notices.Count); Equal(1, effects.Refreshes);
        w.Globals.AdvanceKnownBy[advance] = w.Globals.AdvanceKnownBy[advance].With(3);
        w.Civilizations[1].Researching = (short)advance; w.Civilizations[1].AdvanceSource[advance] = 7;
        byte history = w.Globals.FirstDiscoverer[advance]; int oldEffects = f.Order.Count;
        using (var remove = editor.Begin(new(1), advance, false, "remove")!) { CompleteTechnologyEdit(remove); }
        Equal(false, w.Civilizations[1].Advances.Contains(advance)); Equal(CivilizationSet.Only(3), w.Globals.AdvanceKnownBy[advance]);
        Equal((byte)1, w.Civilizations[1].NumAdvances); Equal((short)advance, w.Civilizations[1].Researching);
        Equal((byte)7, w.Civilizations[1].AdvanceSource[advance]); Equal(history, w.Globals.FirstDiscoverer[advance]);
        Equal(30, w.Civilizations[1].Gold); Equal(oldEffects, f.Order.Count); Equal(2, effects.Refreshes);
        f.Rules.Advances[89] = f.Rules.Advances[89] with { Enabled = true };
        using (var future = editor.Begin(new(1), 89, false, "future")!) { CompleteTechnologyEdit(future); }
        Equal((byte)4, w.Civilizations[1].FutureTechs); Equal((byte)1, w.Civilizations[1].NumAdvances);
        Equal(true, w.Civilizations[1].Advances.Contains(89)); // Existing raw bit is not a known future technology.
    }

    private static void TechnologyEditorAll()
    {
        foreach (short turn in new short[] { 0, 10 })
        {
            var f = new GrantFixture(); var w = f.World; w.Globals.Turn = turn;
            var effects = new TechnologyEditorEffects(); var editor = new TechnologyEditor(w, f.Data.Process.Rules, f.Grants, effects);
            w.Civilizations[1].NumAdvances = 250; w.Civilizations[1].Advances = default(AdvanceSet).With(5);
            w.Civilizations[1].Researching = 73;
            using var all = editor.Begin(new(1), 53, true, "all")!;
            for (int next = 0; next < 100; ++next)
            {
                Equal(null, all.Resume());
                Equal(next == 99 ? ObjectEditResult.Applied : null, all.Result);
                var saved = all.Capture(); Equal(next + 1, saved.NextAdvance); Equal(null, saved.Grant);
            }
            Equal((byte)(turn == 0 ? 250 : 94), w.Civilizations[1].NumAdvances); // No final recount on give-all.
            Equal((byte)1, w.Civilizations[1].FutureTechs); Equal((short)-1, w.Civilizations[1].Researching);
            Equal(true, w.Civilizations[1].Advances.Contains(99)); Equal(false, w.Civilizations[1].Advances.Contains(89));
            Equal(99, Enumerable.Range(0, 100).Count(w.Civilizations[1].Advances.Contains));
            Sequence(new[] { (1, true) }, effects.Notices); Equal(1, effects.Refreshes);
            w.Civilizations[1].Researching = 5; w.Civilizations[1].ResearchProgress = 123;
            var history = Enumerable.Range(0, 100).Select(a => w.Globals.FirstDiscoverer[a]).ToArray();
            for (int a = 0; a < 100; ++a) { w.Globals.AdvanceKnownBy[a] = w.Globals.AdvanceKnownBy[a].With(3).With(1); }
            int oldEffects = f.Order.Count;
            using var remove = editor.Begin(new(1), 53, true, "remove-all")!; CompleteTechnologyEdit(remove);
            Equal(default(AdvanceSet), w.Civilizations[1].Advances); Equal((byte)0, w.Civilizations[1].FutureTechs); Equal((byte)1, w.Civilizations[1].NumAdvances);
            Equal((short)5, w.Civilizations[1].Researching); Equal((short)123, w.Civilizations[1].ResearchProgress);
            for (int a = 0; a < 100; ++a) { Equal(CivilizationSet.Only(3), w.Globals.AdvanceKnownBy[a]); Equal(history[a], w.Globals.FirstDiscoverer[a]); }
            Equal(oldEffects, f.Order.Count); Sequence(new[] { (1, true), (1, false) }, effects.Notices); Equal(2, effects.Refreshes);
            var terminal = remove.Capture(); using var completed = editor.Restore(terminal);
            Equal(null, completed.Resume()); Equal(2, effects.Refreshes); Equal(terminal, completed.Capture());
        }
    }

    private static void TechnologyEditorCheckpoints()
    {
        foreach (int boundary in new[] { 1, 54, 90 })
        {
            var f = new RetainedGrantFixture(); var firstEffects = new TechnologyEditorEffects();
            var editor = new TechnologyEditor(f.World, f.G.Data.Process.Rules, f.Grants, firstEffects);
            using var original = editor.Begin(new(1), 53, true, "all")!;
            for (int i = 0; i < boundary; ++i) { Equal(null, original.Resume()); }
            var saved = original.Capture(); var g = RestoreGrantFixture(f); var nextEffects = new TechnologyEditorEffects();
            var restoredEditor = new TechnologyEditor(g.World, g.G.Data.Process.Rules, g.Grants, nextEffects);
            using var restored = restoredEditor.Restore(saved);
            Equal(saved, restored.Capture()); EqualGrantWorld(f, g); Equal(0, nextEffects.Refreshes);
            CompleteTechnologyEdit(original); CompleteTechnologyEdit(restored); EqualGrantWorld(f, g);
            Equal(original.Capture(), restored.Capture()); Sequence(firstEffects.Notices, nextEffects.Notices);
        }
        // A Great Library recipient can suspend the editor's source-zero grant at a real government choice.
        var library = new RetainedGrantFixture(); var w = library.World;
        library.G.Rules.Advances[AdvanceIds.Monarchy] = library.G.Rules.Advances[AdvanceIds.Monarchy] with { Enabled = true };
        library.G.Data.AddCity(0, 1, new(10, 8)); w.Civilizations[1].CityCount = 1;
        w.Globals.WonderCity[WonderIds.GreatLibrary] = 0;
        w.Civilizations[3].Advances = w.Civilizations[3].Advances.With(AdvanceIds.Monarchy);
        w.Globals.AdvanceKnownBy[AdvanceIds.Monarchy] = CivilizationSet.Only(3);
        var effects = new TechnologyEditorEffects(); var owner = new TechnologyEditor(w, library.G.Data.Process.Rules, library.Grants, effects);
        using var active = owner.Begin(new(2), AdvanceIds.Monarchy, false, "library")!;
        var question = active.Resume(); Equal(true, question is ResearchGrantDecision.Government);
        var checkpoint = active.Capture(); Equal(ResearchGrantPhase.Library, checkpoint.Grant!.Phase);
        Equal(question, active.Resume()); Equal(checkpoint, active.Capture()); Equal(0, effects.Refreshes);
        var copy = RestoreGrantFixture(library); var copyEffects = new TechnologyEditorEffects();
        var copyOwner = new TechnologyEditor(copy.World, copy.G.Data.Process.Rules, copy.Grants, copyEffects);
        using var resumed = copyOwner.Restore(checkpoint);
        Equal(question, resumed.Pending); Equal(question, resumed.Resume()); EqualGrantWorld(library, copy);
        CompleteTechnologyEdit(active); CompleteTechnologyEdit(resumed); EqualGrantWorld(library, copy);
        Equal((byte)1, copy.World.Civilizations[2].NumAdvances); Equal(1, effects.Refreshes); Equal(1, copyEffects.Refreshes);
        foreach (var invalid in new[] { checkpoint with { All = true }, checkpoint with { NextAdvance = 99 }, checkpoint with { Result = ObjectEditResult.Applied },
            checkpoint with { Grant = checkpoint.Grant with { Source = 1 } }, checkpoint with { Grant = checkpoint.Grant with { Call = "other" } } })
        { Throws<ArgumentException>(() => copyOwner.Restore(invalid)); }
    }

    private static void TechnologyEditorFailures()
    {
        var f = new GrantFixture(); var effects = new TechnologyEditorEffects { Fail = true };
        var editor = new TechnologyEditor(f.World, f.Data.Process.Rules, f.Grants, effects);
        f.World.Civilizations[1].FutureTechs = 1;
        using var operation = editor.Begin(new(1), 53, true, "remove")!; CompleteTechnologyEdit(operation);
        Equal(2, operation.PresentationFailures.Count); Equal((byte)0, f.World.Civilizations[1].FutureTechs);
        var saved = operation.Capture(); using var restored = editor.Restore(saved);
        Equal(saved, restored.Capture()); Equal(null, restored.Resume()); Equal(1, effects.Notices.Count); Equal(1, effects.Refreshes);
        operation.Dispose(); Equal(false, operation.CanCapture); Throws<ObjectDisposedException>(() => operation.Resume());
        Throws<InvalidOperationException>(() => operation.Capture());
        var failed = new GrantFixture(); int advance = AdvanceIds.Gunpowder;
        failed.Rules.Advances[advance] = failed.Rules.Advances[advance] with { Enabled = true };
        failed.Data.AddCity(0, 1, new(10, 10)); failed.World.Civilizations[1].CityCount = 1;
        failed.World.Entities.Cities.Storage[0].Improvements = default(ImprovementSet).With(BuildingIds.Barracks);
        failed.OnSale = _ => throw new IOException("sale presentation failed");
        var failedEditor = new TechnologyEditor(failed.World, failed.Data.Process.Rules, failed.Grants, new TechnologyEditorEffects());
        using var faulted = failedEditor.Begin(new(1), advance, false, "failure")!;
        Throws<IOException>(() => faulted.Resume()); Equal(false, faulted.CanCapture); Equal(null, faulted.Result);
        Equal(true, failed.World.Civilizations[1].Advances.Contains(advance));
        Equal(false, failed.World.Entities.Cities.Storage[0].Improvements.Contains(BuildingIds.Barracks));
        Equal(0, failed.World.Civilizations[1].Gold);
        Throws<InvalidOperationException>(() => faulted.Resume()); Throws<InvalidOperationException>(() => faulted.Capture());
    }

    private static void TechnologyEditorSession()
    {
        using var runtime = new SessionRuntime(new(), new(723));
        var f = new RetainedGrantFixture(data: new(runtime.Process, runtime.World));
        var w = f.World;
        f.G.Rules.Advances[AdvanceIds.Monarchy] = f.G.Rules.Advances[AdvanceIds.Monarchy] with { Enabled = true };
        f.G.Data.AddCity(0, 1, new(10, 8)); w.Civilizations[1].CityCount = 1;
        w.Globals.WonderCity[WonderIds.GreatLibrary] = 0;
        w.Civilizations[3].Advances = w.Civilizations[3].Advances.With(AdvanceIds.Monarchy);
        w.Globals.AdvanceKnownBy[AdvanceIds.Monarchy] = CivilizationSet.Only(3);
        var effects = new TechnologyEditorEffects(); var editor = new TechnologyEditor(w, f.G.Data.Process.Rules, f.Grants, effects);
        ParticipantId ownerSeat = default, actorSeat = default;
        runtime.RegisterCommand(new(new(1, "test.technology-editor", "Authored editor adapter test", AccessClass.Player, new([]), new([new("edited", ValueKind.Boolean)])), (_, _, _) => new(),
            _ => new TechnologyEditorOperation(editor.Begin(new(2), AdvanceIds.Monarchy, false, "edit")!,
                c => c == 1 ? ownerSeat : actorSeat, _ => throw new InvalidOperationException("No intelligence in this test"))));
        runtime.BeginClientSession(new()); var actor = SessionClient(runtime, 2); var owner = SessionClient(runtime, 1);
        actorSeat = actor.Identity.Participant; ownerSeat = owner.Identity.Participant;
        var id = actor.Submit(new("test.technology-editor", new([]))).Correlation.Command; runtime.AdvanceOne();
        var prompt = RequiredInteraction(owner, id); Equal(null, RequiredResult(actor, id).Interaction);
        Equal(false, actor.Reply(prompt, 0).Accepted); Equal(true, owner.Reply(prompt, 0).Accepted);
        for (int i = 0; i < 20 && !RequiredResult(actor, id).Status.Terminal(); ++i) { runtime.AdvanceOne(); }
        Equal(CommandStatus.Completed, RequiredResult(actor, id).Status);
        Equal(new CommandValue.Boolean(true), RequiredResult(actor, id).Result.Single().Value); Equal(1, effects.Refreshes);
        var bulk = new GrantFixture(); var bulkEffects = new TechnologyEditorEffects();
        var bulkEditor = new TechnologyEditor(bulk.World, bulk.Data.Process.Rules, bulk.Grants, bulkEffects);
        var context = new OperationContext(bulk.World, bulk.Data.Process, bulk.Random, new PresentationRandom(1, "editor"),
            new(default, new(1)), default, (_, _) => { }, () => { });
        using var operation = new TechnologyEditorOperation(bulkEditor.Begin(new(1), 53, true, "bulk")!, c => new((ulong)c),
            _ => throw new InvalidOperationException("No intelligence in this test"));
        for (int i = 0; i < 99; ++i)
        { var step = operation.Resume(context, new()); Equal(CommandStatus.Pending, step.Status); Equal(true, step.ReadyToContinue); }
        var complete = operation.Resume(context, new()); Equal(CommandStatus.Completed, complete.Status);
        Equal(complete, operation.Resume(context, new())); Equal(1, bulkEffects.Refreshes);
    }
}
