using System.Text;
using OpenCiv2.Base;

namespace OpenCiv2.Formats.Classic;

public enum ClassicEndingKind { Defeat, Arrival, CompetingArrival, Conquest }
public sealed record ClassicEndingCaption(OwnedList<string> Lines, bool SeparateLines = false, bool Uppercase = false, bool Substitute = true)
{
    public string Expand(ClassicTextExpansion parameters)
    {
        string text = SeparateLines ? string.Join("\n", Lines.Select(parameters.Expand))
            : string.Join("", Lines.Select(line => line + " "));
        if (!SeparateLines && Substitute)
        {
            text = parameters.Expand(text);
        }

        return Uppercase ? text.ToUpperInvariant() : text;
    }
}

/// <summary>P10 §17: selected GAME captions use F03 mode 1 and explicit @ terminators.
/// Missing sections are skipped; missing terminators and oversized text are failures.</summary>
public static class ClassicEndingText
{
    public const int MaximumCharacters = 65_536;
    public static OwnedList<ClassicEndingCaption> Read(TextReader reader, string filename, ClassicEndingKind kind)
    {
        string prefix = kind switch
        {
            ClassicEndingKind.Defeat => "ARCHAEOLOGISTS",
            ClassicEndingKind.Arrival => "CENTAURI",
            ClassicEndingKind.CompetingArrival => "CENTAURI_BEATEN",
            ClassicEndingKind.Conquest => "SLAM",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        int count = kind == ClassicEndingKind.Conquest ? 1 : kind == ClassicEndingKind.CompetingArrival ? 5 : 4;
        List<ClassicEndingCaption> captions = [];
        int total = 0;
        for (int page = 0; page < count; ++page)
        {
            try
            {
                string section = prefix + (kind == ClassicEndingKind.Conquest ? "" : page.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (!reader.Open(filename, Encoding.ASCII.GetBytes(section)))
                {
                    continue;
                }

                List<string> lines = [];
                while (true)
                {
                    if (!reader.NextLine())
                    {
                        throw new InvalidDataException("Ending text requires an explicit section terminator");
                    }

                    var line = reader.Line;
                    if (!line.IsEmpty && line[0] == (byte)'@')
                    {
                        break;
                    }

                    string text = ClassicText.DecodeWindows1252(line, "ending");
                    if (text.Length + 1 > MaximumCharacters - total)
                    {
                        throw new InvalidDataException("Ending text exceeds the supported message bound");
                    }

                    total += text.Length + 1;
                    lines.Add(text);
                }
                captions.Add(new(new(lines), kind == ClassicEndingKind.Arrival && page == 3,
                    kind == ClassicEndingKind.Defeat && page == 3, kind != ClassicEndingKind.Conquest));
            }
            finally { reader.Close(); }
        }
        return new(captions);
    }
}
