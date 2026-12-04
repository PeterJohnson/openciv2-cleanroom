using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void ClassicThroneTextGrammar()
    {
        var input = new ClassicTextInput(); input.Directories.Extension = "FRE";
        input.Files["scenario/GAME.FRE"] = "@THRONE\r\n  Café, ^ %STRING0  \r\n\r\n;literal\n@END\n";
        input.Files["home/GAME.FRE"] = "@THRONE\nHome introduction\n@ADDTOTHRONE\nChoose, literally\n@END\n";
        using var reader = input.Reader(); var text = ClassicThroneText.Read(reader, "GAME");
        Equal("Café, ^ %STRING0  ;literal ", text.Introduction);
        Equal("Choose, literally ", text.Selection); Equal(false, reader.IsOpen);
        Equal("caller", input.Directories.Working); Equal("scenario", input.Directories.Search);
        input.Files["scenario/GAME.FRE"] = "@THRONE\n@END\n@ADDTOTHRONE\n" + new string('a', 254) + "Z\n@END\n";
        text = ClassicThroneText.Read(reader, "GAME");
        Equal("", text.Introduction); Equal(new string('a', 254) + " Z ", text.Selection);
        input.Files.Clear(); text = ClassicThroneText.Read(reader, "GAME");
        Equal(null, text.Introduction); Equal(null, text.Selection);
    }

    private static void ClassicThroneTextFailure()
    {
        foreach (string body in new[] { "@THRONE\nNo terminator", "@THRONE\n@END\n@ADDTOTHRONE\nNo terminator",
            "@THRONE\n" + new string('x', ClassicThroneText.MaxCharacters + 1) + "\n@END\n" })
        {
            var input = new ClassicTextInput(); input.Files["scenario/GAME.TXT"] = body;
            using var reader = input.Reader(); Throws<InvalidDataException>(() => ClassicThroneText.Read(reader, "GAME"));
            Equal(false, reader.IsOpen); Equal("caller", input.Directories.Working); Equal("scenario", input.Directories.Search);
        }
        var failed = new ClassicTextInput(); failed.Files["scenario/GAME.TXT"] = "@THRONE\nText\n@END\n";
        var trace = new TextTrace(); failed.Traces["scenario/GAME.TXT"] = trace;
        trace.OnRead = () => { if (trace.Reads == 2) trace.Override = new(TextReadStatus.Failure, new([])); };
        using var bad = failed.Reader(); Throws<InvalidDataException>(() => ClassicThroneText.Read(bad, "GAME"));
        Equal(false, bad.IsOpen); Equal(1, trace.Closes);
    }

    private static void ThroneAuthoredPrivateOperation()
    {
        foreach (int exit in new[] { 0, 1, 2 })
        {
            bool cancel = exit != 0;
            var f = new ThroneFixture(); int reads = 0; var effects = new List<string>();
            var context = OutcomeContext(f.Data, effects);
            using var operation = new ThroneProgressOperation(_ => new(7), () => { ++reads; return new("Intro ^ %STRING0", "Pick, literally"); });
            var first = operation.Resume(context, new());
            Equal("Throne room\nIntro ^ %STRING0\n\nPick, literally", first.Interaction!.Prompt);
            Equal(new ParticipantId(7), first.Interaction.Recipient); Equal(1, reads);
            Equal(first.Interaction.Prompt, operation.Resume(context, new()).Interaction!.Prompt);
            Equal(first.Interaction.Prompt, operation.Resume(context, new(OperationInputKind.Choice, 100)).Interaction!.Prompt);
            Equal(1, reads); Equal((short)1, f.World.Civilizations[1].ThroneRoomUpgrades);
            var done = operation.Resume(context, new(exit == 1 ? OperationInputKind.Cancel : OperationInputKind.Choice, exit == 2 ? -1 : 0));
            Equal(exit == 1 ? CommandStatus.Cancelled : CommandStatus.Completed, done.Status);
            Equal((byte)(cancel ? 0 : 1), f.World.Civilizations[1].ThroneRoom[0]);
            Equal(done, operation.Resume(context, new())); Equal(1, reads);
        }
        var failure = new ThroneFixture(); using var broken = new ThroneProgressOperation(_ => new(7), () => throw new InvalidDataException("Bad text"));
        Throws<InvalidDataException>(() => broken.Resume(OutcomeContext(failure.Data), new()));
        Equal((short)1, failure.World.Civilizations[1].ThroneRoomUpgrades); Equal((byte)0, failure.World.Civilizations[1].ThroneRoom[0]);
        Throws<InvalidOperationException>(() => broken.Resume(OutcomeContext(failure.Data), new()));
    }

    private static void ThroneAuthoredGlobalOperation()
    {
        foreach (bool decline in new[] { false, true })
        {
            var f = new GlobalTurnFixture(); f.Palace(); int reads = 0;
            using var op = new GlobalTurnOperation(f.Begin(), _ => new(1), throneContent: () => { ++reads; return new("Global intro", "Global selection"); });
            var context = OutcomeContext(f.Data);
            var first = op.Resume(context, new()); Equal("Throne room\nGlobal intro\n\nGlobal selection", first.Interaction!.Prompt);
            Equal(true, first.Interaction.Choices.Contains(-1));
            Equal(first.Interaction.Prompt, op.Resume(context, new()).Interaction!.Prompt); Equal(1, reads);
            var next = op.Resume(context, new(OperationInputKind.Choice, decline ? -1 : 0));
            for (int i = 0; i < 50 && !next.Status.Terminal(); ++i) next = op.Resume(context, new());
            Equal(CommandStatus.Completed, next.Status); Equal((byte)(decline ? 0 : 1), f.World.Civilizations[1].ThroneRoom[0]);
            Equal((short)3, f.World.Globals.Turn); Equal(1, reads);
        }
    }

    public static void WithThroneReadyOwner(Action<SinglePlayerGame, SessionRuntime> action)
    {
        using var f = new LoadedOwnerFixture(); var game = f.Active; var runtime = f.Source.Loaded!;
        PrepareThroneOwner(game, runtime); action(game, runtime);
    }

    private static void PrepareThroneOwner(SinglePlayerGame game, SessionRuntime runtime)
    {
        var settler = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))]))).Status);
        int actor = game.Player.Identity.Observer.Value;
        runtime.World.Globals.Turn = 2; runtime.World.Globals.GameOptions.Throne = true;
        runtime.World.Globals.NextHistoryTurn = short.MaxValue;
        runtime.World.Civilizations[actor].FutureTechs = 100;
        runtime.World.Civilizations[actor].ThroneRoomUpgrades = 0;
    }
}
