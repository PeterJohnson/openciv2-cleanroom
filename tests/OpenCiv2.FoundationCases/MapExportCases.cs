using System.Buffers.Binary;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // F06 §4: trusted raw-map export does not run the game/scenario save preparation.
    private static void MapExportOwner()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int failure in Enumerable.Range(0, 4))
                WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                {
                    int opens = 0, closes = 0; List<byte> bytes = [];
                    var storage = new CallbackStorage
                    {
                        ReplaceFile = path =>
                    {
                        Equal("map.MP", path); ++opens;
                        return failure == 1 ? null : new CallbackOutput(data => { bytes.AddRange(data.ToArray()); return failure != 2; },
                            () => { ++closes; return failure != 3; });
                    }
                    };
                    Throws<InvalidOperationException>(() => game.ExportMap("map.MP", storage)); Equal(0, opens);
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                    var revision = game.Editor.InspectScenario()!.Revision;
                    Equal(failure == 0 ? CoreSaveStatus.Success : CoreSaveStatus.Output, game.ExportMap("map.MP", storage));
                    Equal(1, opens); Equal(failure == 1 ? 0 : 1, closes);
                    BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
                    Equal(random, runtime.GameplayRandom.Capture()); Equal(cosmetic, runtime.PresentationRandom.Capture());
                    Equal(revision, game.Editor.InspectScenario()!.Revision);
                    if (failure == 0)
                    {
                        var saved = ClassicFiles.DecodeRawMap(bytes.ToArray());
                        Equal(98 + 6 * runtime.World.Map.Geometry.Area, bytes.Count);
                        Equal(runtime.World.Map.Geometry.Width, (int)saved.Header.Width);
                        Equal(runtime.World.Map.PatternSeed, saved.Header.Seed);
                        Equal(runtime.World.Map.StoredTopology, saved.Header.Topology);
                        Equal(true, saved.StartX.All(x => x == -1) && saved.StartY.All(y => y == -1));
                        BytesEqual(bytes.ToArray(), ClassicFiles.EncodeRawMap(saved));
                        var opaque = RecordCompatibility.Find(runtime.World.Lifetime)?.Map;
                        for (int i = 0; i < saved.Tiles.Count; ++i)
                            Equal(opaque is not null && opaque.BelongsTo(runtime.World.Map) ? opaque.Export(runtime.World.Map, i)
                                : StateConversion.ToStored(runtime.World.Map.Tiles[i]), saved.Tiles[i]);
                        using var premade = new PremadeFixture { Bytes = bytes.ToArray() };
                        Equal(true, premade.Load() is not null);
                        Equal(runtime.World.Map.Geometry.Width, premade.Runtime.World.Map.Geometry.Width);
                        Equal(runtime.World.Map.Geometry.Height, premade.Runtime.World.Map.Geometry.Height);
                        Equal(runtime.World.Map.Geometry.Area, premade.Runtime.World.Map.Geometry.Area);
                        for (int i = 0; i < saved.Tiles.Count; ++i)
                        {
                            var expected = StateConversion.ToLive(saved.Tiles[i]);
                            expected.Features = MapFeatures.None; expected.Claimant = 0; expected.RevealedTo = default;
                            expected.Region = 0; expected.Owner = null; expected.Fertility = 0;
                            Equal(expected, premade.Runtime.World.Map.Tiles[i]);
                        }
                    }
                    var command = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                    Throws<InvalidOperationException>(() => game.ExportMap("busy.MP", storage)); Equal(1, opens);
                    Equal(true, game.Player.Cancel(command).Accepted); game.AdvanceOne();
                    Equal(false, game.Player.Commands().Any(c => c.Name.Contains("export-map", StringComparison.Ordinal)));
                });
    }
    private static void MapExportReplay()
    {
        foreach (int failure in Enumerable.Range(0, 4))
            WithGovernmentOwner(false, false, (game, runtime, _) =>
            {
                using var recorder = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                List<byte> output = [];
                CallbackStorage Storage(List<byte> bytes) => new()
                {
                    ReplaceFile = _ => failure == 1 ? null
                    : new CallbackOutput(data => { bytes.AddRange(data.ToArray()); return failure != 2; }, () => failure != 3)
                };
                Equal(failure == 0 ? CoreSaveStatus.Success : CoreSaveStatus.Output, game.ExportMap("Replay.MP", Storage(output)));
                var document = NativeReplayRoundTrip(recorder.Capture());
                var input = document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.Save>().Single();
                Equal(true, input.MapExport); Equal(false, input.ScenarioExport || input.RuleContinuation);
                Equal(failure == 1, input.AttemptedSha256 is null);
                using var next = new LoadedOwnerFixture(); List<byte> replayOutput = [];
                using var replayed = NativeScenarioReplay.Run(document, ReplayInitialization, ReplayScript, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                    NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray()).Authorizations, ReplayBindings(document), saveStorage: _ => Storage(replayOutput));
                SameNativeReplayWorld(runtime, next.Candidate!); BytesEqual(output.ToArray(), replayOutput.ToArray());
            });
    }
    private static void MapExportCodec()
    {
        var export = new SinglePlayerReplayInput.Save("opaque.MP", ReplaySaveStatus.Success, ReplayScript) { MapExport = true };
        var doc = CodecDocument(export); var frame = doc.Tape.Frames[0];
        doc = doc with
        {
            Tape = doc.Tape with
            {
                RulesSha256 = ReplayScript,
                Frames = new([frame,
            frame with { Input = new SinglePlayerReplayInput.Save("ordinary.SAV", ReplaySaveStatus.Output, null) },
            frame with { Input = new SinglePlayerReplayInput.Save("scenario.SCN", ReplaySaveStatus.Success, ReplayScript) { ScenarioExport = true } },
            frame with { Input = new SinglePlayerReplayInput.Save("rules.oc2save", ReplaySaveStatus.Success, ReplayScript) { RuleContinuation = true } }])
            }
        };
        byte[] bytes = SinglePlayerReplayCodec.Encode(doc);
        Equal(35u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8))); Equal(doc, SinglePlayerReplayCodec.Decode(bytes));
        foreach (var bad in new[] { export with { RuleContinuation = true }, export with { ScenarioExport = true } })
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(doc with
            {
                Tape = doc.Tape with
                { Frames = new([doc.Tape.Frames[0] with { Input = bad }]) }
            }));
        var damaged = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(damaged.AsSpan(8), 34u);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(damaged)));
    }
}
