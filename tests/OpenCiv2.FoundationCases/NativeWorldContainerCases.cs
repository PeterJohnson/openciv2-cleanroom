using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static EventState NativeRetainedEvents()
    {
        var state = new EventState { Loaded = true }; var collection = state.Collection;
        collection.Append(); collection.Append(); collection.Reset();
        var first = collection.Append(); var second = collection.Append();
        first.Values = new()
        {
            Trigger = (EventTrigger)70000,
            Actions = new() { Text = true, MoveUnit = true, CreateUnit = true, ChangeMoney = true, PlayWaveFile = true, MakeAggression = true, JustOnce = true, PlayCdTrack = true, SuppressWonderMovies = true, ChangeTerrain = true, DestroyCivilization = true, GiveTechnology = true, Consumed = true },
            UnitType = -101,
            WhoCiv = 70000,
            TalkerType = -103,
            WhomCiv = -70000,
            ListenerType = 105,
            Turn = int.MinValue,
            Denominator = int.MaxValue,
            Technology = -108,
            MoveOwnerCiv = -109,
            MoveUnitType = -110,
            MoveCount = -111,
            MoveTo = new(int.MaxValue, int.MinValue),
            AggressionWhomCiv = 112,
            AggressionWhoCiv = -113,
            CreateOwnerCiv = 114,
            CreateUnitType = -115,
            CreateLocationCount = int.MaxValue,
            CreateVeteran = true,
            AuxiliaryScalar = -117,
            MoneyReceiverCiv = 118,
            MoneyAmount = int.MinValue,
            DenyNegotiation = true,
            CdTrack = -119,
            TerrainType = 70001,
            DestroyCiv = -120,
            GiveTech = -121,
            GiveTechCiv = 122
        };
        for (int i = 0; i < 4; ++i) { first.Values.MoveRectangle[i] = new(i - 70000, 70000 + i); first.Values.TerrainRectangle[i] = new(int.MinValue + i, int.MaxValue - i); }
        for (int i = 0; i < 10; ++i) { first.Values.CreateLocations[i] = new(70000 + i, -70000 - i); }
        var alias = new EventString("shared\0世界\ud800"); first.SetString(0, alias); first.SetString(23, alias); second.SetString(34, alias);
        first.SetString(4, new("")); first.SetString(6, new("after text hole")); second.SetString(0, new(alias.Value));
        return state;
    }
    private static void NativeEventStateOwned()
    {
        var source = NativeRetainedEvents(); var saved = source.Collection.Capture();
        byte[] bytes = NativeEventStateCodec.Encode(source); var decoded = NativeEventStateCodec.Decode(bytes);
        var first = new EventState(); var second = new EventState(); decoded.Apply(first); decoded.Apply(second);
        Equal(saved, first.Collection.Capture()); Equal(saved, second.Collection.Capture()); Equal(true, first.Loaded);
        Equal(3UL, first.Collection.At(0).Identity); Equal(4UL, first.Collection.At(1).Identity);
        var text = first.Collection.At(0).Strings[0]; text.Value = "changed shared";
        Equal("changed shared", first.Collection.At(1).Strings[34].Value); Equal("changed shared", first.Collection.At(0).Strings[23].Value);
        Equal("shared\0世界\ud800", first.Collection.At(1).Strings[0].Value); Equal(saved, second.Collection.Capture()); Equal(saved, source.Collection.Capture());
        Equal(false, first.Collection.At(0).Strings[0] == second.Collection.At(0).Strings[0]);
        Equal(true, first.Collection.At(0).Strings[4].Present); Equal("", first.Collection.At(0).Strings[4].Value); Equal(false, first.Collection.At(0).Strings[5].Present);
        Equal("after text hole", first.Collection.At(0).Strings[6].Value);
        var old = first.Collection.At(0); decoded.Apply(first); Equal(false, first.Collection.Contains(old)); Equal(saved, first.Collection.Capture());
        Array.Clear(bytes); source.Collection.Reset(); Equal(saved, second.Collection.Capture());
        Equal(5UL, first.Collection.Append().Identity); first.Collection.Reset();
        var empty = NativeEventStateCodec.Decode(NativeEventStateCodec.Encode(first)); empty.Apply(second);
        Equal(false, second.Collection.Pristine); Equal(6UL, second.Collection.Append().Identity);
        var exhausted = new EventState(); exhausted.Collection.Restore(new(ulong.MaxValue, new([]), new([])));
        NativeEventStateCodec.Decode(NativeEventStateCodec.Encode(exhausted)).Apply(second);
        Throws<OverflowException>(() => second.Collection.Append());
    }
    private static void NativeEventStateAdmission()
    {
        var source = NativeRetainedEvents(); var saved = source.Collection.Capture(); var marker = source.Collection.At(0);
        void Reject(EventCollectionSnapshot value)
        {
            Throws<ArgumentException>(() => source.Collection.Restore(value)); Equal(saved, source.Collection.Capture()); Equal(true, source.Collection.Contains(marker));
        }
        Reject(saved with { NextIdentity = 4 }); Reject(saved with { NextIdentity = 0 }); Reject(saved with { Text = new([.. saved.Text, "unused"]) });
        var entries = saved.Events.ToArray(); entries[1] = entries[1] with { Identity = entries[0].Identity }; Reject(saved with { Events = new(entries) });
        entries = saved.Events.ToArray(); var refs = entries[0].Strings.ToArray(); refs[0] = 1; entries[0] = entries[0] with { Strings = new(refs) }; Reject(saved with { Events = new(entries) });
        var blank = new EventState(); blank.Collection.Append(); byte[] valid = NativeEventStateCodec.Encode(blank);
        var corrupt = valid.ToArray(); corrupt[15] ^= 1; Throws<InvalidDataException>(() => NativeEventStateCodec.Decode(corrupt));
        var body = valid[..^32]; body[8] = 2; Throws<InvalidDataException>(() => NativeEventStateCodec.Decode(NativeRecordSeal(body)));
        body = valid[..^32]; BinaryPrimitives.WriteUInt64LittleEndian(body.AsSpan(9), 0); Throws<InvalidDataException>(() => NativeEventStateCodec.Decode(NativeRecordSeal(body)));
        body = valid[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(body.Length - 35 * 4), -2); Throws<InvalidDataException>(() => NativeEventStateCodec.Decode(NativeRecordSeal(body)));
        body = valid[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(21), 4097); Throws<InvalidDataException>(() => NativeEventStateCodec.Decode(NativeRecordSeal(body)));
        Throws<InvalidDataException>(() => NativeEventStateCodec.Decode(NativeRecordSeal(valid[..^33])));
        Throws<InvalidDataException>(() => NativeEventStateCodec.Decode(NativeRecordSeal([.. valid[..^32], 0])));
        blank.Collection.At(0).SetString(0, new(new string('\ud800', NativeEventStateCodec.MaximumTextUnits)));
        var target = new EventState(); NativeEventStateCodec.Decode(NativeEventStateCodec.Encode(blank)).Apply(target);
        Equal(NativeEventStateCodec.MaximumTextUnits, target.Collection.At(0).Strings[0].Value.Length);
        var text = blank.Collection.At(0).Strings[0]; text.Value += "x"; Throws<InvalidDataException>(() => NativeEventStateCodec.Encode(blank));
        blank.Collection.Reset(); for (int i = 0; i < 4097; ++i) { blank.Collection.Append(); }
        Throws<InvalidDataException>(() => NativeEventStateCodec.Encode(blank));
    }
    private static void NativeWorldContainerOwned()
    {
        var process = NativeProcessFixture(); var world = new GameState(process);
        NativeWorldRecordCodec.Decode(NativeWorldRecordCodec.Encode(NativeRecordWorld())).Apply(world);
        var path = new PathFixture(); Equal(-1, path.Run(25));
        NativeEntityCodec.Decode(NativeEntityCodec.Encode(path.Data.World.Entities)).Apply(world.Entities);
        world.Map.Restore(path.Data.World.Map.Capture()); NativeWorkspaceCodec.Decode(NativeWorkspaceCodec.Encode(path.Data.World)).Apply(world);
        world.Events.Collection.Restore(NativeRetainedEvents().Collection.Capture()); world.Events.Loaded = true;
        byte[] bytes = NativeWorldCodec.Encode(world, process); var a = NativeWorldCodec.Decode(bytes); var b = NativeWorldCodec.Decode(bytes);
        AssertNativeProcess(process, a.Process); AssertWorldRecords(world, a.World);
        Sequence(NativeEntityCodec.Encode(world.Entities), NativeEntityCodec.Encode(a.World.Entities)); Sequence(NativeMapCodec.Encode(world.Map), NativeMapCodec.Encode(a.World.Map));
        Sequence(NativeWorkspaceCodec.Encode(world), NativeWorkspaceCodec.Encode(a.World)); Equal(world.Events.Collection.Capture(), a.World.Events.Collection.Capture());
        Sequence(bytes, NativeWorldCodec.Encode(a.World, a.Process));
        Equal(false, ReferenceEquals(world.Lifetime, a.World.Lifetime)); Equal((byte)61, a.World.Map.TileAt(new(-2, -2)).Region);
        a.Process.Fallback.Value.Region = 39; Equal((byte)39, a.World.Map.TileAt(new(-2, -2)).Region); Equal((byte)61, b.World.Map.TileAt(new(-2, -2)).Region);
        a.World.Civilizations[1].Gold = 7; a.World.Map.Tiles[0].Region = 7; a.Process.Rules.Leaders[0].CityNameIndex = 7;
        var alias = a.World.Events.Collection.At(0).Strings[0]; alias.Value = "changed";
        Sequence(bytes, NativeWorldCodec.Encode(b.World, b.Process)); Array.Clear(bytes);
        // Decode cannot publish a partial replacement when the final component fails.
        var good = NativeWorldCodec.Encode(b.World, b.Process); var body = good[..^32]; body[^1] ^= 1;
        Throws<InvalidDataException>(() => NativeWorldCodec.Decode(NativeRecordSeal(body))); Sequence(good, NativeWorldCodec.Encode(b.World, b.Process));
        body = good[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(8), -1); Throws<InvalidDataException>(() => NativeWorldCodec.Decode(NativeRecordSeal(body)));
        Throws<InvalidDataException>(() => NativeWorldCodec.Decode(NativeRecordSeal([.. good[..^32], 0])));
        Throws<InvalidDataException>(() => NativeWorldCodec.Decode(NativeRecordSeal(good[..^33])));
    }
    private static void NativeWorldContainerConsumers()
    {
        var path = new PathFixture(); var world = path.Data.World; var process = path.Data.Process;
        Equal(-1, path.Run(25)); world.Events.Loaded = true; world.Civilizations[1].Gold = 20;
        world.Globals.CivsAlive = CivilizationSet.Only(1);
        world.Events.Collection.Append(); world.Events.Collection.Reset();
        var first = world.Events.Collection.Append(); first.Values = new() { Trigger = EventTrigger.Turn, Turn = 7, Actions = new() { ChangeMoney = true, JustOnce = true, Consumed = true }, MoneyReceiverCiv = 1, MoneyAmount = 100 };
        var second = world.Events.Collection.Append(); second.Values = first.Values with { Actions = new() { ChangeMoney = true, JustOnce = true }, MoneyAmount = 7 };
        var restored = NativeWorldCodec.Decode(NativeWorldCodec.Encode(world, process));
        // Only the real treasury action is enabled; unrelated dispatcher children are never entered.
        foreach (var candidate in new[] { new NativeWorldState(process, world), restored })
        {
            var w = candidate.World; var dispatcher = new ScenarioDispatcher(w, null!, null!, null!, null!, null!);
            var triggers = new ScenarioTriggers(w, new GameplayRandom(71, "native-world"), () => dispatcher);
            using (var turn = triggers.BeginTurn(7, "saved-turn")) { FinishTrigger(turn, 1); }
            Equal(27, w.Civilizations[1].Gold); Equal(true, w.Events.Collection.At(1).Values.Actions.Consumed);
            using (var turn = triggers.BeginTurn(7, "repeat")) { FinishTrigger(turn, 1); }
            Equal(27, w.Civilizations[1].Gold); Equal(4UL, w.Events.Collection.Append().Identity);
            candidate.Process.Rules.Definitions.Terrain[(int)Terrain.Grassland] = new() { MovementCost = 7 };
            Equal(1, LocalPathfinding.NextDirection(w, candidate.Process.Rules.Definitions, new StackOperations(w, new(10000, 64)), path.Source, 1)); Equal(0, w.Paths.ResultCost);
        }
        Sequence(NativeWorldCodec.Encode(world, process), NativeWorldCodec.Encode(restored.World, restored.Process));
    }
}
