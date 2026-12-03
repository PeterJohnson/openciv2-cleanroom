using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>P09 private council preparation and category selection. Advice and selected
/// chapters belong to this interaction; navigation, polling and rendering cannot reroll them.
/// A host without authored content retains the existing stock informational summary.</summary>
public sealed partial class CouncilOperation(int actor, ParticipantId recipient, CouncilOpinions opinions,
    Func<NativeCouncilCatalog?> content) : IContinuation
{
    private readonly Dictionary<CouncilAdvisor, CouncilSelection> selected = [];
    private NativeCouncilCatalog? catalog;
    private GameState? world;
    private InteractionSpec? window;
    private OperationStep? completed;
    private bool started, anarchy, faulted, disposed, advancing;
    private CouncilAdvisor? active;
    public CouncilAdvice? Advice { get; private set; }
    public OwnedList<CouncilChapter> Chapters { get; private set; } = new([]);

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        { throw new InvalidOperationException("Failed council cannot resume"); }
        if (completed is not null)
        { return completed; }
        if (advancing)
        { throw new InvalidOperationException("Council is already advancing"); }
        advancing = true;
        try
        {
            if (actor != context.World.Multiplayer.LocalHuman || !context.World.Globals.HumanPlayers.Contains(actor)
                || world is not null && !ReferenceEquals(world, context.World))
            { return completed = new(CommandStatus.Failed, Code: "council_actor_changed"); }
            if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
            { return completed = new(CommandStatus.Cancelled, Code: "cancelled"); }
            if (!started)
            {
                started = true;
                world = context.World;
                catalog = content();
                if (catalog is null)
                { window = HumanTurnNoticesOperation.StockCouncil(context, CouncilSummary.Prepare(world, actor), recipient); }
                else
                {
                    Advice = opinions.Prepare(actor);
                    context.Effect("council.prepared", new([new("civilization", new CommandValue.Integer(actor))]));
                    anarchy = world.Civilizations[actor].Government == Government.Anarchy;
                    if (anarchy)
                    { Chapters = new([catalog.Anarchy]); Show(null); }
                    else
                    { Select(context, CouncilAdvisor.Military); }
                }
            }
            else if (input.Kind == OperationInputKind.Choice && input.Choice is { } choice)
            {
                if (choice == (catalog is null ? 0 : 5))
                { return completed = new(); }
                if (catalog is not null && !anarchy && choice is >= 0 and < 5)
                { Select(context, (CouncilAdvisor)choice); }
            }
            return new(CommandStatus.AwaitingInteraction, Interaction: window);
        }
        catch { faulted = true; context.Publish(); throw; }
        finally { advancing = false; }
    }

    private void Select(OperationContext context, CouncilAdvisor advisor)
    {
        if (!selected.TryGetValue(advisor, out var chapters))
        {
            string call = FormattableString.Invariant($"council/{context.Correlation.Session.Value}/{context.Correlation.Command.Value}/{actor}");
            chapters = catalog!.Find(Advice!.Era, advisor, Advice[advisor]).SelectRetained(Advice, context.Presentation, call);
            selected.Add(advisor, chapters);
        }
        Chapters = chapters.Chapters;
        Show(advisor);
    }

    private void Show(CouncilAdvisor? advisor)
    {
        active = advisor;
        string body = string.Join("\n\n", Chapters.Where(chapter => chapter.Caption is not null).Select(chapter =>
            chapter.Advisor is { } speaker ? Name(speaker) + ": " + chapter.Caption : chapter.Caption));
        string title = advisor is { } category ? "High Council — " + Name(category) : "High Council — Anarchy";
        var choices = anarchy ? new[] { 5 } : new[] { 0, 1, 2, 3, 4, 5 };
        window = new(title + (body.Length == 0 ? "" : "\n\n" + body), recipient, null, new(choices))
        { Options = new(choices.Select(value => new InteractionOption(value, value == 5 ? "Close council" : Name((CouncilAdvisor)value)))) };
    }
    private static string Name(CouncilAdvisor advisor) => advisor switch
    {
        CouncilAdvisor.Military => "Military",
        CouncilAdvisor.Science => "Science",
        CouncilAdvisor.Economic => "Economic",
        CouncilAdvisor.Foreign => "Foreign",
        CouncilAdvisor.Domestic => "Domestic",
        _ => throw new ArgumentOutOfRangeException(nameof(advisor))
    };
    public void Dispose() { disposed = true; selected.Clear(); Chapters = new([]); Advice = null; window = null; catalog = null; world = null; }
}
