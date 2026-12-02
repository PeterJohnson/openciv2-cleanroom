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

/// <summary>Explicit host-owned CITY membership query and destination storage. Queries must be
/// pure; neither service is a player capability. The storage is already rooted by the host.</summary>
public sealed record EventEditorServices(Func<string, bool> KnownCityName, IBackupFileStorage Storage);

public sealed partial class SessionRuntime
{
    internal bool ContentEditing => state.ContentEditing;
    internal SessionActivity BeginEventEditing()
    {
        if (!EditorStatus.Available || !EditorStatus.Enabled)
        { throw new InvalidOperationException("Event editor is unavailable"); }
        var pin = new SessionActivity(state);
        state.EventEditing = true;
        return pin;
    }
    internal void EndEventEditing() => state.EventEditing = false;
}

public sealed partial class SinglePlayerGame
{
    private EventEditorPort? eventEditorPort;
    public IEventWorldEditor EventEditor(EventEditorServices services)
    {
        CheckAlive();
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.KnownCityName);
        ArgumentNullException.ThrowIfNull(services.Storage);
        return new EventEditorPort(this, services);
    }

    private sealed partial class EventEditorPort(SinglePlayerGame game, EventEditorServices services) : IEventWorldEditor
    {
        private const int MaximumFileBytes = 16 * 1024 * 1024;
        private ScenarioEventEditor? core;
        private SessionActivity? pin;
        private ulong sessionId;
        private string language = "TXT";
        private bool applying;
        private readonly Dictionary<ulong, string?> sounds = [];
        private NativeEventBindingState? savedBindings;
        private List<EventCityNameCheck>? checks;
        private bool Open => core is { Running: true };
        private SessionRuntime Runtime => game.runtime;
        private bool Admitted => Open && ReferenceEquals(game.eventEditorPort, this);
        private string CivilizationName(int slot) => CivilizationText.Plural(Runtime.World, Runtime.Process.Rules, slot);
        private string UnitName(int slot) => RuleText.Display(Runtime.Process.Rules.Definitions.Units[slot].Identity.Name);
        private string? SoundPath(string id) => game.nativeScenario?.Profile.Pack.Resources
            .FirstOrDefault(r => r.Id == id && r.Kind == ResourceKind.Audio)?.File.Receipt.Path;

        public bool KnownCityName(string name)
        {
            game.CheckAlive();
            if (game.eventEditorPort is { } active && !ReferenceEquals(active, this))
            { return active.KnownCityName(name); }
            return (Admitted || Runtime.EditorStatus is { Available: true, Enabled: true }) && services.KnownCityName(name);
        }
        private bool CheckCityName(string name)
        {
            bool known;
            try
            { known = services.KnownCityName(name); }
            catch (IOException) { known = false; }
            checks!.Add(new(name, known));
            return known;
        }
        private OwnedList<NativeEventSoundBinding> SoundChoices() => new(Enumerable.Range(0, Runtime.World.Events.Collection.Count)
            .Select(i => Runtime.World.Events.Collection.At(i).Identity).Select(id => new NativeEventSoundBinding(id, sounds.GetValueOrDefault(id))));

        public EventWorldResult Apply(EventWorldEdit edit)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(edit);
            if (game.eventEditorPort is { } active && !ReferenceEquals(active, this))
            { return active.Apply(edit); }
            if (applying)
            { throw new InvalidOperationException("Event editor callbacks cannot reenter Apply"); }
            applying = true;
            game.ownerWorkStarted = true;
            var recorder = Runtime.SinglePlayerRecorder;
            var view = recorder?.CaptureView();
            checks = [];
            var storage = new ObservedStorage(services.Storage);
            try
            {
                var result = Execute(edit, storage);
                recorder?.Record(new SinglePlayerReplayInput.EventEditor(edit, result,
                    new(new(checks), storage.ReadSucceeded, storage.Previous, storage.WriteSucceeded, storage.AttemptedSha256),
                    Convert.ToHexStringLower(SHA256.HashData(NativeWorldCodec.Encode(Runtime.World, Runtime.Process))),
                    NativeScenarioOwnerStateCodec.EditorEventBindingsSha256(
                        Open ? savedBindings : game.nativeScenario?.Events.CaptureBindings(Runtime.World), Open ? SoundChoices() : new([]))), view);
                return result;
            }
            catch { recorder?.Invalidate(); throw; }
            finally { applying = false; checks = null; }
        }

        private EventWorldResult Result(bool accepted, string code = "", ulong added = 0, bool clamp = false, bool? exported = null)
            => new(new(accepted, code), Open ? sessionId : 0, added, Open, clamp, exported);

        private EventWorldResult Execute(EventWorldEdit edit, ObservedStorage storage)
        {
            if (!Enum.IsDefined(edit.Kind) || !Shape(edit))
            { return Result(false, "invalid_edit"); }
            if (edit.Kind == EventWorldEditKind.Begin)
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
            if (Runtime.EditorRevision >= ulong.MaxValue - (edit.Kind == EventWorldEditKind.Cancel ? 0UL : 1UL))
            { return Result(false, "revision_exhausted"); }
            if (edit.Kind == EventWorldEditKind.Begin)
            {
                string extension = edit.Language ?? "TXT";
                if (extension.Length == 0 || extension.IndexOfAny(['/', '\\', '\0']) >= 0 || extension.Equals("BAK", StringComparison.OrdinalIgnoreCase))
                { return Result(false, "invalid_language"); }
                savedBindings = game.nativeScenario?.Events.CaptureBindings(Runtime.World);
                var media = game.nativeScenario?.Events.InspectBindings(Runtime.World);
                var prepared = new ScenarioEventEditor(Runtime.World.Events, CivilizationName, UnitName, CheckCityName,
                    new(NativeEventSnapshotCodec.MaximumEvents, 256 * 1024), SoundPath);
                try
                { pin = Runtime.BeginEventEditing(); }
                catch { prepared.Dispose(); throw; }
                core = prepared;
                sessionId = Runtime.EditorRevision + 1;
                game.eventEditorPort = this;
                language = extension;
                sounds.Clear();
                if (media is not null)
                { foreach (var binding in media) { sounds.Add(binding.Identity, binding.Resource); } }
                Runtime.Publish();
                return Result(true);
            }
            if (edit.Kind == EventWorldEditKind.Cancel)
            {
                core!.Cancel();
                Close();
                Runtime.Publish();
                return Result(true);
            }
            if (edit.Kind == EventWorldEditKind.Finish)
            {
                var media = SoundChoices();
                try
                { game.nativeScenario?.Events.ValidateEditorChanges(Runtime.World, media); }
                catch (InvalidDataException) { return Result(false, "invalid_event_media"); }
                bool? exported = null;
                EventEditorFinish finished;
                try
                {
                    finished = core!.Finish(() =>
                    {
                        game.nativeScenario?.Events.AcceptEditorChanges(Runtime.World, media);
                        ClassicEventFile.Write(storage, Runtime.World.Events.Collection,
                            Enumerable.Range(0, EntityLimits.Civilizations).Select(CivilizationName).ToArray(), language);
                    });
                    if (finished == EventEditorFinish.Exported)
                    { exported = true; }
                }
                catch (Exception error) when (error is IOException or InvalidDataException or ContentException or UnauthorizedAccessException or ArgumentException)
                { finished = EventEditorFinish.Exported; exported = false; }
                finally { if (!core!.Running) { Close(); } }
                Runtime.Publish();
                return Result(true, exported == false ? "event_output_failed" : "", clamp: finished == EventEditorFinish.ClampNotice, exported: exported);
            }
            ulong added = 0;
            EventEditResult result = edit.Kind switch
            {
                EventWorldEditKind.AddTrigger => core!.AddTrigger(edit.Trigger!, out added),
                EventWorldEditKind.EditTrigger => core!.EditTrigger(edit.Event, edit.Trigger!),
                EventWorldEditKind.DeleteTrigger => core!.DeleteTrigger(edit.Event),
                EventWorldEditKind.AddAction => core!.AddAction(edit.Event, edit.Action!),
                EventWorldEditKind.EditAction => core!.EditAction(edit.Event, edit.Action!),
                EventWorldEditKind.DeleteAction => core!.DeleteAction(edit.Event, edit.ActionKind!.Value),
                _ => throw new InvalidOperationException("Unrecognized event edit")
            };
            if (result != EventEditResult.Applied)
            {
                return Result(false, result switch
                {
                    EventEditResult.StaleTarget => "stale_target",
                    EventEditResult.CapacityExceeded => "event_capacity",
                    EventEditResult.Unavailable => "edit_unavailable",
                    _ => "invalid_choice"
                });
            }
            if (edit.Kind == EventWorldEditKind.DeleteTrigger)
            { sounds.Remove(edit.Event); }
            if (edit.Action is EventActionEdit.PlayWaveFile)
            { sounds[edit.Event] = null; }
            if (edit.Action is EventActionEdit.NativeSound sound)
            { sounds[edit.Event] = sound.Resource; }
            Runtime.Publish();
            return Result(true, added: added);
        }

        private static bool Shape(EventWorldEdit edit)
        {
            bool trigger = edit.Kind is EventWorldEditKind.AddTrigger or EventWorldEditKind.EditTrigger;
            bool action = edit.Kind is EventWorldEditKind.AddAction or EventWorldEditKind.EditAction;
            bool target = edit.Kind is EventWorldEditKind.EditTrigger or EventWorldEditKind.DeleteTrigger
                or EventWorldEditKind.AddAction or EventWorldEditKind.EditAction or EventWorldEditKind.DeleteAction;
            return trigger == (edit.Trigger is not null) && action == (edit.Action is not null)
                && (edit.Kind == EventWorldEditKind.DeleteAction) == edit.ActionKind.HasValue
                && target == (edit.Event != 0) && (edit.Kind == EventWorldEditKind.Begin ? edit.Session == 0 : edit.Language is null);
        }
        private void Close()
        {
            Runtime.EndEventEditing();
            pin?.Dispose();
            pin = null;
            core = null;
            if (ReferenceEquals(game.eventEditorPort, this))
            { game.eventEditorPort = null; }
            sounds.Clear();
            savedBindings = null;
        }
        internal void CancelForDisposal()
        {
            if (Open)
            { _ = Apply(new(EventWorldEditKind.Cancel, Runtime.EditorRevision, sessionId)); }
        }

        private sealed class ObservedStorage(IBackupFileStorage target) : IBackupFileStorage
        {
            public bool? ReadSucceeded, WriteSucceeded;
            public OwnedList<byte>? Previous;
            public string? AttemptedSha256;
            public byte[]? ReadAll(string path)
            {
                try
                {
                    var bytes = target.ReadAll(path);
                    if (bytes is { Length: > MaximumFileBytes })
                    { throw new InvalidDataException("Event file exceeds 16 MiB"); }
                    Previous = bytes is null ? null : new(bytes);
                    ReadSucceeded = true;
                    return bytes;
                }
                catch { ReadSucceeded = false; throw; }
            }
            public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes)
            {
                AttemptedSha256 = Convert.ToHexStringLower(SHA256.HashData(bytes));
                try
                { target.ReplaceWithBackup(path, backupPath, bytes); WriteSucceeded = true; }
                catch { WriteSucceeded = false; throw; }
            }
        }
    }
}
