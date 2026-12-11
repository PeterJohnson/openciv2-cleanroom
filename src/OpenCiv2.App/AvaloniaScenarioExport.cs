using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace OpenCiv2.App;

/// <summary>Desktop selection only. The owning game writes after acceptance and admission checks.</summary>
internal static class AvaloniaScenarioExport
{
    internal static async Task<string?> ChoosePath(TopLevel owner, bool map = false, bool package = false)
    {
        var provider = owner.StorageProvider;
        if (!provider.CanSave)
        {
            throw new IOException("Export file selection is unavailable.");
        }

        using var file = await provider.SaveFilePickerAsync(new()
        {
            Title = package ? "Export current-world package" : map ? "Save map" : "Save as scenario",
            SuggestedFileName = package ? "World.oc2pack" : map ? "World.MP" : "Scenario.SCN",
            DefaultExtension = package ? "oc2pack" : map ? "mp" : "scn",
            ShowOverwritePrompt = true,
            FileTypeChoices = [new(package ? "Native scenario package" : map ? "Classic map" : "Classic scenario") { Patterns = [package ? "*.oc2pack" : map ? "*.mp" : "*.scn"] }]
        });
        if (file is null)
        {
            return null;
        }

        return file.TryGetLocalPath() ?? throw new NotSupportedException("Choose a local file for export.");
    }
}
