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

public sealed record AdvanceRuleEditorServices(IExportFileStorage Storage);

public sealed partial class SessionRuntime
{
    internal SessionActivity BeginRuleEditing()
    {
        if (EditorStatus is not { Available: true, Enabled: true })
        { throw new InvalidOperationException("Rule editor is unavailable"); }
        var pin = new SessionActivity(state);
        state.RuleEditing = true;
        return pin;
    }
    internal void EndRuleEditing() => state.RuleEditing = false;
}

public sealed partial class SinglePlayerGame
{
    private AdvanceRuleEditorPort? advanceRuleEditorPort;
    public IAdvanceRuleEditor AdvanceRuleEditor(AdvanceRuleEditorServices services)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Storage);
        return new AdvanceRuleEditorPort(this, services);
    }

    private sealed class AdvanceRuleEditorPort(SinglePlayerGame game, AdvanceRuleEditorServices services) : IAdvanceRuleEditor
    {
        private Core.AdvanceRuleEditor? core;
        private SessionActivity? pin;
        private AdvanceRuleFileContext? files;
        private ulong sessionId;
        private bool applying, clamped;
        private bool Open => core is { IsOpen: true };
        private bool Admitted => Open && ReferenceEquals(game.advanceRuleEditorPort, this);
        private SessionRuntime Runtime => game.runtime;
        private RuleTables Rules => Runtime.Process.Rules.Definitions;
        private AdvanceRuleEditorPort? Other => game.advanceRuleEditorPort is { } active && !ReferenceEquals(active, this) ? active : null;
        private static AdvanceRuleValues Values(AdvanceRuleFields fields) => new((int)fields.First, (int)fields.Second,
            (int)fields.Epoch, (int)fields.Category, fields.AiValue, fields.CivilizedAiModifier);
        private OwnedList<AdvanceRuleRow> Rows()
        {
            var drafts = Open ? core!.Rows : null;
            return new(Rules.Advances.Select((row, i) => new AdvanceRuleRow(row.Identity.Id,
                drafts?[i].Name ?? row.Identity.Name, row.Enabled,
                drafts is not null ? Values(drafts[i].Fields) : new((int)row.Prerequisites[0], (int)row.Prerequisites[1],
                    (int)row.Epoch, (int)row.Category, row.AiValue, row.CivilizedAiModifier))));
        }
        public AdvanceRuleInspection? Inspect()
        {
            game.CheckAlive();
            if (Other is { } other)
            { return other.Inspect(); }
            if (!Admitted && Runtime.EditorStatus is not { Available: true, Enabled: true })
            { return null; }
            return new(Runtime.EditorRevision, Open ? sessionId : 0, Open, clamped, Rows(), Open ? files : null);
        }
        public OwnedList<AdvanceRuleDependency>? Usage(int row)
        {
            game.CheckAlive();
            if (Other is { } other)
            { return other.Usage(row); }
            if (!Admitted || row is < 0 or >= RuleLimits.Advances)
            { return null; }
            return new(core!.Usage(row).Select(item => new AdvanceRuleDependency(item.Unit, item.Index, item.Name, item.OtherPrerequisite)));
        }
        public AdvanceRuleResult Apply(AdvanceRuleEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            if (Other is { } other)
            { return other.Apply(edit); }
            if (applying)
            { throw new InvalidOperationException("Rule editor callbacks cannot reenter Apply"); }
            applying = true;
            game.ownerWorkStarted = true;
            var recorder = Runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            var storage = new AdvanceRuleObservedStorage(services.Storage);
            try
            {
                var result = Execute(edit, storage);
                recorder?.Record(new SinglePlayerReplayInput.AdvanceRules(edit, result, storage.Capture(),
                    Convert.ToHexStringLower(SHA256.HashData(NativeWorldCodec.Encode(Runtime.World, Runtime.Process))),
                    SinglePlayerReplayCodec.AdvanceRuleDraftSha256(Rows())), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally { applying = false; }
        }
        private AdvanceRuleResult Result(bool accepted, string code = "", bool clamp = false, bool? exported = null, bool homeBackup = false)
            => new(new(accepted, code), Open ? sessionId : 0, Open, clamp, exported, homeBackup);
        private AdvanceRuleResult Execute(AdvanceRuleEdit edit, IExportFileStorage storage)
        {
            if (!Enum.IsDefined(edit.Kind) || !Shape(edit))
            { return Result(false, "invalid_edit"); }
            if (edit.Kind == AdvanceRuleEditKind.Begin)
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
            if (edit.Kind == AdvanceRuleEditKind.Begin)
            {
                string language = edit.Language ?? game.files.Text.Extension;
                if (language.Length == 0 || language.IndexOfAny(['/', '\\', '\0', '.', ':']) >= 0 || language.Equals("BAK", StringComparison.OrdinalIgnoreCase))
                { return Result(false, "invalid_language"); }
                Core.AdvanceRuleEditor prepared;
                try
                { prepared = new(Rules); }
                catch (ArgumentException) { return Result(false, "invalid_rules"); }
                pin = Runtime.BeginRuleEditing();
                core = prepared;
                files = new(game.files.ScenarioDirectory, game.files.Text.Home, language);
                sessionId = Runtime.EditorRevision + 1;
                clamped = false;
                game.advanceRuleEditorPort = this;
                Runtime.Publish();
                return Result(true);
            }
            if (edit.Kind == AdvanceRuleEditKind.Cancel)
            {
                core!.Cancel();
                Close();
                Runtime.Publish();
                return Result(true);
            }
            if (edit.Kind == AdvanceRuleEditKind.Finish)
            {
                if (clamped)
                { clamped = false; Runtime.Publish(); return Result(true, clamp: true); }
                try
                { core!.Apply(); }
                catch (ArgumentException) { return Result(false, "invalid_rules"); }
                bool exported = false, homeBackup = files!.Scenario == files.Home;
                try
                {
                    var prepared = ClassicRuleFile.PrepareAdvances(storage, Rules, files.Scenario, files.Home, files.Language);
                    ClassicRuleFile.Publish(storage, prepared);
                    exported = true;
                }
                catch (Exception error) when (error is IOException or InvalidDataException or ContentException or UnauthorizedAccessException or ArgumentException) { }
                finally { Close(); Runtime.Publish(); }
                return Result(true, exported ? "" : "rule_output_failed", exported: exported, homeBackup: homeBackup);
            }
            try
            {
                if (edit.Kind == AdvanceRuleEditKind.Rename)
                { core!.Rename(edit.Row, edit.Name!); }
                else
                {
                    var fields = edit.Fields!;
                    if (fields.First is < -2 or >= RuleLimits.Advances || fields.Second is < -2 or >= RuleLimits.Advances
                        || fields.Epoch is < 0 or > 3 || fields.Category is < 0 or > 4)
                    { return Result(false, "invalid_choice"); }
                    clamped |= core!.SetFields(edit.Row, new((AdvanceReference)fields.First, (AdvanceReference)fields.Second,
                        (AdvanceEpoch)fields.Epoch, (AdvanceCategory)fields.Category, fields.AiValue, fields.CivilizedAiModifier));
                }
            }
            catch (ArgumentException) { return Result(false, "invalid_choice"); }
            Runtime.Publish();
            return Result(true);
        }
        private static bool Shape(AdvanceRuleEdit edit) => (edit.Kind == AdvanceRuleEditKind.Fields) == (edit.Fields is not null)
            && (edit.Kind == AdvanceRuleEditKind.Rename) == (edit.Name is not null)
            && (edit.Kind is AdvanceRuleEditKind.Fields or AdvanceRuleEditKind.Rename || edit.Row == 0)
            && (edit.Kind == AdvanceRuleEditKind.Begin ? edit.Session == 0 : edit.Language is null);
        private void Close()
        {
            Runtime.EndRuleEditing();
            pin?.Dispose();
            pin = null;
            core = null;
            files = null;
            clamped = false;
            if (ReferenceEquals(game.advanceRuleEditorPort, this))
            { game.advanceRuleEditorPort = null; }
        }
        internal void CancelForDisposal()
        { if (Open) { _ = Apply(new(AdvanceRuleEditKind.Cancel, Runtime.EditorRevision, sessionId)); } }
    }
}
