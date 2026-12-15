using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

public interface IGraphicsPreferences
{
    ArtworkPreferences Artwork { get; }
    string LaunchArtwork { get; }
    Task<MapArtSelection?> InspectArtwork(string? installation, string? file, string? home, bool scenario);
    Task<string> InspectContent(ArtworkPreferences value, string? scenario = null, bool launch = false) => Task.FromResult("");
    string ArtworkDiagnostic { get; }
    Task<string> SelectArtwork(ArtworkPreferences value, bool remember);
    void Installed();
    string Assets { get; }
    string Fonts { get; }
    string Diagnostic { get; }
    Task<string> SaveAsync(string assets, string fonts);
}

internal sealed partial class NewGameView
{
    private void ArtworkPage(IGraphicsPreferences preferences)
    {
        Reset("Game content", "Choose each base separately. Scenario and package overrides take priority. Rules stay with the game.");
        var folder = new TextBox { Text = preferences.Artwork.Installation, PlaceholderText = "Optional classic installation or partial folder" };
        Add("installation", "Classic installation", folder);
        Button("browse-installation", "Browse…", async () =>
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage?.CanPickFolder != true)
            { return; }
            try
            {
                var folders = await storage.OpenFolderPickerAsync(new() { Title = "Classic installation", AllowMultiple = false });
                using var selected = folders.FirstOrDefault();
                if (selected?.TryGetLocalPath() is { } path)
                { folder.Text = path; }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            { message.Text = error.Message; }
        });
        var mode = new ComboBox { ItemsSource = new[] { "Game default", "HD", "Classic" }, SelectedIndex = (int)preferences.Artwork.Mode };
        string[] choices = ["Game default", "OpenCiv2", "Classic"];
        var sound = new ComboBox { ItemsSource = choices, SelectedIndex = (int)preferences.Artwork.Sound };
        var articles = new ComboBox { ItemsSource = choices, SelectedIndex = (int)preferences.Artwork.Articles };
        ArtworkPreferences Draft() => new((ArtworkMode)mode.SelectedIndex, folder.Text?.Trim() ?? "", (ContentMode)sound.SelectedIndex, (ContentMode)articles.SelectedIndex);
        Button("verify-installation", "Verify", async () =>
        {
            string path = folder.Text?.Trim() ?? "";
            if (path.Length == 0)
            { message.Text = "Choose an installation folder."; return; }
            var value = Draft();
            string report = await preferences.InspectContent(value);
            if (value.Mode == ArtworkMode.Classic || value is { Mode: ArtworkMode.GameDefault, Sound: ContentMode.GameDefault, Articles: ContentMode.GameDefault })
            {
                var selected = await preferences.InspectArtwork(path, null, null, false);
                report += "\n" + DesktopArtwork.Summary(selected, fullGraphics, details: true);
            }
            if (controls.GetValueOrDefault("installation") == folder && Draft() == value)
            { message.Text = report; }
        });
        Button("forget-installation", "Forget", async () =>
        {
            message.Text = await preferences.SelectArtwork(new(), true);
            folder.Text = preferences.Artwork.Installation;
            mode.SelectedIndex = (int)preferences.Artwork.Mode;
            sound.SelectedIndex = (int)preferences.Artwork.Sound;
            articles.SelectedIndex = (int)preferences.Artwork.Articles;
        });
        Join("browse-installation", "verify-installation", "forget-installation");
        Add("art-mode", "Base artwork", mode);
        Add("sound-mode", "Sound effects", sound);
        Add("article-mode", "Civilopedia", articles);
        message.Text = preferences.ArtworkDiagnostic + preferences.LaunchArtwork;
        body.Children.Add(message);
        async Task Apply(bool remember)
        {
            if (mode.SelectedIndex < 0)
            { return; }
            message.Text = await preferences.SelectArtwork(Draft(), remember);
        }
        Button("apply-art", "Use for this game", async () => await Apply(false));
        Button("save-art", "Save defaults", async () => await Apply(true));
        Join("apply-art", "save-art");
        Button("home", "Back", SettingsPage);
        FocusLater(folder);
    }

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
