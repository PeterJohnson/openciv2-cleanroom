using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal WorldEditorTerrain? InspectEditorTerrain(MapPoint position) => EditorStatus is { Available: true, Enabled: true }
        ? new TerrainEditor(state.World, state.Process.Rules.Definitions).Inspect(position, state.Revision) : null;
    internal InputReceipt ApplyEditor(TerrainWorldEdit edit, MapCompatibility? compatibility)
    {
        var status = EditorStatus;
        if (!status.Available)
        {
            return new(false, "editor_busy");
        }

        if (!status.Enabled)
        {
            return new(false, "editor_disabled");
        }

        if (state.Revision == ulong.MaxValue)
        {
            return new(false, "revision_exhausted");
        }

        if (state.Revision != edit.Revision)
        {
            return new(false, "stale_target");
        }

        if (compatibility is not null && !compatibility.BelongsTo(state.World.Map))
        {
            return new(false, "edit_unavailable");
        }

        var result = new TerrainEditor(state.World, state.Process.Rules.Definitions,
            compatibility is null ? null : point => compatibility.ClearTerrainMarkers(state.World.Map, point)).Apply(edit);
        if (result != ObjectEditResult.Applied)
        {
            return new(false, result == ObjectEditResult.Unavailable ? "edit_unavailable" : "invalid_edit");
        }

        state.Publish();
        return new(true, "");
    }
}
