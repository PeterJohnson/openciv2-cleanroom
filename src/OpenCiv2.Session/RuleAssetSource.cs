using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerGame
{
    /// <summary>S04 §9: issue a read-only child source through the trusted owner. Selections
    /// use the active parent's staged data and captured file context, never live-rule guesses.</summary>
    public IRuleAssetSource RuleAssets() => RuleAssets(connectedTerrain: true);

    // Only replay can retain the historical rejection of connected Hills/Mountains.
    private IRuleAssetSource RuleAssets(bool connectedTerrain)
    { CheckAlive(); return new RuleAssetSource(this, connectedTerrain); }

    private sealed class RuleAssetSource(SinglePlayerGame game, bool connectedTerrain) : IRuleAssetSource
    {
        public RuleAssetInspection? Inspect(RuleAssetRequest request)
        {
            game.CheckAlive();
            ArgumentNullException.ThrowIfNull(request);
            if (!Enum.IsDefined(request.Parent) || !Enum.IsDefined(request.Action))
            { return null; }
            try
            {
                switch (request.Parent)
                {
                    case RuleAssetParent.City when !game.AssetCallbacksActive
                        && game.runtime.EditorStatus is { Available: true, Enabled: true }:
                        if (request.Session != 0 || request.Revision != game.runtime.EditorRevision || request.Row is < 0 or >= 48)
                        { return null; }
                        var cityTarget = request.Action switch
                        {
                            RuleAssetAction.Icon when request.Choice == 0 => ClassicAssetRouting.City(request.Row % 24 / 4, request.Row % 4, request.Row / 24),
                            RuleAssetAction.Miscellaneous => ClassicAssetRouting.CityMiscellaneous(request.Choice),
                            _ => throw new ArgumentOutOfRangeException(nameof(request))
                        };
                        return Result("City graphics", new(game.files.ScenarioDirectory, game.files.Text.Home, game.files.Text.Extension), cityTarget);
                    case RuleAssetParent.Advance when game.advanceRuleEditorPort is { AssetReady: true } advances:
                        var advance = advances.Inspect()!;
                        if (!Current(advance.Revision, advance.Session, advance.Rows.Count)
                            || request.Action != RuleAssetAction.Icon || request.Choice != 0)
                        { return null; }
                        var technology = advance.Rows[request.Row];
                        return Result(technology.Name, advance.Files!, ClassicAssetRouting.Technology(technology.Fields.Category, technology.Fields.Epoch));
                    case RuleAssetParent.Unit when game.unitRuleEditorPort is { AssetReady: true } units:
                        var unit = units.Inspect()!;
                        if (!Current(unit.Revision, unit.Session, unit.Rows.Count)
                            || request.Action != RuleAssetAction.Icon || request.Choice != 0)
                        { return null; }
                        return Result(unit.Rows[request.Row].Name, unit.Files!, ClassicAssetRouting.Unit(request.Row));
                    case RuleAssetParent.Improvement when game.improvementRuleEditorPort is { AssetReady: true } improvements:
                        var improvement = improvements.Inspect()!;
                        if (!Current(improvement.Revision, improvement.Session, improvement.Rows.Count))
                        { return null; }
                        ClassicAssetTarget target;
                        if (request.Action == RuleAssetAction.Icon && request.Choice == 0)
                        { target = ClassicAssetRouting.Improvement(request.Row); }
                        else if (request.Action == RuleAssetAction.Miscellaneous)
                        { target = ClassicAssetRouting.ImprovementMiscellaneous(request.Choice); }
                        else
                        { return null; }
                        return Result(improvement.Rows[request.Row].Name, improvement.Files!, target);
                    case RuleAssetParent.Terrain when game.terrainRuleEditorPort is { AssetReady: true } terrains:
                        var terrain = terrains.Inspect()!;
                        if (!Current(terrain.Revision, terrain.Session, terrain.Rows.Count) || !terrain.Rows[request.Row].Selectable)
                        { return null; }
                        if (!connectedTerrain && request.Action == RuleAssetAction.Icon && request.Row is 4 or 5 && request.Choice != 0)
                        { return null; }
                        var terrainTarget = request.Action switch
                        {
                            RuleAssetAction.Icon => ClassicAssetRouting.Terrain(request.Row, request.Choice),
                            RuleAssetAction.Miscellaneous => ClassicAssetRouting.TerrainMiscellaneous(request.Choice),
                            RuleAssetAction.River => ClassicAssetRouting.River(request.Choice),
                            RuleAssetAction.Coast => ClassicAssetRouting.Coast(request.Choice),
                            _ => throw new ArgumentOutOfRangeException(nameof(request))
                        };
                        return Result(terrain.Rows[request.Row].Name, terrain.Files!, terrainTarget);
                    default:
                        return null;
                }
            }
            catch (ArgumentOutOfRangeException) { return null; }
            catch (NotSupportedException) { return null; }

            bool Current(ulong revision, ulong session, int rows) => request.Revision == revision
                && request.Session == session && session != 0 && request.Row >= 0 && request.Row < rows;
            RuleAssetInspection Result(string name, RuleFileContext files, ClassicAssetTarget target)
                => new(request, name, files, target, request.Row);
        }
    }
}
