using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed record CosmicRuleEditorServices(IExportFileStorage Rules);

public sealed partial class SinglePlayerGame
{
    private CosmicRuleEditorPort? cosmicRuleEditorPort;
    public ICosmicRuleEditor CosmicRuleEditor(CosmicRuleEditorServices services)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Rules);
        return new CosmicRuleEditorPort(this, services);
    }
    private sealed class CosmicRuleEditorPort(SinglePlayerGame game, CosmicRuleEditorServices services) : ICosmicRuleEditor
    {
        private ClassicCosmicDraft? draft;
        private SessionActivity? pin;
        private RuleFileContext? files;
        private ulong sessionId;
        private bool applying;
        private bool Open => draft?.Editor.IsOpen == true;
        private bool Admitted => Open && ReferenceEquals(game.cosmicRuleEditorPort, this);
        private SessionRuntime Runtime => game.runtime;
        private CosmicRuleEditorPort? Other => game.cosmicRuleEditorPort is { } active && !ReferenceEquals(active, this) ? active : null;
        private CosmicRuleInspection Snapshot() => new(Runtime.EditorRevision, Open ? sessionId : 0, Open,
            new(Open ? CosmicConversion.Parameters.Select(parameter =>
            {
                var row = draft!.Editor.Read(parameter);
                return new CosmicRuleRow(parameter, draft.Descriptions.FirstOrDefault(d => d.Parameter == parameter)?.Text,
                    row.Saved, row.Value, row.Minimum, row.Maximum);
            }) : []), Open ? files : null);
        public CosmicRuleInspection? Inspect()
        {
            game.CheckAlive();
            if (Other is { } other)
            { return other.Inspect(); }
            if (!Admitted && Runtime.EditorStatus is not { Available: true, Enabled: true })
            { return null; }
            return Snapshot();
        }
        public CosmicRuleResult Apply(CosmicRuleEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            if (Other is { } other)
            { return other.Apply(edit); }
            if (applying)
            { throw new InvalidOperationException("Cosmic editor callbacks cannot reenter Apply"); }
            applying = true;
            game.ownerWorkStarted = true;
            var recorder = Runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            var storage = new RuleEditorObservedStorage(services.Rules);
            try
            {
                var result = Execute(edit, storage);
                recorder?.Record(new SinglePlayerReplayInput.CosmicRules(edit, result, storage.Capture(),
                    Convert.ToHexStringLower(SHA256.HashData(NativeWorldCodec.Encode(Runtime.World, Runtime.Process))),
                    SinglePlayerReplayCodec.CosmicRuleDraftSha256(Snapshot())), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally { applying = false; }
        }
        private CosmicRuleResult Result(bool accepted, string code = "", bool? exported = null, bool homeBackup = false)
            => new(new(accepted, code), Open ? sessionId : 0, Open, exported, homeBackup);
        private CosmicRuleResult Execute(CosmicRuleEdit edit, IExportFileStorage storage)
        {
            if (!Enum.IsDefined(edit.Kind) || !Shape(edit))
            { return Result(false, "invalid_edit"); }
            if (edit.Kind == CosmicRuleEditKind.Begin)
            {
                var status = Runtime.EditorStatus;
                if (!status.Available)
                { return Result(false, "editor_busy"); }
                if (!status.Enabled)
                { return Result(false, "editor_disabled"); }
            }
            else if (!Admitted || edit.Session != sessionId)
            { return Result(false, "stale_editor"); }
            if (edit.Revision != Runtime.EditorRevision)
            { return Result(false, "stale_target"); }
            if (Runtime.EditorRevision == ulong.MaxValue)
            { return Result(false, "revision_exhausted"); }
            if (edit.Kind == CosmicRuleEditKind.Begin)
            {
                string language = edit.Language ?? game.files.Text.Extension;
                if (language.Length == 0 || language.IndexOfAny(['/', '\\', '\0', '.', ':']) >= 0
                    || language.Equals("BAK", StringComparison.OrdinalIgnoreCase) || language.Equals("TMP", StringComparison.OrdinalIgnoreCase))
                { return Result(false, "invalid_language"); }
                // Resource reads are external operations: acquire the shared hold before
                // opening either file and release it even when preparation fails.
                pin = Runtime.BeginRuleEditing();
                game.cosmicRuleEditorPort = this;
                files = new(game.files.ScenarioDirectory, game.files.Text.Home, language);
                try
                {
                    using var reader = new OpenCiv2.Formats.Classic.TextReader(new(),
                        new(files.Home, files.Scenario, files.Home, files.Language), new((directory, name) =>
                        {
                            string path = directory.EndsWith('/') || directory.EndsWith('\\') ? directory + name : directory + "\\" + name;
                            var bytes = storage.ReadAll(path);
                            return bytes is null ? new() : new OpenedText(path, new MemoryTextStream(bytes));
                        }), TextCase.Ascii);
                    draft = ClassicCosmicDraft.Load(reader, TextCase.Ascii, Runtime.Process.Rules.Definitions.Cosmic);
                    sessionId = Runtime.EditorRevision + 1;
                    Runtime.Publish();
                    return Result(true);
                }
                catch (Exception error) when (FileFailure(error)) { return Result(false, "rule_input_failed"); }
                finally { if (!Open) { Close(); } }
            }
            if (edit.Kind == CosmicRuleEditKind.Cancel)
            { draft!.Editor.Cancel(); Close(); Runtime.Publish(); return Result(true); }
            if (edit.Kind == CosmicRuleEditKind.Finish)
            {
                var staged = draft!.Editor.Finish();
                bool exported = false, homeBackup = files!.Scenario == files.Home;
                try
                {
                    var prepared = ClassicRuleFile.PrepareCosmic(storage, staged, files.Scenario, files.Home, files.Language);
                    ClassicRuleFile.Publish(storage, prepared);
                    exported = true;
                }
                catch (Exception error) when (FileFailure(error)) { }
                finally { Close(); Runtime.Publish(); }
                return Result(true, exported ? "" : "rule_output_failed", exported, homeBackup);
            }
            if (!Enum.IsDefined(edit.Parameter!.Value) || !draft!.Descriptions.Any(d => d.Parameter == edit.Parameter))
            { return Result(false, "invalid_choice"); }
            draft.Editor.SetValue(edit.Parameter.Value, edit.Value!.Value);
            Runtime.Publish();
            return Result(true);
        }
        private static bool FileFailure(Exception error) => error is IOException or InvalidDataException or ContentException
            or UnauthorizedAccessException or ArgumentException or TextException or RuleLoadException;
        private static bool Shape(CosmicRuleEdit edit) => (edit.Kind == CosmicRuleEditKind.Value) == edit.Parameter.HasValue
            && (edit.Kind == CosmicRuleEditKind.Value) == edit.Value.HasValue
            && (edit.Kind == CosmicRuleEditKind.Begin ? edit.Session == 0 : edit.Language is null);
        private void Close()
        {
            Runtime.EndRuleEditing();
            pin?.Dispose();
            pin = null;
            draft = null;
            files = null;
            if (ReferenceEquals(game.cosmicRuleEditorPort, this))
            { game.cosmicRuleEditorPort = null; }
        }
        internal void CancelForDisposal()
        { if (Open) { _ = Apply(new(CosmicRuleEditKind.Cancel, Runtime.EditorRevision, sessionId)); } }
    }
}
