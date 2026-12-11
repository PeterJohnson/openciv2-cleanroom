using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed record RuleAssetExportServices(Func<RuleAssetInspection, ClassicAssetArchive> Read, IExportFileStorage Storage);

public sealed partial class SinglePlayerGame
{
    public IRuleAssetExporter RuleAssetExporter(RuleAssetExportServices services) => RuleAssetExporter(services, connectedTerrain: true);

    internal IRuleAssetExporter RuleAssetExporter(RuleAssetExportServices services, bool connectedTerrain)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Read);
        ArgumentNullException.ThrowIfNull(services.Storage);
        return new RuleAssetExportPort(this, services, connectedTerrain);
    }
    private sealed class RuleAssetExportPort(SinglePlayerGame game, RuleAssetExportServices services, bool connectedTerrain) : IRuleAssetExporter
    {
        public RuleAssetInspection? Inspect(RuleAssetRequest request) => game.RuleAssets(connectedTerrain).Inspect(request);
        public RuleAssetExportResult Export(RuleAssetExportEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            ArgumentNullException.ThrowIfNull(edit.Request);
            if (game.AssetCallbacksActive)
            { throw new InvalidOperationException("Asset callbacks cannot reenter editor commands"); }
            var selected = Inspect(edit.Request with { Revision = game.runtime.EditorRevision });
            game.assetApplying = true;
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var storage = new RuleEditorObservedStorage(services.Storage);
            AssetArchiveRead? source = null;
            SessionActivity? cityPin = null;
            try
            {
                var view = recorder?.CaptureView();
                var result = Execute();
                recorder?.Record(new SinglePlayerReplayInput.RuleAssetExport(edit, selected?.Target, result, source, storage.Capture(),
                    ContentIdentity.Sha256(NativeWorldCodec.Encode(game.runtime.World, game.runtime.Process)), game.AssetDraftHash(edit.Request.Parent), connectedTerrain), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally
            {
                if (cityPin is not null)
                { game.runtime.EndRuleEditing(); cityPin.Dispose(); }
                game.assetApplying = false;
            }
            RuleAssetExportResult Execute()
            {
                static RuleAssetExportResult Reject(string code) => new(new(false, code));
                if (selected is null)
                {
                    return Reject("stale_editor");
                }

                if (edit.Request.Revision != selected.Request.Revision)
                {
                    return Reject("stale_target");
                }

                if (!edit.Confirmed)
                {
                    return Reject("cancelled");
                }

                if (game.runtime.EditorRevision == ulong.MaxValue)
                {
                    return Reject("revision_exhausted");
                }

                if (selected.Request.Parent == RuleAssetParent.City)
                {
                    cityPin = game.runtime.BeginRuleEditing();
                }

                ClassicAssetSnapshot snapshot;
                try
                {
                    var archive = services.Read(selected);
                    snapshot = archive?.Family(ClassicAssetLayout.SheetName(selected.Target.Kind))
                        ?? throw new InvalidDataException("Missing accepted asset family");
                    // Export observes only this family; retaining unrelated sheets multiplies replay cost.
                    source = new(true, new(ClassicAssetArchiveCodec.Encode(new([snapshot]))));
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
                { source = new(false, null); return Reject("asset_source_failed"); }
                bool exported = false;
                try
                {
                    var unit = snapshot.UnitBackdrop;
                    var tile = snapshot.TileBackdrop;
                    bool needUnit = snapshot.SheetName is "UNITS" or "CITIES";
                    bool needTile = snapshot.SheetName is "TERRAIN1" or "TERRAIN2";
                    if (needUnit && unit is null || needTile && tile is null)
                    {
                        var backdrops = ClassicAssetFile.LoadEditorBackdrops(storage, selected.Files.Home, snapshot.Palette.ToArray());
                        unit ??= backdrops.Unit;
                        tile ??= backdrops.Tile;
                    }
                    var prepared = ClassicAssetFile.Prepare(storage, snapshot.OpenFamily(), selected.Target.Kind,
                        selected.Files.Scenario, selected.Files.Home, snapshot.Palette.ToArray(), unit, tile);
                    ClassicAssetFile.Publish(storage, prepared);
                    exported = true;
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { }
                finally { game.runtime.Publish(); }
                return new(new(true, exported ? "" : "asset_output_failed"), exported);
            }
        }
    }
}

internal sealed class RuleAssetExportReplay
{
    private readonly RuleEditorReplayStorage storage = new();
    private readonly SinglePlayerGame game;
    private readonly RuleAssetExportServices services;
    private AssetArchiveRead? source;
    private bool read;
    internal RuleAssetExportReplay(SinglePlayerGame game)
    {
        this.game = game;
        services = new(_ =>
        {
            if (read || source is null)
            {
                throw new InvalidDataException("Unrecorded asset export source");
            }

            read = true;
            if (!source.Succeeded)
            {
                throw new IOException("Recorded asset export source failure");
            }

            return ClassicAssetArchiveCodec.Decode(source.Archive!.ToArray());
        }, storage);
    }
    internal void Apply(SinglePlayerReplayInput.RuleAssetExport input)
    {
        source = input.Source;
        read = false;
        storage.Apply(input.Output, () => game.RuleAssetExporter(services, input.ConnectedTerrain).Export(input.Edit));
        if (read != (source is not null))
        {
            throw new InvalidDataException("Unused asset export source");
        }
    }
}
