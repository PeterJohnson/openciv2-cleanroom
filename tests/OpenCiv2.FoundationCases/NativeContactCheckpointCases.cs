using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static DiplomaticContactState NativeContactRoundTrip(DiplomaticContactState saved)
    {
        byte[] bytes = NativeContactStateCodec.Encode(saved);
        var result = NativeContactStateCodec.DecodeContact(bytes); Equal(saved, result);
        Sequence(bytes, NativeContactStateCodec.Encode(result)); return result;
    }
    private static UnitCreationState NativeCreationRoundTrip(UnitCreationState saved)
    {
        byte[] bytes = NativeContactStateCodec.Encode(saved);
        var result = NativeContactStateCodec.DecodeUnitCreation(bytes); Equal(saved, result);
        Sequence(bytes, NativeContactStateCodec.Encode(result)); return result;
    }
    private static ScenarioUnitCreationState NativeScenarioCreationRoundTrip(ScenarioUnitCreationState saved)
    {
        byte[] bytes = NativeContactStateCodec.Encode(saved);
        var result = NativeContactStateCodec.DecodeScenarioCreation(bytes); Equal(saved, result);
        Sequence(bytes, NativeContactStateCodec.Encode(result)); return result;
    }
    private static byte[] ContactEnvelope(byte[] payload)
    {
        var output = new ByteWriter(); output.Append(payload); output.Append(SHA256.HashData(payload)); return output.ToArray();
    }
    // OC2CON01's declared little-endian layout, independent of its generated writer.
    private static void NativeContactCodecEnvelope()
    {
        var saved = new DiplomaticContactState(1, 2, new(20, 12), "x", DiplomaticContactPhase.Initial, null, new([]));
        var expected = new ByteWriter(); expected.Append("OC2CON01"u8); expected.U8(1); expected.U8(1);
        expected.I32(1); expected.I32(2); expected.I32(20); expected.I32(12);
        expected.I32(1); expected.U16('x'); expected.I32(0); expected.U8(0); expected.I32(0);
        expected.U8(0); expected.U8(0); expected.U8(0); expected.U8(0);
        Sequence(ContactEnvelope(expected.ToArray()), NativeContactStateCodec.Encode(saved));
        NativeContactRoundTrip(saved);
        NativeContactRoundTrip(saved with { Call = "世界\0\ud800", Phase = DiplomaticContactPhase.Completed, PresentationFailures = new(["", "error 🌍"]) });
        var unit = new UnitCreationState(new(10), new(1), new(-2, 0), "unit", true, UnitCreationPhase.Initial, null, null, null, new([]));
        Equal((byte)2, NativeContactStateCodec.Encode(unit)[8]);
        NativeCreationRoundTrip(unit);
        NativeCreationRoundTrip(unit with { Phase = UnitCreationPhase.Completed, Created = new(new(0), new(0)), Result = new(0) });
        var scenario = new ScenarioUnitCreationState(new(1, 10, new([new(20, 12)]), true, "世界"), null, "scenario", ScenarioUnitCreationPhase.Initial, 0, null, null);
        Equal((byte)3, NativeContactStateCodec.Encode(scenario)[8]); NativeScenarioCreationRoundTrip(scenario);
        Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeContact(NativeContactStateCodec.Encode(unit)));
    }
    private static void NativeContactCodecCorruption()
    {
        var saved = new DiplomaticContactState(1, 2, new(20, 12), "x", DiplomaticContactPhase.Initial, null, new([]));
        byte[] bytes = NativeContactStateCodec.Encode(saved), body = bytes[..^32];
        for (int i = 0; i < bytes.Length; ++i)
        {
            var changed = (byte[])bytes.Clone(); changed[i] ^= 1;
            Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeContact(changed));
        }
        for (int count = 0; count < body.Length; ++count)
        { Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeContact(ContactEnvelope(body[..count]))); }
        foreach (int offset in new[] { 8, 9, 10, 26, 32, 36, 37, 41, 42, 43, 44 })
        {
            var changed = (byte[])body.Clone(); changed[offset] = 255;
            Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeContact(ContactEnvelope(changed)));
        }
        Throws<InvalidDataException>(() => NativeContactStateCodec.DecodeContact(ContactEnvelope([.. body, 0])));
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(saved with { First = 8 }));
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(saved with { Call = null! }));
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(saved with { PresentationFailures = new([null!]) }));
    }
    private static void NativeContactCodecLimits()
    {
        var saved = new DiplomaticContactState(1, 2, new(20, 12), "x", DiplomaticContactPhase.Completed, null, new([]));
        NativeContactRoundTrip(saved with { Call = new string('x', NativeContactStateCodec.MaximumTextUnits) });
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(saved with { Call = new string('x', NativeContactStateCodec.MaximumTextUnits + 1) }));
        NativeContactRoundTrip(saved with { PresentationFailures = new(Enumerable.Repeat("", NativeContactStateCodec.MaximumListItems)) });
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(saved with { PresentationFailures = new(Enumerable.Repeat("", NativeContactStateCodec.MaximumListItems + 1)) }));
        Throws<InvalidDataException>(() => NativeContactStateCodec.Encode(saved with { PresentationFailures = new(Enumerable.Repeat(new string('x', 65536), 64)) }));
        // A hostile in-memory graph must hit a structural budget before recursive semantic validation.
        var f = CreationContact(); var creator = RetainedCreation(f); using var op = creator.Begin(new(10), new(1), new(20, 12), "deep"); op.Resume();
        var creation = op.Capture(); var nested = creation.Revelation!.Contact!;
        for (int i = 0; i < NativeContactStateCodec.MaximumDepth; ++i)
        {
            var child = creation with { Revelation = creation.Revelation with { Contact = nested } };
            nested = saved with
            {
                Permission = new(1, 2, false, "nested", true, null,
                new(1, "nested", ScenarioDispatchPhase.Creation, null, new([]))
                { Creation = new(null, 1, "nested", ScenarioUnitCreationPhase.Creation, 1, null, child) }, new([]))
            };
        }
        try { NativeContactStateCodec.Encode(nested); throw new InvalidOperationException("Unbounded graph accepted"); }
        catch (InvalidDataException error) { Equal(true, error.Message.Contains("nesting/node", StringComparison.Ordinal)); }
        // Reusing child objects does not evade the node budget: every serialized occurrence counts.
        nested = creation.Revelation.Contact!;
        var audience = nested.Audience!;
        for (int i = 0; i < 13; ++i)
        {
            var child = creation with { Revelation = creation.Revelation with { Contact = nested } };
            var permission = new ScenarioPermissionState(1, 2, false, "nested", true, null,
                new(1, "nested", ScenarioDispatchPhase.Creation, null, new([]))
                { Creation = new(null, 1, "nested", ScenarioUnitCreationPhase.Creation, 1, null, child) }, new([]));
            nested = saved with { Permission = permission, Audience = audience with { Permission = permission } };
        }
        try { NativeContactStateCodec.Encode(nested); throw new InvalidOperationException("Excessive node graph accepted"); }
        catch (InvalidDataException error) { Equal(true, error.Message.Contains("nesting/node", StringComparison.Ordinal)); }
        f.F.T.T.Random.RequireChoicesConsumed();
    }
    private static void NativeContactCodecPendingResume()
    {
        var f = CreationContact(); var service = RetainedCreation(f);
        var op = service.Begin(new(10), new(1), new(20, 12), "native"); op.Resume();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.F.T.T.Random.Capture();
        var saved = NativeCreationRoundTrip(op.Capture()); var target = op.Created; op.Dispose();
        using var resumed = service.Restore(saved); Equal(target, resumed.Created);
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.F.T.T.Random.Capture());
        resumed.Resume(new(1)); Equal(true, resumed.Completed); Equal(target, resumed.Created); Equal(1, f.F.C.Closed);
        NativeCreationRoundTrip(resumed.Capture()); f.F.T.T.Random.RequireChoicesConsumed();
    }
}
