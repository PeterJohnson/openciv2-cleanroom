using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Read supplies current accepted sheets, initialized selected/UNITS families and required backdrops.
/// Publish replaces prepared in-memory resources. Storage is used only after accepted publication.</summary>
public sealed record PixelAssetServices(Func<RuleAssetInspection, ClassicAssetArchive> Read,
    Action<ClassicAssetArchive> Publish, IExportFileStorage Storage);

public sealed partial class SinglePlayerGame
{
    public IPixelAssetEditor PixelAssetEditor(PixelAssetServices services) => PixelAssetEditor(services, sampledKey: true, connectedTerrain: true);

    // Legacy semantics are admitted only by replay, never by a live editor request.
    internal IPixelAssetEditor PixelAssetEditor(PixelAssetServices services, bool sampledKey, bool connectedTerrain)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Read);
        ArgumentNullException.ThrowIfNull(services.Publish);
        ArgumentNullException.ThrowIfNull(services.Storage);
        return new PixelAssetPort(this, services, sampledKey, connectedTerrain);
    }
    private sealed class PixelAssetPort(SinglePlayerGame game, PixelAssetServices services, bool sampledKey, bool connectedTerrain) : IPixelAssetEditor
    {
        public RuleAssetInspection? Inspect(RuleAssetRequest request)
        {
            var selected = game.RuleAssets(connectedTerrain).Inspect(request);
            // The original non-unit offset read can exceed its 64-cell backing.
            // This profile refuses that child; it does not invent a marker or touch adjacent state.
            return selected is { MarkerRow: >= 0 and < 64 } ? selected : null;
        }
        public PixelAssetResult Apply(PixelAssetEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            ArgumentNullException.ThrowIfNull(edit.Request);
            if (game.AssetCallbacksActive)
            {
                throw new InvalidOperationException("Asset callbacks cannot reenter editor commands");
            }

            var selected = Inspect(edit.Request with { Revision = game.runtime.EditorRevision });
            game.assetApplying = true;
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var storage = new RuleEditorObservedStorage(services.Storage);
            AssetArchiveRead? source = null;
            string? published = null;
            SessionActivity? cityPin = null;
            try
            {
                var view = recorder?.CaptureView();
                var result = Execute();
                recorder?.Record(new SinglePlayerReplayInput.PixelAsset(edit, selected?.Target, result, source, published, storage.Capture(),
                    ContentIdentity.Sha256(NativeWorldCodec.Encode(game.runtime.World, game.runtime.Process)), game.AssetDraftHash(edit.Request.Parent), sampledKey, connectedTerrain), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally
            {
                if (cityPin is not null)
                { game.runtime.EndRuleEditing(); cityPin.Dispose(); }
                game.assetApplying = false;
            }
            PixelAssetResult Execute()
            {
                static PixelAssetResult Reject(string code) => new(new(false, code));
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

                if (edit.Width is < 1 or > 640 || edit.Height is < 1 or > 480 || edit.Pixels?.Count != edit.Width * edit.Height
                    || edit.Palette?.Count != 256 || edit.Palette.Any(c => c > 0xffffff)
                    || edit.Marker.X is < 0 or >= 64 || edit.Marker.Y is < 0 or >= 48)
                {
                    return Reject("invalid_pixels");
                }

                if (selected.Request.Parent == RuleAssetParent.City)
                {
                    cityPin = game.runtime.BeginRuleEditing();
                }

                ClassicAssetArchive before;
                var kind = selected.Target.Kind;
                string sheet = ClassicAssetLayout.SheetName(kind);
                try
                {
                    before = services.Read(selected);
                    if (before?.Family(sheet) is null || before.Family("UNITS") is null)
                    {
                        throw new InvalidDataException("Missing pixel editor source");
                    }

                    source = new(true, new(ClassicAssetArchiveCodec.Encode(before)));
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
                { source = new(false, null); return Reject("asset_source_failed"); }
                if (before.Identity != edit.SourceSha256)
                {
                    return Reject("stale_pixels");
                }

                var snapshot = before.Family(sheet)!;
                var family = snapshot.OpenFamily();
                if (Enumerable.Range(0, 256).Any(i => (i < 10 || i > 201) && edit.Palette[i] != snapshot.Palette[i]))
                {
                    return Reject("invalid_pixels");
                }

                // A separately accepted bulk import can replace the live sprite's dimensions/key.
                // S04 keeps the outer pixel draft's old extent/key. This trusted capability
                // therefore validates owned bounded draft data, not equality to the new sprite.
                var accepted = ClassicPixelEditor.NormalizeAcceptance(new(edit.Width, edit.Height, edit.Key, edit.Pixels.ToArray()));
                if (!sampledKey)
                {
                    // Replay v36/v37 retained the incoming key. Preserve its publication/output hashes.
                    byte[] legacy = new byte[accepted.Width * accepted.Height];
                    accepted.CopyPixels(legacy);
                    accepted = new(accepted.Width, accepted.Height, edit.Key, legacy);
                }
                family.Replace(kind, selected.Target.Cell, accepted);
                ClassicAssetArchive after;
                try
                {
                    var units = before.Family("UNITS")!;
                    if (sheet == "UNITS")
                    {
                        family.ReplaceUnitMarker(selected.MarkerRow, new(edit.Marker.X, edit.Marker.Y));
                    }

                    after = before.With(new(family, edit.Palette.ToArray(), snapshot.UnitBackdrop, snapshot.TileBackdrop));
                    if (sheet != "UNITS")
                    {
                        var unitFamily = units.OpenFamily();
                        unitFamily.ReplaceUnitMarker(selected.MarkerRow, new(edit.Marker.X, edit.Marker.Y));
                        after = after.With(new(unitFamily, units.Palette.ToArray(), units.UnitBackdrop, units.TileBackdrop));
                    }
                }
                catch (InvalidDataException) { return Reject("asset_resource_limit"); }
                services.Publish(after);
                published = after.Identity;
                bool exported = false;
                try
                {
                    var prepared = ClassicAssetFile.Prepare(storage, family, kind, selected.Files.Scenario, selected.Files.Home,
                        edit.Palette.ToArray(), snapshot.UnitBackdrop, snapshot.TileBackdrop);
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

internal sealed class PixelAssetReplay
{
    private readonly RuleEditorReplayStorage storage = new();
    private readonly SinglePlayerGame game;
    private readonly PixelAssetServices services;
    private AssetArchiveRead? source; private bool read;
    internal PixelAssetReplay(SinglePlayerGame game, Action<AssetArchivePublication>? publish)
    {
        this.game = game;
        services = new(_ =>
        {
            if (read || source is null)
            {
                throw new InvalidDataException("Unrecorded pixel source");
            }

            read = true;
            if (!source.Succeeded)
            {
                throw new IOException("Recorded pixel source failure");
            }

            return ClassicAssetArchiveCodec.Decode(source.Archive!.ToArray());
        }, archive => publish?.Invoke(new(new(ClassicAssetArchiveCodec.Encode(archive)))), storage);
    }
    internal void Apply(SinglePlayerReplayInput.PixelAsset input)
    {
        source = input.Source;
        read = false;
        storage.Apply(input.Output, () => game.PixelAssetEditor(services, input.SampledKey, input.ConnectedTerrain).Apply(input.Edit));
        if (read != (source is not null))
        {
            throw new InvalidDataException("Unused pixel source outcome");
        }
    }
}
