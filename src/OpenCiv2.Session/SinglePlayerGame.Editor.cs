using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerGame
{
    private IWorldEditor? editor;
    /// <summary>Trusted desktop/editor host port, separate from Player and scenario authority.</summary>
    public IWorldEditor Editor
    {
        get
        {
            CheckAlive();
            return editor ??= new EditorPort(this);
        }
    }

    private sealed class EditorPort(SinglePlayerGame game) : IWorldEditor
    {
        public WorldEditorStatus Status
        {
            get
            {
                game.CheckAlive();
                return game.runtime.EditorStatus;
            }
        }
        public WorldEditorTile? Inspect(MapPoint position)
        {
            game.CheckAlive();
            return game.runtime.InspectEditor(position);
        }
        public InputReceipt Apply(WorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var receipt = game.runtime.ApplyEditor(edit);
                if (recorder is not null)
                {
                    string world = Convert.ToHexStringLower(SHA256.HashData(NativeWorldRecordCodec.Encode(game.runtime.World)));
                    recorder.Record(new SinglePlayerReplayInput.Editor(edit, receipt, world), view);
                }
                return receipt;
            }
            catch
            {
                recorder?.Invalidate();
                throw;
            }
        }
        public WorldEditorTerrain? InspectTerrain(MapPoint position)
        { game.CheckAlive(); return game.runtime.InspectEditorTerrain(position); }
        public InputReceipt ApplyTerrain(TerrainWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var receipt = game.runtime.ApplyEditor(edit, (game.files.RecordBytes?.For(game.runtime.World.Lifetime) ?? RecordCompatibility.Find(game.runtime.World.Lifetime))?.Map);
                if (recorder is not null)
                {
                    recorder.Record(new SinglePlayerReplayInput.TerrainEditor(edit, receipt,
                        Convert.ToHexStringLower(SHA256.HashData(NativeWorldRecordCodec.Encode(game.runtime.World))),
                        NativeScenarioOwnerStateCodec.EditorFilesSha256(game.files, game.runtime.World)), view);
                }

                return receipt;
            }
            catch { recorder?.Invalidate(); throw; }
        }
        public WorldEditorScenario? InspectScenario()
        {
            game.CheckAlive();
            return game.runtime.InspectEditorScenario();
        }
        public InputReceipt ApplyScenario(ScenarioWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var receipt = game.runtime.ApplyEditor(edit);
                if (recorder is not null)
                {
                    string world = Convert.ToHexStringLower(SHA256.HashData(NativeWorldRecordCodec.Encode(game.runtime.World)));
                    recorder.Record(new SinglePlayerReplayInput.ScenarioEditor(edit, receipt, world), view);
                }
                return receipt;
            }
            catch { recorder?.Invalidate(); throw; }
        }
        public WorldEditorCivilizations? InspectCivilizations()
        {
            game.CheckAlive();
            return game.runtime.InspectEditorCivilizations();
        }
        public WorldEditorControl? InspectControl()
        { game.CheckAlive(); return game.runtime.InspectEditorControl(); }
        public MapObservation? ObserveMap()
        { game.CheckAlive(); return game.runtime.ObserveEditorMap(game.Player); }
        public InputReceipt ApplyControl(ControlWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var receipt = game.runtime.ApplyEditorControl(edit, game.Player, out var player);
                game.Player = player;
                recorder?.Record(new SinglePlayerReplayInput.ControlEditor(edit, receipt,
                    Convert.ToHexStringLower(SHA256.HashData(NativeWorldCodec.Encode(game.runtime.World, game.runtime.Process)))), view);
                return receipt;
            }
            catch { recorder?.Invalidate(); throw; }
        }
        public WorldEditorTechnologies? InspectTechnologies(CivilizationSlot civilization)
        {
            game.CheckAlive();
            return game.runtime.InspectEditorTechnologies(civilization);
        }
        public WorldEditorUnitCreation? InspectUnitCreation(CivilizationSlot owner, bool showObsolete = false, bool ignorePrerequisites = false)
        { game.CheckAlive(); return game.runtime.InspectEditorUnitCreation(owner, showObsolete, ignorePrerequisites); }
        public CommandUpdate SubmitDestruction(DestructionWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var update = game.runtime.SubmitEditorDestruction(edit, game.Player);
                recorder?.Record(new SinglePlayerReplayInput.DestructionEditor(edit, update.Correlation.Command, update.Status, update.Code), view);
                return update;
            }
            catch { recorder?.Invalidate(); throw; }
        }
        public CommandUpdate SubmitUnitCreation(UnitCreationWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var update = game.runtime.SubmitEditorUnitCreation(edit, game.Player);
                recorder?.Record(new SinglePlayerReplayInput.UnitCreationEditor(edit, update.Correlation.Command, update.Status, update.Code), view);
                return update;
            }
            catch { recorder?.Invalidate(); throw; }
        }
        public CommandUpdate SubmitTechnology(TechnologyWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var update = game.runtime.SubmitEditorTechnology(edit, game.Player);
                recorder?.Record(new SinglePlayerReplayInput.TechnologyEditor(edit, update.Correlation.Command,
                    update.Status, update.Code), view);
                return update;
            }
            catch { recorder?.Invalidate(); throw; }
        }
        public CommandUpdate SubmitGovernmentSelection(GovernmentSelectionWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var update = game.runtime.SubmitEditorGovernmentSelection(edit, game.Player);
                recorder?.Record(new SinglePlayerReplayInput.GovernmentSelectionEditor(edit, update.Correlation.Command,
                    update.Status, update.Code), view);
                return update;
            }
            catch { recorder?.Invalidate(); throw; }
        }
        public CommandUpdate SubmitResearchCompletion(ResearchCompletionWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var update = game.runtime.SubmitEditorResearchCompletion(edit, game.Player);
                recorder?.Record(new SinglePlayerReplayInput.ResearchCompletionEditor(edit, update.Correlation.Command,
                    update.Status, update.Code), view);
                return update;
            }
            catch { recorder?.Invalidate(); throw; }
        }
        public CommandUpdate SubmitResearchChoice(ResearchChoiceWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var update = game.runtime.SubmitEditorResearchChoice(edit, game.Player);
                recorder?.Record(new SinglePlayerReplayInput.ResearchChoiceEditor(edit, update.Correlation.Command,
                    update.Status, update.Code), view);
                return update;
            }
            catch { recorder?.Invalidate(); throw; }
        }
        public InputReceipt ApplyCivilization(CivilizationWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            game.ownerWorkStarted = true;
            var recorder = game.runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            try
            {
                var receipt = game.runtime.ApplyEditor(edit);
                if (recorder is not null)
                {
                    string world = Convert.ToHexStringLower(SHA256.HashData(NativeWorldRecordCodec.Encode(game.runtime.World)));
                    string process = Convert.ToHexStringLower(SHA256.HashData(NativeProcessCodec.Encode(game.runtime.Process)));
                    recorder.Record(new SinglePlayerReplayInput.CivilizationEditor(edit, receipt, world, process), view);
                }
                return receipt;
            }
            catch
            {
                recorder?.Invalidate();
                throw;
            }
        }
    }
}
