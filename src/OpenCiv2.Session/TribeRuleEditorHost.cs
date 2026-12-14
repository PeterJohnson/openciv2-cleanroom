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

public sealed record TribeRuleEditorServices(IExportFileStorage Rules, IExportFileStorage City);

public sealed partial class SinglePlayerGame
{
    private TribeRuleEditorPort? tribeRuleEditorPort;
    public ITribeRuleEditor TribeRuleEditor(TribeRuleEditorServices services)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.Rules);
        ArgumentNullException.ThrowIfNull(services.City);
        return new TribeRuleEditorPort(this, services);
    }
    private sealed class TribeRuleEditorPort(SinglePlayerGame game, TribeRuleEditorServices services) : ITribeRuleEditor
    {
        private Core.TribeRuleEditor? core;
        private SessionActivity? pin;
        private RuleFileContext? files;
        private ulong sessionId;
        private bool applying;
        private bool Open => core is { IsOpen: true };
        private bool Admitted => Open && ReferenceEquals(game.tribeRuleEditorPort, this);
        private SessionRuntime Runtime => game.runtime;
        private RuleState Rules => Runtime.Process.Rules;
        private TribeRuleEditorPort? Other => game.tribeRuleEditorPort is { } active && !ReferenceEquals(active, this) ? active : null;
        private TribeNameDetails Names(int tribe)
        {
            var leader = Rules.Leaders[tribe];
            int owner = Array.FindIndex(Runtime.World.Civilizations, 1, EntityLimits.Civilizations - 1, civ => civ.Tribe == tribe);
            // C01 always uses the rule plural, even after S02 sets a custom local name.
            string key = leader.Plural.Text;
            Core.City.CityNameList[] lists;
            try
            { lists = game.session.EditorNames.MatchingLists(key).ToArray(); }
            catch (ContentException) { lists = []; } // A native name may be outside the classic code page.
            return new(leader.Names[0].Text, leader.Names[1].Text,
                owner < 0 ? null : CivilizationText.Leader(Runtime.World, Rules, owner), key,
                lists.FirstOrDefault()?.Names ?? new([]), lists.Length);
        }
        private TribeRuleInspection Snapshot()
        {
            var rows = Open ? core!.Rows.Select((r, i) => new TribeRuleRow(Rules.Definitions.Tribes[i].Id, r.Plural, r.Adjective,
                new(r.Fields.CityStyle, r.Fields.Attack, r.Fields.Expansion, r.Fields.Civilization))
            { Names = Names(i) }) : Rules.Leaders.Select((leader, tribe) =>
                {
                    int owner = Array.FindIndex(Runtime.World.Civilizations, 1, EntityLimits.Civilizations - 1, civ => civ.Tribe == tribe);
                    return new TribeRuleRow(Rules.Definitions.Tribes[tribe].Id,
                        owner < 0 ? leader.Plural.Text : CivilizationText.Plural(Runtime.World, Rules, owner),
                        owner < 0 ? leader.Adjective.Text : CivilizationText.Adjective(Runtime.World, Rules, owner),
                        new(owner < 0 ? leader.CityStyle : Runtime.World.Names[owner].CityStyle, leader.Attack + 1, leader.Expand + 1, leader.Civilize + 1));
                });
            var governments = Open ? core!.Governments : new OwnedList<GovernmentRule>(Rules.Definitions.Governments);
            var commodities = Open ? core!.Commodities : new OwnedList<string>(Rules.Definitions.Commodities.Select(c => c.Name));
            return new(Runtime.EditorRevision, Open ? sessionId : 0, Open, new(rows),
                new(governments.Select(g => new TribeGovernmentRow(g.Identity.Id, g.Identity.Name, g.Titles.Male, g.Titles.Female))),
                new(commodities.Select((name, i) => new TribeCommodityRow(Rules.Definitions.Commodities[i].Id, name))), Open ? files : null);
        }
        public TribeRuleInspection? Inspect()
        {
            game.CheckAlive();
            if (Other is { } other)
            { return other.Inspect(); }
            if (!Admitted && Runtime.EditorStatus is not { Available: true, Enabled: true })
            { return null; }
            return Snapshot();
        }
        public TribeRuleResult Apply(TribeRuleEdit edit)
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
            var rules = new RuleEditorObservedStorage(services.Rules);
            var city = new RuleEditorObservedStorage(services.City);
            try
            {
                var result = Execute(edit, rules, city);
                recorder?.Record(new SinglePlayerReplayInput.TribeRules(edit, result, rules.Capture(), city.Capture(),
                    Convert.ToHexStringLower(SHA256.HashData(NativeWorldCodec.Encode(Runtime.World, Runtime.Process))),
                    SinglePlayerReplayCodec.TribeRuleDraftSha256(Snapshot())), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally { applying = false; }
        }
        private TribeRuleResult Result(bool accepted, string code = "", CityNameOutput city = CityNameOutput.NotAttempted, bool? exported = null, bool homeBackup = false)
            => new(new(accepted, code), Open ? sessionId : 0, Open, city, exported, homeBackup);
        private TribeRuleResult Execute(TribeRuleEdit edit, IExportFileStorage ruleStorage, IExportFileStorage cityStorage)
        {
            if (!Enum.IsDefined(edit.Kind) || !Shape(edit))
            { return Result(false, "invalid_edit"); }
            if (edit.Kind == TribeRuleEditKind.Begin)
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
            if (edit.Kind == TribeRuleEditKind.Begin)
            {
                string language = edit.Language ?? game.files.Text.Extension;
                if (language.Length == 0 || language.IndexOfAny(['/', '\\', '\0', '.', ':']) >= 0
                    || language.Equals("BAK", StringComparison.OrdinalIgnoreCase) || language.Equals("TMP", StringComparison.OrdinalIgnoreCase))
                { return Result(false, "invalid_language"); }
                Core.TribeRuleEditor prepared;
                try
                { prepared = new(Runtime.World, Rules); }
                catch (ArgumentException) { return Result(false, "invalid_rules"); }
                pin = Runtime.BeginRuleEditing();
                core = prepared;
                files = new(game.files.ScenarioDirectory, game.files.Text.Home, language);
                sessionId = Runtime.EditorRevision + 1;
                game.tribeRuleEditorPort = this;
                Runtime.Publish();
                return Result(true);
            }
            if (edit.Kind == TribeRuleEditKind.Cancel)
            { core!.Cancel(); Close(); Runtime.Publish(); return Result(true); }
            if (edit.Kind == TribeRuleEditKind.Finish)
            {
                var city = CityNameOutput.Failed;
                try
                {
                    var prepared = ClassicCityNameFile.Prepare(cityStorage, core!.CityNames(), files!.Scenario, files.Home, TextCase.Ascii, files.Language);
                    ClassicCityNameFile.Publish(cityStorage, prepared);
                    city = prepared.Kind switch { ClassicCityFileKind.HomeSkipped => CityNameOutput.HomeSkipped, ClassicCityFileKind.Absent => CityNameOutput.Absent, _ => CityNameOutput.Written };
                }
                catch (Exception error) when (OutputFailure(error)) { }
                core!.Apply();
                bool exported = false, homeBackup = files!.Scenario == files.Home;
                try
                {
                    var prepared = ClassicRuleFile.PrepareTribes(ruleStorage, Rules, files.Scenario, files.Home, files.Language);
                    ClassicRuleFile.Publish(ruleStorage, prepared);
                    exported = true;
                }
                catch (Exception error) when (OutputFailure(error)) { }
                finally { Close(); Runtime.Publish(); }
                string code = city == CityNameOutput.Failed ? exported ? "city_output_failed" : "city_and_rule_output_failed" : exported ? "" : "rule_output_failed";
                return Result(true, code, city, exported, homeBackup);
            }
            try
            {
                switch (edit.Kind)
                {
                    case TribeRuleEditKind.Fields:
                        var f = edit.Fields!;
                        core!.SetFields(edit.Row, new(f.CityStyle, f.Attack, f.Expansion, f.Civilization));
                        break;
                    case TribeRuleEditKind.RenameGovernment:
                        core!.RenameGovernment(edit.Row, edit.Name!);
                        break;
                    case TribeRuleEditKind.RenameTitle:
                        core!.RenameTitle(edit.Row, edit.Name!);
                        break;
                    case TribeRuleEditKind.RenameCommodity:
                        core!.RenameCommodity(edit.Row, edit.Name!);
                        break;
                }
            }
            catch (ArgumentException) { return Result(false, "invalid_choice"); }
            Runtime.Publish();
            return Result(true);
        }
        private static bool OutputFailure(Exception error) => error is IOException or InvalidDataException or ContentException or UnauthorizedAccessException or ArgumentException or TextException;
        private static bool Rename(TribeRuleEditKind kind) => kind is TribeRuleEditKind.RenameGovernment or TribeRuleEditKind.RenameTitle or TribeRuleEditKind.RenameCommodity;
        private static bool Shape(TribeRuleEdit edit) => (edit.Kind == TribeRuleEditKind.Fields) == (edit.Fields is not null)
            && Rename(edit.Kind) == (edit.Name is not null)
            && (edit.Kind == TribeRuleEditKind.Fields || Rename(edit.Kind) || edit.Row == 0)
            && (edit.Kind == TribeRuleEditKind.Begin ? edit.Session == 0 : edit.Language is null);
        private void Close()
        {
            Runtime.EndRuleEditing();
            pin?.Dispose();
            pin = null;
            core = null;
            files = null;
            if (ReferenceEquals(game.tribeRuleEditorPort, this))
            { game.tribeRuleEditorPort = null; }
        }
        internal void CancelForDisposal()
        { if (Open) { _ = Apply(new(TribeRuleEditKind.Cancel, Runtime.EditorRevision, sessionId)); } }
    }
}
