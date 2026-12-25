using System.Text.Json;
using OpenCiv2.App;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;

internal sealed partial class GraphicsPreferences
{
    private const string ArtworkKey = "artwork";
    private ArtworkPreferences remembered = new();
    public ArtworkPreferences Artwork { get; private set; } = new();
    public string ArtworkDiagnostic { get; private set; } = "";

    public Task<bool> CheckInstallation(string folder) => Task.Run(() => IsInstallation(folder));

    internal static bool IsInstallation(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        { return false; }
        try
        {
            var storage = new ClassicStorage(folder);
            using var marker = storage.OpenReadStream(storage.Working, "RULES.TXT", out _);
            return marker is { Length: > 0 };
        }
        catch (Exception error) when (Recoverable(error))
        { return false; }
    }

    public Task<string> InspectContent(ArtworkPreferences value, string? scenario = null, bool launch = false, string? saveBase = null) =>
        Task.Run(() => DesktopBases.Inspect(value, launch, scenario, saveBase));
    public string LaunchArtwork => (DesktopBases.Music is { } m ? $"Music override · {m.Mode} " : "") + (DesktopBases.Sound is { } s ? $"Effects override · {s.Mode} " : "") + (DesktopBases.Articles is { } a ? $"Articles override · {a.Mode} " : "") + (DesktopStockMedia.ScenarioArt is not null ? "Explicit scenario art folder for this launch" :
        DesktopStockMedia.InstallationArt is not null ? "Explicit installation art for this launch" : "");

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
        Artwork = remembered = new();
        ArtworkDiagnostic = "";
        try
        {
            var bytes = store.ReadAsync(ArtworkKey).GetAwaiter().GetResult();
            if (bytes is null)
            { return; }
            var value = JsonSerializer.Deserialize(bytes, GraphicsJson.Default.ArtworkPreferences);
            if (value is null || !Enum.IsDefined(value.Sound) || !Enum.IsDefined(value.Articles) || !Enum.IsDefined(value.Mode) ||
                !Enum.IsDefined(value.Music) || !Enum.IsDefined(value.Game) || value.Installation is null ||
                value.Installation.Length != 0 && !Path.IsPathFullyQualified(value.Installation))
            { throw new InvalidDataException(); }
            // Old "Game default" profiles could implicitly opt into other families.
            value = value with
            {
                Mode = value.Mode == ArtworkMode.GameDefault ? ArtworkMode.HD : value.Mode,
                Sound = value.Sound == ContentMode.GameDefault ? ContentMode.OpenCiv2 : value.Sound,
                Articles = value.Articles == ContentMode.GameDefault ? ContentMode.OpenCiv2 : value.Articles
            };
            if ((value.RequiresInstallation() || value.Installation.Length > 0) && !IsInstallation(value.Installation))
            {
                ArtworkDiagnostic = "The saved folder has moved or lacks RULES.TXT. Using Modern until you choose the original game folder.";
                value = value with
                {
                    Mode = ArtworkMode.HD,
                    Sound = ContentMode.OpenCiv2,
                    Articles = ContentMode.OpenCiv2,
                    Music = ContentMode.OpenCiv2,
                    Game = ContentMode.OpenCiv2
                };
            }
            Artwork = remembered = value;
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
            { folder = Path.GetFullPath(folder); }
            if ((folder.Length != 0 || value.RequiresInstallation()) && !await CheckInstallation(folder))
            { return "Choose the original game folder containing RULES.TXT, or clear the path for Modern."; }
            value = value with { Installation = folder };
            if (remember)
            {
                await store.WriteAsync(ArtworkKey, JsonSerializer.SerializeToUtf8Bytes(value, GraphicsJson.Default.ArtworkPreferences));
                remembered = value;
            }
            Artwork = value;
            ArtworkDiagnostic = "";
            string result = remember ? "Saved for future games." : "Selected for the next game only.";
            if (value.Music == ContentMode.Classic && DesktopBases.Music is null &&
                await Task.Run(() => new DesktopMusicSource(new(value.Music, folder)).Tracks.Length == 0))
            { result += " No classic tracks found. Music will be unavailable."; }
            return result + " " + LaunchArtwork;
        }
        catch (Exception error) when (Recoverable(error))
        { return "Could not apply artwork settings. Check the folder and profile permissions."; }
    }
}
