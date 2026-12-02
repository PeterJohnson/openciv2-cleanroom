using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed record ImprovementRuleEditorServices(IExportFileStorage Storage);

public sealed partial class SinglePlayerGame
{
    private ImprovementRuleEditorPort? improvementRuleEditorPort;
    public IImprovementRuleEditor ImprovementRuleEditor(ImprovementRuleEditorServices services)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Storage);
        return new ImprovementRuleEditorPort(this, services);
    }

    private sealed class ImprovementRuleEditorPort(SinglePlayerGame game, ImprovementRuleEditorServices services) : IImprovementRuleEditor
    {
        private Core.ImprovementRuleEditor? core;
        private SessionActivity? pin;
        private RuleFileContext? files;
        private ulong sessionId;
        private bool applying, clamped;
        private bool Open => core is { IsOpen: true };
        private bool Admitted => Open && ReferenceEquals(game.improvementRuleEditorPort, this);
        internal bool AssetReady => Admitted && !applying && !game.assetApplying;
        internal bool AssetApplying => applying;
        internal string AssetDraftHash() => SinglePlayerReplayCodec.ImprovementRuleDraftSha256(Rows());
        private SessionRuntime Runtime => game.runtime;
        private RuleTables Rules => Runtime.Process.Rules.Definitions;
        private ImprovementRuleEditorPort? Other => game.improvementRuleEditorPort is { } active && !ReferenceEquals(active, this) ? active : null;
        private static ImprovementRuleValues Values(ImprovementRuleFields fields) => new(fields.Cost, fields.Upkeep,
            (int)fields.Prerequisite, (int)fields.Expiry);
        private OwnedList<ImprovementRuleRow> Rows()
        {
            var drafts = Open ? core!.Rows : null;
            return new(Rules.Improvements.Select((row, i) => new ImprovementRuleRow(row.Identity.Id,
                drafts?[i].Name ?? row.Identity.Name, i >= 39, i > 39,
                drafts is not null ? Values(drafts[i].Fields) : new(row.CostRows, row.Upkeep, (int)row.Prerequisite,
                    i >= 39 ? (int)Rules.WonderObsolescence[i - 39] : -1))));
        }
        public ImprovementRuleInspection? Inspect()
        {
            game.CheckAlive();
            if (Other is { } other)
            { return other.Inspect(); }
            if (!Admitted && Runtime.EditorStatus is not { Available: true, Enabled: true })
            { return null; }
            return new(Runtime.EditorRevision, Open ? sessionId : 0, Open, clamped, Rows(), new(Rules.Advances.Select(a => a.Identity.Name)), Open ? files : null);
        }
        public ImprovementRuleResult Apply(ImprovementRuleEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            if (Other is { } other)
            { return other.Apply(edit); }
            if (applying || game.assetApplying)
            { throw new InvalidOperationException("Rule editor callbacks cannot reenter Apply"); }
            applying = true;
            game.ownerWorkStarted = true;
            var recorder = Runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            var storage = new RuleEditorObservedStorage(services.Storage);
            try
            {
                var result = Execute(edit, storage);
                recorder?.Record(new SinglePlayerReplayInput.ImprovementRules(edit, result, storage.Capture(),
                    Convert.ToHexStringLower(SHA256.HashData(NativeWorldCodec.Encode(Runtime.World, Runtime.Process))),
                    SinglePlayerReplayCodec.ImprovementRuleDraftSha256(Rows())), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally { applying = false; }
        }
        private ImprovementRuleResult Result(bool accepted, string code = "", bool clamp = false, bool? exported = null, bool homeBackup = false)
            => new(new(accepted, code), Open ? sessionId : 0, Open, clamp, exported, homeBackup);
        private ImprovementRuleResult Execute(ImprovementRuleEdit edit, IExportFileStorage storage)
        {
            if (!Enum.IsDefined(edit.Kind) || !Shape(edit))
            { return Result(false, "invalid_edit"); }
            if (edit.Kind == ImprovementRuleEditKind.Begin)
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
            if (edit.Kind == ImprovementRuleEditKind.Begin)
            {
                string language = edit.Language ?? game.files.Text.Extension;
                if (language.Length == 0 || language.IndexOfAny(['/', '\\', '\0', '.', ':']) >= 0 || language.Equals("BAK", StringComparison.OrdinalIgnoreCase))
                { return Result(false, "invalid_language"); }
                Core.ImprovementRuleEditor prepared;
                try
                { prepared = new(Rules); }
                catch (ArgumentException) { return Result(false, "invalid_rules"); }
                pin = Runtime.BeginRuleEditing();
                core = prepared;
                files = new(game.files.ScenarioDirectory, game.files.Text.Home, language);
                sessionId = Runtime.EditorRevision + 1;
                clamped = false;
                game.improvementRuleEditorPort = this;
                Runtime.Publish();
                return Result(true);
            }
            if (edit.Kind == ImprovementRuleEditKind.Cancel)
            {
                core!.Cancel();
                Close();
                Runtime.Publish();
                return Result(true);
            }
            if (edit.Kind == ImprovementRuleEditKind.Finish)
            {
                if (clamped)
                { clamped = false; Runtime.Publish(); return Result(true, clamp: true); }
                try
                { core!.Apply(); }
                catch (ArgumentException) { return Result(false, "invalid_rules"); }
                bool exported = false, homeBackup = files!.Scenario == files.Home;
                try
                {
                    var prepared = ClassicRuleFile.PrepareImprovements(storage, Rules, files.Scenario, files.Home, files.Language);
                    ClassicRuleFile.Publish(storage, prepared);
                    exported = true;
                }
                catch (Exception error) when (error is IOException or InvalidDataException or ContentException or UnauthorizedAccessException or ArgumentException) { }
                finally { Close(); Runtime.Publish(); }
                return Result(true, exported ? "" : "rule_output_failed", exported: exported, homeBackup: homeBackup);
            }
            try
            {
                if (edit.Kind == ImprovementRuleEditKind.Rename)
                { core!.Rename(edit.Row, edit.Name!); }
                else
                {
                    var fields = edit.Fields!;
                    if (fields.Prerequisite is < -2 or >= RuleLimits.Advances || fields.Expiry is < -2 or >= RuleLimits.Advances)
                    { return Result(false, "invalid_choice"); }
                    clamped |= core!.SetFields(edit.Row, new(fields.Cost, fields.Upkeep,
                        (AdvanceReference)fields.Prerequisite, (AdvanceReference)fields.Expiry));
                }
            }
            catch (ArgumentException) { return Result(false, "invalid_choice"); }
            Runtime.Publish();
            return Result(true);
        }
        private static bool Shape(ImprovementRuleEdit edit) => (edit.Kind == ImprovementRuleEditKind.Fields) == (edit.Fields is not null)
            && (edit.Kind == ImprovementRuleEditKind.Rename) == (edit.Name is not null)
            && (edit.Kind is ImprovementRuleEditKind.Fields or ImprovementRuleEditKind.Rename || edit.Row == 0)
            && (edit.Kind == ImprovementRuleEditKind.Begin ? edit.Session == 0 : edit.Language is null);
        private void Close()
        {
            Runtime.EndRuleEditing();
            pin?.Dispose();
            pin = null;
            core = null;
            files = null;
            clamped = false;
            if (ReferenceEquals(game.improvementRuleEditorPort, this))
            { game.improvementRuleEditorPort = null; }
        }
        internal void CancelForDisposal()
        { if (Open) { _ = Apply(new(ImprovementRuleEditKind.Cancel, Runtime.EditorRevision, sessionId)); } }
    }
}
