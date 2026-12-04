using OpenCiv2.Formats.Content;

namespace OpenCiv2.Formats.Classic;

/// <summary>P10 §16 / native documents Appendix A: F03 mode-1 lines, one leading
/// heading marker, EOF or @ termination. The consumer owns and closes each stream.</summary>
public static class ClassicCreditsText
{
    public const int MaximumLines = 65_536;
    public const int MaximumCharacters = 1_048_576;
    public static string Filename(string id) => id switch
    {
        "base" => "CREDITS",
        "multiplayer" => "MPCREDITS",
        "fantastic-worlds" => "FCREDITS",
        "scenarios" => "SCREDITS",
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };
    public static CreditsDocument? Read(TextReader reader, string id)
    {
        string filename = Filename(id);
        try
        {
            if (!reader.Open(filename, "CREDITS"u8.ToArray()))
            { return null; }
            List<CreditBlock> blocks = [];
            int characters = 0;
            while (true)
            {
                var status = reader.NextLineStatus();
                if (status == TextReadStatus.Failure)
                { throw new InvalidDataException("Credits text could not be read"); }
                if (status == TextReadStatus.End)
                { break; }
                var line = reader.Line;
                if (!line.IsEmpty && line[0] == (byte)'@')
                { break; }
                characters += line.Length;
                if (blocks.Count == MaximumLines || characters > MaximumCharacters)
                { throw new InvalidDataException("Credits text exceeds the supported document bound"); }
                var kind = line.IsEmpty ? CreditBlockKind.Blank : line[0] == (byte)'^' ? CreditBlockKind.Heading : CreditBlockKind.Text;
                if (kind == CreditBlockKind.Heading)
                { line = line[1..]; }
                blocks.Add(new(kind, ClassicText.DecodeWindows1252(line, "credits")));
            }
            return new(id, new(blocks));
        }
        catch { reader.Dispose(); throw; }
        finally { reader.Close(); }
    }
}
