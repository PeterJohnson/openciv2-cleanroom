using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.Session;

/// <summary>Read supplies the complete current archive, initializing the selected sheet
/// if necessary. Publish replaces a fully prepared archive in memory, never a sheet file.
/// Both callbacks are excluded from reentering rule or asset mutation commands.</summary>
public sealed record RuleAssetImportServices(Func<RuleAssetInspection, ClassicAssetArchive> Read, Action<ClassicAssetArchive> Publish);

public sealed partial class SinglePlayerGame
{
    public IRuleAssetImporter RuleAssetImporter(RuleAssetImportServices services) => RuleAssetImporter(services, connectedTerrain: true);

    internal IRuleAssetImporter RuleAssetImporter(RuleAssetImportServices services, bool connectedTerrain)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Read);
        ArgumentNullException.ThrowIfNull(services.Publish);
        return new RuleAssetImportPort(this, services, connectedTerrain);
    }
    private bool AssetCallbacksActive => assetApplying || unitSoundApplying || advanceRuleEditorPort?.AssetApplying == true
        || improvementRuleEditorPort?.AssetApplying == true || terrainRuleEditorPort?.AssetApplying == true || unitRuleEditorPort?.AssetApplying == true;
    private string AssetDraftHash(RuleAssetParent parent) => parent switch
    {
        RuleAssetParent.Advance => advanceRuleEditorPort?.AssetDraftHash() ?? SinglePlayerReplayCodec.AdvanceRuleDraftSha256(new([])),
        RuleAssetParent.Improvement => improvementRuleEditorPort?.AssetDraftHash() ?? SinglePlayerReplayCodec.ImprovementRuleDraftSha256(new([])),
        RuleAssetParent.Terrain => terrainRuleEditorPort?.AssetDraftHash() ?? SinglePlayerReplayCodec.TerrainRuleDraftSha256(new([])),
        RuleAssetParent.Unit => unitRuleEditorPort?.SoundDraftHash() ?? SinglePlayerReplayCodec.UnitRuleDraftSha256(new([])),
        _ => ContentIdentity.Sha256([])
    };
    private sealed class RuleAssetImportPort(SinglePlayerGame game, RuleAssetImportServices services, bool connectedTerrain) : IRuleAssetImporter
    {
        public RuleAssetInspection? Inspect(RuleAssetRequest request) => game.RuleAssets(connectedTerrain).Inspect(request);
        public RuleAssetImportResult Apply(RuleAssetImportEdit edit)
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
            AssetArchiveRead? source = null;
            string? published = null;
            SessionActivity? cityPin = null;
            try
            {
                var view = recorder?.CaptureView();
                var result = Execute();
                recorder?.Record(new SinglePlayerReplayInput.RuleAssetImport(edit, selected?.Target, result, source, published,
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

            RuleAssetImportResult Execute()
            {
                static RuleAssetImportResult Reject(string code) => new(new(false, code));
                if (selected is null)
                { return Reject("stale_editor"); }
                if (edit.Request.Revision != selected.Request.Revision)
                { return Reject("stale_target"); }
                if (!edit.Confirmed)
                { return Reject("cancelled"); }
                if (selected.Target.Kind == ClassicAssetKind.Cursor)
                { return Reject("asset_unavailable"); }
                if (game.runtime.EditorRevision == ulong.MaxValue)
                { return Reject("revision_exhausted"); }
                if (edit.Image is null || edit.Image.Count > ClassicAssetImport.MaximumBytes)
                { return Reject("invalid_image"); }
                // The city browser has no rule draft. Hold the world only across the
                // accepted import's callbacks, just as a rule parent holds its children.
                if (selected.Request.Parent == RuleAssetParent.City)
                { cityPin = game.runtime.BeginRuleEditing(); }
                var kind = selected.Target.Kind;
                try
                { _ = ClassicAssetImport.InspectPath(kind, edit.Path); }
                catch (Exception error) when (error is ArgumentException or InvalidDataException) { return Reject("invalid_image"); }
                string sheet = ClassicAssetLayout.SheetName(kind);
                ClassicAssetArchive before;
                try
                {
                    before = services.Read(selected);
                    if (before is null || before.Family(sheet) is null)
                    { throw new InvalidDataException("Missing current asset sheet"); }
                    source = new(true, new(ClassicAssetArchiveCodec.Encode(before)));
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
                { source = new(false, null); return Reject("asset_source_failed"); }
                var snapshot = before.Family(sheet)!;
                ClassicAssetImport import;
                ClassicAssetFamily family;
                int count;
                try
                {
                    import = ClassicAssetImport.Open(kind, edit.Path, edit.Image.ToArray(), snapshot.Palette.ToArray());
                    family = snapshot.OpenFamily();
                    count = import.ImportAll(family, confirmed: true);
                }
                catch (Exception error) when (error is ArgumentException or InvalidDataException) { return Reject("invalid_image"); }
                ClassicAssetArchive after;
                try
                { after = before.With(new(family, import.Palette.ToArray(), snapshot.UnitBackdrop, snapshot.TileBackdrop)); }
                catch (InvalidDataException) { return Reject("asset_resource_limit"); }
                published = after.Identity;
                services.Publish(after);
                game.runtime.Publish();
                return new(new(true, ""), count);
            }
        }
    }
}

internal sealed class RuleAssetImportReplay
{
    private readonly SinglePlayerGame game;
    private readonly RuleAssetImportServices services;
    private AssetArchiveRead? source;
    private bool read;
    internal RuleAssetImportReplay(SinglePlayerGame game, Action<AssetArchivePublication>? publish)
    {
        this.game = game;
        services = new(_ =>
        {
            if (read || source is null)
            { throw new InvalidDataException("Unrecorded rule asset read"); }
            read = true;
            if (!source.Succeeded)
            { throw new IOException("Recorded asset read failure"); }
            if (source.Archive is not { } bytes || bytes.Count > ClassicAssetArchiveCodec.MaximumBytes)
            { throw new InvalidDataException("Invalid recorded asset source"); }
            return ClassicAssetArchiveCodec.Decode(bytes.ToArray());
        }, archive => publish?.Invoke(new(new(ClassicAssetArchiveCodec.Encode(archive)))));
    }
    internal void Apply(SinglePlayerReplayInput.RuleAssetImport input)
    {
        source = input.Source;
        read = false;
        _ = game.RuleAssetImporter(services, input.ConnectedTerrain).Apply(input.Edit);
        if (read != (source is not null))
        { throw new InvalidDataException("Unused asset read outcome"); }
    }
}
