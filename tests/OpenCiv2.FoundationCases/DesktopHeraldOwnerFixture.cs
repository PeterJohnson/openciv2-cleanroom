using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>Actual P07 Contact -> V05 conversation, with authored diplomatic state.</summary>
    public static void WithDesktopHeraldOwner(bool ordinary, Action<SinglePlayerGame, SessionRuntime, CommandId> run)
        => WithForeignOwner(ordinary, (game, runtime) =>
        {
            var (actor, other) = PrepareForeignOwner(game, runtime, ordinary);
            var world = runtime.World;
            world.Civilizations[actor].Treaties[other] = world.Civilizations[other].Treaties[actor] = new() { Alliance = true, Peace = true };
            world.Civilizations[other].Attitude[actor] = 0; world.Civilizations[other].DiploRequestCount = 0;
            world.Civilizations[actor].Gold = 200; world.Civilizations[other].Gold = 300;
            world.Civilizations[other].Tribe = 7;
            world.Globals.GameOptions.Diplomacy = world.Globals.GameOptions.Heralds = true;
            var command = OpenForeignContact(game); ForeignReply(game, command, 16 + other);
            for (int i = 0; i < 100 && RequiredResult(game.Player, command).Interaction?.Spec.Prompt.StartsWith("Speak with") != true; ++i)
            {
                var step = RequiredResult(game.Player, command);
                if (step.Status.Terminal()) throw new InvalidOperationException("Audience ended before conversation");
                if (step.Interaction is { } question) ForeignReply(game, command, question.Spec.Choices.Contains(0) ? 0 : question.Spec.Choices[0]);
                else game.AdvanceOne();
            }
            Equal(true, RequiredResult(game.Player, command).Interaction!.Spec.Prompt.StartsWith("Speak with"));
            run(game, runtime, command);
        });

    public static void WithDesktopHeraldHotseatOwner(Action<NativeHotseatOwnerState> run)
        => WithHotseatRateOwner(1, (game, runtime) =>
        {
            var (actor, other) = PrepareHotseatForeign(game, runtime); var world = runtime.World;
            world.Civilizations[other].Attitude[actor] = 0; world.Civilizations[other].DiploRequestCount = 0;
            world.Civilizations[actor].Gold = 200; world.Civilizations[other].Gold = 300;
            world.Civilizations[other].Tribe = 7;
            world.Globals.GameOptions.Diplomacy = world.Globals.GameOptions.Heralds = true;
            var command = game.Player!.Submit(new(LocalGameplaySession.Foreign, new([]))).Correlation.Command;
            Equal(true, game.AdvanceOne()); HotseatRateReply(game, command, 16 + other);
            for (int i = 0; i < 100 && !game.Decision!.Interaction!.Spec.Prompt.StartsWith("Speak with"); ++i)
                HotseatRateReply(game, command, game.Decision.Interaction.Spec.Choices.Contains(0) ? 0 : game.Decision.Interaction.Spec.Choices[0]);
            Equal(true, game.Decision!.Interaction!.Spec.Prompt.StartsWith("Speak with"));
            world.Multiplayer.Saved.TurnTimeLimit = 2000;
            world.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == actor ? "Secret" : ""));
            run(CaptureHotseatRates(game, new([])));
        });
}
