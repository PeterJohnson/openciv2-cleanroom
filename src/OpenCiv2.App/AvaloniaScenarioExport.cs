using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace OpenCiv2.App;

/// <summary>Desktop selection only. The owning game writes after acceptance and admission checks.</summary>
internal static class AvaloniaScenarioExport
{
    internal static async Task<string?> ChoosePath(TopLevel owner)
    {
        var provider = owner.StorageProvider;
        if (!provider.CanSave)
        {
            throw new IOException("Scenario file selection is unavailable.");
        }

        using var file = await provider.SaveFilePickerAsync(new()
        {
            Title = "Save as scenario",
            SuggestedFileName = "Scenario.SCN",
            DefaultExtension = "scn",
            ShowOverwritePrompt = true,
            FileTypeChoices = [new("Classic scenario") { Patterns = ["*.scn"] }]
        });
        if (file is null)
        {
            return null;
        }

        return file.TryGetLocalPath() ?? throw new NotSupportedException("Choose a local file for classic scenario export.");
    }
}
