using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

public interface IGraphicsPreferences
{
    ArtworkPreferences Artwork { get; }
    Task<bool> CheckInstallation(string folder);
    string LaunchArtwork { get; }
    Task<MapArtSelection?> InspectArtwork(string? installation, string? file, string? home, bool scenario);
    Task<string> InspectContent(ArtworkPreferences value, string? scenario = null, bool launch = false, string? saveBase = null) => Task.FromResult("");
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
    private void ArtworkPage(IGraphicsPreferences preferences, Action? backToLoad = null)
    {
        Reset("Game content", "Choose a base for each category. Scenarios and packages keep their own overrides.");
        var folder = new TextBox { Text = preferences.Artwork.Installation, PlaceholderText = "Optional • Folder containing RULES.TXT" };
        Add("installation", "Original game folder", folder);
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
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        ComboBox Choice(string key, string label, bool classic)
        {
            var selector = new ComboBox
            {
                ItemsSource = new[] { "Modern", "Classic" },
                SelectedIndex = classic ? 1 : 0,
                IsEnabled = false,
                MinWidth = 145
            };
            Register(key, selector);
            var caption = new TextBlock { Text = label, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
            Avalonia.Automation.AutomationProperties.SetName(selector, label);
            Grid.SetColumn(selector, 1);
            body.Children.Add(new Grid { ColumnDefinitions = new("*,Auto"), Children = { caption, selector } });
            return selector;
        }
        var initial = preferences.Artwork;
        body.Children.Add(status);
        var mode = Choice("art-mode", "Artwork", initial.Mode == ArtworkMode.Classic);
        var sound = Choice("sound-mode", "Sound effects", initial.Sound == ContentMode.Classic);
        var music = Choice("music-mode", "Music", initial.Music == ContentMode.Classic);
        var articles = Choice("article-mode", "Civilopedia", initial.Articles == ContentMode.Classic);
        var game = Choice("game-mode", "Other game content • New world rules and text", initial.Game == ContentMode.Classic);
        Choice("style-mode", "Style • Classic dialogs are unavailable", false);
        var local = new WrapPanel();
        CheckBox Priority(string key, string caption, bool enabled)
        {
            var field = new CheckBox { Content = caption, IsChecked = enabled, Margin = new(0, 0, 14, 0) };
            Register(key, field);
            local.Children.Add(field);
            return field;
        }
        var localArt = Priority("save-artwork", "Artwork", initial.SaveArtwork);
        var localSound = Priority("save-sound", "Sound effects", initial.SaveSound);
        var localArticles = Priority("save-articles", "Civilopedia", initial.SaveArticles);
        var localRules = Priority("save-rules", "Rules (RULES.TXT)", initial.SaveRules);
        body.Children.Add(new TextBlock { Text = "Prefer files beside classic saves (.SAV and .HOT)", FontWeight = FontWeight.Bold });
        body.Children.Add(local);
        body.Children.Add(new TextBlock
        {
            Text = "Clear a box to use the selected base. Clearing Rules uses the data folder or Modern if blank. A mismatch can change what units and advances mean.",
            TextWrapping = TextWrapping.Wrap
        });
        ComboBox[] options = [mode, sound, music, articles, game];
        static ContentMode Source(ComboBox selector) => selector.SelectedIndex == 1 ? ContentMode.Classic : ContentMode.OpenCiv2;
        ArtworkPreferences Draft() => new(mode.SelectedIndex == 1 ? ArtworkMode.Classic : ArtworkMode.HD,
            folder.Text?.Trim() ?? "", Source(sound), Source(articles), Source(music), Source(game))
        {
            SaveArtwork = localArt.IsChecked == true,
            SaveSound = localSound.IsChecked == true,
            SaveArticles = localArticles.IsChecked == true,
            SaveRules = localRules.IsChecked == true
        };

        int revision = 0;
        Button("verify-installation", "Verify", async () =>
        {
            var value = Draft();
            if (!await preferences.CheckInstallation(value.Installation))
            {
                if (controls.GetValueOrDefault("installation") == folder)
                { await ValidateFolder(); }
                return;
            }
            string report = await preferences.InspectContent(value);
            if (value.Mode == ArtworkMode.Classic)
            {
                var selected = await preferences.InspectArtwork(value.Installation, null, null, false);
                report += "\n" + DesktopArtwork.Summary(selected, fullGraphics, details: true);
            }
            if (controls.GetValueOrDefault("installation") == folder && Draft() == value)
            { message.Text = report; }
        });
        Button("forget-installation", "Forget", async () =>
        {
            message.Text = await preferences.SelectArtwork(new(), true);
            if (preferences.Artwork.Installation.Length == 0)
            {
                folder.Text = "";
                localArt.IsChecked = localSound.IsChecked = localArticles.IsChecked = localRules.IsChecked = true;
            }
        });
        Join("browse-installation", "verify-installation", "forget-installation");
        message.Text = preferences.ArtworkDiagnostic + preferences.LaunchArtwork;
        body.Children.Add(message);
        async Task Apply(bool remember)
        {
            message.Text = await preferences.SelectArtwork(Draft(), remember);
        }
        Button("apply-art", "Use for this game", async () => await Apply(false));
        Button("save-art", "Save defaults", async () => await Apply(true));
        Join("apply-art", "save-art");
        Button("home", backToLoad is null ? "Back" : "Back to load", backToLoad ?? SettingsPage);

        async Task ValidateFolder()
        {
            int current = ++revision;
            string path = folder.Text?.Trim() ?? "";
            foreach (var option in options)
            { option.IsEnabled = false; }
            controls["verify-installation"].IsEnabled = false;
            controls["apply-art"].IsEnabled = controls["save-art"].IsEnabled = false;
            bool valid = path.Length > 0 && await preferences.CheckInstallation(path);
            if (current != revision || controls.GetValueOrDefault("installation") != folder)
            { return; }
            foreach (var option in options)
            {
                option.IsEnabled = valid;
                if (!valid)
                { option.SelectedIndex = 0; }
            }
            controls["verify-installation"].IsEnabled = valid;
            controls["apply-art"].IsEnabled = controls["save-art"].IsEnabled = valid || path.Length == 0;
            status.Text = valid ? "Classic music uses Music/Track02.wav through Track12.wav or .ogg files."
                : path.Length == 0 ? "Choose the original game folder to enable Classic."
                : "Choose a folder with a readable RULES.TXT file or clear the path.";
        }
        foreach (var option in options)
        { option.SelectionChanged += (_, _) => message.Text = preferences.LaunchArtwork; }
        folder.TextChanged += async (_, _) => await ValidateFolder();
        _ = ValidateFolder();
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
