using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void CouncilPrivateMedia()
    {
        WithNativeCouncilOwner((game, runtime) =>
        {
            runtime.World.Civilizations[game.Player.Identity.Observer.Value].Government = Government.Monarchy;
            var command = game.Player.Submit(new(LocalGameplaySession.Council, new([]))).Correlation.Command;
            Equal(null, game.ReadCouncil(command, new(0))); game.AdvanceOne();
            var update = game.Player.Result(command)!; var id = update.Interaction!.Id;
            var saved = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.PresentationRandom.Capture();
            var media = game.ReadCouncil(command, id)!; Equal(game.Player.Identity, media.Observer);
            BytesEqual([1, 2, 3], media.Chapters[0].Clip!.Resource.File.Bytes.ToArray());
            Equal(media, game.ReadCouncil(command, id)); Equal(null, game.ReadCouncil(command, new(0)));
            RestoreCouncilOwner(game, false, new([]), (restored, _, _) =>
            {
                Equal(media.Chapters, restored.ReadCouncil(command, id)!.Chapters);
                Equal(true, restored.Player.Reply(id, 1).Accepted);
                Equal(null, restored.ReadCouncil(command, id));
            });
            Equal(random, runtime.PresentationRandom.Capture()); BytesEqual(saved, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            Equal(true, game.Player.Reply(id, 5).Accepted); Equal(null, game.ReadCouncil(command, id));
        }, [1, 2, 3]);
        WithTimedCouncilOwner(1, false, saved =>
        {
            using var fixture = new HotseatNativeRestoreFixture();
            var game = fixture.Restore(saved, playWave: _ => { }, playMusic: _ => { });
            var command = saved.PendingPlayerCommand!.Value;
            Equal(null, game.ReadCouncil(command, new(0)));
            Equal(true, game.AnswerAccess(game.PendingAccess!, true, "Secret"));
            var id = game.Decision!.Interaction!.Id;
            Equal(true, game.ReadCouncil(command, id) is not null);
            fixture.Runtime.World.PlayerPhaseActive = false; Equal(true, game.CloseExpiredCouncil());
            Equal(null, game.ReadCouncil(command, id));
        });
        WithInvitedCouncil(true, 1, (game, runtime) => RestoreInvitedCouncil(game, true, (restored, _, command) =>
        {
            var id = restored.Player.Result(command)!.Interaction!.Id;
            Equal(true, restored.ReadCouncil(command, id)!.Chapters.Count > 0);
            Equal(true, restored.Player.Reply(id, 5).Accepted);
            Equal(null, restored.ReadCouncil(command, id));
        }));
    }
}
