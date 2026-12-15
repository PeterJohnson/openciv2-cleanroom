using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;

/// <summary>Immutable stock selection. Classic/scenario captures keep their own bytes and
/// absences; stock fallback is applied only while acquiring new resources, never on restore.</summary>
internal static class DesktopStockMedia
{
    internal static StockMedia? Catalog { get; private set; }
    internal static NativeVideoDecoder? Decoder { get; private set; }
    private static readonly Dictionary<string, OwnedList<byte>> waves = [];
    internal static void Configure(string root, NativeVideoDecoder? decoder)
    {
        Catalog = StockMedia.Load(name => File.OpenRead(Path.Combine(root, name)));
        Decoder = decoder;
        waves.Clear();
    }
    internal static string? ScenarioArt { get; set; }
    internal static string? InstallationArt { get; set; }

    internal static ClassicArtwork? SelectArtwork(string? scenario = null)
    {
        var preference = OpenCiv2.App.SeamApp.GraphicsPreferences?.Artwork;
        string? installation = InstallationArt;
        if (installation is null && preference is not null && (preference.Mode == OpenCiv2.App.ArtworkMode.Classic ||
            preference.Mode == OpenCiv2.App.ArtworkMode.GameDefault && scenario is not null))
        { installation = preference.Installation; }
        if (ScenarioArt is null && scenario is null && string.IsNullOrEmpty(installation))
        { return null; }
        var artwork = ClassicArtwork.Capture(ScenarioArt ?? scenario, installation);
        return artwork.Selection.Sources.Count != 0 || artwork.Selection.Diagnostics.Count != 0 ? artwork : null;
    }

    internal static ClassicGameplayResources Capture(ClassicStorage storage, TextDirectories directories,
        string mission, EventCollection events, string scenario, string home, bool selectedFile = false, bool scenarioEntry = false, ClassicArtwork? generated = null, bool fresh = true, ResolvedPack? package = null)
    {
        var captured = AddStockResources(ClassicGameplayResources.Capture(storage, directories, mission, events, scenario, home, tolerateWaveFailures: true));
        // Capture user-provided unit sounds at acquisition only. A broken optional effect
        // must not prevent entry, evict an event wave or require a lookup during restoration.
        foreach (string leaf in Enum.GetValues<UnitSoundEffect>().Select(ClassicUnitSoundFile.FileName))
        {
            try
            {
                if (storage.EntryExists(scenario + "\\SOUND\\" + leaf) || storage.EntryExists(home + "\\SOUND\\" + leaf))
                {
                    captured = captured.CaptureAdditionalWaves([leaf], tolerateWaveFailures: true);
                }
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
            { Console.Error.WriteLine($"Cannot capture {leaf}. Check the SOUND folder and capture budget."); }
        }
        var art = selectedFile ? SelectArtwork(!scenarioEntry && scenario == home ? null : scenario.Replace('\\', Path.DirectorySeparatorChar)) : generated;
        if (art is not null)
        { captured = captured.WithArtwork(art); }
        return fresh ? DesktopBases.Install(captured, package) : captured;
    }

    internal static ClassicGameplayResources Standalone(ClassicGameplayResources game, ResolvedPack? package, bool fresh = true)
    {
        var stock = AddStockResources(game);
        return fresh ? DesktopBases.Install(stock, package) : stock;
    }
    internal static ClassicGameplayResources AddStockResources(ClassicGameplayResources resources)
    {
        return AddStockHeraldVideos(AddStockWonderVideos(AddStockWaves(resources)));
    }

    private static ClassicGameplayResources AddStockWonderVideos(ClassicGameplayResources resources)
    {
        if (Catalog is null || !resources.WonderVideos.IsCaptured)
        {
            return resources;
        }

        bool changed = false;
        var movies = resources.WonderVideos.Movies.Select((movie, wonder) =>
        {
            string path = "Video/WONDER" + wonder.ToString("D2", System.Globalization.CultureInfo.InvariantCulture) + ".AVI";
            if (movie.Bytes is not null || Catalog.Entries.FirstOrDefault(e => e.Kind == "video"
                && e.ClassicPath.Equals(path, StringComparison.OrdinalIgnoreCase)) is not { } stock)
            {
                return movie;
            }

            changed = true;
            return movie with { Bytes = stock.Bytes, Soundtrack = stock.Audio };
        });
        var captured = new ClassicWonderVideos(movies);
        return changed ? new(resources.Working, resources.Context, resources.ScenarioDirectory, resources.MediaHome,
            resources.Text, resources.Waves, resources.Graphics, resources.CouncilVideos, captured, resources.HeraldVideos, resources.EndingVideos, resources.LaunchVideos, resources.Artwork, resources.Bases) : resources;
    }

    private static ClassicGameplayResources AddStockHeraldVideos(ClassicGameplayResources resources)
    {
        if (Catalog is null || !resources.HeraldVideos.IsCaptured)
        {
            return resources;
        }

        bool changed = false;
        var movies = resources.HeraldVideos.Movies.Select(movie =>
        {
            string leaf = movie.Path.Replace('/', '\\').Split('\\')[^1];
            if (movie.Bytes is not null || Catalog.Entries.FirstOrDefault(e => e.Kind == "video"
                && e.ClassicPath.Equals("KINGS/" + leaf, StringComparison.OrdinalIgnoreCase)) is not { } stock)
            {
                return movie;
            }

            changed = true;
            return movie with { Bytes = stock.Bytes, Soundtrack = stock.Audio, Segments = stock.Segments };
        });
        var captured = new ClassicHeraldVideos(movies);
        return changed ? new(resources.Working, resources.Context, resources.ScenarioDirectory, resources.MediaHome,
            resources.Text, resources.Waves, resources.Graphics, resources.CouncilVideos, resources.WonderVideos, captured, resources.EndingVideos, resources.LaunchVideos, resources.Artwork, resources.Bases) : resources;
    }

    internal static ClassicGameplayResources CaptureAdditional(ClassicGameplayResources resources,
        IEnumerable<string> names, string? scenario = null, bool tolerateWaveFailures = false)
    {
        var captured = resources.CaptureAdditionalWaves(names, scenario, tolerateWaveFailures);
        // Old missing observations are immutable replay inputs. Fill only newly captured paths.
        var old = resources.Waves.Select(w => w.Path).ToHashSet(StringComparer.Ordinal);
        var updated = AddStockWaves(captured, old);
        if (!ReferenceEquals(resources.WonderVideos, captured.WonderVideos))
        {
            updated = AddStockWonderVideos(updated);
        }

        return ReferenceEquals(resources.HeraldVideos, captured.HeraldVideos) ? updated : AddStockHeraldVideos(updated);
    }

    internal static ClassicGameplayResources AddStockWaves(ClassicGameplayResources resources, HashSet<string>? retained = null)
    {
        if (Catalog is null || Decoder is null)
        { return resources; }
        bool changed = false;
        long remaining = ClassicGameplayResourcesCodec.MaximumWaveBytes - resources.Waves.Sum(w => (long)(w.Bytes?.Count ?? 0));
        var selected = resources.Waves.Select(wave =>
        {
            // Only the home fallback candidate is eligible; never replace a present
            // (even empty/malformed) authored file or synthesize a scenario override.
            string prefix = resources.MediaHome.Replace('/', '\\') + "\\SOUND\\";
            string path = wave.Path.Replace('/', '\\');
            if (wave.Bytes is not null || retained?.Contains(wave.Path) == true || !path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                || Catalog.Sound(path[prefix.Length..]) is not { } item)
            { return wave; }
            if (!waves.TryGetValue(item.Id, out var bytes))
            {
                var pcm = Decoder.DecodeAudioAsync(item.Bytes.ToArray()).GetAwaiter().GetResult();
                bytes = new(EncodeWave(pcm));
                waves.Add(item.Id, bytes);
            }
            if (bytes.Count > remaining)
            { Console.Error.WriteLine("No room for optional matching effect."); return wave; }
            remaining -= bytes.Count;
            changed = true;
            return wave with { Bytes = bytes };
        }).ToArray();
        return changed ? new(resources.Working, resources.Context, resources.ScenarioDirectory, resources.MediaHome,
            resources.Text, new(selected), resources.Graphics, resources.CouncilVideos, resources.WonderVideos, resources.HeraldVideos, resources.EndingVideos, resources.LaunchVideos, resources.Artwork, resources.Bases) : resources;
    }
    private static byte[] EncodeWave(PcmAudio pcm)
    {
        byte[] bytes = new byte[44 + pcm.Samples.Length * 2];
        "RIFF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), bytes.Length - 8);
        "WAVEfmt "u8.CopyTo(bytes.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(22), (short)pcm.Channels);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), pcm.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), pcm.SampleRate * pcm.Channels * 2);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(32), (short)(pcm.Channels * 2));
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(34), 16);
        "data"u8.CopyTo(bytes.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(40), bytes.Length - 44);
        for (int i = 0; i < pcm.Samples.Length; ++i)
        { BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(44 + i * 2), (short)Math.Clamp((int)MathF.Round(pcm.Samples[i] * 32768), -32768, 32767)); }
        return bytes;
    }
    internal static async Task<MediaResult> PlayTrack(int track, IPresentationMedia output, CancellationToken cancellation)
    {
        if (Catalog?.Music(track) is not { } item || Decoder is null)
        { return MediaResult.Unavailable; }
        return await output.PlayAsync(new(item.Id, item.Title, await Decoder.DecodeAudioAsync(item.Bytes.ToArray(), cancellation)), cancellation);
    }
}
