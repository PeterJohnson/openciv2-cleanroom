using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>Authored V03/S02 desktop input: the next AI Monarchy grant gives the
    /// human Great Library owner its retained government choice. Requires an owned city.</summary>
    public static byte[] DesktopScenarioGrantEntry(byte[] input, string rulesText)
    {
        var text = new ClassicTextInput(); text.Files["scenario/RULES.TXT"] = rulesText;
        using var reader = text.Reader();
        var rules = Installed(new RuleLoader(reader, TextCase.Ascii).Load("RULES"));
        var saved = ClassicFiles.DecodeStoredSave(DesktopScenarioEntry(input));
        int human = saved.Globals.SavedCurrentCiv, other = human == 1 ? 2 : 1;
        // A holder with no cities/units can be recreated during the intervening AI
        // round, losing the prerequisite knowledge before this turn event runs.
        int third = Enumerable.Range(1, 7).First(c => c != human && c != other
            && saved.Cities.Any(city => city.Token.Occupied && city.Owner.Value == c));
        int city = Enumerable.Range(0, saved.Cities.Count).First(i => saved.Cities[i].Owner.Value == human);
        return ClassicFiles.EncodeStoredSave(saved with
        {
            // F06 restores default titles only when the stored plural matches the
            // installed tribe. Retain that generated name across S01 gender setup.
            Names = new(saved.Names.Select((names, c) =>
            {
                if (c != human) { return names; }
                var plural = new byte[24];
                ClassicText.EncodeField(rules.Leaders[saved.Civilizations[c].Tribe].Plural.Text).CopyTo(plural, 0);
                return names with { Tribe = new(plural) };
            })),
            // The generated source can have settled every unit. Put the load
            // fixture's extra warrior on the city so granted unit reads are nonempty.
            Units = new(saved.Units.Select((unit, index) => index == saved.Units.Count - 1
                ? unit with { X = saved.Cities[city].X, Y = saved.Cities[city].Y, Visibility = (byte)(1 << human) } : unit)),
            Globals = saved.Globals with
            {
                Turn = 1,
                RevealMap = 0,
                CivsAlive = (byte)(saved.Globals.CivsAlive | 1 << other | 1 << third),
                WonderCity = new(Enumerable.Range(0, RuleLimits.Wonders).Select(w => (short)(w == WonderIds.GreatLibrary ? city : -1))),
                AdvanceKnownBy = new(Enumerable.Range(0, RuleLimits.Advances).Select(a => (byte)(a == AdvanceIds.Monarchy ? 1 << third : 0)))
            },
            Civilizations = new(saved.Civilizations.Select((stored, c) =>
            {
                var live = StateConversion.ToLive(stored);
                live.Advances = c == third ? default(AdvanceSet).With(AdvanceIds.Monarchy) : default;
                live.NumAdvances = (byte)(c == third ? 1 : 0);
                live.Government = c == human ? Government.Despotism : Government.Monarchy;
                return StateConversion.ToStored(live);
            }))
        });
    }

    private static void ScenarioGrantCheckpointResolvedInputs()
    {
        var f = new RetainedGrantFixture(); ScenarioLibrary(f); var entry = TechnologyEvent(f);
        var service = CivilizationActions(f); using var original = service.BeginGrant(entry, "saved");
        var question = original.Resume(); var saved = original.Capture(); Equal(true, saved.Started);
        var g = RestoreGrantFixture(f); var changed = g.World.Events.Collection.Find(entry.Identity)!;
        changed.Values.GiveTech = AdvanceIds.Republic; changed.Values.GiveTechCiv = 7;
        g.World.Globals.CivsAlive = default; // Do not rerun admission or resolve an already-admitted grant.
        using var resumed = CivilizationActions(g).RestoreGrant(saved);
        Equal(question, resumed.Resume()); Equal(saved, resumed.Capture());
        Equal(null, resumed.Resume(0)); Equal(1, resumed.Result);
        Equal(true, g.World.Civilizations[1].Advances.Contains(AdvanceIds.Monarchy));
        Equal(false, g.World.Civilizations[7].Advances.Contains(AdvanceIds.Republic));
        Equal((byte)1, g.World.Civilizations[1].NumAdvances); Equal((byte)1, g.World.Civilizations[2].NumAdvances);
        using var completed = CivilizationActions(g).RestoreGrant(resumed.Capture());
        Equal(null, completed.Resume(1)); Equal(1, completed.Result);
        foreach (var bad in new[] { saved with { Started = false }, saved with { Result = 1 }, saved with { Grant = null }, saved with { Call = "wrong" } })
            Throws<ArgumentException>(() => service.RestoreGrant(bad));
        g.World.Events.Collection.Reset(); Equal(false, resumed.CanCapture);
        Throws<ArgumentException>(() => CivilizationActions(g).RestoreGrant(saved));
    }
    private static void ScenarioGrantPreparedInteraction()
    {
        // V03/V05 retained child plus S02 order. Intelligence presentation may mutate diplomacy.
        var f = new EventFixture(choices: [Choice.Create(new("V03.emissary", "scan/event/1/technology/grant"),
            new SamplingLaw.SecondaryRange(0, 2), ChoiceCode.Secondary(0))]);
        var e = TechnologyEvent(f.Grant); e.Values.Trigger = EventTrigger.Turn; e.Values.Turn = 10;
        e.Values.Actions = new() { ChangeMoney = true, GiveTechnology = true, Text = true, JustOnce = true };
        e.Values.MoneyReceiverCiv = 1; e.Values.MoneyAmount = 7;
        f.World.Globals.RevealMap = 0; f.World.Civilizations[2].Treaties[1].Contact = true;
        f.World.Civilizations[1].Treaties[2].Embassy = f.World.Civilizations[1].Treaties[2].Alliance = false;
        f.World.Diplomacy.AskedEmissary = false; f.World.Diplomacy.EmissaryResponse = 0;
        int prepared = 0, gold = f.World.Civilizations[1].Gold;
        InteractionSpec Intelligence(EmissaryIntelligence _) { ++prepared; f.World.Diplomacy.Attitude = 71; return new("Retained intelligence", new(1), null, new([0])); }
        var core = f.Triggers.BeginTurn(10, "scan");
        using var adapter = new ScenarioTriggerOperation(core, c => new((ulong)c), Intelligence);
        Equal(CommandStatus.AwaitingInteraction, adapter.Resume(f.Context(), new()).Status);
        // The core supports reply2 even when the private session would not offer it at initial reception.
        Equal(CommandStatus.AwaitingInteraction, adapter.Resume(f.Context(), new(OperationInputKind.Choice, 2)).Status);
        Equal(1, prepared); Equal(gold + 7, f.World.Civilizations[1].Gold);
        var saved = adapter.Capture(); adapter.Dispose();
        using var resumed = ScenarioTriggerOperation.Restore(f.Triggers, saved, c => new((ulong)c),
            _ => throw new InvalidOperationException("Restoration must reuse the prepared intelligence"));
        Equal(saved.PreparedInteraction, resumed.Resume(f.Context(), new()).Interaction); Equal(1, prepared);
        Equal(gold + 7, f.World.Civilizations[1].Gold); Equal(71, f.World.Diplomacy.Attitude);
        var receive = resumed.Resume(f.Context(), new(OperationInputKind.Choice, 0));
        Equal(CommandStatus.AwaitingInteraction, receive.Status); Equal(2, resumed.Capture().Trigger.Dispatch!.Technology!.Grant!.Emissary!.Attempt);
        Equal(CommandStatus.AwaitingInteraction, resumed.Resume(f.Context(), new(OperationInputKind.Cancel)).Status); // Later TEXT.
        Equal(CommandStatus.Completed, resumed.Resume(f.Context(), new(OperationInputKind.Choice, 0)).Status);
        Equal(true, e.Values.Actions.Consumed); Equal((byte)1, f.World.Civilizations[2].NumAdvances);
        Equal(gold + 7, f.World.Civilizations[1].Gold); f.Consumed();
        Throws<ArgumentException>(() => ScenarioTriggerOperation.Restore(f.Triggers,
            saved with { PreparedInteraction = saved.PreparedInteraction! with { Choices = new([99]) } }, c => new((ulong)c)));
    }
    private static void PrepareNativeLibraryCity(LoadedOwnerFixture f)
    {
        var settler = f.Active.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        Equal(CommandStatus.Completed, DriveOwnedGame(f.Active, f.Active.Player, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))]))).Status);
        Equal(CoreSaveStatus.Success, f.Active.SaveClassic("grant-city.SAV", f.Source.Storage));
        f.Bytes = f.Source.Files["grant-city.SAV"];
    }
    private static CommandId SuspendNativeGrant(LoadedOwnerFixture f, SinglePlayerGame game, bool library)
    {
        int other = PrepareNativeGrant(f.Candidate!, game.Player, library);
        var entry = f.Candidate!.World.Events.Collection.At(0); entry.Values.Actions.GiveTechnology = true;
        entry.Values.GiveTechCiv = other; entry.Values.GiveTech = AdvanceIds.Monarchy;
        var command = SuspendNativeRoundEvent(f, game, EventTrigger.Turn);
        var prompt = game.Player.Result(command)!.Interaction!;
        Equal(true, prompt.Spec.Prompt.StartsWith(library ? "Begin a revolution" : "Receive an emissary", StringComparison.Ordinal));
        return command;
    }
    private static int PrepareNativeGrant(SessionRuntime runtime, IPlayerClient player, bool library)
    {
        var w = runtime.World; int human = player.Identity.Observer.Value;
        int other = Enumerable.Range(1, 7).First(c => !w.Globals.HumanPlayers.Contains(c));
        w.Globals.Turn = 10; w.Globals.RevealMap = 0; w.Multiplayer.Saved.AutoplayActive = false;
        w.Globals.CivsAlive = w.Globals.CivsAlive.With(other);
        w.Civilizations[human].Government = Government.Despotism;
        w.Civilizations[other].Government = Government.Monarchy;
        w.Civilizations[human].MilitaryStrength = w.Civilizations[other].MilitaryStrength = 20;
        w.Civilizations[other].Treaties[human].Contact = true; w.Civilizations[other].Treaties[human].Alliance = false;
        w.Civilizations[human].Treaties[other].Embassy = w.Civilizations[human].Treaties[other].Alliance = false;
        w.Diplomacy.AskedEmissary = w.Diplomacy.MeetingActive = w.Diplomacy.InitialEvaluationDone = false;
        w.Diplomacy.EmissaryResponse = 0;
        foreach (int c in Enumerable.Range(0, 8)) { w.Civilizations[c].Advances = w.Civilizations[c].Advances.With(AdvanceIds.Monarchy, false); }
        w.Globals.AdvanceKnownBy[AdvanceIds.Monarchy] = default;
        w.Civilizations[human].NumAdvances = w.Civilizations[other].NumAdvances = 0;
        if (library)
        {
            int third = Enumerable.Range(1, 7).First(c => c != human && c != other);
            w.Civilizations[third].Advances = w.Civilizations[third].Advances.With(AdvanceIds.Monarchy);
            w.Globals.AdvanceKnownBy[AdvanceIds.Monarchy] = CivilizationSet.Only(third);
            var city = player.OwnCities().Records.Single(); w.Globals.WonderCity[WonderIds.GreatLibrary] = (short)city.Slot.Value;
            int obsolete = (int)runtime.Process.Rules.Definitions.WonderObsolescence[WonderIds.GreatLibrary];
            if (obsolete >= 0) { w.Globals.AdvanceKnownBy[obsolete] = default; }
        }
        else
        {
            w.Globals.WonderCity[WonderIds.GreatLibrary] = w.Globals.WonderCity[WonderIds.UnitedNations] = w.Globals.WonderCity[WonderIds.MarcoPolo] = -1;
            // Choose an authored seed whose first V03 draw admits the real emissary service.
            for (ulong seed = 1; ; ++seed)
            {
                var random = new GameplayRandom(seed, runtime.GameplayRandom.Context); var checkpoint = random.Capture();
                if (random.SecondaryRange(new ChoiceKey("fixture", "seed"), 0, 2) == 0)
                { runtime.GameplayRandom.Restore(checkpoint, 1_000_000); break; }
            }
        }
        return other;
    }
    private static void NativeOwnerGrantCheckpoints()
    {
        foreach (bool library in new[] { false, true })
            foreach (int reply in new[] { 0, 1, -1 })
                foreach (bool accepted in new[] { false, true })
                {
                    using var f = new LoadedOwnerFixture(); if (library) PrepareNativeLibraryCity(f);
                    using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
                    var command = SuspendNativeGrant(f, game, library); var runtime = f.Candidate!;
                    var prompt = game.Player.Result(command)!.Interaction!; int human = game.Player.Identity.Observer.Value;
                    int gold = runtime.World.Civilizations[human].Gold;
                    void Answer(SinglePlayerGame owner) => Equal(true, reply < 0 ? owner.Player.Cancel(command).Accepted : owner.Player.Reply(prompt.Id, reply).Accepted);
                    if (accepted) Answer(game);
                    Equal(true, game.CanCaptureNativeScenarioOwner);
                    var bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                    Equal("OC2OWN03", System.Text.Encoding.ASCII.GetString(bytes, 0, 8));
                    var saved = NativeScenarioOwnerStateCodec.Decode(bytes); Sequence(bytes, NativeScenarioOwnerStateCodec.Encode(saved));
                    using var next = new LoadedOwnerFixture();
                    var restoration = SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                        saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch));
                    using var restored = restoration.Game; var target = next.Candidate!;
                    Sequence(NativeWorldCodec.Encode(runtime.World, runtime.Process), NativeWorldCodec.Encode(target.World, target.Process));
                    Equal(runtime.GameplayRandom.Capture(), target.GameplayRandom.Capture());
                    Equal(game.Player.Result(command), restored.Player.Result(command));
                    Sequence(NativeOwnerBlock(bytes, 5), NativeOwnerBlock(NativeScenarioOwnerStateCodec.Encode(restored.CaptureNativeScenarioOwner()), 5));
                    if (!accepted) { Equal(false, restored.AdvanceOne()); Answer(game); Answer(restored); }
                    int eventTexts = 0;
                    for (int step = 0; step < 1000 && !game.Player.Result(command)!.Status.Terminal(); ++step)
                    {
                        Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                        Equal(game.Player.Result(command), restored.Player.Result(command));
                        if (game.Player.Result(command)!.Interaction is { } text)
                        {
                            int answer;
                            if (text.Spec.Prompt.Contains("Checkpoint event", StringComparison.Ordinal))
                            {
                                ++eventTexts; answer = 0;
                                Equal(gold, target.World.Civilizations[human].Gold);
                                Equal(library && reply == 1 ? Government.Anarchy : Government.Despotism, target.World.Civilizations[human].Government);
                                Equal((byte)(library ? 1 : 0), target.World.Civilizations[human].NumAdvances);
                                Equal("OC2OWN02", System.Text.Encoding.ASCII.GetString(NativeScenarioOwnerStateCodec.Encode(restored.CaptureNativeScenarioOwner()), 0, 8));
                            }
                            else
                            {
                                // The real city upkeep may now select its next research target. That later
                                // parent is outside the event checkpoint profile, but must resume identically.
                                Equal(1, eventTexts); Equal(true, target.World.Events.Collection.At(0).Values.Actions.Consumed);
                                Equal(false, restored.CanCaptureNativeScenarioOwner); answer = text.Spec.Choices[0];
                            }
                            Equal(true, game.Player.Reply(text.Id, answer).Accepted); Equal(true, restored.Player.Reply(text.Id, answer).Accepted);
                        }
                    }
                    Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status); SameNativeReplayWorld(runtime, target);
                    Equal(reply < 0, restored.Stopped);
                    if (reply >= 0) SameNativeOwners(runtime, target);
                    Equal(1, eventTexts);
                    Equal(true, target.World.Events.Collection.At(0).Values.Actions.Consumed);
                    if (reply >= 0) Equal("OC2OWN01", System.Text.Encoding.ASCII.GetString(NativeScenarioOwnerStateCodec.Encode(restored.CaptureNativeScenarioOwner()), 0, 8));
                    else Equal(false, restored.CanCaptureNativeScenarioOwner);
                }
    }
    private static void NativeOwnerGrantCodecValidation()
    {
        using var f = new LoadedOwnerFixture(); PrepareNativeLibraryCity(f);
        using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var command = SuspendNativeGrant(f, game, true);
        byte[] bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
        foreach (byte version in new[] { (byte)'1', (byte)'2' })
        {
            var bad = (byte[])bytes.Clone(); bad[7] = version; SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(bad));
        }
        string scope = "native-owner/attempt/0/selected/play/round/0/events/turn/event/1/technology/grant";
        int grantCall = LastString(scope), grantTail = grantCall + 4 + 2 * scope.Length;
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(grantCall - 5), 7)); // S02 source must remain zero.
        Reject(b => b[grantTail + 1] = 99); // Unknown grant phase.
        Reject(b => b[grantTail] = 0); // Retained child cannot use synchronous services.
        Reject(b => b[LastString(scope + "/library/4") + 4] ^= 1); // Parent/child invocation mismatch.
        int prepared = LastString(game.Player.Result(command)!.Interaction!.Spec.Prompt);
        Reject(b => b[prepared + 4] ^= 1); // Prepared prompt must match the outstanding interaction.
        Reject(b => b[prepared - 1] = 0); // Required prepared interaction omitted.
        var broken = (byte[])bytes.Clone(); broken[^40] ^= 1;
        Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(broken));
        int LastString(string value)
        {
            byte[] encoded = new byte[4 + value.Length * 2]; BinaryPrimitives.WriteInt32LittleEndian(encoded, value.Length);
            for (int i = 0; i < value.Length; ++i) BinaryPrimitives.WriteUInt16LittleEndian(encoded.AsSpan(4 + i * 2), value[i]);
            int offset = bytes.AsSpan(0, bytes.Length - 32).LastIndexOf(encoded); Equal(true, offset >= 0); return offset;
        }
        void Reject(Action<byte[]> change)
        {
            byte[] bad = (byte[])bytes.Clone(); change(bad);
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(bad));
        }
        Equal(true, game.Player.Result(command)!.Interaction is not null);
        Equal(true, game.CanCaptureNativeScenarioOwner);
    }
    private static void NativeOwnerGrantReplay()
    {
        foreach (bool accepted in new[] { false, true })
        {
            using var f = new LoadedOwnerFixture(); PrepareNativeLibraryCity(f);
            using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var command = SuspendNativeGrant(f, game, true);
            if (accepted) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 1).Accepted);
            using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
            if (!accepted) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 1).Accepted);
            for (int i = 0; i < 1000 && !game.Player.Result(command)!.Status.Terminal(); ++i)
            {
                Equal(true, game.AdvanceOne());
                if (game.Player.Result(command)!.Interaction is { } text) Equal(true, game.Player.Reply(text.Id, 0).Accepted);
            }
            Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            using var next = new LoadedOwnerFixture(); using var restored = RunNativeReplay(NativeReplayRoundTrip(recording.Capture()), next);
            SameNativeReplayWorld(f.Candidate!, next.Candidate!);
        }
    }
}
