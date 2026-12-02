using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed record UnitSoundEditorServices(IExportFileStorage Sounds, Func<string, bool> EntryExists);

public sealed partial class SinglePlayerGame
{
    private bool unitSoundApplying;
    /// <summary>S04 separately issued child authority; requires an already open unit-rule draft.</summary>
    public IUnitSoundEditor UnitSoundEditor(UnitSoundEditorServices services)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Sounds);
        ArgumentNullException.ThrowIfNull(services.EntryExists);
        return new UnitSoundEditorPort(this, services);
    }
    private sealed class UnitSoundEditorPort(SinglePlayerGame game, UnitSoundEditorServices services) : IUnitSoundEditor
    {
        public UnitSoundInspection? Inspect(int row)
        {
            game.CheckAlive();
            return game.unitRuleEditorPort?.InspectSound(row);
        }
        public UnitSoundResult Apply(UnitSoundEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            if (game.unitSoundApplying || game.unitAssetApplying || game.unitRuleEditorPort?.SoundApplying == true)
            { throw new InvalidOperationException("Unit sound callbacks cannot reenter editor commands"); }
            game.unitSoundApplying = true;
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var output = new RuleEditorObservedStorage(services.Sounds);
            UnitSoundDirectory? directory = null;
            bool Exists(string path)
            {
                try
                { bool exists = services.EntryExists(path); directory = new(path, true, exists); return exists; }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                { directory = new(path, false, false); throw new IOException("Sound directory lookup failed", error); }
            }
            try
            {
                var view = recorder?.CaptureView();
                var result = game.unitRuleEditorPort?.ApplySound(edit, output, Exists) ?? new(new(false, "stale_editor"), null);
                recorder?.Record(new SinglePlayerReplayInput.UnitSound(edit, result, directory, output.Capture(),
                    Convert.ToHexStringLower(SHA256.HashData(NativeWorldCodec.Encode(game.runtime.World, game.runtime.Process))),
                    game.unitRuleEditorPort?.SoundDraftHash() ?? SinglePlayerReplayCodec.UnitRuleDraftSha256(new([]))), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally { game.unitSoundApplying = false; }
        }
    }
    private sealed partial class UnitRuleEditorPort
    {
        internal bool SoundApplying => applying;
        internal string SoundDraftHash() => SinglePlayerReplayCodec.UnitRuleDraftSha256(Rows());
        internal UnitSoundInspection? InspectSound(int row) => Admitted && row is >= 0 and < RuleLimits.UnitTypes
            ? new(Runtime.EditorRevision, sessionId, row, core!.Rows[row].Name, core.SoundChoices(row), files!.Scenario) : null;
        internal UnitSoundResult ApplySound(UnitSoundEdit edit, IExportFileStorage storage, Func<string, bool> exists)
        {
            static UnitSoundResult Reject(string code) => new(new(false, code), null);
            if (!Admitted || edit.Session != sessionId)
            { return Reject("stale_editor"); }
            if (edit.Revision != Runtime.EditorRevision)
            { return Reject("stale_target"); }
            if (Runtime.EditorRevision == ulong.MaxValue)
            { return Reject("revision_exhausted"); }
            if (!Enum.IsDefined(edit.Slot) || edit.Row is < 0 or >= RuleLimits.UnitTypes)
            { return Reject("invalid_choice"); }
            if (core!.SoundChoices(edit.Row)[edit.Slot] is not { } effect)
            { return Reject("sound_unavailable"); }
            if (edit.Wave is null || edit.Wave.Count > SinglePlayerReplayCodec.MaximumUnitSoundBytes)
            { return Reject("invalid_wave"); }
            byte[] bytes = edit.Wave.ToArray();
            try
            { _ = WaveAudio.Decode(bytes); }
            catch (Exception error) when (error is ArgumentException or InvalidDataException) { return Reject("invalid_wave"); }
            bool exported = false;
            try
            {
                var prepared = ClassicUnitSoundFile.Prepare(files!.Scenario, effect, bytes, exists);
                ClassicUnitSoundFile.Publish(storage, prepared);
                exported = true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { }
            finally { Runtime.Publish(); }
            return new(new(true, exported ? "" : "sound_output_failed"), exported);
        }
    }
}

/// <summary>Recorded directory/file outcomes drive the real child port. An optional callback
/// updates isolated replay media after publication; it is not authority for external file writes.</summary>
internal sealed class UnitSoundEditorReplay
{
    private readonly RuleEditorReplayStorage storage = new();
    private readonly IUnitSoundEditor editor;
    private UnitSoundDirectory? directory;
    private bool queried;
    private readonly Action<UnitSoundPublication>? published;
    internal UnitSoundEditorReplay(SinglePlayerGame game, Action<UnitSoundPublication>? published)
    {
        this.published = published;
        editor = game.UnitSoundEditor(new(storage, path =>
        {
            if (queried || directory is null || directory.Path != path)
            { throw new InvalidDataException("Unrecorded sound directory lookup"); }
            queried = true;
            if (!directory.Succeeded)
            { throw new IOException("Recorded sound directory failure"); }
            return directory.Exists;
        }));
    }
    internal void Apply(SinglePlayerReplayInput.UnitSound input)
    {
        directory = input.Directory;
        queried = false;
        storage.Apply(input.Output, () =>
        {
            var result = editor.Apply(input.Edit);
            if (queried != (directory is not null))
            { throw new InvalidDataException("Unused sound directory outcome"); }
            if (result.Exported == true)
            { published?.Invoke(new(input.Output.Destination!, input.Edit.Wave!)); }
        });
    }
}
