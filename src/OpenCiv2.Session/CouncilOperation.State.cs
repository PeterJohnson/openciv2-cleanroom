using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed record CouncilCategoryState(CouncilAdvisor Advisor, OwnedList<string> Responses);
public sealed record CouncilOperationState(int Actor, ParticipantId Recipient, CouncilAdvice? Advice,
    string? SourceSha256, string? Locale, bool Anarchy, CouncilAdvisor? Active,
    OwnedList<CouncilCategoryState> Selected, InteractionSpec Prompt);

public sealed partial class CouncilOperation
{
    public bool CanCapture => started && window is not null && !advancing && !faulted && !disposed && completed is null;
    public CouncilOperationState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Council has no pending checkpoint boundary"); }
        var saved = new CouncilOperationState(actor, recipient, Advice, catalog?.Source.Receipt.Sha256, catalog?.Locale,
            anarchy, active, new(selected.OrderBy(p => p.Key).Select(p => new CouncilCategoryState(p.Key, p.Value.Responses))), window!);
        ValidateState(saved);
        return saved;
    }

    public static CouncilOperation Restore(GameState world, CouncilOpinions opinions, Func<NativeCouncilCatalog?> content, CouncilOperationState saved)
    {
        ValidateState(saved);
        var operation = new CouncilOperation(saved.Actor, saved.Recipient, opinions, content)
        {
            started = true,
            world = world,
            Advice = saved.Advice,
            anarchy = saved.Anarchy,
            active = saved.Active,
            window = saved.Prompt
        };
        if (saved.Advice is { } advice)
        {
            var catalog = content() ?? throw new InvalidDataException("Saved authored council content is unavailable");
            if (catalog.Source.Receipt.Sha256 != saved.SourceSha256 || catalog.Locale != saved.Locale)
            { throw new InvalidDataException("Saved council content identity changed"); }
            operation.catalog = catalog;
            foreach (var category in saved.Selected)
            { operation.selected.Add(category.Advisor, catalog.Find(advice.Era, category.Advisor, advice[category.Advisor]).RestoreSelection(advice, category.Responses)); }
            operation.Chapters = saved.Anarchy ? new([catalog.Anarchy]) : operation.selected[saved.Active!.Value].Chapters;
            operation.Show(saved.Active);
            if (operation.window != saved.Prompt)
            { throw new InvalidDataException("Saved council prompt differs from its selected content"); }
        }
        return operation;
    }

    public static void ValidateState(CouncilOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Recipient.Value == 0 || saved.Selected is null
            || saved.Prompt is not { Target: null, Deadline: null, DefaultChoice: null, Cancellable: true, PowerHistory: null, CityReport: null, TextInput: null } prompt
            || prompt.Recipient != saved.Recipient || prompt.Prompt is null || prompt.Choices is null || prompt.Options is null)
        { throw new InvalidDataException("Invalid council checkpoint identity or prompt"); }
        if (saved.Advice is not { } advice)
        {
            if (saved.SourceSha256 is not null || saved.Locale is not null || saved.Anarchy || saved.Active is not null || saved.Selected.Count != 0
                || !prompt.Choices.SequenceEqual(new[] { 0 }) || !prompt.Options.SequenceEqual(new[] { new InteractionOption(0, "Continue") }))
            { throw new InvalidDataException("Invalid stock council checkpoint"); }
            return;
        }
        if (advice.Civilization != saved.Actor || !Enum.IsDefined(advice.Era) || saved.SourceSha256 is not { Length: 64 }
            || saved.SourceSha256.Any(c => !char.IsAsciiHexDigit(c)) || string.IsNullOrEmpty(saved.Locale)
            || saved.Selected.Count > 5 || saved.Active is { } active && !Enum.IsDefined(active))
        { throw new InvalidDataException("Invalid authored council checkpoint"); }
        foreach (var advisor in Enum.GetValues<CouncilAdvisor>())
        {
            if (advice[advisor] < 1 || advice[advisor] > CouncilContentNames.OpinionCount(advisor))
            { throw new InvalidDataException("Invalid prepared council opinion"); }
        }
        int previous = -1;
        foreach (var category in saved.Selected)
        {
            if (category is null || !Enum.IsDefined(category.Advisor) || (int)category.Advisor <= previous || category.Responses is null
                || category.Responses.Count > 2 || category.Responses.Any(id => string.IsNullOrEmpty(id) || id.Length > NativeScenarioOwnerStateCodec.MaximumTextUnits))
            { throw new InvalidDataException("Invalid retained council category"); }
            previous = (int)category.Advisor;
        }
        if (saved.Anarchy ? saved.Active is not null || saved.Selected.Count != 0
            : saved.Active is null || !saved.Selected.Any(c => c.Advisor == CouncilAdvisor.Military) || !saved.Selected.Any(c => c.Advisor == saved.Active))
        { throw new InvalidDataException("Invalid active council category"); }
        var choices = saved.Anarchy ? new[] { 5 } : new[] { 0, 1, 2, 3, 4, 5 };
        if (!prompt.Choices.SequenceEqual(choices) || !prompt.Options.SequenceEqual(choices.Select(c => new InteractionOption(c, c == 5 ? "Close council" : Name((CouncilAdvisor)c)))))
        { throw new InvalidDataException("Invalid council category choices"); }
    }
}
