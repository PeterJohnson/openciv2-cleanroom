using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static void WithRestoredHotseatAutomation(NativeHotseatOwnerState saved, Action<HotseatGame, SessionRuntime> run,
        OwnedList<ClientIdentity>? approved = null)
    {
        using var target = new HotseatNativeRestoreFixture();
        var game = target.Restore(saved, approved);
        run(game, target.Runtime);
    }

    public static void PumpHotseatAutomation(HotseatGame game, Func<bool> ready) => PumpHotseatOwner(game, ready);

    /// <summary>Actual generated two-seat owner with authored setup/content for
    /// the optional Lua suite. The host still owns handoff and session pumping.</summary>
    public sealed class HotseatAutomationFixture : IDisposable
    {
        private readonly HotseatOwnerFixture source = new();
        public HotseatGame Game { get; }
        public SessionRuntime Runtime => source.Runtime;
        public Action? Concealing { set => source.Concealing = value; }
        public HotseatAutomationFixture()
        {
            Game = source.Start()!;
            PumpToSeat(1);
        }
        public void PumpToSeat(int civilization) => PumpHotseatOwner(Game,
            () => Game.CanSave && Game.Player!.Identity.Observer.Value == civilization);
        public void Dispose() => source.Dispose();
    }
}
