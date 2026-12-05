using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>Actual generated two-seat engine for the optional desktop probe.
    /// Uses specification-derived fixture content; no original-game oracle claim.</summary>
    public sealed class DesktopHotseatOwnerFixture : IDisposable
    {
        private readonly HotseatOwnerFixture source = new();
        private readonly LoadedOwnerFixture target = new();
        public NativeHotseatOwnerState Saved { get; }
        public LoadedSinglePlayerServices Services { get; }
        public SessionRuntime SourceRuntime => source.Runtime;
        public SessionRuntime TargetRuntime => target.Candidate!;
        public IPlayerClient SourcePlayer => source.Game!.Player!;
        public DesktopHotseatOwnerFixture(bool customRules = false, int timerSeconds = 2)
        {
            if (customRules) { source.Services = source.Services with { Bundle = CustomFortressBundle() }; }
            source.Options.Timer = _ => timerSeconds;
            var game = source.Start()!; PumpHotseatOwner(game, () => game.CanSave);
            var change = game.BeginPasswordChange(); game.AnswerPasswordChange(change, true, "Secret");
            game.AnswerPasswordChange(game.PendingPasswordChange!, true);
            source.Cursor = new(12, 10);
            Saved = NativeHotseatOwnerStateCodec.Decode(NativeHotseatOwnerStateCodec.Encode(game.CaptureNativeOwner()));
            Services = NativeOwnerRestoreServices(target);
        }
        public void CheckWorld() => SameHotseatOwners(source.Runtime, target.Candidate!);
        public NativeHotseatOwnerState CaptureWithPlayer()
        {
            var player = source.Game!.Bind(ControllerKind.Automation);
            try { return source.Game.CaptureNativeOwner(new OwnedList<ClientIdentity>([player.Identity])); }
            finally { source.Game.Revoke(player.Identity); }
        }
        public void ExpireAndAdvanceSource()
        {
            using var clock = new TurnTimerFixture(source.Runtime.World);
            clock.Timer.Tick();
            PumpHotseatOwner(source.Game!, () => source.Game!.CanSave && source.Game.Player!.Identity.Observer.Value == 2);
        }
        public void Dispose() { target.Dispose(); source.Dispose(); }
    }
}
