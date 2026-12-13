using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace OpenCiv2.App;

public interface IGraphicsPreferences
{
    string Assets { get; }
    string Fonts { get; }
    string Diagnostic { get; }
    Task<string> SaveAsync(string assets, string fonts);
}

internal sealed partial class NewGameView
{
    private void GraphicsPage(IGraphicsPreferences preferences)
    {
        Reset("Graphics packages", "Choose the installed graphics and font folders, separate from the optional classic game data folder. Explicit launch paths take priority.");
        var status = new TextBlock { Text = preferences.Diagnostic, TextWrapping = TextWrapping.Wrap };
        TextBox Folder(string key, string title, string value)
        {
            var path = new TextBox { Text = value };
            Add(key, title, path);
            Button("browse-" + key, "Browse…", async () =>
            {
                var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
                if (storage?.CanPickFolder != true)
                { status.Text = "Enter the folder path above."; return; }
                try
                {
                    var folders = await storage.OpenFolderPickerAsync(new() { Title = title, AllowMultiple = false });
                    if (folders.Count == 1 && folders[0].TryGetLocalPath() is { } local)
                    {
                        path.Text = local;
                    }
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                { status.Text = error.Message; }
            });
            return path;
        }
        var atlas = Folder("assets", "Graphics package containing package.json and data/atlas-hd.pack", preferences.Assets);
        var fonts = Folder("fonts", "DejaVu 2.37 folder containing LICENSE and ttf/", preferences.Fonts);
        body.Children.Add(status);
        Button("accept", "Verify and save", async () =>
        {
            var save = controls["accept"];
            save.IsEnabled = false;
            status.Text = "Verifying both packages…";
            try
            { status.Text = await preferences.SaveAsync(atlas.Text ?? "", fonts.Text ?? ""); }
            finally { save.IsEnabled = true; }
        });
        Button("home", "Back", SettingsPage);
        FocusLater(atlas);
    }
}
