using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void SinglePlayerReplayHostView() => SinglePlayerReplayHostView(false);
    private static void SinglePlayerReplayCompactHostView() => SinglePlayerReplayHostView(true);
    private static void SinglePlayerReplayHostView(bool compact)
    {
        using var source = new GeneratedOwnerFixture(4);
        var view = new SinglePlayerReplayView(new(4, 4), null);
        var captured = new List<SinglePlayerReplayView>();
        source.ReadView = () => new(view.Cursor, view.SelectedCity?.Slot);
        bool changedDuringStep = false;
        source.PrepareView = () =>
        {
            view = view with { Cursor = new(18, 12) };
            changedDuringStep |= captured[^1] != view;
        };
        using var game = source.Start()!;
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, clock,
            captureView: () => { captured.Add(view); return view; }, compactAdvances: compact);
        OwnedCommand(game, SinglePlayerSession.Advance);
        var automation = game.Bind(ControllerKind.Automation);
        var settler = automation.OwnUnits().Records.First(u => u.Type.Value == 0);
        view = view with { Cursor = settler.Position };
        var founded = DriveOwnedGame(game, automation, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
        Equal(CommandStatus.Completed, founded.Status);
        var city = automation.OwnCities().Records.Single();
        view = new(city.Position, new(city.Slot, city.Token));
        // Both typed and ordinary rejected replies, plus cancellation, retain their incoming view.
        Equal(false, game.Player.Reply(new(0), -1).Accepted);
        Equal(false, game.Player.Reply(new(0), -1, "unavailable").Accepted);
        Equal(false, game.Player.Cancel(new(0)).Accepted);
        var pending = automation.Submit(PlayerDialog.Request(ReplayMessage)); game.AdvanceOne();
        Equal(CommandStatus.AwaitingInteraction, automation.Result(pending.Correlation.Command)!.Status);
        view = view with { Cursor = new(6, 4) };
        clock.Advance(10); game.AdvanceOne();
        game.Player.Updates(); automation.Updates();
        Equal(true, game.RetireCommand(founded.Correlation.Command));
        OwnedCommand(game, SinglePlayerSession.EndTurn);
        OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(CoreSaveStatus.Success, game.SaveClassic("view.SAV", source.Storage));
        game.Revoke(automation.Identity); game.RequestStop(); OwnedCommand(game, SinglePlayerSession.Advance);
        var tape = RoundTripOwnerTape(recorder.Capture());
        Equal(true, changedDuringStep);
        var expandedViews = tape.Frames.SelectMany(frame => Enumerable.Repeat(frame.View,
            frame.Input is SinglePlayerReplayInput.AdvanceRun run ? run.Count : 1)).ToArray();
        Equal(captured.Count, expandedViews.Length);
        Equal(true, captured.SequenceEqual(expandedViews));
        if (compact)
        { Equal(true, tape.Frames.Any(frame => frame.Input is SinglePlayerReplayInput.AdvanceRun { Count: > 1 })); }
        Equal(true, tape.Frames.Any(frame => frame.View?.SelectedCity is not null));
        using var target = new GeneratedOwnerFixture(4);
        var restored = new SinglePlayerReplayView(new(0, 0), null);
        target.ReadView = () => new(restored.Cursor, restored.SelectedCity?.Slot);
        target.PrepareView = () => restored = restored with { Cursor = new(18, 12) };
        using var replayed = target.Start(999)!;
        int restores = 0;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage,
            new(() => restored, value => { restored = value; ++restores; }));
        Equal(expandedViews.Length, restores);
        Equal(true, replayed.Stopped);
        foreach (var (name, bytes) in source.Files) BytesEqual(bytes, target.Files[name]);
        Equal(source.Loaded!.GameplayRandom.Capture(), target.Loaded!.GameplayRandom.Capture());
        Equal(source.Loaded.PresentationRandom.Capture(), target.Loaded.PresentationRandom.Capture());
    }

    private static void SinglePlayerReplayHostViewFailures()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var view = new SinglePlayerReplayView(new(2, 2), null);
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, captureView: () => view);
        OwnedCommand(game, SinglePlayerSession.Advance);
        var tape = recorder.Capture();
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start()!)
        {
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage));
            // Missing host rejection occurred before attaching a recorder or executing an input.
            _ = replayed.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript);
            Equal(false, replayed.NeedsInput);
        }
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start()!)
        {
            var wrong = new SinglePlayerReplayView(new(0, 0), null);
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization,
                _ => target.Storage, new(() => wrong, _ => { })));
            Equal(false, replayed.NeedsInput);
        }
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start()!)
        {
            var mixed = tape with { Frames = new(tape.Frames.Select((frame, i) => i == 0 ? frame with { View = null } : frame)) };
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(mixed, replayed, ReplayOwnerInitialization,
                _ => target.Storage, new(() => view, value => view = value)));
        }
        foreach (bool throws in new[] { false, true })
        {
            using var target = new GeneratedOwnerFixture(); using var replayed = target.Start()!;
            var failed = replayed.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript,
                captureView: () => throws ? throw new IOException("Host view unavailable") : null!);
            Equal(CommandStatus.Completed, OwnedCommand(replayed, SinglePlayerSession.Advance).Status);
            Equal(true, replayed.NeedsInput);
            Throws<InvalidOperationException>(() => failed.Capture());
        }
    }

    private static void SinglePlayerReplayViewCodec()
    {
        var baseDocument = CodecDocument(new SinglePlayerReplayInput.Stop(), new SinglePlayerReplayInput.Stop());
        var first = new SinglePlayerReplayView(new(int.MinValue, int.MaxValue), new(new(ushort.MaxValue), new(uint.MaxValue)));
        var second = new SinglePlayerReplayView(new(0, -1), null);
        var document = baseDocument with
        {
            Tape = baseDocument.Tape with { Frames = new(baseDocument.Tape.Frames.Select((frame, i) => frame with { View = i == 0 ? first : second })) }
        };
        byte[] encoded = SinglePlayerReplayCodec.Encode(document);
        Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(encoded));
        BytesEqual(encoded, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(encoded)));
        Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(baseDocument).AsSpan(8)));
        int start = 16 + BinaryPrimitives.ReadInt32LittleEndian(encoded.AsSpan(12)) + 64 + 148 + 4;
        foreach (int position in new[] { start, start + 1 + 8 })
        {
            var changed = (byte[])encoded.Clone(); changed[position] = 2;
            SHA256.HashData(changed.AsSpan(0, changed.Length - 32)).CopyTo(changed, changed.Length - 32);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(changed));
        }
        var open = document with
        {
            Tape = document.Tape with
            {
                Frames = new(document.Tape.Frames.Select((frame, i) =>
                i == 0 ? frame with { View = first with { CityOpen = true } } : frame))
            }
        };
        byte[] extended = SinglePlayerReplayCodec.Encode(open);
        Equal(41u, BinaryPrimitives.ReadUInt32LittleEndian(extended.AsSpan(8)));
        Equal(open, SinglePlayerReplayCodec.Decode(extended));
        extended[start + 4] = 1;
        SHA256.HashData(extended.AsSpan(0, extended.Length - 32)).CopyTo(extended, extended.Length - 32);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(extended));

        var unsupported = (byte[])encoded.Clone(); unsupported[8] = 4;
        SHA256.HashData(unsupported.AsSpan(0, unsupported.Length - 32)).CopyTo(unsupported, unsupported.Length - 32);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(unsupported));
    }
}
