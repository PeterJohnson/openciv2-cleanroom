using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class RuleAssetImportPanel
{
    private sealed record TargetChoice(string Caption, int Choice = 0, int? Row = null)
    { public override string ToString() => Caption; }

    // S04 §9: these are target choices, independent of the imported source cell.
    // The host remains authoritative and filters unresolved/unsupported targets.
    private RuleAssetRequest TargetRequest(Mode mode, TargetChoice target) => request! with
    {
        Action = mode.Action,
        Choice = target.Choice,
        Row = request!.Parent == RuleAssetParent.City ? target.Row ?? cityRow : request.Row
    };

    private void LoadTargets()
    {
        var offered = request is not null && modes.SelectedItem is Mode mode
            ? TargetChoices(mode).Where(target => port.Inspect(TargetRequest(mode, target)) is not null).ToArray() : [];
        targets.ItemsSource = offered;
        targets.SelectedIndex = request?.Parent == RuleAssetParent.City && offered.Any(t => t.Row == cityRow)
            ? Array.FindIndex(offered, t => t.Row == cityRow) : offered.Length == 0 ? -1 : 0;
    }

    private IEnumerable<TargetChoice> TargetChoices(Mode mode)
    {
        switch (request!.Parent, mode.Action)
        {
            case (RuleAssetParent.City, RuleAssetAction.Icon):
                return Enumerable.Range(0, 48).Select(row => new TargetChoice(
                    $"Style {row % 24 / 4 + 1}, size {row % 4 + 1}, {(row < 24 ? "unwalled" : "walled")}", Row: row));
            case (RuleAssetParent.City, RuleAssetAction.Miscellaneous) when mode.Choice == 0:
                return [new("Fortify", 0), new("Fortress", 10), new("Airbase", 1), new("Occupied airbase", 11)];
            case (RuleAssetParent.City, RuleAssetAction.Miscellaneous):
                return Enumerable.Range(0, 16).Select(n => new TargetChoice(
                    $"Civilization {n % 8}, {(n < 8 ? "normal" : "dark")} flag", n < 8 ? n + 2 : n + 4));
            case (RuleAssetParent.Improvement, RuleAssetAction.Miscellaneous) when mode.Choice == 0:
                return [new("Map cursor")];
            case (RuleAssetParent.Improvement, RuleAssetAction.Miscellaneous):
                return Enumerable.Range(1, 8).Select(n => new TargetChoice($"Explosion frame {n}", n));
            case (RuleAssetParent.Terrain, RuleAssetAction.Icon):
                return request.Row is 3 or 4 or 5
                    ? Enumerable.Range(0, 17).Select(n => new TargetChoice(n == 0 ? "Base texture" : $"Connected variant {n}", n))
                    : [new("Selected terrain or resource texture")];
            case (RuleAssetParent.Terrain, RuleAssetAction.Miscellaneous):
                return Enumerable.Range(0, 24).Select(n => new TargetChoice(n switch
                {
                    < 3 => $"Land improvement {n + 1}",
                    < 12 => $"Road variant {n - 2}",
                    12 => "Pollution",
                    13 => "Shield",
                    14 => "Hut",
                    _ => $"Railroad variant {n - 14}"
                }, n));
            case (RuleAssetParent.Terrain, RuleAssetAction.River):
                return Enumerable.Range(0, 20).Select(n => new TargetChoice(n < 16 ? $"River variant {n + 1}" : $"River mouth {n - 15}", n));
            case (RuleAssetParent.Terrain, RuleAssetAction.Coast):
                return Enumerable.Range(0, 32).Select(n => new TargetChoice($"Coast group {n / 4 + 1}, quarter {n % 4 + 1}", n));
            default:
                return [new("Selected icon")];
        }
    }
}
