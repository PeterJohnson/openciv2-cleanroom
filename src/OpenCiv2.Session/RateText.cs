using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class RateText
{
    internal static RatePromptText Read(OperationContext context, RateTextKind kind, RateTextValues values)
    {
        if (context.RateText is { } authored)
        {
            return authored(kind, values);
        }

        string hold = new[] { "None", "Tax", "Science", "Luxury" }[values.Hold];
        string prompt = $"Tax {values.Tax * 10}% · Science {values.Science * 10}% · Luxury {values.Luxury * 10}%\n"
            + $"Income {values.Income}, upkeep {values.Upkeep}, science {values.Research}. "
            + $"Discovery in {values.DiscoveryTurns} turns.\nMaximum {values.Maximum * 10}% · Hold: {hold}.";
        if (kind == RateTextKind.Overview)
        {
            return new(prompt, new(["Apply rates", "Adjust tax", "Adjust science", "Adjust luxury", "Choose a hold"]));
        }

        if (kind == RateTextKind.Hold)
        {
            return new(prompt + "\nChoose a rate to hold while adjusting another rate.", new(["No hold", "Hold tax", "Hold science", "Hold luxury"]));
        }

        return new(prompt + $"\nChoose {kind}; the other rates will balance to 100%.",
            new(Enumerable.Range(0, values.Maximum + 1).Select(value => $"{value * 10}%")));
    }
}
