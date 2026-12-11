using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    // AdvisorReport tag 10 appends to the existing OC2OWN01 alternatives.
    private static void Write(ByteWriter output, CasualtyReport value)
    {
        Flag(output, true);
        Count(output, value.Records.Count);
        foreach (var row in value.Records)
        {
            Flag(output, true);
            Write(output, row.Record);
            Write(output, row.Type);
            Write(output, Required(row.Name));
            Write(output, row.Year);
            Write(output, row.DateText);
            Write(output, row.Position);
            Write(output, row.OpponentColor);
            Write(output, Required(row.OpponentName));
        }
        Write(output, Required(value.Heading));
        Budget(output);
    }
    private static CasualtyReport ReadCasualtyReport(ref ByteReader input)
    {
        Require(Flag(ref input), "missing casualty report");
        int count = Count(ref input);
        Require(count is >= 0 and < 300, "invalid casualty report count");
        var rows = new CasualtyRow[count];
        for (int i = 0; i < count; ++i)
        {
            Require(Flag(ref input), "missing casualty row");
            int record = ReadInt32(ref input);
            Require(record is >= 0 and < 300, "invalid casualty record index");
            rows[i] = new(record, ReadInt32(ref input), Required(ReadString(ref input)), ReadInt32(ref input),
                ReadString(ref input), ReadMapPoint(ref input), ReadInt32(ref input), Required(ReadString(ref input)));
        }
        Unique(rows.Select(row => row.Record));
        return new(Required(ReadAdvisorHeading(ref input)), new(rows));
    }
}
