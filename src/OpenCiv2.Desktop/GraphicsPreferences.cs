using System.Text.Json;
using OpenCiv2.App;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;

/// <summary>Desktop-local package roots. Keep installation paths out of saves and content profiles.</summary>
internal sealed partial class GraphicsPreferences(string directory) : IGraphicsPreferences
{
    private readonly NativeByteStore store = new(Path.Combine(directory, "settings"));
    private const string Key = "graphics";
    public string Assets { get; private set; } = "";
    public string Fonts { get; private set; } = "";
    public string Diagnostic { get; private set; } = "";

    private static bool Recoverable(Exception error) => error is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or JsonException or OverflowException or NotSupportedException;

    public (AssetAtlas Atlas, PinnedFonts Fonts)? Load(string? checkoutContent = null)
    {
        var saved = LoadSaved();
        if (saved is not null)
        { return saved; }
        bool packaged = checkoutContent is null;
        checkoutContent ??= Path.Combine(AppContext.BaseDirectory, "content");
        if (packaged && !Directory.Exists(Path.Combine(checkoutContent, "assets")))
        { return null; }

        // Use the same pin checks as a manual selection, without changing the player's profile.
        Assets = Path.Combine(checkoutContent, "assets");
        Fonts = Path.Combine(checkoutContent, "fonts");
        try
        {
            var graphics = Validate(Assets, Fonts);
            Diagnostic = (packaged ? "Using installed Modern graphics. " : "Using Modern graphics from the checkout. ") + Diagnostic;
            return graphics;
        }
        catch (Exception error) when (Recoverable(error))
        {
            Diagnostic = (packaged ? "Installed graphics unavailable. Extract the complete package again. "
                : "Checkout graphics unavailable. Run play.py to repair them. ") + error.Message;
            return null;
        }
    }

    private (AssetAtlas Atlas, PinnedFonts Fonts)? LoadSaved()
    {
        try
        {
            var bytes = store.ReadAsync(Key).GetAwaiter().GetResult();
            if (bytes is null)
            {
                return null;
            }

            if (JsonSerializer.Deserialize(bytes, GraphicsJson.Default.StringArray) is not [string assets, string fonts]
                || !Path.IsPathFullyQualified(assets) || !Path.IsPathFullyQualified(fonts))
            {
                throw new InvalidDataException("Invalid graphics settings.");
            }

            Assets = assets;
            Fonts = fonts;
            return Validate(assets, fonts);
        }
        catch (Exception error) when (Recoverable(error))
        {
            Diagnostic = "Saved graphics unavailable. Choose both folders again. " + error.Message;
            return null;
        }
    }

    private static (AssetAtlas, PinnedFonts) Validate(string assets, string fonts)
    {
        var faces = PinnedGraphics.LoadFonts(new ContentDirectory(fonts).OpenRead);
        return (PinnedGraphics.LoadAtlas(new ContentDirectory(assets).OpenRead), faces);
    }

    public async Task<string> SaveAsync(string assets, string fonts)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(assets) || string.IsNullOrWhiteSpace(fonts))
            {
                return "Choose both the graphics package folder and the DejaVu font folder.";
            }

            assets = Path.GetFullPath(assets);
            fonts = Path.GetFullPath(fonts);
            await Task.Run(() => Validate(assets, fonts));
            await store.WriteAsync(Key, JsonSerializer.SerializeToUtf8Bytes(new[] { assets, fonts }, GraphicsJson.Default.StringArray));
            Assets = assets;
            Fonts = fonts;
            Diagnostic = "";
            return "Both packages verified. Restart OpenCiv2 to use the saved graphics.";
        }
        catch (Exception error) when (Recoverable(error))
        {
            return "Could not save graphics settings. Check both folders. " + error.Message;
        }
    }
}
