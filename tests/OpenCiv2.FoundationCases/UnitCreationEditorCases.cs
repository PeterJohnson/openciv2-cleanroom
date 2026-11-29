using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Session;
namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static UnitCreationEditor BasicUnitEditor(RevelationFixture f) => new(f.World, f.Rules, new(f.World, f.Process, f.Stacks, f));
    private static UnitCreationEditor ContactUnitEditor(ContactFixture f) => new(f.World, f.Data.Rules, RetainedCreation(f));
    private static EditorUnitCreation EditorCreation(int owner = 1, int type = 0, bool veteran = true) => new(new((byte)owner), type, new(20, 12), veteran, true, true);
    // S03 §4's own filter, not C06 production eligibility or S02 placement admission.
    private static void UnitEditorChoices()
    {
        var f = new RevelationFixture(); var editor = BasicUnitEditor(f);
        f.World.Globals.CivsAlive = CivilizationSet.Only(2).With(5);
        Sequence(new byte[] { 0, 2, 5 }, editor.Owners().Select(c => c.Value));
        for (int i = 0; i < RuleLimits.UnitTypes; ++i)
            f.Rules.Units[i] = f.Rules.Units[0] with { Prerequisite = AdvanceReference.None, ObsoleteBy = AdvanceReference.Never };
        f.Rules.Units[0] = f.Rules.Units[0] with { Prerequisite = (AdvanceReference)10 };
        f.Rules.Units[1] = f.Rules.Units[1] with { ObsoleteBy = (AdvanceReference)11 };
        f.Rules.Units[2] = f.Rules.Units[2] with { Prerequisite = AdvanceReference.Never };
        f.World.Civilizations[1].Advances = f.World.Civilizations[1].Advances.With(11);
        byte[] before = NativeWorldCodec.Encode(f.World, f.Process);
        Sequence(Enumerable.Range(3, RuleLimits.UnitTypes - 3), editor.Options(new(1)).Select(t => t.Type));
        Equal(true, editor.Options(new(1), showObsolete: true).Any(t => t.Type == 1));
        Equal(false, editor.Options(new(1), showObsolete: true).Any(t => t.Type == 0));
        Equal(true, editor.Options(new(1), ignorePrerequisites: true).Any(t => t.Type == 0));
        Equal(true, editor.Options(new(1), ignorePrerequisites: true).Any(t => t.Type == 2));
        Equal(false, editor.Options(new(1), ignorePrerequisites: true).Any(t => t.Type == 1));
        Equal(62, editor.Options(new(1), true, true).Count); Equal(0, editor.Options(new(255), true, true).Count);
        BytesEqual(before, NativeWorldCodec.Encode(f.World, f.Process));
        using var stale = editor.Begin(new(new(1), 3, new(20, 12), false), "stale-choice");
        f.Rules.Units[3] = f.Rules.Units[3] with { Prerequisite = AdvanceReference.Never };
        stale.Resume(); Equal(ObjectEditResult.InvalidChoice, stale.Result); Equal(null, stale.Created);
        Equal(0, f.World.Entities.Units.End);
        foreach (var invalid in new[] { EditorCreation(type: -1), EditorCreation(type: 62), EditorCreation(owner: 255) })
        {
            using var op = editor.Begin(invalid, "invalid"); op.Resume(); Equal(ObjectEditResult.InvalidChoice, op.Result);
            using var restored = editor.Restore(op.Capture()); Equal(op.Capture(), restored.Capture());
        }
    }
    private static void UnitEditorPlacement()
    {
        foreach (int variant in Enumerable.Range(0, 7))
        {
            var f = new RevelationFixture(); var editor = BasicUnitEditor(f); var input = EditorCreation();
            f.World.Globals.CivsAlive = default; // A retained owner is not re-filtered by the owner-picker list.
            if (variant == 0) f.World.Map.TileAt(input.Position).Terrain = Terrain.Ocean;
            if (variant == 1) input = input with { Type = 1 }; // Sea unit on land.
            if (variant == 2) f.AddUnit(0, 2, 0, input.Position);
            if (variant == 3) f.AddCity(0, 2, input.Position);
            if (variant == 4) { f.AddCity(0, 1, new(18, 12)); }
            if (variant == 5) input = input with { Owner = new(0) };
            if (variant == 6) input = input with { Position = new(-1, -1) };
            f.OnReveal = slot => Equal(false, f.Unit(slot).Flags.Veteran);
            using var op = editor.Begin(input, "placement"); op.Resume(); Equal(ObjectEditResult.Applied, op.Result);
            var created = op.Created!.Value; ref var unit = ref f.World.Entities.Units.At(created.Slot);
            Equal(input.Position, unit.Position); Equal(input.Owner, unit.Owner); Equal(input.Type, (int)unit.Type.Value);
            Equal(true, unit.Flags.Veteran); Equal(variant == 4 ? new CitySlot(0) : (CitySlot?)null, unit.Home);
            uint token = f.Process.Tokens.NextUnit; Equal(null, op.Resume()); Equal(token, f.Process.Tokens.NextUnit);
            using var done = editor.Restore(op.Capture()); Equal(null, done.Resume()); Equal(op.Capture(), done.Capture());
        }
    }
    private static void UnitEditorFailures()
    {
        var f = new RevelationFixture(); var editor = BasicUnitEditor(f);
        f.World.Civilizations[1].MilitaryCount = 1949;
        using (var full = editor.Begin(EditorCreation(), "capacity"))
        { full.Resume(); Equal(ObjectEditResult.Applied, full.Result); Equal(null, full.Created); editor.Restore(full.Capture()).Dispose(); }
        Equal(UnitCreationNotice.TooManyUnits, f.Notices.Single()); Equal((uint)1, f.Process.Tokens.NextUnit);
        f = new(); editor = BasicUnitEditor(f); f.OnReveal = _ => throw new InvalidOperationException("revelation failed");
        using (var failed = editor.Begin(EditorCreation(), "failure"))
        {
            Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture);
            Throws<InvalidOperationException>(() => failed.Resume()); Throws<InvalidOperationException>(() => failed.Capture());
            Equal(1, f.World.UnitTotals[1]); Equal(false, f.Unit(0).Flags.Veteran);
        }
        var contact = CreationContact(); var retained = ContactUnitEditor(contact);
        using var changed = retained.Begin(EditorCreation(type: 10), "changed"); changed.Resume();
        var target = changed.Created!.Value;
        // A changed token at a retained decision must never receive the old operation's Veteran write.
        contact.Data.Unit(target.Slot.Value).Token = new(target.Token.Value + 1000);
        changed.Resume(new(1)); Equal(ObjectEditResult.StaleTarget, changed.Result);
        Equal(false, contact.Data.Unit(target.Slot.Value).Flags.Veteran);
        using var done = retained.Restore(changed.Capture()); Equal(changed.Capture(), done.Capture());
        contact.F.T.T.Random.RequireChoicesConsumed();
    }
    private static void UnitEditorCheckpoint()
    {
        foreach (bool failClose in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = CreationContact(); var editor = ContactUnitEditor(f); var op = editor.Begin(EditorCreation(type: 10), "checkpoint");
                if (restore) { var initial = op.Capture(); op.Dispose(); op = editor.Restore(initial); }
                Equal(true, op.Resume() is not null); var target = op.Created!.Value;
                Equal(false, f.Data.Unit(target.Slot.Value).Flags.Veteran); uint next = f.Data.Process.Tokens.NextUnit;
                f.F.C.FailClose = failClose;
                if (restore)
                {
                    var saved = op.Capture(); saved = saved with { Creation = NativeCreationRoundTrip(saved.Creation!) }; op.Dispose();
                    byte[] before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.F.T.T.Random.Capture();
                    op = editor.Restore(saved); Equal(saved, op.Capture()); Equal(op.Pending, op.Resume());
                    BytesEqual(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.F.T.T.Random.Capture());
                }
                using (op)
                {
                    op.Resume(new(1)); Equal(ObjectEditResult.Applied, op.Result); Equal(next, f.Data.Process.Tokens.NextUnit);
                    Equal(true, f.Data.Unit(target.Slot.Value).Flags.Veteran); Equal(failClose ? 1 : 0, op.PresentationFailures.Count);
                }
                byte[] final = NativeWorldCodec.Encode(f.World, f.Data.Process); if (expected is null) expected = final; else BytesEqual(expected, final);
                Equal(1, f.F.C.Closed); f.F.T.T.Random.RequireChoicesConsumed();
            }
        }
        var fixture = CreationContact(); var service = ContactUnitEditor(fixture); using var pending = service.Begin(EditorCreation(type: 10), "invalid"); pending.Resume();
        var snapshot = pending.Capture();
        foreach (var invalid in new[] { snapshot with { Phase = UnitCreationEditPhase.Complete }, snapshot with { Creation = null },
            snapshot with { Result = ObjectEditResult.Applied }, snapshot with { Edit = snapshot.Edit with { Type = 11 } },
            snapshot with { Call = "different" }, snapshot with { Creation = snapshot.Creation! with { Position = new(0, 0) } } })
            Throws<ArgumentException>(() => service.Restore(invalid));
    }
    private static void UnitEditorInteraction()
    {
        foreach (bool failClose in new[] { false, true })
            foreach (var input in new[] { new OperationInput(OperationInputKind.Choice, 1), new(OperationInputKind.Cancel), new(OperationInputKind.Timeout) })
            {
                var f = CreationContact(); var editor = ContactUnitEditor(f); int effects = 0; f.F.C.FailClose = failClose;
                var context = new OperationContext(f.World, f.Data.Process, f.F.T.T.Random, new PresentationRandom(1, "editor"),
                    new(default, new(2)), default, (_, _) => ++effects, () => { });
                var op = new UnitCreationEditorOperation(editor.Begin(EditorCreation(type: 10), "interaction"), c => new((ulong)c), _ => throw new InvalidOperationException());
                var initial = op.Capture(); UnitCreationEditorOperation.ValidateState(initial);
                Equal(CommandStatus.AwaitingInteraction, op.Resume(context, new()).Status);
                var saved = op.Capture(); Equal(new ParticipantId(1), saved.Prepared!.Recipient);
                var created = saved.Edit.Creation!.Created!.Value; Equal(false, f.Data.Unit(created.Slot.Value).Flags.Veteran);
                op.Dispose();
                Throws<ArgumentException>(() => UnitCreationEditorOperation.Restore(editor, saved, _ => new(99), _ => throw new InvalidOperationException()));
                Throws<ArgumentException>(() => UnitCreationEditorOperation.ValidateState(saved with { Prepared = saved.Prepared with { Choices = new([99]) } }));
                using var resumed = UnitCreationEditorOperation.Restore(editor, saved, c => new((ulong)c), _ => throw new InvalidOperationException());
                Equal(saved.Prepared, resumed.Resume(context, new()).Interaction);
                var result = resumed.Resume(context, input); Equal(failClose ? CommandStatus.Failed : CommandStatus.Completed, result.Status);
                Equal(failClose ? "unit_editor_presentation_failed" : "", result.Code);
                Equal(new CommandValue.Boolean(true), result.Result!.Single(v => v.Name == "created").Value);
                Equal(true, f.Data.Unit(created.Slot.Value).Flags.Veteran); Equal(1, effects);
                Equal(result, resumed.Resume(context, input)); Equal(1, effects); Equal(false, resumed.CanCapture);
                f.F.T.T.Random.RequireChoicesConsumed();
            }
        var data = new RevelationFixture(); var basic = BasicUnitEditor(data);
        var ctx = new OperationContext(data.World, data.Process, new GameplayRandom(1, "cancel"), new PresentationRandom(1, "cancel"),
            new(default, new(1)), default, (_, _) => { }, () => { });
        using var cancelled = new UnitCreationEditorOperation(basic.Begin(EditorCreation(), "cancel"), c => new((ulong)c), _ => throw new InvalidOperationException());
        Equal(CommandStatus.Cancelled, cancelled.Resume(ctx, new(OperationInputKind.Cancel)).Status); Equal(0, data.World.Entities.Units.End);
        data.World.Civilizations[1].MilitaryCount = 1949;
        using (var full = new UnitCreationEditorOperation(basic.Begin(EditorCreation(), "capacity"), c => new((ulong)c), _ => throw new InvalidOperationException()))
        {
            var result = full.Resume(ctx, new()); Equal(CommandStatus.Completed, result.Status); Equal("unit_capacity", result.Code);
            Equal(new CommandValue.Boolean(false), result.Result!.Single().Value);
        }
        using var runtime = new SessionRuntime(new(), new(256)); var privateFixture = CreationContact(new(runtime.Process, runtime.World));
        ParticipantId humanSeat = default;
        runtime.RegisterCommand(new(new(1, "test.editor-create", "Create", AccessClass.Player, new([]), new([new("created", ValueKind.Boolean), new("unit", ValueKind.Unit, false)])),
            (_, _, _) => new(), _ => new UnitCreationEditorOperation(ContactUnitEditor(privateFixture).Begin(EditorCreation(type: 10), "private"), _ => humanSeat, _ => throw new InvalidOperationException())));
        runtime.BeginClientSession(new()); var actor = SessionClient(runtime, 2); var human = SessionClient(runtime, 1); humanSeat = human.Identity.Participant;
        var command = actor.Submit(new("test.editor-create", new([]))).Correlation.Command; runtime.AdvanceOne();
        var prompt = RequiredInteraction(human, command); Equal(false, actor.Reply(prompt, 1).Accepted); Equal(null, RequiredResult(actor, command).Interaction);
        Equal(true, human.Reply(prompt, 1).Accepted); runtime.AdvanceOne(); Equal(CommandStatus.Completed, RequiredResult(actor, command).Status);
        privateFixture.F.T.T.Random.RequireChoicesConsumed();
    }
}
