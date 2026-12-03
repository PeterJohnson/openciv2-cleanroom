using OpenCiv2.Core;

namespace OpenCiv2.Formats.Content;

public static partial class NativeCouncilContent
{
    private static Dictionary<string, CouncilStep> ReadSteps(ContentReader field, Func<ContentReader, CouncilAdvisor?, bool, CouncilChapter> chapter)
    {
        Dictionary<string, CouncilStep> steps = new(StringComparer.Ordinal);
        foreach (string name in field.Object().Select(p => p.Key).ToArray())
        {
            _ = new ContentReader(System.Text.Json.Nodes.JsonValue.Create(name), field.Path).Id();
            var step = field.At(name);
            switch (step.At("kind").Text())
            {
                case "response":
                    step.Members(["kind", "advisor", "opinion", "caption", "whenIncluded", "whenSkipped"], ["clip"]);
                    var advisor = Advisor(step.At("advisor"));
                    steps.Add(name, new CouncilStep.Response(advisor, step.At("opinion").Value is null ? null : Opinion(step.At("opinion"), advisor),
                        chapter(step, advisor, true), step.At("whenIncluded").Id(), step.At("whenSkipped").Id()));
                    break;
                case "chance":
                    step.Fields(["kind", "probability", "onSuccess", "onFailure"]);
                    var probability = step.At("probability");
                    probability.Fields(["numerator", "denominator"]);
                    int numerator = probability.At("numerator").Integer(0);
                    int denominator = probability.At("denominator").Integer(1);
                    long scaled = 10L * numerator;
                    if (numerator > denominator || scaled % denominator != 0)
                    {
                        probability.Error("probability must be in [0,1] and exactly representable in tenths");
                    }

                    steps.Add(name, new CouncilStep.Chance((int)(scaled / denominator), step.At("onSuccess").Id(), step.At("onFailure").Id()));
                    break;
                case "end":
                    step.Fields(["kind"]);
                    steps.Add(name, new CouncilStep.End());
                    break;
                default:
                    step.At("kind").Error("unknown council dialogue step");
                    break;
            }
        }
        return steps;
    }
    private static void ValidateGraph(ContentReader field, string start, Dictionary<string, CouncilStep> steps)
    {
        if (!steps.ContainsKey(start))
        {
            field.Error("unresolved council start step");
        }

        var incoming = steps.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        foreach (var (id, step) in steps)
        {
            foreach (string target in step.Edges)
            {
                if (!steps.ContainsKey(target))
                {
                    field.At(id).Error("unresolved council continuation " + target);
                }

                ++incoming[target];
            }
        }
        HashSet<string> reached = [];
        Stack<string> visit = new();
        visit.Push(start);
        while (visit.TryPop(out var id))
        {
            if (!reached.Add(id))
            {
                continue;
            }

            foreach (var target in steps[id].Edges)
            {
                visit.Push(target);
            }
        }
        if (reached.Count != steps.Count)
        {
            field.Error("unreachable council dialogue step");
        }

        Queue<string> ready = new(incoming.Where(p => p.Value == 0).Select(p => p.Key));
        int ordered = 0;
        while (ready.TryDequeue(out var id))
        {
            ++ordered;
            foreach (string target in steps[id].Edges)
            {
                if (--incoming[target] == 0)
                {
                    ready.Enqueue(target);
                }
            }
        }
        if (ordered != steps.Count)
        {
            field.Error("cyclic council dialogue");
        }
    }
}
