using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S04 §§9/11: the city browser has no rule transaction; accepted groups survive Close.
    private static RuleAssetRequest CityAssetRequest(SinglePlayerGame game, RuleAssetAction action = RuleAssetAction.Icon, int choice = 0)
        => new(RuleAssetParent.City, game.Editor.InspectScenario()!.Revision, 0, 0, action, choice);
    private static void CityAssetAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithTerrainRuleOwner(ordinary, (game, runtime, _) =>
        {
            var live = InitialRuleAssets(); int reads = 0;
            var port = game.RuleAssetImporter(new(_ => { reads++; return live; }, next => live = next));
            Equal(null, port.Inspect(new(RuleAssetParent.City, 0, 0, 0)));
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            var request = CityAssetRequest(game);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            for (int row = 0; row < 48; row++)
                Equal(ClassicAssetRouting.City(row % 24 / 4, row % 4, row / 24), port.Inspect(request with { Row = row })!.Target);
            for (int choice = 0; choice < 20; choice++)
                Equal(ClassicAssetRouting.CityMiscellaneous(choice), port.Inspect(request with { Action = RuleAssetAction.Miscellaneous, Choice = choice })!.Target);
            foreach (var bad in new[] { request with { Row = -1 }, request with { Row = 48 }, request with { Session = 1 },
                request with { Choice = 1 }, request with { Action = RuleAssetAction.Coast },
                request with { Action = RuleAssetAction.Miscellaneous, Choice = 20 } })
                Equal(null, port.Inspect(bad));
            Equal(0, reads);
            var stale = RuleAssetEdit(port, request);
            Equal("cancelled", port.Apply(stale with { Confirmed = false }).Receipt.Code); Equal(0, reads);
            foreach (var (action, choice) in new[] { (RuleAssetAction.Icon, 0), (RuleAssetAction.Miscellaneous, 0), (RuleAssetAction.Miscellaneous, 2) })
            {
                request = CityAssetRequest(game, action, choice); var selected = port.Inspect(request)!;
                var prior = live; Equal(ClassicAssetLayout.BulkCells(selected.Target.Kind).Count(), port.Apply(RuleAssetEdit(port, request)).Imported);
                foreach (int cell in ClassicAssetLayout.BulkCells(selected.Target.Kind))
                    Equal((byte)42, live.Family("CITIES")!.OpenFamily().Sprite(selected.Target.Kind, cell).Pixel(0, 0));
                foreach (var kind in new[] { ClassicAssetKind.City, ClassicAssetKind.CityMiscellaneous, ClassicAssetKind.Flag }.Where(k => k != selected.Target.Kind))
                    foreach (int cell in ClassicAssetLayout.BulkCells(kind))
                        Equal(true, ReferenceEquals(prior.Family("CITIES")!.OpenFamily().Sprite(kind, cell), live.Family("CITIES")!.OpenFamily().Sprite(kind, cell)));
                Equal(true, ReferenceEquals(prior.Family("UNITS"), live.Family("UNITS")));
                Equal(true, game.Editor.Status.Available);
            }
            Equal("stale_target", port.Apply(stale).Receipt.Code);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            Equal(random, runtime.GameplayRandom.Capture()); Equal(cosmetic, runtime.PresentationRandom.Capture());
            var (current, close) = OpenAssetParent(game, RuleAssetParent.Terrain);
            Equal(null, port.Inspect(request)); close();
            string accepted = live.Identity; game.Editor.Apply(new(WorldEditKind.ToggleMode));
            Equal(null, port.Inspect(request)); Equal(accepted, live.Identity);
        });
    }
    private static void CityAssetFailures()
    {
        WithTerrainRuleOwner(true, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var live = InitialRuleAssets(); var before = live; int phase = 0;
            var request = CityAssetRequest(game); IRuleAssetImporter? port = null;
            void Reentry()
            {
                Equal(false, game.Editor.Status.Available);
                Equal(null, port!.Inspect(request));
                Equal(false, game.Editor.Apply(new(WorldEditKind.ToggleMode)).Accepted);
                Equal(CommandStatus.Rejected, game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Status);
                Throws<InvalidOperationException>(() => port.Apply(new(request, "CITIES.BMP", null, true)));
                Equal(false, game.CanSaveContinuation);
            }
            port = game.RuleAssetImporter(new(_ =>
            {
                Reentry();
                if (phase == 0) throw new IOException("source unavailable");
                return live;
            }, next => { Reentry(); if (phase == 1) throw new IOException("publication failed"); live = next; }));
            var edit = RuleAssetEdit(port, request);
            Equal("asset_source_failed", port.Apply(edit).Receipt.Code); Equal(before, live); Equal(true, game.Editor.Status.Available);
            phase = 1; Throws<IOException>(() => port.Apply(edit)); Equal(before, live); Equal(true, game.Editor.Status.Available);
            phase = 2; Equal("invalid_image", port.Apply(edit with { Image = new([1, 2]) }).Receipt.Code); Equal(before, live); Equal(true, game.Editor.Status.Available);
            Equal(true, port.Apply(edit).Receipt.Accepted); Equal(true, game.Editor.Status.Available);
        });
    }
    private static void CityAssetReplay()
    {
        WithTerrainRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            using var recording = BeginFixtureNativeReplay(game);
            var live = InitialRuleAssets(); var port = game.RuleAssetImporter(new(_ => live, next => live = next));
            foreach (var (action, choice) in new[] { (RuleAssetAction.Icon, 0), (RuleAssetAction.Miscellaneous, 0), (RuleAssetAction.Miscellaneous, 2) })
            {
                var edit = RuleAssetEdit(port, CityAssetRequest(game, action, choice));
                Equal("cancelled", port.Apply(edit with { Confirmed = false }).Receipt.Code);
                Equal(true, port.Apply(edit).Receipt.Accepted);
            }
            var document = NativeReplayRoundTrip(recording.Capture());
            var encoded = SinglePlayerReplayCodec.Encode(document.Replay);
            Equal(31u, BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(8)));
            var body = encoded[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 30);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
            using var next = new LoadedOwnerFixture(); var outputs = new List<AssetArchivePublication>();
            using var restored = NativeScenarioReplay.Run(document, ReplayInitialization, ReplayScript, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray()).Authorizations, ReplayBindings(document), ruleAssetPublished: outputs.Add);
            SameNativeReplayWorld(runtime, next.Candidate!); Equal(3, outputs.Count);
            Equal(live.Identity, ClassicAssetArchiveCodec.Decode(outputs[^1].Archive.ToArray()).Identity);
        });
    }
}
