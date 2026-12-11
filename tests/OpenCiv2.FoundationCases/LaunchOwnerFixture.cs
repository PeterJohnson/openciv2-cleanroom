using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>Authored ready ship over real local owners, not an original-game observation.</summary>
    public static void WithLaunchMovieOwner(bool native, byte[]? video, Action<SinglePlayerGame, SessionRuntime> run,
        bool invalidVideoKind = false)
    {
        void Prepare(SinglePlayerGame game, SessionRuntime runtime)
        { PrepareLaunchOwner(runtime); run(game, runtime); }
        if (!native) { WithThroneReadyOwner(Prepare); return; }
        WithNativeThroneOwner(Prepare, null, pack =>
        {
            if (video is null) return;
            var resource = pack.Source("launch.avi", video);
            resource["id"] = "spaceship.launch-video";
            resource["kind"] = invalidVideoKind ? "audio" : "video";
            pack.Manifest["resources"] ??= new JsonArray(); pack.Manifest["resources"]!.AsArray().Add((JsonNode)resource);
        });
    }
    public static void WithLaunchHotseatOwner(Action<HotseatGame, SessionRuntime> run)
    {
        using var fixture = new HotseatOwnerFixture();
        fixture.Services = fixture.Services with { NativeContent = NativeGeneratedStartup() };
        var game = fixture.Start()!; PumpHotseatOwner(game, () => game.CanSave);
        PrepareLaunchOwner(fixture.Runtime); run(game, fixture.Runtime);
    }
    private static void LaunchNativeReplay() => WithLaunchMovieOwner(true, [3, 2, 1], (game, runtime) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        var command = OpenLaunchMovie(game);
        var question = game.Player.Result(command)!.Interaction!;
        Equal(true, game.Player.Reply(question.Id, 0).Accepted);
        for (int i = 0; i < 2000 && !game.Player.Result(command)!.Status.Terminal(); ++i) game.AdvanceOne();
        Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
    });
    private static void PrepareLaunchOwner(SessionRuntime runtime)
    {
        var world = runtime.World;
        int actor = world.Multiplayer.LocalHuman;
        for (int i = 1; i < 8; ++i) world.Civilizations[i].SpaceshipFlags = default;
        world.Names[actor].Tribe = "Launch people"; world.Names[actor].Adjective = "Launch";
        var leader = runtime.Process.Rules.Leaders[world.Civilizations[actor].Tribe];
        leader.Plural = new("Launch people"); leader.Adjective = new("Launch");
        world.Globals.FirstLaunchTurn = -1;
        world.Globals.GameOptions.Throne = false;
        ref var civ = ref world.Civilizations[actor];
        civ.SpaceshipFlags = default; civ.SpaceshipFlags.Exists = true;
        short[] parts = [39, 8, 8, 4, 4, 4];
        for (int i = 0; i < parts.Length; ++i) civ.SpaceshipParts[i] = parts[i];
    }
    public static CommandId OpenLaunchMovie(SinglePlayerGame game)
        => OpenLaunchMovie(game.Player, () => game.AdvanceOne());
    public static CommandId OpenLaunchMovie(HotseatGame game)
        => OpenLaunchMovie(game.Player!, () => game.AdvanceOne());
    private static CommandId OpenLaunchMovie(IPlayerClient player, Action advance)
    {
        var command = player.Submit(new(SinglePlayerSession.Spaceship, new([]))).Correlation.Command;
        for (int stage = 0; stage < 3; ++stage)
        {
            for (int i = 0; i < 2000 && player.Result(command)!.Interaction is null; ++i) advance();
            var update = player.Result(command)!;
            var question = update.Interaction ?? throw new InvalidOperationException($"Launch stage {stage}: {update.Status}/{update.Code}");
            Equal(true, player.Reply(question.Id, stage == 0 ? player.Identity.Observer.Value : 1).Accepted);
            for (int i = 0; i < 2000 && player.Result(command)!.Interaction?.Id == question.Id; ++i) advance();
        }
        for (int i = 0; i < 2000 && player.Result(command)!.Status == CommandStatus.Pending; ++i) advance();
        var launch = player.Result(command)!;
        if (launch.Interaction?.Spec.SpaceshipLaunch is not { } owner)
        { throw new InvalidOperationException($"Launch final: {launch.Status}/{launch.Code}: {launch.Interaction?.Spec.Prompt}"); }
        Equal(player.Identity.Observer, owner);
        return command;
    }
}
