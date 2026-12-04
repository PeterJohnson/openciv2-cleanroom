using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P09 §§7–9 / N04: viewing owns a snapshot, never scores or upgrades, and needs the normal seat.
    private static void ThroneSinglePlayerPresentation()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        Equal(OpenCiv2.Contracts.CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var runtime = f.Loaded!; int observer = game.Player.Identity.Observer.Value;
        ref var civ = ref runtime.World.Civilizations[observer];
        civ.ThroneRoomUpgrades = -3;
        for (int i = 0; i < 8; i++) { civ.ThroneRoom[i] = (byte)(i % 5); }
        civ.ThroneRoom[8] = 0b1010101;
        byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
        var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
        var view = game.ReadThrone()!;
        Equal(game.Player.Identity, view.Observer); Equal(observer, view.Room.Civilization);
        Equal((short)-3, view.Room.Progress); Sequence(new byte[] { 0, 1, 2, 3, 4, 0, 1, 2 }, view.Room.Pieces);
        Sequence(new[] { true, false, true, false, true, false, true }, view.Room.Overlays);
        _ = game.ReadThrone();
        Sequence(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
        Equal(random, runtime.GameplayRandom.Capture()); Equal(cosmetic, runtime.PresentationRandom.Capture());
        civ.ThroneRoom[0] = 4; civ.ThroneRoom[8] = 0;
        Equal((byte)0, view.Room.Pieces[0]); Equal(true, view.Room.Overlays[0]);
        Equal((byte)4, game.ReadThrone()!.Room.Pieces[0]);
        game.Dispose(); Throws<ObjectDisposedException>(() => game.ReadThrone());
    }

    private static void ThroneHotseatPresentation()
    {
        using var f = new HotseatOwnerFixture(); var game = f.Start()!;
        Equal(null, game.ReadThrone());
        PumpHotseatOwner(game, () => game.CanSave);
        f.Runtime.World.Civilizations[1].ThroneRoom[0] = 2;
        f.Runtime.World.Civilizations[2].ThroneRoom[0] = 4;
        var first = game.ReadThrone()!;
        Equal(1, first.Observer.Observer.Value); Equal((byte)2, first.Room.Pieces[0]);
        int concealed = 0;
        f.Concealing = () => { ++concealed; Equal(null, game.ReadThrone()); };
        var password = game.BeginPasswordChange(); Equal(null, game.ReadThrone());
        game.AnswerPasswordChange(password, false); Equal(first.Observer, game.ReadThrone()!.Observer);
        _ = game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        Equal(true, concealed > 0); var second = game.ReadThrone()!;
        Equal(2, second.Observer.Observer.Value); Equal((byte)4, second.Room.Pieces[0]);
        Equal((byte)2, first.Room.Pieces[0]);
        game.Dispose(); Throws<ObjectDisposedException>(() => game.ReadThrone());
    }
}
