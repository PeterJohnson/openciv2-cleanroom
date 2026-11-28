using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.Session;

internal sealed record ClassicEventSnapshot(ulong Identity, OwnedList<byte> Retained, EventRecord? Record);

/// <summary>Owned file-adapter state. Restoration rebinds opaque bytes to new world/event lifetimes.</summary>
internal sealed record ClassicFileSnapshot(string Working, string Search, string Home, string TextExtension,
    string Extension, string OpenedPath, string ScenarioDirectory, string DefaultGameStem, string GameStem,
    string LoadedFilename, string RememberedSubdirectory, StartingPositions Starts, MapPoint Cursor,
    SavedLayout PackedLayout, Rectangle CurrentScreen, RecordCompatibilityState? Records,
    OwnedList<StoredRegionSummary>? RetainedRegions, OwnedList<ClassicEventSnapshot> Events)
{
    internal static ClassicFileSnapshot Capture(ClassicFileState files, GameState world)
    {
        var opaque = files.RecordBytes?.For(world.Lifetime) ?? RecordCompatibility.Find(world.Lifetime);
        var events = files.EventBytes.OrderBy(p => p.Key).Where(p => world.Events.Collection.Find(p.Key) is { } entry && p.Value.BelongsTo(entry))
            .Select(p => new ClassicEventSnapshot(p.Key, p.Value.Retained, p.Value.Record));
        return new(files.Text.Working, files.Text.Search, files.Text.Home, files.Text.Extension, files.Extension,
            files.OpenedPath, files.ScenarioDirectory, files.DefaultGameStem, files.GameStem, files.LoadedFilename,
            files.RememberedSubdirectory, files.Starts, files.Cursor, files.PackedLayout, files.CurrentScreen,
            opaque is null ? null : RecordCompatibilityState.Capture(opaque, world.Lifetime, world.Map),
            MapCompatibility.CaptureRetainedRegions(world.Map), new(events));
    }
    internal ClassicFileState Restore(GameState world)
    {
        var files = new ClassicFileState
        {
            Extension = Extension,
            OpenedPath = OpenedPath,
            ScenarioDirectory = ScenarioDirectory,
            DefaultGameStem = DefaultGameStem,
            GameStem = GameStem,
            LoadedFilename = LoadedFilename,
            RememberedSubdirectory = RememberedSubdirectory,
            Starts = Starts,
            Cursor = Cursor,
            PackedLayout = PackedLayout,
            CurrentScreen = CurrentScreen,
            RecordBytes = Records?.Restore(world)
        };
        files.Text.Working = Working;
        files.Text.Search = Search;
        files.Text.Home = Home;
        files.Text.Extension = TextExtension;
        MapCompatibility.RestoreRetainedRegions(world.Map, RetainedRegions);
        foreach (var entry in Events)
        {
            var owner = world.Events.Collection.Find(entry.Identity) ?? throw new InvalidDataException("Missing imported event owner");
            files.EventBytes.Add(entry.Identity, entry.Record is { } record
                ? ImportedEventBytes.FromRecord(owner, record) : new(owner, entry.Retained));
        }
        return files;
    }
}
