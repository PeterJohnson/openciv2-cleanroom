using OpenCiv2.Base;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats.Classic;

public sealed record ClassicDialogOption(int Value, string Text);
public sealed record ClassicDialogEdit(string Label, string Default, int MaximumLength);
public sealed record ClassicDialogHint(string Name, int Value);
public sealed record ClassicDialogContent(string Source, string? Title, OwnedList<string> Text,
    OwnedList<ClassicDialogOption> Options, OwnedList<ClassicDialogEdit> Edits, OwnedList<string> Buttons,
    int Choice, bool Checkboxes, bool Cancel, bool SystemList, OwnedList<ClassicDialogHint> Hints);

/// <summary>P04 §5 resource grammar over F03 section lookup. Captures substitutions once,
/// preserves authored option values and edit constraints, and exposes layout only as hints.
/// A missing source/section returns null without changing supplied append content.</summary>
public sealed class ClassicDialogResource(TextReader reader)
{
    public ClassicDialogContent? Read(string filename, string section, TextParameters parameters,
        int choice = 0, string? optionalText = null, bool preserveBlank = false, bool checkboxes = false,
        ClassicDialogContent? append = null)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentException.ThrowIfNullOrEmpty(section);
        var expansion = ClassicTextExpansion.Capture(parameters);
        var strings = new OwnedList<string>(parameters.Strings);
        string? editDefault = optionalText;
        string? title = append?.Title;
        var text = append?.Text.ToList() ?? [];
        var options = append?.Options.ToList() ?? [];
        var edits = append?.Edits.ToList() ?? [];
        var buttons = append?.Buttons.ToList() ?? [];
        var hints = append?.Hints.ToList() ?? [];
        checkboxes |= append?.Checkboxes ?? false;
        bool cancel = append?.Cancel ?? false, system = append?.SystemList ?? false;
        int state = 0, ordinal = 0;
        try
        {
            if (!reader.Open(filename, ClassicText.EncodeWindows1252(section)))
            { return null; }
            while (reader.NextLine())
            {
                string line = ClassicText.DecodeWindows1252(reader.Line);
                if (line.Length == 0)
                {
                    if (preserveBlank)
                    {
                        text.Add("");
                    }
                    else if (++state == 2)
                    {
                        break;
                    }

                    continue;
                }
                if (line[0] != '@')
                {
                    string expanded = expansion.Expand(line);
                    if (state == 0)
                    {
                        text.Add(expanded);
                    }
                    else if (optionalText is not null)
                    {
                        if (choice == 0)
                        {
                            choice = 5;
                        }

                        if (edits.Count >= strings.Count)
                        { throw new InvalidDataException("Dialog edit has no supplied default string"); }
                        edits.Add(new(expanded, edits.Count == 0 ? editDefault! : strings[edits.Count], choice));
                    }
                    else
                    {
                        options.Add(new(ordinal++, expanded));
                    }

                    continue;
                }
                string directive = line[1..];
                bool Whole(string name) => directive.Equals(name, StringComparison.OrdinalIgnoreCase);
                bool Prefix(string name) => directive.StartsWith(name, StringComparison.OrdinalIgnoreCase);
                if (Whole("OPTIONS") || directive == "PROMPT")
                {
                    state = 1;
                }
                else if (Whole("TEXT"))
                {
                    state = 0;
                }
                else if (Prefix("TITLE"))
                {
                    title = expansion.Expand(Suffix(directive));
                }
                else if (Prefix("BUTTON"))
                {
                    buttons.Add(expansion.Expand(Suffix(directive)));
                }
                else if (Prefix("WIDTH"))
                {
                    hints.Add(new("width", Number(directive)));
                }
                else if (Prefix("HEIGHT"))
                {
                    hints.Add(new("height", Number(directive)));
                }
                else if (Prefix("COLUMNS"))
                {
                    hints.Add(new("columns", Number(directive)));
                }
                else if (Prefix("LISTBOX"))
                { int rows = Number(directive); hints.Add(new("listbox", rows == 0 ? 16 : rows)); }
                else if (Prefix("LENGTH"))
                {
                    if (choice == 0)
                    {
                        choice = Number(directive);
                    }
                }
                else if (Prefix("DEFAULT"))
                {
                    if (optionalText is not null)
                    {
                        if (optionalText.Length == 0)
                        {
                            editDefault = Suffix(directive);
                        }
                    }
                    else if (choice == 0)
                    {
                        choice = Number(directive);
                    }
                }
                else if (Whole("SMALLFONT"))
                {
                    hints.Add(new("smallfont", 1));
                }
                else if (Coordinate(directive, 'X'))
                {
                    hints.Add(new("x", Number(directive, signed: true)));
                }
                else if (Coordinate(directive, 'Y'))
                {
                    hints.Add(new("y", Number(directive, signed: true)));
                }
                else if (Prefix("CHECKBO"))
                { checkboxes = true; cancel = true; }
                else if (Prefix("SYSTEM"))
                {
                    system = true;
                }
                else if (!directive.StartsWith('@'))
                {
                    break;
                }
            }
            return new(reader.SourcePath, title, new(text), new(options), new(edits), new(buttons),
                choice, checkboxes, cancel, system, new(hints));
        }
        finally { reader.Close(); }
    }

    private static string Suffix(string directive)
    {
        int equals = directive.IndexOf('=');
        return equals < 0 ? "" : directive[(equals + 1)..];
    }
    private static bool Coordinate(string directive, char name) => directive.Length != 0
        && char.ToUpperInvariant(directive[0]) == name
        && (directive.Length == 1 || !(directive[1] is >= 'A' and <= 'Z' or >= 'a' and <= 'z'));
    private static int Number(string directive, bool signed = false)
    {
        int start = 0;
        while (start < directive.Length && !(directive[start] is >= '0' and <= '9') && !(signed && directive[start] == '-'))
        {
            ++start;
        }

        return TextReader.ParseDecimal(ClassicText.EncodeWindows1252(directive[start..]));
    }
}
