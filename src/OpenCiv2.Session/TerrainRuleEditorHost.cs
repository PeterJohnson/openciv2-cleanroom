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

public sealed record TerrainRuleEditorServices(IExportFileStorage Storage);

public sealed partial class SinglePlayerGame
{
    private TerrainRuleEditorPort? terrainRuleEditorPort;
    public ITerrainRuleEditor TerrainRuleEditor(TerrainRuleEditorServices services)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Storage);
        return new TerrainRuleEditorPort(this, services);
    }

    private sealed class TerrainRuleEditorPort(SinglePlayerGame game, TerrainRuleEditorServices services) : ITerrainRuleEditor
    {
        private Core.TerrainRuleEditor? core;
        private SessionActivity? pin;
        private RuleFileContext? files;
        private ulong sessionId;
        private bool applying, clamped;
        private bool Open => core is { IsOpen: true };
        private bool Admitted => Open && ReferenceEquals(game.terrainRuleEditorPort, this);
        internal bool AssetReady => Admitted && !applying && !game.assetApplying;
        internal bool AssetApplying => applying;
        internal string AssetDraftHash() => SinglePlayerReplayCodec.TerrainRuleDraftSha256(Rows());
        private SessionRuntime Runtime => game.runtime;
        private RuleTables Rules => Runtime.Process.Rules.Definitions;
        private TerrainRuleEditorPort? Other => game.terrainRuleEditorPort is { } active && !ReferenceEquals(active, this) ? active : null;
        private static TerrainRuleValues Values(TerrainRuleFields fields) => new(fields.Movement, fields.Defense,
            fields.Food, fields.Shields, fields.Trade, (int)fields.Irrigation.Result, fields.Irrigation.Bonus,
            fields.Irrigation.Time, fields.Irrigation.Government, (int)fields.Mining.Result, fields.Mining.Bonus,
            fields.Mining.Time, fields.Mining.Government, (int)fields.Transformation);
        private static int Signed(byte value) => unchecked((sbyte)value);
        private static TerrainRuleValues LiveValues(TerrainRule row, int index)
        {
            var work = index < RuleLimits.BaseTerrains ? row.Work : null;
            return new(Signed(row.MovementCost), Signed(row.DefenseFactor), Signed(row.Food), Signed(row.Shields), Signed(row.Trade),
                (int)(work?.Irrigation.Result ?? TerrainResult.NoResult), Signed(work?.Irrigation.YieldBonus ?? 0),
                Signed(work?.Irrigation.WorkTurns ?? 0), Signed(work?.Irrigation.AiGovernmentThreshold ?? 0),
                (int)(work?.Mining.Result ?? TerrainResult.NoResult), Signed(work?.Mining.YieldBonus ?? 0),
                Signed(work?.Mining.WorkTurns ?? 0), Signed(work?.Mining.AiGovernmentThreshold ?? 0),
                (int)(work?.Transformation ?? TerrainResult.NoResult));
        }
        private OwnedList<TerrainRuleRow> Rows()
        {
            var drafts = Open ? core!.Rows : null;
            return new(Rules.Terrain.Select((row, i) => new TerrainRuleRow(row.Identity.Id,
                drafts?[i].Name ?? row.Identity.Name, i < RuleLimits.BaseTerrains, i is not (13 or 24),
                drafts is not null ? Values(drafts[i].Fields) : LiveValues(row, i))));
        }
        public TerrainRuleInspection? Inspect()
        {
            game.CheckAlive();
            if (Other is { } other)
            { return other.Inspect(); }
            if (!Admitted && Runtime.EditorStatus is not { Available: true, Enabled: true })
            { return null; }
            return new(Runtime.EditorRevision, Open ? sessionId : 0, Open, clamped, Rows(), new(Rules.Governments.Select(g => g.Identity.Name)), Open ? files : null);
        }
        public TerrainRuleResult Apply(TerrainRuleEdit edit)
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
                recorder?.Record(new SinglePlayerReplayInput.TerrainRules(edit, result, storage.Capture(),
                    Convert.ToHexStringLower(SHA256.HashData(NativeWorldCodec.Encode(Runtime.World, Runtime.Process))),
                    SinglePlayerReplayCodec.TerrainRuleDraftSha256(Rows())), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally { applying = false; }
        }
        private TerrainRuleResult Result(bool accepted, string code = "", bool clamp = false, bool? exported = null, bool homeBackup = false)
            => new(new(accepted, code), Open ? sessionId : 0, Open, clamp, exported, homeBackup);
        private TerrainRuleResult Execute(TerrainRuleEdit edit, IExportFileStorage storage)
        {
            if (!Enum.IsDefined(edit.Kind) || !Shape(edit))
            { return Result(false, "invalid_edit"); }
            if (edit.Kind == TerrainRuleEditKind.Begin)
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
            if (edit.Kind == TerrainRuleEditKind.Begin)
            {
                string language = edit.Language ?? game.files.Text.Extension;
                if (language.Length == 0 || language.IndexOfAny(['/', '\\', '\0', '.', ':']) >= 0 || language.Equals("BAK", StringComparison.OrdinalIgnoreCase))
                { return Result(false, "invalid_language"); }
                Core.TerrainRuleEditor prepared;
                try
                { prepared = new(Rules); }
                catch (ArgumentException) { return Result(false, "invalid_rules"); }
                pin = Runtime.BeginRuleEditing();
                core = prepared;
                files = new(game.files.ScenarioDirectory, game.files.Text.Home, language);
                sessionId = Runtime.EditorRevision + 1;
                clamped = false;
                game.terrainRuleEditorPort = this;
                Runtime.Publish();
                return Result(true);
            }
            if (edit.Kind == TerrainRuleEditKind.Cancel)
            {
                core!.Cancel();
                Close();
                Runtime.Publish();
                return Result(true);
            }
            if (edit.Kind == TerrainRuleEditKind.Finish)
            {
                if (clamped)
                { clamped = false; Runtime.Publish(); return Result(true, clamp: true); }
                try
                { core!.Apply(); }
                catch (ArgumentException) { return Result(false, "invalid_rules"); }
                bool exported = false, homeBackup = files!.Scenario == files.Home;
                try
                {
                    var prepared = ClassicRuleFile.PrepareTerrain(storage, Rules, files.Scenario, files.Home, files.Language);
                    ClassicRuleFile.Publish(storage, prepared);
                    exported = true;
                }
                catch (Exception error) when (error is IOException or InvalidDataException or ContentException or UnauthorizedAccessException or ArgumentException) { }
                finally { Close(); Runtime.Publish(); }
                return Result(true, exported ? "" : "rule_output_failed", exported: exported, homeBackup: homeBackup);
            }
            if (edit.Row is 13 or 24)
            { return Result(false, "invalid_choice"); }
            try
            {
                if (edit.Kind == TerrainRuleEditKind.Rename)
                { core!.Rename(edit.Row, edit.Name!); }
                else
                {
                    var fields = edit.Fields!;
                    // Validate raw host integers before narrowing them to terrain references.
                    if (fields.IrrigationResult is < -2 or >= RuleLimits.BaseTerrains
                        || fields.MiningResult is < -2 or >= RuleLimits.BaseTerrains
                        || fields.Transformation is < -1 or >= RuleLimits.BaseTerrains
                        || fields.IrrigationGovernment is < 0 or >= RuleLimits.Governments
                        || fields.MiningGovernment is < 0 or >= RuleLimits.Governments)
                    { return Result(false, "invalid_choice"); }
                    clamped |= core!.SetFields(edit.Row, new(fields.Movement, fields.Defense, fields.Food, fields.Shields, fields.Trade,
                        new((TerrainResult)fields.IrrigationResult, fields.IrrigationBonus, fields.IrrigationTime, fields.IrrigationGovernment),
                        new((TerrainResult)fields.MiningResult, fields.MiningBonus, fields.MiningTime, fields.MiningGovernment),
                        (TerrainResult)fields.Transformation));
                }
            }
            catch (ArgumentException) { return Result(false, "invalid_choice"); }
            Runtime.Publish();
            return Result(true);
        }
        private static bool Shape(TerrainRuleEdit edit) => (edit.Kind == TerrainRuleEditKind.Fields) == (edit.Fields is not null)
            && (edit.Kind == TerrainRuleEditKind.Rename) == (edit.Name is not null)
            && (edit.Kind is TerrainRuleEditKind.Fields or TerrainRuleEditKind.Rename || edit.Row == 0)
            && (edit.Kind == TerrainRuleEditKind.Begin ? edit.Session == 0 : edit.Language is null);
        private void Close()
        {
            Runtime.EndRuleEditing();
            pin?.Dispose();
            pin = null;
            core = null;
            files = null;
            clamped = false;
            if (ReferenceEquals(game.terrainRuleEditorPort, this))
            { game.terrainRuleEditorPort = null; }
        }
        internal void CancelForDisposal()
        { if (Open) { _ = Apply(new(TerrainRuleEditKind.Cancel, Runtime.EditorRevision, sessionId)); } }
    }
}
