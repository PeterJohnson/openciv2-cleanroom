using System.Buffers.Binary;
using System.Text;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P04/P07 retained presentation and local native record versions. Expected
    // byte records are independently composed from the documented wire fields.
    private static void AdvisorTextNativeCodec()
    {
        WithOrdinaryOwner((game, runtime) => Check(game, runtime, true));
        WithNativeEncyclopediaOwner((game, runtime) => Check(game, runtime, false));
        static void Check(SinglePlayerGame game, SessionRuntime runtime, bool ordinary)
        {
            if (game.Player.OwnCities().Records.Count == 0)
            {
                var unit = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
                Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Found,
                    new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))]))).Status);
            }
            var city = game.Player.OwnCities().Records.First();
            runtime.World.Entities.Cities.At(city.Slot).Name = "Named city 世界";
            runtime.World.Globals.WonderCity[0] = (short)city.Slot.Value;
            var labels = runtime.Process.Rules.Labels.Entries;
            while (labels.Count < 432) labels.Add(null);
            labels[0] = "Before 世界"; labels[1] = "After 世界"; labels[421] = "Month 世界";
            runtime.World.Globals.Year = (short)(ordinary ? -4000 : 1201);
            if (!ordinary) runtime.World.Scenario.YearIncrement = -1;
            Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, AdvisorRequest(AdvisorKind.TopCities)).Status);
            var before = (TopCitiesReport)game.Player.ObserveAdvisor(AdvisorKind.TopCities)!.Report;
            Equal(ordinary ? "4000 Before 世界" : "Native february %STRING0 100", before.Heading.DateText);
            Equal(true, before.Cities.Count > 0 && before.Cities.All(c => c.Names is not null));
            byte[] image = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner())
                : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
            Restore(image, restored => Equal(before, restored.Player.ObserveAdvisor(AdvisorKind.TopCities)!.Report));
            int metadataOffset = 8;
            for (int i = 0; i < (ordinary ? 4 : 5); ++i)
                metadataOffset += 4 + BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(metadataOffset));
            byte[] metadata = image[(metadataOffset + 4)..^32];
            var heading = new ByteWriter(); heading.U8(2); heading.U8(before.Heading.Actor.Value);
            foreach (string text in new[] { before.Heading.Civilization, before.Heading.RulerTitle, before.Heading.Ruler, before.Heading.Government }) String(heading, text);
            heading.I32(before.Heading.Year); int oldHeadingLength = heading.ToArray().Length; String(heading, before.Heading.DateText!);
            byte[] header = heading.ToArray();
            Reject(Replace(metadata, header, [3, .. header.AsSpan(1)]));
            Reject(Replace(metadata, header, [.. header.AsSpan(0, oldHeadingLength), 255, 255, 255, 255]));
            byte[] oldHeader = header[..oldHeadingLength]; oldHeader[0] = 1;
            byte[] legacy = Replace(metadata, header, oldHeader);
            foreach (var row in before.Cities)
            {
                var record = new ByteWriter(); record.U8(2); record.U8(1); // TopCity v2, required CityAttitudeRow.
                var c = row.City; record.U16(c.City.Slot.Value); record.U32(c.City.Token.Value); record.U8(c.Owner.Value); String(record, c.Name);
                foreach (int value in new[] { c.Size, (int)c.Attitude, c.Happy, c.Ordinary, c.Unhappy }) record.I32(value);
                record.I32(c.Specialists.Count); foreach (int value in c.Specialists) record.I32(value);
                record.I32(row.Score); record.I32(row.Wonders.Count); foreach (int value in row.Wonders) record.I32(value);
                int oldLength = record.ToArray().Length; String(record, row.Names!.Civilization);
                int countOffset = record.ToArray().Length; record.I32(row.Names.Wonders.Count); foreach (string text in row.Names.Wonders) String(record, text);
                byte[] signature = record.ToArray();
                Reject(Replace(metadata, signature, [3, .. signature.AsSpan(1)]));
                Reject(Replace(metadata, signature, [.. signature.AsSpan(0, oldLength), 255, 255, 255, 255, .. signature.AsSpan(countOffset)]));
                if (row.Wonders.Count != 0)
                    Reject(Replace(metadata, signature, [.. signature.AsSpan(0, countOffset), 0, 0, 0, 0]));
                byte[] oldRow = signature[..oldLength]; oldRow[0] = 1;
                legacy = Replace(legacy, signature, oldRow);
            }
            byte[] oldImage = Seal(legacy);
            Restore(oldImage, restored =>
            {
                var report = (TopCitiesReport)restored.Player.ObserveAdvisor(AdvisorKind.TopCities)!.Report;
                Equal(null, report.Heading.DateText); Equal(true, report.Cities.All(c => c.Names is null));
                Equal(before.Heading with { DateText = null }, report.Heading);
                Sequence(before.Cities.Select(c => c with { Names = null }), report.Cities);
            });
            byte[] encoded = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(NativeSinglePlayerOwnerStateCodec.Decode(oldImage))
                : NativeScenarioOwnerStateCodec.Encode(NativeScenarioOwnerStateCodec.Decode(oldImage));
            BytesEqual(oldImage, encoded);

            byte[] Seal(byte[] data)
            { var result = new ByteWriter(); result.Append(image.AsSpan(0, metadataOffset)); result.I32(data.Length); result.Append(data); return NativeRecordSeal(result.ToArray()); }
            void Reject(byte[] data)
            {
                if (ordinary) Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(Seal(data)));
                else Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(Seal(data)));
            }
            void Restore(byte[] data, Action<SinglePlayerGame> check)
            {
                if (ordinary) WithRestoredOrdinaryOwner(NativeSinglePlayerOwnerStateCodec.Decode(data), (restored, _) => check(restored.Game));
                else WithRestoredNativeOwnerState(NativeScenarioOwnerStateCodec.Decode(data), (restored, _) => check(restored.Game));
            }
        }
        static void String(ByteWriter writer, string text) { writer.I32(text.Length); writer.Append(Encoding.Unicode.GetBytes(text)); }
        static byte[] Replace(byte[] data, byte[] signature, byte[] replacement)
        {
            int at = data.AsSpan().IndexOf(signature); Equal(true, at >= 0);
            Equal(-1, data.AsSpan(at + signature.Length).IndexOf(signature));
            return [.. data.AsSpan(0, at), .. replacement, .. data.AsSpan(at + signature.Length)];
        }
    }
}
