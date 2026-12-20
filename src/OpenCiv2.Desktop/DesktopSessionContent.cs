using OpenCiv2.App;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Platform.Native;

/// <summary>Owner-local presentation overrides. Never replace the captured inputs used by
/// native saves, replay, the editor, scenario events or the simulation.</summary>
internal sealed class DesktopSessionContent(DesktopMusicPlayback music, string extension) : ISessionContent
{
    public SessionContentSelection Selection { get; private set; } = new(SeamApp.GraphicsPreferences?.Artwork.Installation ?? "");
    public MapArtSelection? Artwork { get; private set; }
    private ClassicBases? replacement;
    private ClassicGameplayResources? original, presentation;

    public Task<Action> Prepare(SessionContentSelection selection)
    {
        var previous = Selection;
        return Task.Run<Action>(() =>
        {
            string folder = selection.Installation.Trim();
            if (selection.RequiresInstallation && !GraphicsPreferences.IsInstallation(folder))
            { throw new InvalidDataException("Choose an original game folder containing RULES.TXT."); }
            var art = selection.Art == ContentMode.Classic ? ClassicArtwork.Capture(null, folder).Selection : null;
            var bases = DesktopBases.Capture(new(selection.Sound, folder), new(selection.Articles, folder), extension);
            bool switchMusic = previous.Music != selection.Music ||
                selection.Music == ContentMode.Classic && previous.Installation != folder;
            var playlist = switchMusic && selection.Music != ContentMode.GameDefault
                ? new DesktopMusicSource(new(selection.Music, folder)) : null;
            return () =>
            {
                Selection = selection with { Installation = folder };
                Artwork = art;
                replacement = bases;
                original = presentation = null;
                if (switchMusic)
                { music.ChangeSource(playlist); }
            };
        });
    }

    internal ClassicGameplayResources Present(ClassicGameplayResources game)
    {
        if (replacement is null || Selection.Sound == ContentMode.GameDefault && Selection.Articles == ContentMode.GameDefault)
        { return game; }
        if (ReferenceEquals(game, original))
        { return presentation!; }

        // Preserve the other category's exact bytes, including explicit absences.
        bool sound = Selection.Sound != ContentMode.GameDefault;
        bool articles = Selection.Articles != ContentMode.GameDefault;
        var effects = sound ? replacement : game.Bases;
        var book = articles ? replacement : game.Bases;
        var keys = ClassicBases.Keys(effects?.Sound ?? ClassicBase.GameDefault, book?.Articles ?? ClassicBase.GameDefault);
        var files = keys.Select(key => (ClassicBases.Effects.Contains(key) ? effects : book)!.Files.Single(f => f.Key == key));
        var selected = new ClassicBases(effects?.Sound ?? ClassicBase.GameDefault, book?.Articles ?? ClassicBase.GameDefault,
            new(files), effects?.Overrides ?? new([]));
        var exclusions = game.Context.Exclusions | (sound ? ClassicSaveExclusions.Sound : 0)
            | (articles ? ClassicSaveExclusions.Articles : 0);
        presentation = game.WithBases(selected, exclusions);
        original = game;
        return presentation;
    }
}
