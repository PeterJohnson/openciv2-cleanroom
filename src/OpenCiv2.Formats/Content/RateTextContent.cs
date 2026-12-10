using System.Globalization;
using OpenCiv2.Base;

namespace OpenCiv2.Formats.Content;

public enum RateTextKind { Overview, Tax, Science, Luxury, Hold }
public sealed record RateTextValues(string Government, int Tax, int Science, int Luxury,
    int Income, int Upkeep, int Research, int DiscoveryTurns, int Maximum, int Hold);
public sealed record RatePromptText(string Prompt, OwnedList<string> Labels);

/// <summary>V02 rate reports and labels. The session retains caps, numeric choices and drafts.</summary>
public static class NativeRateText
{
    public const int MaximumCharacters = 65_536;
    public static RatePromptText Read(ResolvedPack pack, RateTextKind kind, RateTextValues values)
    {
        if (!Enum.IsDefined(kind) || values.Maximum is < 0 or > 10 || values.Hold is < 0 or > 3)
        { throw new ArgumentOutOfRangeException(nameof(values)); }
        bool adjust = kind is RateTextKind.Tax or RateTextKind.Science or RateTextKind.Luxury;
        string id = kind == RateTextKind.Overview ? "rates.overview" : kind == RateTextKind.Hold ? "rates.hold" : "rates.adjustment";
        string[] optionIds = kind == RateTextKind.Overview
            ? ["apply", "adjust-tax", "adjust-science", "adjust-luxury", "choose-hold"]
            : kind == RateTextKind.Hold ? ["no-hold", "hold-tax", "hold-science", "hold-luxury"] : [];
        string holdId = new[] { "none", "tax", "science", "luxury" }[values.Hold];
        string rateId = kind switch { RateTextKind.Tax => "tax", RateTextKind.Science => "science", _ => "luxury" };
        string[] requiredLabels = optionIds.Append(holdId).Concat(adjust ? [rateId] : Array.Empty<string>())
            .Select(s => "rates." + s).Distinct(StringComparer.Ordinal).ToArray();
        var labels = NativeLiteralLabels.Read(pack, requiredLabels);
        var root = NativeTextFragments.Catalog(pack);
        foreach (string label in labels.Values)
        {
            Validate(label);
        }

        string[] parameters = ["government", "tax", "science", "luxury", "income", "upkeep", "research", "discoveryTurns", "maximum", "hold"];
        var report = new NativeTextFragments(root, [id], adjust ? [.. parameters, "rate"] : parameters);
        string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
        string prompt = Render(report.Read(id, name => name switch
        {
            "government" => values.Government,
            "tax" => Number(values.Tax * 10),
            "science" => Number(values.Science * 10),
            "luxury" => Number(values.Luxury * 10),
            "income" => Number(values.Income),
            "upkeep" => Number(values.Upkeep),
            "research" => Number(values.Research),
            "discoveryTurns" => Number(values.DiscoveryTurns),
            "maximum" => Number(values.Maximum * 10),
            "hold" => labels["rates." + holdId],
            "rate" => labels["rates." + rateId],
            _ => throw new InvalidDataException("Unavailable rate text parameter: " + name)
        }));
        if (!adjust)
        {
            return new(prompt, new(optionIds.Select(s => labels["rates." + s])));
        }

        var percentages = new NativeTextFragments(root, ["rates.percentage"], "percentage");
        return new(prompt, new(Enumerable.Range(0, values.Maximum + 1)
            .Select(value => Render(percentages.Read("rates.percentage", _ => Number(value * 10))))));

        string Render(NativeTextFragment message)
        {
            string text = message.Title is { Length: > 0 } title
                ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
            Validate(text);
            return text;
        }
        void Validate(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumCharacters)
            { root.Error("rate text must be nonblank and within the supported message bound"); }
        }
    }
}
