using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO;

namespace OpenCiv2.Platform.Native;

public enum ClassicBase { GameDefault, OpenCiv2, Classic }
public sealed record BaseFile(string Key, OwnedList<byte>? Bytes, bool Failed = false);

/// <summary>Presentation-only inputs. Logical leaves cannot authorize subsequent disk reads.</summary>
public sealed class ClassicBases
{
    public static readonly OwnedList<string> Effects = new(Enum.GetValues<UnitSoundEffect>().Select(ClassicUnitSoundFile.FileName).Order(StringComparer.Ordinal));
    public const int AudioLimit = 32 << 20, ArticleLimit = 8 << 20;
    public ClassicBase Sound { get; }
    public ClassicBase Articles { get; }
    public OwnedList<BaseFile> Files { get; }
    public OwnedList<string> Overrides { get; }

    public static IEnumerable<string> Keys(ClassicBase sound, ClassicBase articles) =>
        (sound == ClassicBase.Classic ? Effects.AsEnumerable() : []).Concat(articles == ClassicBase.Classic ? ["DESCRIBE", "PEDIA"] : []).Order(StringComparer.Ordinal);

    public ClassicBases(ClassicBase sound, ClassicBase articles, OwnedList<BaseFile> files, OwnedList<string> overrides)
    {
        if (!Enum.IsDefined(sound) || !Enum.IsDefined(articles) || !Keys(sound, articles).SequenceEqual(files.Select(f => f.Key))
            || !Effects.Where(overrides.Contains).SequenceEqual(overrides)
            || files.Any(f => f.Failed && f.Bytes is not null || !Effects.Contains(f.Key) && f.Bytes?.Count > ArticleLimit)
            || files.Where(f => Effects.Contains(f.Key)).Sum(f => (long)(f.Bytes?.Count ?? 0)) > AudioLimit)
        { throw new InvalidDataException("Invalid presentation inputs"); }
        Sound = sound;
        Articles = articles;
        Files = files;
        Overrides = overrides;
    }

    public ClassicBases Prefer(IEnumerable<string> names) => new(Sound, Articles, Files, new(Effects.Where(key => Overrides.Contains(key) || names.Contains(key, StringComparer.OrdinalIgnoreCase))));
}

public static partial class ClassicGameplayResourcesCodec
{
    public static void WriteBases(ByteWriter writer, ClassicBases bases)
    {
        writer.I32((int)bases.Sound);
        writer.I32((int)bases.Articles);
        writer.I32(bases.Files.Count);
        foreach (var file in bases.Files)
        {
            Text(writer, file.Key);
            writer.I32(file.Failed ? -2 : file.Bytes?.Count ?? -1);
            if (file.Bytes is { } bytes)
            { writer.Append(bytes.ToArray()); }
        }
        writer.I32(bases.Overrides.Count);
        foreach (string key in bases.Overrides)
        { Text(writer, key); }
    }
    public static bool HasArtwork(ref ByteReader reader) => reader.I32() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid artwork flag") };

    public static ClassicBases ReadBases(ref ByteReader reader)
    {
        var sound = (ClassicBase)reader.I32();
        var articles = (ClassicBase)reader.I32();
        var keys = ClassicBases.Keys(sound, articles).ToArray();
        if (reader.I32() != keys.Length)
        { throw new InvalidDataException("Invalid base file count"); }
        int remaining = ClassicBases.AudioLimit;
        List<BaseFile> files = [];
        foreach (string key in keys)
        {
            if (Text(ref reader) != key)
            { throw new InvalidDataException("Invalid base leaf"); }
            int size = reader.I32();
            bool audio = ClassicBases.Effects.Contains(key);
            if (size < -2 || size > (audio ? remaining : ClassicBases.ArticleLimit))
            { throw new InvalidDataException("Invalid base file size"); }
            if (audio && size > 0)
            { remaining -= size; }
            files.Add(new(key, size < 0 ? null : new(reader.Take(size).ToArray()), size == -2));
        }
        int count = reader.I32();
        if (count < 0 || count > ClassicBases.Effects.Count)
        { throw new InvalidDataException("Invalid override count"); }
        var names = new string[count];
        for (int i = 0; i < count; i++)
        { names[i] = Text(ref reader); }
        return new(sound, articles, new(files), new(names));
    }
}
