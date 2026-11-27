using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static SinglePlayerGame LoadRuleCandidate(LoadedOwnerFixture fixture, byte[] bytes, ulong identity = 950)
    {
        var loaded = SinglePlayerGame.LoadContinuation(new(identity), new(123, 456),
            PreferenceFiles.Capture(fixture.Source.Entry.Runtime.Process), "C:\\saves\\resume.oc2save", bytes,
            fixture.Services, "rule-owner");
        Equal(CoreLoadStatus.Success, loaded.Status); return loaded.Game!;
    }

    // M4a-01: source receipts and exact bytes survive independently of nearby content.
    private static void RuleContinuationSourceAdmission()
    {
        var builtin = GameplayContent.Builtin;
        Equal(builtin, builtin.Archive!.Load()); Equal(6, builtin.Archive.Resources.Count);
        var bundle = CustomFortressBundle(); Equal(bundle, bundle.Archive!.Load());
        using (var missing = new GeneratedOwnerFixture())
        {
            missing.Services = missing.Services with { Bundle = bundle with { Archive = null } };
            Throws<InvalidDataException>(() => missing.Start()); Equal(0, missing.ContentLoads);
        }
        ContentError("unused-source", () => (bundle.Archive with
        { Resources = new(bundle.Archive.Resources.Concat([new GameplayResource("nearby.lua", "nearby", new([1]))])) }).Load());
        ContentError("source-error", () => (bundle.Archive with { Resources = new(bundle.Archive.Resources.Skip(1)) }).Load());
        ContentError("duplicate-source", () => (bundle.Archive with
        { Resources = new(bundle.Archive.Resources.Concat([bundle.Archive.Resources[0]])) }).Load());

        using var fixture = new GeneratedOwnerFixture(4); fixture.Services = fixture.Services with { Bundle = bundle };
        using var owner = fixture.Start()!; OwnedCommand(owner, SinglePlayerSession.Advance);
        Equal(CoreSaveStatus.Success, owner.SaveContinuation("source.oc2save", fixture.Storage));
        var bytes = fixture.Files["source.oc2save"];
        var saved = RuleContinuationCodec.Decode(bytes);
        Equal(owner.RuleIdentity, saved.Identity); Equal(bundle, saved.Bundle);
        BytesEqual(bytes, RuleContinuationCodec.Encode(saved.Identity, saved.Bundle, saved.ClassicSave.ToArray()));
        Throws<InvalidDataException>(() => RuleContinuationCodec.Encode(saved.Identity with { BehaviorSha256 = ReplayScript }, bundle, saved.ClassicSave.ToArray()));
        Throws<InvalidDataException>(() => RuleContinuationCodec.Encode(saved.Identity, bundle with { Archive = null }, saved.ClassicSave.ToArray()));
        Throws<ArgumentException>(() => owner.SaveContinuation("misleading.SAV", fixture.Storage));
        foreach (var broken in new[] { bytes[..^1], new byte[60], bytes.Select((b, i) => i == 50 ? (byte)(b ^ 1) : b).ToArray() })
            Throws<InvalidDataException>(() => RuleContinuationCodec.Decode(broken));
        var length = (byte[])bytes.Clone(); BinaryPrimitives.WriteInt32LittleEndian(length.AsSpan(8), int.MaxValue);
        SHA256.HashData(length.AsSpan(0, length.Length - 32)).CopyTo(length, length.Length - 32);
        Throws<InvalidDataException>(() => RuleContinuationCodec.Decode(length));
        var badSource = (byte[])bytes.Clone();
        int body = 12 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8));
        int manifestLength = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(body));
        // Damage a selected component but recompute the outer digest: manifest hashes still reject it.
        int resource = body + 4 + manifestLength + 4;
        resource += 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(resource));
        resource += 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(resource));
        badSource[resource + 4] ^= 1;
        SHA256.HashData(badSource.AsSpan(0, badSource.Length - 32)).CopyTo(badSource, badSource.Length - 32);
        ContentError("hash-mismatch", () => RuleContinuationCodec.Decode(badSource));
    }

    private static void RuleContinuationOwnerRoundTrip()
    {
        var bundle = CustomFortressBundle();
        using var source = new GeneratedOwnerFixture(4); source.Services = source.Services with { Bundle = bundle };
        using var game = source.Start()!; OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(true, source.Files.Keys.Any(path => path.EndsWith(".oc2save", StringComparison.Ordinal)));
        Equal(false, source.Files.Keys.Any(path => path.EndsWith(".SAV", StringComparison.OrdinalIgnoreCase)));
        string current = source.Files.Keys.Single(); byte[] firstAuto = source.Files[current];
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        BytesEqual(firstAuto, source.Files[current[..^8] + "2.oc2save"]);
        foreach (var autosave in source.Files.Values) Equal(game.RuleIdentity, RuleContinuationCodec.Decode(autosave).Identity);
        Equal(CoreSaveStatus.Success, game.SaveContinuation("custom.oc2save", source.Storage));
        Equal(CoreSaveStatus.Success, game.SaveClassic("explicit-recovery.SAV", source.Storage));
        var saved = RuleContinuationCodec.Decode(source.Files["custom.oc2save"]);
        BytesEqual(source.Files["explicit-recovery.SAV"], saved.ClassicSave.ToArray());
        using var loaded = new LoadedOwnerFixture();
        var previous = SinglePlayerSnapshot.Capture(loaded.Active.Player);
        using var resumed = LoadRuleCandidate(loaded, source.Files["custom.oc2save"]);
        Equal(game.RuleIdentity, resumed.RuleIdentity);
        Equal(0, loaded.Reads); // The selected capsule supplies bytes; no second save lookup.
        Equal(false, resumed.Ready);
        OwnedCommand(resumed, SinglePlayerSession.Advance); Equal(true, resumed.Ready);
        Equal(source.Loaded!.World.Globals.Turn, loaded.Candidate!.World.Globals.Turn);
        Equal(source.Loaded.World.Civilizations[4].Gold, loaded.Candidate.World.Civilizations[4].Gold);
        Equal(previous, SinglePlayerSnapshot.Capture(loaded.Active.Player));
        Equal(CoreSaveStatus.Success, resumed.SaveContinuation("continued.oc2save", loaded.Source.Storage));
        Equal(saved.Bundle, RuleContinuationCodec.Decode(loaded.Source.Files["continued.oc2save"]).Bundle);
        using var mismatch = new LoadedOwnerFixture(); var input = mismatch.Source.Entry.Input;
        var improvements = input.Definitions.Improvements.ToArray();
        improvements[1] = improvements[1] with { CostRows = (byte)(improvements[1].CostRows + 1) };
        mismatch.Source.Entry.Input = input with { Definitions = input.Definitions with { Improvements = new(improvements) } };
        var active = SinglePlayerSnapshot.Capture(mismatch.Active.Player); int loads = mismatch.Source.ContentLoads;
        Throws<InvalidDataException>(() => LoadRuleCandidate(mismatch, source.Files["custom.oc2save"]));
        Equal(loads, mismatch.Source.ContentLoads); Equal(0, mismatch.Parses); Equal(0, mismatch.Music);
        Equal(active, SinglePlayerSnapshot.Capture(mismatch.Active.Player));
        using var scenario = new LoadedOwnerFixture(); scenario.Scenario();
        var bad = RuleContinuationCodec.Encode(game.RuleIdentity, bundle, scenario.Bytes);
        Throws<NotSupportedException>(() => LoadRuleCandidate(scenario, bad)); Equal(0, scenario.Parses);
        using var events = new LoadedOwnerFixture();
        var eventOnly = ClassicFiles.EncodeStoredSave(ClassicFiles.DecodeStoredSave(saved.ClassicSave.ToArray()) with { Events = new([]) });
        Throws<NotSupportedException>(() => LoadRuleCandidate(events, RuleContinuationCodec.Encode(game.RuleIdentity, bundle, eventOnly)));
        Equal(0, events.Parses);
        using var classicScenario = scenario.Load().Game!; OwnedCommand(classicScenario, SinglePlayerSession.Advance);
        Throws<NotSupportedException>(() => classicScenario.SaveContinuation("scenario.oc2save", scenario.Source.Storage));
    }

    private static void RuleContinuationReplayAndFailures()
    {
        var bundle = CustomFortressBundle();
        using var source = new GeneratedOwnerFixture(); source.Services = source.Services with { Bundle = bundle };
        using var game = source.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(CoreSaveStatus.Output, game.SaveContinuation("missing.oc2save", new CallbackStorage()));
        int writes = 0, closes = 0;
        var failure = new CallbackStorage { ReplaceFile = _ => new CallbackOutput(_ => { ++writes; return true; }, () => { ++closes; return false; }) };
        Equal(CoreSaveStatus.Output, game.SaveContinuation("close.oc2save", failure)); Equal(1, writes); Equal(1, closes);
        var shortWrite = new CallbackStorage { ReplaceFile = _ => new CallbackOutput(_ => false, () => true) };
        Equal(CoreSaveStatus.Output, game.SaveContinuation("write.oc2save", shortWrite));
        Equal(CoreSaveStatus.Success, game.SaveContinuation("custom.oc2save", source.Storage));
        Equal(CoreSaveStatus.Success, game.SaveClassic("explicit.SAV", source.Storage));
        var tape = RoundTripOwnerTape(recorder.Capture());
        var saves = tape.Frames.Select(frame => frame.Input).OfType<SinglePlayerReplayInput.Save>().ToArray();
        Equal(5, saves.Length); Equal(true, saves[0].RuleContinuation); Equal(null, saves[0].AttemptedSha256);
        Equal(true, saves[1].AttemptedSha256 is not null); Equal(true, saves[2].AttemptedSha256 is not null);
        Equal(false, saves[4].RuleContinuation);
        using var target = new GeneratedOwnerFixture(); target.Services = target.Services with { Bundle = bundle };
        using var replayed = target.Start()!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization,
            path => path == "missing.oc2save" ? new CallbackStorage() : path == "close.oc2save" ? failure : path == "write.oc2save" ? shortWrite : target.Storage);
        foreach (var (path, bytes) in source.Files) BytesEqual(bytes, target.Files[path]);

        using var loaded = new LoadedOwnerFixture(); using var resumed = LoadRuleCandidate(loaded, source.Files["custom.oc2save"]);
        var resumeRecorder = resumed.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(resumed, SinglePlayerSession.Advance); OwnedCommand(resumed, SinglePlayerSession.Advance);
        OwnedCommand(resumed, SinglePlayerSession.EndTurn); OwnedCommand(resumed, SinglePlayerSession.Advance);
        Equal(CoreSaveStatus.Success, resumed.SaveContinuation("after-turn.oc2save", loaded.Source.Storage));
        using var again = new LoadedOwnerFixture(); using var repeated = LoadRuleCandidate(again, source.Files["custom.oc2save"]);
        SinglePlayerReplay.Run(RoundTripOwnerTape(resumeRecorder.Capture()), repeated, ReplayOwnerInitialization, _ => again.Source.Storage);
        BytesEqual(loaded.Source.Files["after-turn.oc2save"], again.Source.Files["after-turn.oc2save"]);
    }

    private static void RuleContinuationReplayCodec()
    {
        var document = CodecDocument(new SinglePlayerReplayInput.Save("selected.oc2save", ReplaySaveStatus.Output, null)
        { RuleContinuation = true });
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document));
        document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document);
        Equal(5u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes));
        int kind = 16 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12)) + 96 + 148 + 4 + 2;
        bytes[kind] = 2;
        SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(bytes));
    }
}
