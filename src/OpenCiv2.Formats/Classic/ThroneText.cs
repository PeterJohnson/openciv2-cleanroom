using System.Text;
using OpenCiv2.Core;

namespace OpenCiv2.Formats.Classic;

/// <summary>P09 §10 mode-1 text assembly through F03. Missing sections are distinct from
/// empty sections; EOF/read failure is never an invented section terminator.</summary>
public static class ClassicThroneText
{
    public const int MaxCharacters = 65_536;
    public static ThroneUpgradeText Read(TextReader reader, string filename)
    {
        string? Section(byte[] name)
        {
            try
            {
                if (!reader.Open(filename, name))
                { return null; }
                var text = new StringBuilder();
                while (true)
                {
                    if (!reader.NextLine())
                    { throw new InvalidDataException("Throne text requires an explicit section terminator"); }
                    // NextLine is F03 mode 1: trim the provider window and set the live
                    // cursor to its start. Do not tokenize commas or skip blanks/comments.
                    var line = reader.Line;
                    if (!line.IsEmpty && line[0] == (byte)'@')
                    { return text.ToString(); }
                    string part = ClassicText.DecodeWindows1252(line, "throne");
                    if (part.Length + 1 > MaxCharacters - text.Length)
                    { throw new InvalidDataException("Throne text exceeds the supported message bound"); }
                    text.Append(part).Append(' ');
                }
            }
            catch { reader.Dispose(); throw; }
            finally { reader.Close(); }
        }
        return new(Section("THRONE"u8.ToArray()), Section("ADDTOTHRONE"u8.ToArray()));
    }
}
