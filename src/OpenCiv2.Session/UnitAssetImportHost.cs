using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.Session;

/// <summary>Trusted captured resource services. Read supplies the current archive including initialized UNITS state;
/// Publish replaces the prepared archive in memory after all preparation and budget checks.
/// Neither callback may reenter unit editor commands. Publish must not write a sheet file.</summary>
public sealed record UnitAssetImportServices(Func<RuleAssetInspection, ClassicAssetArchive> Read,
    Action<ClassicAssetArchive> Publish);

public sealed partial class SinglePlayerGame
{
    private bool unitAssetApplying;
    public IUnitAssetImporter UnitAssetImporter(UnitAssetImportServices services)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Read);
        ArgumentNullException.ThrowIfNull(services.Publish);
        return new UnitAssetImportPort(this, services);
    }

    private sealed class UnitAssetImportPort(SinglePlayerGame game, UnitAssetImportServices services) : IUnitAssetImporter
    {
        public RuleAssetInspection? Inspect(int row)
        {
            game.CheckAlive();
            if (game.unitAssetApplying || game.unitRuleEditorPort?.AssetReady != true)
            { return null; }
            var parent = game.unitRuleEditorPort.Inspect()!;
            return game.RuleAssets().Inspect(new(RuleAssetParent.Unit, parent.Revision, parent.Session, row));
        }

        public UnitAssetImportResult Apply(UnitAssetImportEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            if (game.unitAssetApplying || game.unitSoundApplying || game.unitRuleEditorPort?.SoundApplying == true)
            { throw new InvalidOperationException("Asset callbacks cannot reenter editor commands"); }
            // Capture admission before taking the callback guard: guarded queries are unavailable.
            var selected = Inspect(edit.Row);
            game.unitAssetApplying = true;
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            UnitAssetRead? source = null;
            string? published = null;
            try
            {
                var view = recorder?.CaptureView();
                var result = Execute();
                recorder?.Record(new SinglePlayerReplayInput.UnitAssetImport(edit, result, source, published,
                    ContentIdentity.Sha256(NativeWorldCodec.Encode(game.runtime.World, game.runtime.Process)),
                    game.unitRuleEditorPort?.SoundDraftHash() ?? SinglePlayerReplayCodec.UnitRuleDraftSha256(new([]))), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally { game.unitAssetApplying = false; }

            UnitAssetImportResult Execute()
            {
                static UnitAssetImportResult Reject(string code) => new(new(false, code));
                if (selected is null || edit.Session != selected.Request.Session)
                { return Reject("stale_editor"); }
                if (edit.Revision != selected.Request.Revision)
                { return Reject("stale_target"); }
                if (!edit.Confirmed)
                { return Reject("cancelled"); }
                if (game.runtime.EditorRevision == ulong.MaxValue)
                { return Reject("revision_exhausted"); }
                if (edit.Image is null || edit.Image.Count > ClassicAssetImport.MaximumBytes)
                { return Reject("invalid_image"); }
                try
                { _ = ClassicAssetImport.InspectPath(ClassicAssetKind.Unit, edit.Path); }
                catch (Exception error) when (error is ArgumentException or InvalidDataException) { return Reject("invalid_image"); }
                ClassicAssetArchive before;
                try
                {
                    before = services.Read(selected);
                    if (before is null || before.Family("UNITS") is null)
                    { throw new InvalidDataException("Expected current UNITS state"); }
                    source = new(true, new(ClassicAssetArchiveCodec.Encode(before)));
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
                { source = new(false, null); return Reject("asset_source_failed"); }
                var units = before.Family("UNITS")!;
                ClassicAssetImport import;
                ClassicAssetFamily family;
                try
                {
                    import = ClassicAssetImport.Open(ClassicAssetKind.Unit, edit.Path, edit.Image.ToArray(), units.Palette.ToArray());
                    family = units.OpenFamily();
                    import.ImportAll(family, confirmed: true);
                }
                catch (Exception error) when (error is ArgumentException or InvalidDataException)
                { return Reject("invalid_image"); }
                ClassicAssetArchive after;
                try
                { after = before.With(new(family, import.Palette.ToArray(), units.UnitBackdrop, units.TileBackdrop)); }
                catch (InvalidDataException) { return Reject("asset_resource_limit"); }
                published = after.Identity;
                services.Publish(after);
                game.runtime.Publish();
                return new(new(true, ""), 63);
            }
        }
    }
}

internal sealed class UnitAssetImportReplay
{
    private readonly IUnitAssetImporter editor;
    private UnitAssetRead? source;
    private bool read;
    private readonly Action<UnitAssetPublication>? publish;
    internal UnitAssetImportReplay(SinglePlayerGame game, Action<UnitAssetPublication>? publish)
    {
        this.publish = publish;
        editor = game.UnitAssetImporter(new(_ =>
        {
            if (read || source is null)
            { throw new InvalidDataException("Unrecorded unit asset read"); }
            read = true;
            if (!source.Succeeded)
            { throw new IOException("Recorded unit asset read failure"); }
            if (source.Archive is not { } bytes || bytes.Count > ClassicAssetArchiveCodec.MaximumBytes)
            { throw new InvalidDataException("Invalid recorded unit asset source"); }
            var archive = ClassicAssetArchiveCodec.Decode(bytes.ToArray());
            if (archive.Family("UNITS") is null)
            { throw new InvalidDataException("Invalid recorded unit asset source"); }
            return archive;
        }, archive => this.publish?.Invoke(new(new(ClassicAssetArchiveCodec.Encode(archive))))));
    }
    internal void Apply(SinglePlayerReplayInput.UnitAssetImport input)
    {
        source = input.Source;
        read = false;
        _ = editor.Apply(input.Edit);
        if (read != (source is not null))
        { throw new InvalidDataException("Unused unit asset read outcome"); }
    }
}
