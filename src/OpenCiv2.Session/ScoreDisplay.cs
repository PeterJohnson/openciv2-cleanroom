using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;

namespace OpenCiv2.Session;

/// <summary>Presentation data scoped to an issued V08 question. A repaint cannot run a scoring query.</summary>
public abstract record ScoreDisplay(string Heading)
{
    public sealed record Entry(int Rank, string Name, bool Local);
    public sealed record Chronicle(string Author, string Subject, OwnedList<Entry> Rows) : ScoreDisplay("Historian report");
    public sealed record Components(ScoreReport Report, bool IncludeRating) : ScoreDisplay("Civilization score");
    public sealed record Ladder(string Ruler, int Rating, OwnedList<string> Titles) : ScoreDisplay("Civilization rating");
    public sealed record Records(OwnedList<HallRow> Rows, OwnedList<string> Titles, int Highlight) : ScoreDisplay("Hall of Fame");

    private static readonly ConditionalWeakTable<InteractionSpec, ScoreDisplay> views = new();
    internal void Attach(InteractionSpec spec) => views.Add(spec, this);
    public static ScoreDisplay? Read(InteractionSpec spec) => views.TryGetValue(spec, out var result) ? result : null;

    internal static OwnedList<string> TitlesFor(Func<bool, OwnedList<string>>? reader, bool female, string ruler, int rank)
    {
        string[] parameters = Enumerable.Repeat("", TextParameters.StringCount).ToArray();
        parameters[0] = ruler;
        var expansion = new ClassicTextExpansion(new(new int[6]), new(parameters));
        OwnedList<string>? lines = reader?.Invoke(female);
        var titles = new List<string>();
        for (int i = 0; i <= Math.Clamp(rank, 0, 23); i++)
        {
            string title = "";
            if (lines is not null && i < lines.Count)
            {
                try
                { title = expansion.Expand(lines[i]); }
                catch (InvalidDataException) { title = ""; }
            }
            titles.Add(string.IsNullOrWhiteSpace(title) ? $"{ruler}  ·  Rank {i + 1}" : title);
        }
        return new(titles);
    }
}

/// <summary>P05 World 603 adds the direct fame and history views only for a locked score.</summary>
internal sealed class ScoreReview(GameReportServices services) : IContinuation
{
    private IContinuation? child;
    private int stage;
    private bool locked;

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (stage == 0)
        {
            locked = context.World.Globals.Status.Scored;
            child = new CivilizationScoreOperation(scoreService: services.Score);
            stage = 1;
        }
        while (child is not null)
        {
            var step = child.Resume(context, input);
            if (!step.Status.Terminal() || !locked || step.Status != CommandStatus.Completed || input.Kind == OperationInputKind.Timeout)
            {
                return step;
            }

            child.Dispose();
            child = stage++ switch
            {
                1 => new CivilizationRatingOperation(context.Actor.Civilization.Value, services.Score, services.Fame),
                2 => new PowerHistoryOperation(services.Calendar),
                _ => null
            };
            input = new();
        }
        return new();
    }
    public void Dispose() { child?.Dispose(); child = null; }
}
