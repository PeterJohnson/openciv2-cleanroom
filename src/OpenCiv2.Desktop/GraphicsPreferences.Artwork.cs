using System.Text.Json;
using OpenCiv2.App;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Platform.Native;

internal sealed partial class GraphicsPreferences
{
    private const string ArtworkKey = "artwork";
    private ArtworkPreferences remembered = new();
    public ArtworkPreferences Artwork { get; private set; } = new();
    public string ArtworkDiagnostic { get; private set; } = "";

    public string LaunchArtwork => DesktopStockMedia.ScenarioArt is not null ? "Explicit scenario art folder for this launch" :
        DesktopStockMedia.InstallationArt is not null ? "Explicit installation art for this launch" : "";

    public Task<MapArtSelection?> InspectArtwork(string? installation, string? file, string? home, bool scenario) =>
        Task.Run(() =>
        {
            if (installation is not null)
            { return ClassicArtwork.Capture(null, installation).Selection; }
            string? source = file is null ? null : Path.GetDirectoryName(Path.GetFullPath(file));
            if (!scenario && !string.IsNullOrWhiteSpace(home) && Path.GetFullPath(home) == source)
            { source = null; }
            return DesktopStockMedia.SelectArtwork(source)?.Selection;
        });

    internal void LoadArtwork()
    {
        try
        {
            var bytes = store.ReadAsync(ArtworkKey).GetAwaiter().GetResult();
            if (bytes is null)
            { return; }
            var value = JsonSerializer.Deserialize<ArtworkPreferences>(bytes);
            if (value is null || !Enum.IsDefined(value.Mode) || value.Installation is null ||
                value.Installation.Length != 0 && !Path.IsPathFullyQualified(value.Installation))
            { throw new InvalidDataException(); }
            Artwork = remembered = value;
            if (value.Installation.Length > 0 && !Directory.Exists(value.Installation))
            { ArtworkDiagnostic = "The saved artwork folder has moved. Choose another folder or use available graphics."; }
        }
        catch (Exception error) when (Recoverable(error))
        { ArtworkDiagnostic = "Saved artwork settings could not be read. Choose the folder again."; }
    }

    public void Installed() => Artwork = remembered;

    public async Task<string> SelectArtwork(ArtworkPreferences value, bool remember)
    {
        try
        {
            string folder = value.Installation.Trim();
            if (folder.Length != 0)
            {
                folder = Path.GetFullPath(folder);
                if (!Directory.Exists(folder))
                { return "Choose an existing folder or clear the path."; }
            }
            if (folder.Length == 0 && value.Mode == ArtworkMode.Classic)
            { return "Choose a classic installation folder first."; }
            value = value with { Installation = folder };
            if (remember)
            {
                await store.WriteAsync(ArtworkKey, JsonSerializer.SerializeToUtf8Bytes(value));
                remembered = value;
            }
            Artwork = value;
            ArtworkDiagnostic = "";
            return remember ? "Saved for future games." : "Selected for the next game only.";
        }
        catch (Exception error) when (Recoverable(error))
        { return "Could not apply artwork settings. Check the folder and profile permissions."; }
    }
}
