using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static GameplayBundle CustomFortressBundle(string advance = "advance.radio")
    {
        var document = BehaviorDocument();
        document["requirements"]!["terrain.fortress.technology"] = new JsonObject { ["knowsAdvance"] = advance };
        var input = BehaviorBundle(document); input.Custom(); return input.Load();
    }

    // M4a-01: actual F05/F06 owners install selected bindings; no nearby-file discovery.
    private static void SinglePlayerRuleSelection()
    {
        var bundle = CustomFortressBundle("authored.masonry");
        using var selected = new GeneratedOwnerFixture();
        var input = selected.Entry.Input; var advances = input.Definitions.Advances.ToArray();
        advances[47] = advances[47] with { Identity = new("authored.masonry", "Stonework") };
        selected.Entry.Input = input with { Definitions = input.Definitions with { Advances = new(advances) } };
        selected.Services = selected.Services with { Bundle = bundle };
        using var game = selected.Start()!;
        Equal(47, selected.Loaded!.Process.Rules.Definitions.Behaviors!.Requirements[0].Reference);
        Equal(true, game.RuleIdentity.CustomMode);
        Equal(bundle.SemanticSha256, game.RuleIdentity.GameplaySha256);
        Equal(bundle.BehaviorSha256, game.RuleIdentity.BehaviorSha256);
        Equal(game.RuleIdentity, GameRuleIdentityContent.Create(bundle, selected.Loaded.Process.Rules.Definitions));

        using var loaded = new LoadedOwnerFixture();
        loaded.Services = loaded.Services with { Bundle = CustomFortressBundle() };
        using var resumed = loaded.Load().Game!;
        Equal(AdvanceIds.Radio, loaded.Candidate!.Process.Rules.Definitions.Behaviors!.Requirements[0].Reference);
        Equal(true, resumed.RuleIdentity.CustomMode);

        using var fresh = new GeneratedOwnerFixture(); using var classic = fresh.Start()!;
        Equal(false, classic.RuleIdentity.CustomMode);
        Equal(AdvanceIds.Construction, fresh.Loaded!.Process.Rules.Definitions.Behaviors!.Requirements[0].Reference);
        Equal(false, classic.RuleIdentity.BindingSha256 == game.RuleIdentity.BindingSha256);
        // A new default game matches another cold default, independent of prior selection.
        using var cold = new GeneratedOwnerFixture(); using var coldGame = cold.Start()!;
        Equal(classic.RuleIdentity, coldGame.RuleIdentity);
        Equal(fresh.Loaded.GameplayRandom.Capture(), cold.Loaded!.GameplayRandom.Capture());
        Equal(SinglePlayerSnapshot.Capture(classic.Player), SinglePlayerSnapshot.Capture(coldGame.Player));
    }

    private static void SinglePlayerRuleCandidateFailure()
    {
        using var loaded = new LoadedOwnerFixture();
        var before = SinglePlayerSnapshot.Capture(loaded.Active.Player);
        var rules = loaded.Active.RuleIdentity;
        var random = loaded.Source.Loaded!.GameplayRandom.Capture();
        loaded.Services = loaded.Services with { Bundle = CustomFortressBundle("authored.missing") };
        ContentError("unresolved-reference", () => loaded.Load());
        Equal(before, SinglePlayerSnapshot.Capture(loaded.Active.Player));
        Equal(rules, loaded.Active.RuleIdentity);
        Equal(random, loaded.Source.Loaded.GameplayRandom.Capture());
        using var failed = new GeneratedOwnerFixture();
        failed.Services = failed.Services with { Bundle = loaded.Services.Bundle };
        ContentError("unresolved-reference", () => failed.Start());
        Equal(0, failed.ContentLoads); // Failure precedes gameplay/presentation construction.
        failed.Services = failed.Services with { Bundle = GameplayContent.Builtin };
        using var recovered = failed.Start()!;
        Equal(false, recovered.RuleIdentity.CustomMode);
        using var scenario = new LoadedOwnerFixture(); scenario.Scenario();
        scenario.Services = scenario.Services with { Bundle = CustomFortressBundle("authored.missing") };
        ContentError("unresolved-reference", () => scenario.Load());
        Equal(0, scenario.Parses); // Invalid rule references fail before scenario effects.
    }

    private static void SinglePlayerRuleReplayIdentity()
    {
        var bundle = CustomFortressBundle();
        using var source = new GeneratedOwnerFixture(); source.Services = source.Services with { Bundle = bundle };
        using var game = source.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var tape = RoundTripOwnerTape(recorder.Capture());
        Equal(GameRuleIdentityContent.Fingerprint(game.RuleIdentity), tape.RulesSha256);
        using var target = new GeneratedOwnerFixture(); target.Services = target.Services with { Bundle = bundle };
        using var replayed = target.Start()!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage);
        Equal(source.Loaded!.GameplayRandom.Capture(), target.Loaded!.GameplayRandom.Capture());
        Equal(SinglePlayerSnapshot.Capture(game.Player), SinglePlayerSnapshot.Capture(replayed.Player));
        foreach (var changed in new[] { GameplayContent.Builtin, CustomFortressBundle("advance.railroad"), bundle })
        {
            using var mismatch = new GeneratedOwnerFixture(); mismatch.Services = mismatch.Services with { Bundle = changed };
            if (changed == bundle)
            {
                var input = mismatch.Entry.Input; var advances = input.Definitions.Advances.ToArray();
                advances[47] = advances[47] with { Identity = new("authored.changed", "Changed content") };
                mismatch.Entry.Input = input with { Definitions = input.Definitions with { Advances = new(advances) } };
            }
            using var other = mismatch.Start()!;
            var before = SinglePlayerSnapshot.Capture(other.Player);
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape, other, ReplayOwnerInitialization, _ => mismatch.Storage));
            Equal(before, SinglePlayerSnapshot.Capture(other.Player));
            _ = other.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript); // No recorder was attached on rejection.
        }
        using var missing = new GeneratedOwnerFixture(); using var missingGame = missing.Start()!;
        Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { RulesSha256 = null }, missingGame,
            ReplayOwnerInitialization, _ => missing.Storage));
    }

    private static void SinglePlayerRuleReplayCodec()
    {
        var old = CodecDocument(new SinglePlayerReplayInput.Stop());
        var document = old with { Tape = old.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document);
        Equal(4u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes));
        Equal(old, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(old)));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Tape = document.Tape with { RulesSha256 = "invalid" } }));
        bytes[8] = 3;
        SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(bytes));
    }
}
