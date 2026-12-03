using System.Collections.Frozen;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Core;

namespace OpenCiv2.Formats.Content;

public sealed record CouncilClip(ResolvedResource Resource, int StartFrame, int EndFrame);
public sealed record ClassicCouncilFrames(CouncilEra Era, int StartFrame, int EndFrame);
public sealed record CouncilChapter(CouncilAdvisor? Advisor, string? Caption, CouncilClip? Clip)
{
    // Original frame operands remain distinct from admitted native video bytes.
    public ClassicCouncilFrames? ClassicFrames { get; init; }
}
public sealed record CouncilSelection(OwnedList<CouncilChapter> Chapters, OwnedList<string> Responses);

/// <summary>Native content Appendix C names for P09's existing opinion identities.</summary>
public static class CouncilContentNames
{
    private static readonly string[][] opinions =
    [
        ["unit-shortage", "land-capability-lag", "naval-capability-lag", "no-barracks", "undefended-capital", "ready", "peaceful-power"],
        ["science-lag", "low-science-rate", "research-building-shortage", "trade-shortage", "competitive-research", "reserved", "science-lead"],
        ["treasury-deficit", "economic-technology-needed", "economic-building-shortage", "trade-technology-needed", "trade-capacity-shortage", "low-surplus", "healthy-surplus"],
        ["no-contact", "alliance-opportunity", "diplomatic-technology-needed", "poor-relations", "intelligence-needed", "seek-exchanges", "relations-established"],
        ["democratic-disorder", "luxury-spending-needed", "unhappiness", "balanced-without-luxuries", "content", "celebrating"]
    ];
    public static string Advisor(CouncilAdvisor advisor) => advisor switch
    {
        CouncilAdvisor.Military => "military",
        CouncilAdvisor.Science => "science",
        CouncilAdvisor.Economic => "economic",
        CouncilAdvisor.Foreign => "foreign",
        CouncilAdvisor.Domestic => "domestic",
        _ => throw new ArgumentOutOfRangeException(nameof(advisor))
    };
    public static string Era(CouncilEra era) => era switch
    { CouncilEra.Early => "early", CouncilEra.Middle => "middle", CouncilEra.Late => "late", _ => throw new ArgumentOutOfRangeException(nameof(era)) };
    public static int OpinionCount(CouncilAdvisor advisor)
    { _ = Advisor(advisor); return opinions[(int)advisor].Length; }
    public static string Opinion(CouncilAdvisor advisor, int opinion)
    {
        if (opinion < 1 || opinion > OpinionCount(advisor))
        {
            throw new ArgumentOutOfRangeException(nameof(opinion));
        }

        return opinions[(int)advisor][opinion - 1];
    }
    internal static int FindOpinion(CouncilAdvisor advisor, string name) => Array.IndexOf(opinions[(int)advisor], name) + 1;
}

internal abstract record CouncilStep
{
    internal sealed record Response(CouncilAdvisor Advisor, int? Opinion, CouncilChapter Chapter, string Included, string Skipped) : CouncilStep;
    internal sealed record Chance(int Tenths, string Success, string Failure) : CouncilStep;
    internal sealed record End : CouncilStep;
    internal IEnumerable<string> Edges => this switch
    { Response r => [r.Included, r.Skipped], Chance c => [c.Success, c.Failure], _ => [] };
}

/// <summary>Admitted acyclic content. Selection emits at most three chapters, using a
/// separate presentation context. Rendering, media skipping and painting never rerun it.</summary>
public sealed class CouncilDialogue
{
    private readonly FrozenDictionary<string, CouncilStep> steps;
    private readonly string start;
    public CouncilEra Era { get; }
    public CouncilAdvisor Advisor { get; }
    public int Opinion { get; }
    public CouncilChapter Opening { get; }
    public int StepCount => steps.Count;
    internal CouncilDialogue(CouncilEra era, CouncilAdvisor advisor, int opinion, CouncilChapter opening,
        string start, Dictionary<string, CouncilStep> steps)
    { Era = era; Advisor = advisor; Opinion = opinion; Opening = opening; this.start = start; this.steps = steps.ToFrozenDictionary(StringComparer.Ordinal); }

    public OwnedList<CouncilChapter> Select(CouncilAdvice advice, PresentationRandom random, string call)
        => SelectRetained(advice, random, call).Chapters;

    public CouncilSelection SelectRetained(CouncilAdvice advice, PresentationRandom random, string call)
    {
        ArgumentNullException.ThrowIfNull(advice);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentException.ThrowIfNullOrEmpty(call);
        if (advice.Era != Era || advice[Advisor] != Opinion)
        {
            throw new ArgumentException("Council opening does not match prepared advice", nameof(advice));
        }

        foreach (var advisor in Enum.GetValues<CouncilAdvisor>())
        {
            _ = CouncilContentNames.Opinion(advisor, advice[advisor]);
        }

        List<CouncilChapter> chapters = [Opening];
        List<string> responses = [];
        HashSet<CouncilAdvisor> heard = [];
        string next = start;
        while (chapters.Count < 3)
        {
            switch (steps[next])
            {
                case CouncilStep.End:
                    return new(new(chapters), new(responses));
                case CouncilStep.Response response:
                    if (heard.Contains(response.Advisor) || response.Opinion is { } opinion && advice[response.Advisor] != opinion)
                    { next = response.Skipped; }
                    else
                    { chapters.Add(response.Chapter); responses.Add(next); heard.Add(response.Advisor); next = response.Included; }
                    break;
                case CouncilStep.Chance chance:
                    string identity = call + "/" + CouncilContentNames.Era(Era) + "/" + CouncilContentNames.Advisor(Advisor)
                        + "/" + CouncilContentNames.Opinion(Advisor, Opinion) + "/" + next;
                    int draw = random.SecondaryRange(new ChoiceKey("P09.council-chance", identity), 1, 10);
                    next = draw > 10 - chance.Tenths ? chance.Success : chance.Failure;
                    break;
            }
        }
        return new(new(chapters), new(responses));
    }

    /// <summary>Rebind retained response identities without sampling. Validate that at
    /// least one possible path emits exactly this sequence under the prepared opinions.
    /// Chance gates permit only outcomes with nonzero probability.</summary>
    public CouncilSelection RestoreSelection(CouncilAdvice advice, OwnedList<string> responses)
    {
        ArgumentNullException.ThrowIfNull(advice);
        ArgumentNullException.ThrowIfNull(responses);
        if (advice.Era != Era || advice[Advisor] != Opinion || responses.Count > 2)
        { throw new InvalidDataException("Council selection differs from its prepared opening"); }
        foreach (var advisor in Enum.GetValues<CouncilAdvisor>())
        { _ = CouncilContentNames.Opinion(advisor, advice[advisor]); }
        List<CouncilChapter> chapters = [Opening];
        int[] heard = new int[3];
        for (int i = 0; i < responses.Count; ++i)
        {
            if (responses[i] is null || !steps.TryGetValue(responses[i], out var step) || step is not CouncilStep.Response response)
            { throw new InvalidDataException("Unknown retained council response"); }
            chapters.Add(response.Chapter);
            heard[i + 1] = heard[i] | 1 << (int)response.Advisor;
        }
        var pending = new Queue<(string Step, int Count)>();
        var visited = new HashSet<(string Step, int Count)>();
        pending.Enqueue((start, 0));
        while (pending.TryDequeue(out var current))
        {
            if (!visited.Add(current))
            { continue; }
            if (current.Count == 2 || steps[current.Step] is CouncilStep.End)
            {
                if (current.Count == responses.Count)
                { return new(new(chapters), responses); }
                continue;
            }
            switch (steps[current.Step])
            {
                case CouncilStep.Chance chance:
                    if (chance.Tenths > 0)
                    { pending.Enqueue((chance.Success, current.Count)); }
                    if (chance.Tenths < 10)
                    { pending.Enqueue((chance.Failure, current.Count)); }
                    break;
                case CouncilStep.Response response:
                    if ((heard[current.Count] & 1 << (int)response.Advisor) != 0
                        || response.Opinion is { } opinion && advice[response.Advisor] != opinion)
                    { pending.Enqueue((response.Skipped, current.Count)); }
                    else if (current.Count < responses.Count && current.Step == responses[current.Count])
                    { pending.Enqueue((response.Included, current.Count + 1)); }
                    break;
            }
        }
        throw new InvalidDataException("Retained council responses have no permitted content path");
    }
}

public sealed class NativeCouncilCatalog
{
    private readonly FrozenDictionary<(CouncilEra, CouncilAdvisor, int), CouncilDialogue> byOpinion;
    public string Locale { get; }
    public ResolvedFile Source { get; }
    public CouncilChapter Anarchy { get; }
    public OwnedList<CouncilDialogue> Dialogues { get; }
    internal NativeCouncilCatalog(string locale, ResolvedFile source, CouncilChapter anarchy, IEnumerable<CouncilDialogue> dialogues)
    {
        Locale = locale;
        Source = source;
        Anarchy = anarchy;
        Dialogues = new(dialogues.OrderBy(d => d.Era).ThenBy(d => d.Advisor).ThenBy(d => d.Opinion));
        byOpinion = Dialogues.ToFrozenDictionary(d => (d.Era, d.Advisor, d.Opinion));
    }
    public CouncilDialogue Find(CouncilEra era, CouncilAdvisor advisor, int opinion)
    {
        _ = CouncilContentNames.Era(era);
        _ = CouncilContentNames.Opinion(advisor, opinion);
        return byOpinion[(era, advisor, opinion)];
    }
}

/// <summary>Native content §6.5 and Appendix C. Admit a complete selected locale
/// without installing gameplay, decoding video or consuming random choices.</summary>
public static partial class NativeCouncilContent
{
    public static NativeCouncilCatalog Load(ResolvedPack pack)
    {
        var document = pack.Localized["council"][pack.SelectedLocale];
        var resources = pack.Resources.ToDictionary(r => r.Id, StringComparer.Ordinal);
        return Load(document, pack.SelectedLocale, (field, advisor, nullable) => new(advisor, Caption(field.At("caption"), nullable), Clip(field, resources)));
    }
    internal static NativeCouncilCatalog Load(ResolvedDocument document, string locale,
        Func<ContentReader, CouncilAdvisor?, bool, CouncilChapter> chapter)
    {
        var root = new ContentReader(document.Read(), document.File.Receipt.Path);
        root.Fields(["format", "locale", "eras", "anarchy"], extensions: true);
        root.At("format").Constant("openciv2-council/1");
        root.At("locale").Constant(locale);
        root.At("anarchy").Members(["caption"], ["clip"]);
        var anarchy = chapter(root.At("anarchy"), null, true);
        List<CouncilDialogue> dialogues = [];
        HashSet<CouncilEra> eras = [];
        var rows = root.At("eras");
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            row.Fields(["era", "opinions"]);
            var era = Era(row.At("era"));
            if (!eras.Add(era))
            {
                row.At("era").Error("duplicate council era");
            }

            HashSet<(CouncilAdvisor, int)> found = [];
            var opinions = row.At("opinions");
            for (int j = 0; j < opinions.ArraySize(); ++j)
            {
                var opinion = opinions.Element(j);
                opinion.Fields(["advisor", "opinion", "opening", "start", "dialogue"]);
                var advisor = Advisor(opinion.At("advisor"));
                int index = Opinion(opinion.At("opinion"), advisor);
                if (!found.Add((advisor, index)))
                {
                    opinion.Error("duplicate advisor opinion");
                }

                opinion.At("opening").Members(["caption"], ["clip"]);
                var opening = chapter(opinion.At("opening"), advisor, false);
                string start = opinion.At("start").Id();
                var steps = ReadSteps(opinion.At("dialogue"), chapter);
                ValidateGraph(opinion.At("dialogue"), start, steps);
                dialogues.Add(new(era, advisor, index, opening, start, steps));
            }
            foreach (var advisor in Enum.GetValues<CouncilAdvisor>())
            {
                for (int index = 1; index <= CouncilContentNames.OpinionCount(advisor); ++index)
                {
                    if (!found.Contains((advisor, index)))
                    {
                        opinions.Error("missing " + CouncilContentNames.Advisor(advisor) + " opinion " + CouncilContentNames.Opinion(advisor, index));
                    }
                }
            }
        }
        if (eras.Count != 3)
        {
            rows.Error("council requires early, middle and late eras");
        }

        return new(locale, document.File, anarchy, dialogues);
    }
    private static CouncilEra Era(ContentReader field) => field.Text() switch
    { "early" => CouncilEra.Early, "middle" => CouncilEra.Middle, "late" => CouncilEra.Late, _ => throw new ContentException("invalid-content", field.Path, "unknown council era") };
    private static CouncilAdvisor Advisor(ContentReader field) => field.Text() switch
    {
        "military" => CouncilAdvisor.Military,
        "science" => CouncilAdvisor.Science,
        "economic" => CouncilAdvisor.Economic,
        "foreign" => CouncilAdvisor.Foreign,
        "domestic" => CouncilAdvisor.Domestic,
        _ => throw new ContentException("invalid-content", field.Path, "unknown council advisor")
    };
    private static int Opinion(ContentReader field, CouncilAdvisor advisor)
    {
        int opinion = CouncilContentNames.FindOpinion(advisor, field.Text());
        if (opinion == 0)
        {
            field.Error("unknown opinion for council advisor");
        }

        return opinion;
    }
    private static string? Caption(ContentReader field, bool nullable) => nullable && field.Value is null ? null : field.Text(false);
    private static CouncilClip? Clip(ContentReader parent, Dictionary<string, ResolvedResource> resources)
    {
        if (!parent.Has("clip"))
        {
            return null;
        }

        var field = parent.At("clip");
        field.Fields(["resource", "startFrame", "endFrame"]);
        if (!resources.TryGetValue(field.At("resource").Id(), out var resource) || resource.Kind != ResourceKind.Video)
        {
            field.At("resource").Error("council clip requires a declared video resource");
        }

        return new(resource!, field.At("startFrame").Integer(), field.At("endFrame").Integer());
    }
}
