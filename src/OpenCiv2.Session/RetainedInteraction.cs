using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

internal static class RetainedInteraction
{
    internal static void Validate(InteractionSpec prompt, ParticipantId? recipient, IEnumerable<int> choices,
        bool cancellable, bool allowEmptyOptions = false, CommandValue? target = null)
    {
        if (recipient is { Value: 0 } || prompt.Recipient != recipient || prompt.Choices is null || !prompt.Choices.SequenceEqual(choices)
            || prompt.Options is null || prompt.Options.Any(o => o is null || o.Label is null || o.Illustration is { IsValid: false })
            || (!allowEmptyOptions || prompt.Options.Count != 0) && !prompt.Options.Select(o => o.Value).SequenceEqual(prompt.Choices)
            || string.IsNullOrWhiteSpace(prompt.Prompt) || prompt.Cancellable != cancellable
            || prompt.DefaultChoice is not null || prompt.Deadline is not null || prompt.Target != target
            || prompt.TextInput is not null || prompt.CityReport is not null || prompt.PowerHistory is not null)
        { throw new ArgumentException("Invalid retained choice prompt"); }
    }
}
