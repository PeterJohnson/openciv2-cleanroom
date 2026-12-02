using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;

/// <summary>Matches actual accepted resource publications to v29 owner inputs. Ordinary
/// resource refreshes cannot introduce graphics, even if a later refresh restores them.</summary>
internal sealed class DesktopGraphicsJournal(ClassicAssetArchive initial)
{
    private readonly List<string> publications = [];
    private string current = initial.Identity;
    private string? pending;
    private bool valid = true;
    internal void Announce(ClassicAssetArchive archive)
    {
        if (pending is not null || publications.Count >= SinglePlayerReplayCodec.MaximumFrames)
        { valid = false; return; }
        pending = archive.Identity;
    }
    internal void Observe(ClassicAssetArchive archive)
    {
        string next = archive.Identity;
        if (pending is { } expected)
        {
            if (expected != next)
            { valid = false; }
            publications.Add(next);
            pending = null;
        }
        else if (current != next)
        { valid = false; }
        current = next;
    }
    internal void Complete(SinglePlayerReplayTape tape)
    {
        if (!valid || pending is not null)
        { throw new InvalidDataException("Untracked graphics publication"); }
        Validate(initial, publications, current, tape);
    }
    internal static void Validate(ClassicAssetArchive initial, IReadOnlyList<string> publications,
        string current, SinglePlayerReplayTape tape)
    {
        if (tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.RuleAssetImport))
        { throw new InvalidDataException("Rule asset imports require desktop resource journal integration"); }
        string expected = initial.Identity;
        bool units = initial.Family("UNITS") is not null;
        int position = 0;
        foreach (var input in tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.UnitAssetImport>())
        {
            if (input.Source is { } read && read.Succeeded != (read.Archive is not null))
            { throw new InvalidDataException("Invalid graphics source capture"); }
            if (input.Source is { Succeeded: true, Archive: { } bytes })
            {
                var before = Decode(bytes);
                // A first read may initialize UNITS from classic files, but cannot introduce
                // other families or replace already accepted state outside the command.
                string source = units ? expected : initial.With(before.Family("UNITS")
                    ?? throw new InvalidDataException("Missing recorded UNITS source")).Identity;
                if (source != before.Identity)
                { throw new InvalidDataException("Graphics source differs from accepted resources"); }
            }
            if (!input.Result.Receipt.Accepted)
            { continue; }
            if (input.Source is not { Succeeded: true, Archive: not null } || input.PublishedSha256 is not { } hash
                || position >= publications.Count || publications[position++] != hash)
            { throw new InvalidDataException("Graphics publication capture is incomplete"); }
            expected = hash;
            units = true;
        }
        if (position != publications.Count || expected != current)
        { throw new InvalidDataException("Graphics publication history differs from replay inputs"); }
    }
    internal static ClassicAssetArchive Decode(OpenCiv2.Base.OwnedList<byte> bytes)
    {
        if (bytes.Count > ClassicAssetArchiveCodec.MaximumBytes)
        { throw new InvalidDataException("Oversized graphics publication"); }
        return ClassicAssetArchiveCodec.Decode(bytes.ToArray());
    }
}

/// <summary>Isolated resource consumer; no source paths, output files or producer scripts.</summary>
internal sealed class DesktopGraphicsReplay(ClassicAssetArchive initial)
{
    private readonly ClassicAssetArchive initialGraphics = initial;
    private readonly List<string> publications = [];
    internal ClassicAssetArchive Current { get; private set; } = initial;
    internal void Apply(UnitAssetPublication publication)
    {
        if (publications.Count >= SinglePlayerReplayCodec.MaximumFrames)
        { throw new InvalidDataException("Too many graphics publications"); }
        var next = DesktopGraphicsJournal.Decode(publication.Archive);
        publications.Add(next.Identity);
        Current = next;
    }
    internal void Complete(SinglePlayerReplayTape tape) => DesktopGraphicsJournal.Validate(initialGraphics, publications, Current.Identity, tape);
}
