using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Local P05 cheat preview. The draft has no access to the live world, prepared responses or random streams.</summary>
public sealed class CouncilPreview
{
    private readonly NativeCouncilCatalog catalog;
    private readonly CouncilAdvice initial;
    internal CouncilPreview(NativeCouncilCatalog catalog, CouncilAdvice initial)
    {
        this.catalog = catalog;
        this.initial = initial;
    }
    public int Era => (int)initial.Era;
    public int Opinion(int advisor) => initial[(CouncilAdvisor)advisor];
    public OwnedList<CouncilChapter> Select(int era, int speaker, IReadOnlyList<int> opinions)
    {
        if (speaker is < 0 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(speaker));
        }

        if (speaker == 5)
        {
            return new([catalog.Anarchy]);
        }

        if (opinions.Count != 5)
        {
            throw new ArgumentException("Five opinions are required.", nameof(opinions));
        }

        var advice = new CouncilAdvice(initial.Civilization, (CouncilEra)era, opinions[0], opinions[1], opinions[2], opinions[3], opinions[4]);
        return catalog.Find(advice.Era, (CouncilAdvisor)speaker, opinions[speaker])
            .Select(advice, new PresentationRandom(0, "council-preview"), "preview");
    }
}

public sealed partial class CouncilOperation
{
    internal CouncilPreview? Preview(InteractionSpec expected) =>
        CanCapture && window == expected && catalog is not null && Advice is not null ? new(catalog, Advice) : null;
}

public abstract partial class LocalGameplaySession
{
    internal CouncilPreview? PreviewCouncil(IContinuation value, InteractionSpec expected) => RetainedCouncil(value)?.Preview(expected);
}

public sealed partial class SessionRuntime
{
    internal CouncilPreview? PreviewCouncil(IPlayerClient player, CommandId command, InteractionId interaction)
    {
        if (World.Globals.Multiplayer != GameMode.SinglePlayer || !World.Globals.GameOptions.CheatMode ||
            ReadCouncil(player, command, interaction) is null || !state.Commands.TryGetValue(command.Value, out var record) ||
            record.Continuation is not { } continuation || record.Update.Interaction is not { } visible)
        {
            return null;
        }

        return state.LocalGameplay?.PreviewCouncil(continuation, visible.Spec);
    }
}

public sealed partial class SinglePlayerGame
{
    public CouncilPreview? PreviewCouncil(CommandId command, InteractionId interaction)
    {
        CheckAlive();
        return !session.Initialized || session.Stopped ? null : runtime.PreviewCouncil(Player, command, interaction);
    }
}
