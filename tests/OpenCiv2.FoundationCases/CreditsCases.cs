using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P10 §16, native documents §6.4 / Appendix A. Authored contract fixtures.
    private static JsonObject CreditsInput() => JsonNode.Parse("""
        {"format":"openciv2-documents/1","locale":"en","briefings":[],"credits":[
        {"id":"base","blocks":[{"kind":"heading","text":"Independent authors"},{"kind":"blank"},
        {"kind":"text","text":"  Literal ^ %STRING0 世界\n"},{"kind":"text","text":""},{"kind":"text","text":""}]},
        {"id":"multiplayer","blocks":[]},{"id":"fantastic-worlds","blocks":[{"kind":"heading","text":""}]},
        {"id":"scenarios","blocks":[{"kind":"text","text":"Scenario creators"}]},
        {"id":"pack.credits","blocks":[{"kind":"text","text":"Pack authors"}]}]}
        """)!.AsObject();
    private static void SetCredits(PackInput pack, JsonObject document) =>
        pack.Manifest["files"]!["documents"]![document["locale"]!.GetValue<string>()] = pack.Source("documents." + document["locale"]!.GetValue<string>() + ".json", document.ToJsonString());
    private static void NativeCreditsAdmission()
    {
        var input = CreditsInput(); var pack = new PackInput(); SetCredits(pack, input);
        var credits = new NativeCreditsContent(ContentPacks.Resolve(pack.Mount()));
        Equal(5, credits.Entries.Count); Equal(5, credits.Find("base")!.Blocks.Count);
        Equal("  Literal ^ %STRING0 世界\n", credits.Find("base")!.Blocks[2].Text);
        Equal(CreditBlockKind.Blank, credits.Find("base")!.Blocks[1].Kind);
        Equal(0, credits.Find("multiplayer")!.Blocks.Count); Equal(null, credits.Find("missing"));
        void Reject(Action<JsonObject> change)
        {
            var bad = CreditsInput(); change(bad); var source = new PackInput(); SetCredits(source, bad);
            ContentError("invalid-content", () => new NativeCreditsContent(ContentPacks.Resolve(source.Mount())));
        }
        Reject(d => d["credits"]![1]!["id"] = "base");
        Reject(d => d["credits"]![0]!["id"] = "Bad ID");
        Reject(d => d["credits"]![0]!["blocks"]![0]!["kind"] = "Heading");
        Reject(d => d["credits"]![0]!["blocks"]![0]!["text"] = null);
        Reject(d => d["credits"]![0]!["blocks"]![1]!["text"] = "ignored?");
        Reject(d => d["credits"]![0]!["blocks"]![0]!["effect"] = "run");
        Reject(d => d["credits"]![0]!.AsObject().Remove("blocks"));
        Reject(d => d["credits"] = new JsonObject());
        Reject(d => d["briefings"] = false);
        Reject(d => d["extra"] = true);
        Equal(5, credits.Entries.Count); // Failed replacement cannot affect the prior value.
    }
    private static void NativeCreditsArchive()
    {
        var pack = new PackInput(); SetCredits(pack, CreditsInput());
        foreach (string kind in ContentPacks.LocalizedComponents) pack.Document(kind, "fr", kind + ".fr.json", "French");
        var french = CreditsInput(); french["locale"] = "fr"; french["credits"]![0]!["blocks"]![0]!["text"] = "Auteurs";
        SetCredits(pack, french);
        var archive = ContentArchive.Capture(pack.Mount(), requestedLocale: "fr");
        pack.Files.Clear();
        var credits = new NativeCreditsContent(archive.Load());
        Equal("Auteurs", credits.Find("base")!.Blocks[0].Text); Equal("documents.fr.json", credits.Source.Receipt.Path);
        var image = ContentArchiveCodec.Encode(archive);
        Sequence(credits.Entries, new NativeCreditsContent(ContentArchiveCodec.Decode(image).Load()).Entries);
    }
    private static void ClassicCreditsGrammar()
    {
        var input = new ClassicTextInput(); input.Directories.Extension = "FRE";
        input.Files["scenario/CREDITS.FRE"] = "@CREDITS\r\n  ^Café  \r\n\r\n^^literal\n;literal, %STRING0\nrepeat\nrepeat\n @NEXT\nignored\n";
        input.Files["scenario/MPCREDITS.FRE"] = "@OTHER\nunused\n";
        input.Files["home/MPCREDITS.FRE"] = "@CREDITS\nHome multiplayer";
        input.Files["home/FCREDITS.FRE"] = "@CREDITS\n@END\n";
        input.Files["home/SC.TXT"] = "@CREDITS\nNot scenarios\n";
        using var reader = input.Reader();
        var baseCredits = ClassicCreditsText.Read(reader, "base")!;
        Sequence(new[] { "Café", "", "^literal", ";literal, %STRING0", "repeat", "repeat" }, baseCredits.Blocks.Select(b => b.Text));
        Sequence(new[] { CreditBlockKind.Heading, CreditBlockKind.Blank, CreditBlockKind.Heading, CreditBlockKind.Text, CreditBlockKind.Text, CreditBlockKind.Text }, baseCredits.Blocks.Select(b => b.Kind));
        Equal(false, reader.IsOpen); Equal("caller", input.Directories.Working); Equal("scenario", input.Directories.Search);
        Equal("Home multiplayer", ClassicCreditsText.Read(reader, "multiplayer")!.Blocks.Single().Text);
        Equal(0, ClassicCreditsText.Read(reader, "fantastic-worlds")!.Blocks.Count);
        Equal(null, ClassicCreditsText.Read(reader, "scenarios"));
        Throws<ArgumentOutOfRangeException>(() => ClassicCreditsText.Read(reader, "openciv2"));
        input.Files["scenario/SCREDITS.FRE"] = "@CREDITS\n" + new string('x', 254) + "Z\n";
        Sequence(new[] { new string('x', 254), "Z" }, ClassicCreditsText.Read(reader, "scenarios")!.Blocks.Select(b => b.Text));
    }
    private static void ClassicCreditsFailures()
    {
        foreach (string body in new[] { string.Concat(Enumerable.Repeat("\n", ClassicCreditsText.MaximumLines + 1)), new string('x', ClassicCreditsText.MaximumCharacters + 1) })
        {
            var input = new ClassicTextInput(); input.Files["scenario/CREDITS.TXT"] = "@CREDITS\n" + body;
            using var reader = input.Reader(); Throws<InvalidDataException>(() => ClassicCreditsText.Read(reader, "base")); Equal(false, reader.IsOpen);
        }
        var failed = new ClassicTextInput(); failed.Files["scenario/CREDITS.TXT"] = "@CREDITS\nText\n";
        var trace = new TextTrace(); failed.Traces["scenario/CREDITS.TXT"] = trace;
        trace.OnRead = () => { if (trace.Reads == 2) trace.Override = new(TextReadStatus.Failure, new([])); };
        using var bad = failed.Reader(); Throws<InvalidDataException>(() => ClassicCreditsText.Read(bad, "base")); Equal(false, bad.IsOpen); Equal(1, trace.Closes);
    }
    public static void WithNativeCreditsOwner(Action<SinglePlayerGame, SessionRuntime> action)
    {
        using var f = new LoadedOwnerFixture();
        var selection = NativeOwnerSelection(f, [], configure: pack => SetCredits(pack, CreditsInput()));
        using var game = StartNativeOwner(f, selection);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        action(game, f.Candidate!);
    }
    private static void CreditsOwnerContext()
    {
        WithOrdinaryOwner((game, runtime) => Check(game, runtime, false));
        WithNativeCreditsOwner((game, runtime) =>
        {
            Check(game, runtime, true);
            var before = game.PrepareCredits()!;
            var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
            WithRestoredNativeOwnerState(saved, (restored, target) =>
            {
                Check(restored.Game, target, true);
                Sequence(before.Native!.Entries, restored.Game.PrepareCredits()!.Native!.Entries);
            });
        });
        static void Check(SinglePlayerGame game, SessionRuntime runtime, bool native)
        {
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var gameplay = runtime.GameplayRandom.Capture(); var random = runtime.PresentationRandom.Capture();
            for (int i = 0; i < 3; ++i)
            {
                var context = game.PrepareCredits()!; Equal(game.Player.Identity, context.Observer); Equal(native, context.Native is not null);
                if (native) { Equal("Independent authors", context.Native!.Find("base")!.Blocks[0].Text); }
            }
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            Equal(gameplay, runtime.GameplayRandom.Capture()); Equal(random, runtime.PresentationRandom.Capture());
        }
    }
    private static void CreditsHotseatContext()
    {
        using var f = new HotseatOwnerFixture(); var game = f.Start()!;
        Equal(null, game.PrepareCredits()); PumpHotseatOwner(game, () => game.CanSave);
        Equal(1, game.PrepareCredits()!.Observer.Observer.Value);
        f.Concealing = () => Equal(null, game.PrepareCredits());
        var password = game.BeginPasswordChange(); Equal(null, game.PrepareCredits());
        game.AnswerPasswordChange(password, false);
        _ = game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        Equal(2, game.PrepareCredits()!.Observer.Observer.Value);
        game.Dispose(); Throws<ObjectDisposedException>(() => game.PrepareCredits());
    }
}
