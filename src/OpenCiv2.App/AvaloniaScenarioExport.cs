using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace OpenCiv2.App;

/// <summary>Desktop selection only. The owning game writes after acceptance and admission checks.</summary>
internal static class AvaloniaScenarioExport
{
    internal static async Task<string?> ChoosePath(TopLevel owner, bool map = false)
    {
        var provider = owner.StorageProvider;
        if (!provider.CanSave)
        {
            throw new IOException("Export file selection is unavailable.");
        }

        using var file = await provider.SaveFilePickerAsync(new()
        {
            Title = map ? "Save map" : "Save as scenario",
            SuggestedFileName = map ? "World.MP" : "Scenario.SCN",
            DefaultExtension = map ? "mp" : "scn",
            ShowOverwritePrompt = true,
            FileTypeChoices = [new(map ? "Classic map" : "Classic scenario") { Patterns = [map ? "*.mp" : "*.scn"] }]
        });
        if (file is null)
        {
            return null;
        }

        return file.TryGetLocalPath() ?? throw new NotSupportedException("Choose a local file for classic export.");
    }
}
