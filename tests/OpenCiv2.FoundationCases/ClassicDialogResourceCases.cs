using OpenCiv2.Base;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P04 §5 and F03 lookup, independently authored source text.
    private static (ClassicDialogContent? Content, ClassicTextInput Input) DialogResource(string body,
        int choice = 0, string? optional = null, bool blanks = false, ClassicDialogContent? append = null)
    {
        var input = new ClassicTextInput(); input.Files["scenario/BRIEF.TXT"] = "@SCENARIO\n" + body;
        using var reader = input.Reader();
        var result = new ClassicDialogResource(reader).Read("BRIEF", "SCENARIO", ExpansionParameters(), choice, optional, blanks, append: append);
        Equal(false, reader.IsOpen); return (result, input);
    }
    private static void ClassicDialogStates()
    {
        var result = DialogResource("@TiTlE =Campaign %STRING0\nOpening %NUMBER0\n\nFirst\nSecond\n\nIgnored\n").Content!;
        Equal("Campaign alpha", result.Title); Sequence(new[] { "Opening 42" }, result.Text);
        Sequence(new[] { new ClassicDialogOption(0, "First"), new ClassicDialogOption(1, "Second") }, result.Options);
        Equal(0, result.Edits.Count); Equal(0, result.Choice);
        var transitions = DialogResource("A\n@options\nOne\n@TEXT\nB\n@PROMPT\nTwo\n@@unknown\nThree\n@unknown\nIgnored\n").Content!;
        Sequence(new[] { "A", "B" }, transitions.Text);
        Sequence(new[] { "One", "Two", "Three" }, transitions.Options.Select(o => o.Text));
        Sequence(new[] { 0, 1, 2 }, transitions.Options.Select(o => o.Value));
        Equal(0, DialogResource("@prompt\nUnreachable\n").Content!.Text.Count);
        var blanks = DialogResource("\nA\n\n@OPTIONS\n\nOne\n\n", blanks: true).Content!;
        Sequence(new[] { "", "A", "", "", "" }, blanks.Text); Equal("One", blanks.Options.Single().Text);
    }
    private static void ClassicDialogDirectives()
    {
        var result = DialogResource("""
            @WIDTH=-250
            @HEIGHT abc 80
            @COLUMNS=2
            @LISTBOX=0
            @SMALLFONT
            @X=-12
            @y +4
            @DEFAULT=2
            @LENGTH=9
            @CHECKBO-other
            @SYSTEManything
            @BUTTON=%STRING1
            @TITLE no separator
            @OPTIONS
            Zero
            One
            Two
            """ + "\n").Content!;
        Equal("", result.Title); Equal(2, result.Choice); Equal(true, result.Checkboxes); Equal(true, result.Cancel); Equal(true, result.SystemList);
        Sequence(new[] { "%NUMBER0" }, result.Buttons);
        Sequence(new[] { new ClassicDialogHint("width", 250), new("height", 80), new("columns", 2), new("listbox", 16), new("smallfont", 1), new("x", -12), new("y", 4) }, result.Hints);
        Equal(7, DialogResource("@DEFAULT=2\n@LENGTH=9\n", choice: 7).Content!.Choice);
        Equal(3, DialogResource("@LENGTH=3\n@DEFAULT=2\n").Content!.Choice);
        Equal(0, DialogResource("@Xylophone=9\nUnreachable\n").Content!.Text.Count);
        Equal(0, DialogResource("@WIDTH=-\n").Content!.Hints.Single().Value);
    }
    private static void ClassicDialogEdits()
    {
        var result = DialogResource("@LENGTH=23\n@DEFAULT=%STRING0\n@OPTIONS\nName %NUMBER0\nNext\n", optional: "").Content!;
        Sequence(new[] { new ClassicDialogEdit("Name 42", "%STRING0", 23), new("Next", "%NUMBER0", 23) }, result.Edits);
        Equal(0, result.Options.Count);
        Equal("supplied", DialogResource("@DEFAULT=ignored\n@OPTIONS\nName\n", optional: "supplied").Content!.Edits.Single().Default);
        Equal(5, DialogResource("@OPTIONS\nName\n", optional: "").Content!.Edits.Single().MaximumLength);
        Equal("last", DialogResource("@DEFAULT=first\n@DEFAULT=last\n@OPTIONS\nName\n", optional: "").Content!.Edits.Single().Default);
        Throws<InvalidDataException>(() => DialogResource("@OPTIONS\n" + string.Join('\n', Enumerable.Repeat("Field", 12)) + "\n", optional: ""));
    }
    private static void ClassicDialogLookupAndAppend()
    {
        var input = new ClassicTextInput(); input.Files["scenario/BRIEF.TXT"] = "@OTHER\nWrong\n";
        input.Files["home/BRIEF.TXT"] = "@SCENARIO\n@TITLE=Fallback\nAuthored home text\n";
        using var reader = input.Reader(); var parser = new ClassicDialogResource(reader);
        var found = parser.Read("BRIEF", "SCENARIO", new())!;
        Equal("Fallback", found.Title); Equal("Authored home text", found.Text.Single()); Equal(false, reader.IsOpen);
        var appended = DialogResource("More %STRING0\n@OPTIONS\nNew option\n", append: found).Content!;
        Sequence(new[] { "Authored home text", "More alpha" }, appended.Text); Equal("Fallback", appended.Title);
        Equal(1, found.Text.Count); Equal(0, found.Options.Count); Equal(1, appended.Options.Count);
        Equal(null, parser.Read("MISSING", "SCENARIO", new(), append: found)); Equal(false, reader.IsOpen);
        input.Files["scenario/BRIEF.TXT"] = "@SCENARIO\n%STRING12\n";
        Throws<InvalidDataException>(() => parser.Read("BRIEF", "SCENARIO", new())); Equal(false, reader.IsOpen);
        Equal(1, found.Text.Count);
    }
}
