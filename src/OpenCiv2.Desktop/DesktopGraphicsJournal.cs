using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;

/// <summary>Matches actual accepted resource publications to accepted asset owner inputs. Ordinary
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
        string expected = initial.Identity;
        var initialized = initial.Families.Select(f => f.SheetName).ToHashSet(StringComparer.Ordinal);
        int position = 0;
        foreach (var input in tape.Frames.Select(f => f.Input))
        {
            bool pixels = false;
            string? sheet;
            AssetArchiveRead? read;
            InputReceipt receipt;
            string? hash;
            switch (input)
            {
                case SinglePlayerReplayInput.UnitAssetImport unit:
                    sheet = "UNITS";
                    read = unit.Source is { } source ? new(source.Succeeded, source.Archive) : null;
                    receipt = unit.Result.Receipt;
                    hash = unit.PublishedSha256;
                    break;
                case SinglePlayerReplayInput.RuleAssetImport rule:
                    if (rule.Target is { } target && (!Enum.IsDefined(target.Kind) || target.Cell < 0 || target.Cell >= ClassicAssetLayout.Count(target.Kind)))
                    { throw new InvalidDataException("Invalid graphics target"); }
                    sheet = rule.Target is { } value ? ClassicAssetLayout.SheetName(value.Kind) : null;
                    read = rule.Source;
                    receipt = rule.Result.Receipt;
                    hash = rule.PublishedSha256;
                    break;
                case SinglePlayerReplayInput.PixelAsset pixel:
                    if (pixel.Target is { } pt && (!Enum.IsDefined(pt.Kind) || pt.Cell < 0 || pt.Cell >= ClassicAssetLayout.Count(pt.Kind)))
                    { throw new InvalidDataException("Invalid pixel target"); }
                    pixels = true;
                    sheet = pixel.Target is { } pv ? ClassicAssetLayout.SheetName(pv.Kind) : null;
                    read = pixel.Source;
                    receipt = pixel.Result.Receipt;
                    hash = pixel.PublishedSha256;
                    break;
                default:
                    continue;
            }
            if (read is not null && (sheet is null || read.Succeeded != (read.Archive is not null)))
            { throw new InvalidDataException("Invalid graphics source capture"); }
            if (read is { Succeeded: true, Archive: { } bytes })
            {
                var before = Decode(bytes);
                if (before.Family(sheet!) is null)
                { throw new InvalidDataException("Missing recorded graphics source"); }
                // Pixel opening may initialize UNITS marker backing and selected-sheet
                // backdrops. Only removing these additions may recover the exact prior hash.
                // Existing sprites, palettes, markers and backdrops cannot be replaced by a read.
                var retained = before.Families.Where(f => initialized.Contains(f.SheetName)
                    || f.SheetName != sheet && (!pixels || f.SheetName != "UNITS")).ToArray();
                bool matches = new ClassicAssetArchive(retained).Identity == expected;
                if (!matches && pixels && retained.FirstOrDefault(f => f.SheetName == sheet) is { } selected)
                {
                    for (int mask = 1; mask <= 3 && !matches; mask++)
                    {
                        var stripped = new ClassicAssetSnapshot(selected.OpenFamily(), selected.Palette.ToArray(),
                            (mask & 1) != 0 ? null : selected.UnitBackdrop, (mask & 2) != 0 ? null : selected.TileBackdrop);
                        matches = new ClassicAssetArchive(retained.Select(f => f.SheetName == sheet ? stripped : f)).Identity == expected;
                    }
                }
                if (!matches || pixels && before.Family("UNITS") is null)
                { throw new InvalidDataException("Graphics source differs from accepted resources"); }
            }
            if (!receipt.Accepted)
            {
                if (hash is not null)
                { throw new InvalidDataException("Rejected import published graphics"); }
                continue;
            }
            if (sheet is null || read is not { Succeeded: true, Archive: not null } || hash is null
                || position >= publications.Count || publications[position++] != hash)
            { throw new InvalidDataException("Graphics publication capture is incomplete"); }
            expected = hash;
            initialized.Add(sheet);
            if (pixels)
            {
                initialized.Add("UNITS");
            }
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
    internal void Apply(UnitAssetPublication publication) => Apply(publication.Archive);
    internal void Apply(AssetArchivePublication publication) => Apply(publication.Archive);
    private void Apply(OpenCiv2.Base.OwnedList<byte> bytes)
    {
        if (publications.Count >= SinglePlayerReplayCodec.MaximumFrames)
        { throw new InvalidDataException("Too many graphics publications"); }
        var next = DesktopGraphicsJournal.Decode(bytes);
        publications.Add(next.Identity);
        Current = next;
    }
    internal void Complete(SinglePlayerReplayTape tape) => DesktopGraphicsJournal.Validate(initialGraphics, publications, Current.Identity, tape);
}
