using System.Security.Cryptography;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopHotseatReplayChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Directory.CreateDirectory(output);
        string root = Path.Combine(Path.GetTempPath(), "oc2-hotseat-replay-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string input = Path.Combine(root, "initial.oc2save"), timed = Path.Combine(root, "timed.oc2save");
            FoundationSuite.WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
            {
                runtime.World.Multiplayer.Saved.TurnTimeLimit = 0;
                var change = game.BeginPasswordChange(); game.AnswerPasswordChange(change, true, "Secret");
                game.AnswerPasswordChange(game.PendingPasswordChange!, true);
                // Protect both seats so foreign access exercises rejected and successful authentication.
                runtime.World.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c is 1 or 2 ? "Secret" : ""));
                runtime.World.Multiplayer.Passwords.Pending[1] = runtime.World.Multiplayer.Passwords.Pending[2] = true;
                var engine = game.CaptureNativeScenarioOwner();
                var resources = ClassicGameplayResources.Capture(new(root), new(root, root, root), "GAME", new(), root, root);
                var state = new HotseatDesktopState(engine, new(engine.View.Cursor, null, null, null, null, false, null, false, false),
                    new(0, 0, 0, false, false, false, 0));
                File.WriteAllBytes(input, DesktopHotseatSaveCodec.Encode(new(state, resources, false) { Tasks = new(InitialTaskArchive()) }));
                runtime.World.Multiplayer.Saved.TurnTimeLimit = 2000;
                File.WriteAllBytes(timed, DesktopHotseatSaveCodec.Encode(new(state with { Engine = game.CaptureNativeScenarioOwner() }, resources, false)
                { Tasks = new(InitialTaskArchive()) }));
            }, stateVersion: 1, wave: Wave());
            using var recording = new DesktopReplayRecording(ContentIdentity.Sha256("desktop-hotseat-check/1"u8));
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = recording.StartHotseat(new("", 1, false, LoadPath: input, Hotseat: true), Path.Combine(root, "storage"),
                presentation, _ => Task.FromResult(new SetupReply(0, [], [])), CancellationToken.None, new Producer())!;
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, pinnedFonts: false, cancelLoad: () => { });
            var window = new Window { Width = 1200, Height = 850, Content = view };
            window.Show(); Dispatcher.UIThread.RunJobs();
            owner.Answer(owner.Access!, true, "Secret");
            Require(owner.Ready, "initial private authentication");
            owner.MarkInstalled();
            int actor = owner.Player!.Identity.Observer.Value;
            var task = owner.Game.BindDeclaredScenarioScript("task.main");
            var recipient = task.Grant.Recipients.Single(r => r.Civilization.Value != actor);
            task.Submit(new(SessionRuntime.ScenarioDialog, new([
                new("recipient", new CommandValue.Text(recipient.Participant.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))),
                new("spec", new CommandValue.Text("""{"version":1,"kind":"choose","prompt":"Private replay branch","options":[{"id":"accept","label":"Accept"},{"id":"decline","label":"Decline"}]}"""))])));
            Pump(() => owner.Access is not null);
            owner.Answer(owner.Access!, true, "Wrong");
            Require(owner.Player is null, "wrong password retains private concealment");
            owner.Answer(owner.Access!, true, "Secret");
            Require(owner.Decision?.Interaction is not null, "foreign private choice restored");
            owner.Player!.Reply(owner.Decision!.Interaction!.Id, 0);
            Pump(() => owner.Player?.Identity.Observer.Value == actor && owner.CanCaptureNativeScenarioWithPlayers(OwnedList<ClientIdentity>.Empty));
            for (int handoff = 0; handoff < 2; ++handoff)
            {
                int before = owner.Player!.Identity.Observer.Value;
                owner.Player.Updates();
                var end = owner.Player.Submit(new(SinglePlayerSession.EndTurn, new([])));
                Require(end.Status != CommandStatus.Rejected, "end turn accepted: " + end.Code);
                Pump(() => owner.Player is not null && owner.Player.Identity.Observer.Value != before
                    && owner.CanCaptureNativeScenarioWithPlayers(OwnedList<ClientIdentity>.Empty));
            }
            void Pump(Func<bool> ready)
            {
                for (int i = 0; i < 200000 && !ready(); ++i)
                {
                    owner.NotifyExecutionBoundary();
                    if (owner.Access is { } access) { owner.Answer(access, true, "Secret"); }
                    else if (owner.Handoff is { ReadyForReply: true } handoff) { owner.Answer(handoff, true, "Secret"); }
                    else if (owner.Decision is { Status: CommandStatus.AwaitingInteraction, Interaction: { } decision })
                    { owner.Player!.Reply(decision.Id, 0); }
                    else { Require(owner.AdvanceOne(), "owner makes progress: " + owner.Failure + " decision=" + owner.Decision?.Interaction?.Spec); }
                    Require(!owner.Stopped, owner.Failure);
                }
                Require(ready(), "owner reaches the expected boundary");
            }
            byte[] finalOwner = NativeHotseatOwnerStateCodec.Encode(owner.CaptureNativeScenario(OwnedList<ClientIdentity>.Empty).Engine);
            Require(finalOwner.AsSpan().StartsWith("OC2HOT05"u8), "settled scenario owner encoding");
            var reader = new ByteReader(finalOwner.AsSpan(8));
            byte[] expected = reader.Take(reader.I32()).ToArray();
            owner.Dispose(); window.Close();
            byte[] trace = recording.Capture();
            using (var timedRecording = new DesktopReplayRecording(ContentIdentity.Sha256("desktop-hotseat-check/1"u8)))
            {
                var timedPresentation = new SinglePlayerDesktopPresentation();
                using var timedOwner = timedRecording.StartHotseat(new("", 1, false, LoadPath: timed, Hotseat: true), Path.Combine(root, "timed-storage"),
                    timedPresentation, _ => Task.FromResult(new SetupReply(0, [], [])), CancellationToken.None, new Producer())!;
                var timedView = new SinglePlayerView(timedOwner, timedPresentation, painter, pinnedFonts: false, cancelLoad: () => { });
                timedOwner.Answer(timedOwner.Access!, true, "Secret"); timedOwner.MarkInstalled(); timedOwner.NotifyExecutionBoundary();
                Require(timedOwner.Ready && !timedOwner.Stopped, "replay rejection preserves timed play");
                timedOwner.Dispose();
                try { timedRecording.Capture(); throw new Exception("Timed replay must reject"); }
                catch (InvalidOperationException e) { Require(e.Message.Contains("timers", StringComparison.Ordinal), "explicit timer rejection"); }
            }
            Directory.Delete(root, true);
            Reject(() => DesktopReplayRecording.Replay(trace));
            Reject(() => DesktopReplayRecording.Replay(trace, hotseat: new((_, _) => false, _ => "Secret")));
            Reject(() => DesktopReplayRecording.Replay(trace, hotseat: new((_, _) => true, _ => "Wrong")));
            var decoded = DesktopHotseatReplayCodec.Decode(trace);
            var changed = DesktopHotseatReplayCodec.Environment(decoded.Environment);
            byte[] changedServices = DesktopHotseatReplayCodec.Environment(changed with { PrepareScenarioText = !changed.PrepareScenarioText });
            byte[] changedTrace = DesktopHotseatReplayCodec.Encode(decoded.Document, changedServices, decoded.WorldHash);
            Reject(() => DesktopReplayRecording.Replay(changedTrace, hotseat: new((_, _) => true,
                _ => throw new Exception("Changed services must reject before requesting a password"))));
            var damaged = (byte[])trace.Clone(); damaged[^1] ^= 1;
            Reject(() => DesktopReplayRecording.Replay(damaged, hotseat: new((_, _) => true, _ => "Secret")));
            var passwords = new List<string>();
            byte[] actual = DesktopReplayRecording.Replay(trace, hotseat: new((initial, bindings) => initial.Count == 0 && bindings.Count == 1,
                request =>
                {
                    string value = request.Input is SinglePlayerReplayInput.HotseatAccess { Accepted: true, Granted: false } ? "Wrong" : "Secret";
                    passwords.Add(value); return value;
                }));
            Require(actual.AsSpan().SequenceEqual(expected), "complete replay world/process matches after source deletion");
            File.WriteAllBytes(Path.Combine(output, "hotseat.replay"), trace);
            File.WriteAllBytes(Path.Combine(output, "expected.world"), expected);
            File.WriteAllText(Path.Combine(output, "credentials.json"), JsonSerializer.Serialize(passwords));
            File.WriteAllText(Path.Combine(output, "hotseat-replay.json"), JsonSerializer.Serialize(new
            { passed = true, prompts = passwords.Count, sourceDeleted = true, privateChoice = true, handoffs = 2, rejectionChecks = 6, timedPlayPreserved = true, worldSha256 = Convert.ToHexStringLower(SHA256.HashData(actual)) }));
            File.WriteAllText(Path.Combine(output, "hotseat-replay.identity.json"), ApplicationIdentity.Read(typeof(DesktopHotseatReplayChecks).Assembly,
                typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly, typeof(ClassicGameplayResources).Assembly));
        }
        finally { if (Directory.Exists(root)) { Directory.Delete(root, true); } }
    }
    private static byte[] Wave()
    {
        var w = new ByteWriter(); w.Append("RIFF"u8); w.I32(38); w.Append("WAVEfmt "u8);
        w.I32(16); w.U16(1); w.U16(1); w.I32(8000); w.I32(8000); w.U16(1); w.U16(8);
        w.Append("data"u8); w.I32(2); w.Append([128, 128]); return w.ToArray();
    }
    // An unstarted OC2HST01 task set. This test producer intentionally never starts
    // an interpreter; normal launcher restoration is qualified separately.
    private static byte[] InitialTaskArchive()
    {
        var w = new ByteWriter(); w.Append("OC2HST01"u8);
        w.U8(0); w.I32(0); w.U8(0); w.I32(0); w.I32(0);
        w.Append(SHA256.HashData(w.ToArray())); return w.ToArray();
    }
    private sealed class Producer : IDesktopHotseatPersistence
    {
        public void Prepare(HotseatDesktopGame owner, DesktopHotseatTaskSave save) { }
        public IDesktopHotseatRestore Read(byte[] bytes, NativeHotseatOwnerState engine)
        {
            Require(bytes.AsSpan().SequenceEqual(InitialTaskArchive()) && engine.ActivatedScenarioScripts.Count == 0,
                "test producer accepts only its unstarted task set");
            return new Restore(engine);
        }
    }
    private sealed class Restore(NativeHotseatOwnerState engine) : IDesktopHotseatRestore
    {
        public OwnedList<ClientIdentity> PlayerAuthorizations => engine.PlayerAuthorizations;
        public OwnedList<ScenarioAuthorization>? ScenarioAuthorizations => engine.ScenarioAuthorizations;
        public bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation) => true;
        public void Attach(HotseatDesktopGame owner, DesktopHotseatTaskSave save) { }
    }
    private static void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } }
    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Expected replay rejection");
    }
}
