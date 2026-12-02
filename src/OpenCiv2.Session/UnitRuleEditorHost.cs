using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Rules storage accepts captured qualified paths; events storage is rooted by
/// the host using the inspection's captured EventFiles context. Neither changes cwd.</summary>
public sealed record UnitRuleEditorServices(IExportFileStorage Rules, IBackupFileStorage Events);

public sealed partial class SinglePlayerGame
{
    private UnitRuleEditorPort? unitRuleEditorPort;
    public IUnitRuleEditor UnitRuleEditor(UnitRuleEditorServices services)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Rules);
        ArgumentNullException.ThrowIfNull(services.Events);
        return new UnitRuleEditorPort(this, services);
    }

    private sealed partial class UnitRuleEditorPort(SinglePlayerGame game, UnitRuleEditorServices services) : IUnitRuleEditor
    {
        private ClassicUnitRuleEditor? core;
        private SessionActivity? pin;
        private RuleFileContext? files;
        private EventFileContext? eventFiles;
        private ulong sessionId;
        private bool applying, clamped;
        private bool Open => core is { IsOpen: true };
        private bool Admitted => Open && ReferenceEquals(game.unitRuleEditorPort, this);
        internal bool AssetReady => Admitted && !applying && !game.unitSoundApplying && !game.assetApplying;
        internal bool AssetApplying => applying;
        private SessionRuntime Runtime => game.runtime;
        private RuleTables Rules => Runtime.Process.Rules.Definitions;
        private UnitRuleEditorPort? Other => game.unitRuleEditorPort is { } active && !ReferenceEquals(active, this) ? active : null;
        private static int Signed(byte value) => unchecked((sbyte)value);
        private static UnitRuleValues Values(ClassicUnitRuleFields fields) => new((int)fields.Prerequisite, (int)fields.ObsoleteBy,
            Signed((byte)fields.Role), Signed((byte)fields.Domain), fields.Cost, fields.Holds, fields.Movement, fields.Range,
            fields.Attack, fields.Defense, fields.HitPoints, fields.Firepower);
        private EventFileContext EventFiles(string language) => new(game.files.ScenarioDirectory, game.files.Text.Working,
            game.files.Text.Search, game.files.Text.Home, language);
        private OwnedList<UnitRuleRow> Rows()
        {
            var drafts = Open ? core!.Rows : null;
            int road = Rules.Cosmic.RoadMovementMultiplier;
            // Zero cannot produce a loaded S04 movement draft. Keep inspection available
            // to explain failed Begin, without inventing divided values.
            if (drafts is null && road == 0)
            { return new([]); }
            var flags = RuleCompatibility.CaptureUnitFlags(Rules);
            return new(Rules.Units.Select((row, i) => new UnitRuleRow(row.Identity.Id, drafts?[i].Name ?? row.Identity.Name,
                drafts is not null ? Values(drafts[i].Fields) : new((int)row.Prerequisite, (int)row.ObsoleteBy,
                    Signed((byte)row.Role), Signed((byte)row.Domain), Signed(row.CostRows), Signed(row.Capacity),
                    Signed(row.Movement) / road, Signed(row.Range), Signed(row.Attack), Signed(row.Defense), Signed(row.HitPoints) / 10, Signed(row.Firepower)),
                drafts?[i].Flags ?? (StateConversion.EncodeUnitAbilities(row.Abilities) | (flags?[i] ?? 0)))));
        }
        public UnitRuleInspection? Inspect()
        {
            game.CheckAlive();
            if (Other is { } other)
            { return other.Inspect(); }
            if (!Admitted && Runtime.EditorStatus is not { Available: true, Enabled: true })
            { return null; }
            int road = Rules.Cosmic.RoadMovementMultiplier;
            return new(Runtime.EditorRevision, Open ? sessionId : 0, Open, clamped, Rows(), new(Rules.Advances.Select(a => a.Identity.Name)),
                Open ? core!.MaximumMovement : road == 0 ? null : 127 / road, Open ? files : null,
                eventFiles ?? EventFiles(game.files.Text.Extension));
        }
        public OwnedList<string>? PreviewClassicWaves(UnitRuleEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            if (Other is { } other)
            { return other.PreviewClassicWaves(edit); }
            if (applying || !Admitted || clamped || edit.Kind != UnitRuleEditKind.Finish || !Shape(edit)
                || edit.Revision != Runtime.EditorRevision || edit.Session != sessionId || Runtime.EditorRevision == ulong.MaxValue)
            { return null; }
            var preview = new EventCollection();
            preview.Restore(Runtime.World.Events.Collection.Capture());
            var drafts = core!.Rows;
            for (int i = 0; i < RuleLimits.UnitTypes; ++i)
            {
                string previous = Rules.Units[i].Identity.Name;
                if (!string.Equals(previous, drafts[i].Name, StringComparison.Ordinal))
                { ScenarioEventUnitNames.Rename(preview, previous, drafts[i].Name); }
            }
            return game.nativeScenario?.Events.PreviewClassicWaves(Runtime.World, preview) ?? new(
                Enumerable.Range(0, preview.Count).Select(preview.At)
                    .Where(e => e.Values.Actions.PlayWaveFile && e.Strings[ScenarioPresentationActions.WaveNameField].Present)
                    .Select(e => e.Strings[ScenarioPresentationActions.WaveNameField].Value));
        }
        public UnitRuleResult Apply(UnitRuleEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            if (Other is { } other)
            { return other.Apply(edit); }
            if (applying || game.unitSoundApplying || game.assetApplying)
            { throw new InvalidOperationException("Rule editor callbacks cannot reenter Apply"); }
            applying = true;
            game.ownerWorkStarted = true;
            var recorder = Runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            var output = new RuleEditorObservedStorage(services.Rules);
            var events = new RuleEditorObservedStorage(services.Events);
            try
            {
                var result = Execute(edit, output, events);
                recorder?.Record(new SinglePlayerReplayInput.UnitRules(edit, result, output.Capture(), events.Capture(),
                    Convert.ToHexStringLower(SHA256.HashData(NativeWorldCodec.Encode(Runtime.World, Runtime.Process))),
                    SinglePlayerReplayCodec.UnitRuleDraftSha256(Rows()), NativeScenarioOwnerStateCodec.EditorEventBindingsSha256(
                        game.nativeScenario?.Events.CaptureBindings(Runtime.World), new([]))), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally { applying = false; }
        }
        private UnitRuleResult Result(bool accepted, string code = "", bool clamp = false, bool? exported = null,
            bool? eventsExported = null, int renamed = 0, bool homeBackup = false)
            => new(new(accepted, code), Open ? sessionId : 0, Open, clamp, exported, eventsExported, renamed, homeBackup);
        private UnitRuleResult Execute(UnitRuleEdit edit, IExportFileStorage output, IBackupFileStorage events)
        {
            if (!Enum.IsDefined(edit.Kind) || !Shape(edit))
            { return Result(false, "invalid_edit"); }
            if (edit.Kind == UnitRuleEditKind.Begin)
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
            if (edit.Kind == UnitRuleEditKind.Begin)
            {
                string language = edit.Language ?? game.files.Text.Extension;
                if (language.Length == 0 || language.IndexOfAny(['/', '\\', '\0', '.', ':']) >= 0 || language.Equals("BAK", StringComparison.OrdinalIgnoreCase))
                { return Result(false, "invalid_language"); }
                ClassicUnitRuleEditor prepared;
                try
                { prepared = new(Rules, Runtime.World.Events); }
                catch (ArgumentException) { return Result(false, "invalid_rules"); }
                if (game.nativeScenario is { } native)
                {
                    try
                    { native.Events.ValidateEditorChanges(Runtime.World, native.Events.InspectBindings(Runtime.World)); }
                    catch (InvalidDataException) { return Result(false, "invalid_event_media"); }
                }
                pin = Runtime.BeginRuleEditing();
                core = prepared;
                files = new(game.files.ScenarioDirectory, game.files.Text.Home, language);
                eventFiles = EventFiles(language);
                sessionId = Runtime.EditorRevision + 1;
                clamped = false;
                game.unitRuleEditorPort = this;
                Runtime.Publish();
                return Result(true);
            }
            if (edit.Kind == UnitRuleEditKind.Cancel)
            { core!.Cancel(); Close(); Runtime.Publish(); return Result(true); }
            if (edit.Kind == UnitRuleEditKind.Finish)
            {
                if (clamped)
                { clamped = false; Runtime.Publish(); return Result(true, clamp: true); }
                bool exported = false, homeBackup = files!.Scenario == files.Home;
                ClassicUnitRuleApply accepted;
                try
                {
                    accepted = core!.Apply(() =>
                    {
                        game.nativeScenario?.Events.AcceptUnitRuleChanges(Runtime.World);
                        ClassicEventFile.Write(events, Runtime.World.Events.Collection,
                            Enumerable.Range(0, EntityLimits.Civilizations).Select(i => CivilizationText.Plural(Runtime.World, Runtime.Process.Rules, i)).ToArray(), files.Language);
                    });
                    try
                    {
                        var prepared = ClassicRuleFile.PrepareUnits(output, Rules, files.Scenario, files.Home, files.Language);
                        ClassicRuleFile.Publish(output, prepared);
                        exported = true;
                    }
                    catch (Exception error) when (error is IOException or InvalidDataException or ContentException or UnauthorizedAccessException or ArgumentException) { }
                }
                finally { Close(); Runtime.Publish(); }
                string code = !exported ? accepted.EventsExported == false ? "event_and_rule_output_failed" : "rule_output_failed"
                    : accepted.EventsExported == false ? "event_output_failed" : "";
                return Result(true, code, exported: exported, eventsExported: accepted.EventsExported, renamed: accepted.RenamedReferences, homeBackup: homeBackup);
            }
            try
            {
                if (edit.Kind == UnitRuleEditKind.Rename)
                { core!.Rename(edit.Row, edit.Name!); }
                else if (edit.Kind == UnitRuleEditKind.Abilities)
                {
                    var reply = edit.Abilities!;
                    if (reply.Reply == 0 && (reply.Flags & ~StateConversion.UnitAbilitiesMask) != 0)
                    { return Result(false, "invalid_choice"); }
                    core!.Abilities(edit.Row, reply.Reply, StateConversion.DecodeUnitAbilities(reply.Flags));
                }
                else
                {
                    var fields = edit.Fields!;
                    if (fields.Prerequisite is < -2 or >= RuleLimits.Advances || fields.ObsoleteBy is < -2 or >= RuleLimits.Advances
                        || fields.Role is < 0 or > 7 || fields.Domain is < 0 or > 2)
                    { return Result(false, "invalid_choice"); }
                    clamped |= core!.SetFields(edit.Row, new((AdvanceReference)fields.Prerequisite, (AdvanceReference)fields.ObsoleteBy,
                        (RuleRole)fields.Role, (RuleDomain)fields.Domain, fields.Cost, fields.Holds, fields.Movement, fields.Range,
                        fields.Attack, fields.Defense, fields.HitPoints, fields.Firepower));
                }
            }
            catch (ArgumentException) { return Result(false, "invalid_choice"); }
            Runtime.Publish();
            return Result(true);
        }
        private static bool Shape(UnitRuleEdit edit) => (edit.Kind == UnitRuleEditKind.Fields) == (edit.Fields is not null)
            && (edit.Kind == UnitRuleEditKind.Rename) == (edit.Name is not null) && (edit.Kind == UnitRuleEditKind.Abilities) == (edit.Abilities is not null)
            && (edit.Kind is UnitRuleEditKind.Fields or UnitRuleEditKind.Rename or UnitRuleEditKind.Abilities || edit.Row == 0)
            && (edit.Kind == UnitRuleEditKind.Begin ? edit.Session == 0 : edit.Language is null);
        private void Close()
        {
            Runtime.EndRuleEditing();
            pin?.Dispose();
            pin = null;
            core = null;
            files = null;
            eventFiles = null;
            clamped = false;
            if (ReferenceEquals(game.unitRuleEditorPort, this))
            { game.unitRuleEditorPort = null; }
        }
        internal void CancelForDisposal()
        { if (Open) { _ = Apply(new(UnitRuleEditKind.Cancel, Runtime.EditorRevision, sessionId)); } }
    }
}
