using OpenCiv2.Base;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;

/// <summary>Frozen initial file reads and write-through recording. Replay has no native
/// provider. Divergent/failed native writes invalidate export while preserving real I/O results.</summary>
internal sealed class ReplayGameStorage : IFileStorage
{
    public const int MaximumFiles = 128, MaximumFileBytes = 32 * 1024 * 1024, MaximumBytes = 64 * 1024 * 1024;
    private readonly ClassicStorage? native;
    private readonly Dictionary<string, (string Name, byte[] Bytes)> files = new(StringComparer.Ordinal);
    private long bytes;
    public string Root { get; }
    public bool Valid { get; private set; } = true;
    public DesktopGameStorage Ports => new(Root, this, Rename, ChangeDirectory);

    public ReplayGameStorage(string root, IReadOnlyDictionary<string, byte[]> initial, ClassicStorage? native = null)
    {
        Root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        this.native = native;
        foreach (var (name, data) in initial)
        {
            Leaf(name);
            if (data.Length > MaximumFileBytes || files.Count == MaximumFiles || bytes + data.Length > MaximumBytes || !files.TryAdd(Key(name), (name, (byte[])data.Clone())))
            {
                throw new ArgumentException("Replay storage exceeds its limits or has ambiguous names.");
            }

            bytes += data.Length;
        }
    }

    internal static ReplayGameStorage CaptureNative(string saveDirectory)
    {
        Directory.CreateDirectory(saveDirectory);
        var native = new ClassicStorage(saveDirectory);
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        long total = 0;
        foreach (string path in Directory.EnumerateFiles(native.Working).Where(p => Selected(Path.GetFileName(p)))
            .Take(MaximumFiles + 1).Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileName(path);
            Leaf(name);
            using var input = native.OpenReadStream(native.Working, name, out _) ?? throw new IOException("Replay storage input is unavailable");
            if (files.Count == MaximumFiles || input.Length > MaximumFileBytes || total + input.Length > MaximumBytes)
            { throw new InvalidDataException("Replay storage input exceeds its limit"); }
            byte[] bytes = new byte[(int)input.Length];
            input.ReadExactly(bytes);
            if (input.ReadByte() != -1)
            { throw new IOException("Replay storage input changed during capture"); }
            files.Add(name, bytes);
            total += bytes.Length;
        }
        return new(native.Working, files, native);
    }

    public static bool Selected(string name) => ClassicStorage.PathEqual(name, "CIV2.DAT") ||
        ClassicStorage.PathEqual(name, "HALLFAME.DAT") || ClassicStorage.PathEqual(Path.GetExtension(name), ".SAV")
        || DesktopRuleSelection.IsContinuation(name);
    public static void Leaf(string name)
    {
        if (string.IsNullOrEmpty(name) || name is "." or ".." || name.Length > 255 || name.IndexOfAny(['/', '\\', '\0']) >= 0 || !Selected(name))
        {
            throw new ArgumentException("Unsupported replay storage name.");
        }
    }
    private static string Key(string name) => string.Concat(name.Select(c => c is >= 'a' and <= 'z' ? (char)(c - 'a' + 'A') : c));
    private string? Name(string path)
    {
        string full = Path.GetFullPath(path.Replace('\\', Path.DirectorySeparatorChar), Root);
        string name = Path.GetFileName(full);
        if (!ClassicStorage.PathEqual(Path.GetDirectoryName(full)!, Root) || !Selected(name))
        {
            Valid = false;
            if (native is null)
            {
                throw new InvalidDataException("Replay attempted storage outside its declared root.");
            }

            return null;
        }
        return name;
    }
    private T Call<T>(Func<T> action)
    {
        try
        { return action(); }
        catch { Valid = false; throw; }
    }
    public CoreInput? Read(string path)
    {
        if (!Valid && native is not null)
        {
            return native.Read(path);
        }

        string? name = Name(path);
        if (name is null)
        {
            return native!.Read(path);
        }

        return files.TryGetValue(Key(name), out var file) ? new Input(file.Bytes) : null;
    }
    public CoreOutput? Replace(string path)
    {
        if (!Valid && native is not null)
        {
            return native.Replace(path);
        }

        string? name = Name(path);
        if (name is null)
        {
            return native!.Replace(path);
        }

        var output = native is null ? null : Call(() => native.Replace(path));
        if (native is not null && output is null)
        { Valid = false; return null; }
        return new Output(this, name, output);
    }
    public bool Remove(string path)
    {
        if (!Valid && native is not null)
        {
            return native.Remove(path);
        }

        string? name = Name(path);
        if (name is null)
        {
            return native!.Remove(path);
        }

        bool expected = files.ContainsKey(Key(name));
        bool result = native is null ? expected : Call(() => native.Remove(path));
        if (result != expected)
        {
            Valid = false;
        }

        if (result && files.Remove(Key(name), out var removed))
        {
            bytes -= removed.Bytes.Length;
        }

        return result;
    }
    private bool Rename(string source, string destination)
    {
        if (!Valid && native is not null)
        {
            return native.Rename(source, destination);
        }

        string? from = Name(source), to = Name(destination);
        if (from is null || to is null)
        {
            return native!.Rename(source, destination);
        }

        bool expected = files.ContainsKey(Key(from)) && !files.ContainsKey(Key(to));
        bool result = native is null ? expected : Call(() => native.Rename(source, destination));
        if (result != expected)
        {
            Valid = false;
        }

        if (result && files.Remove(Key(from), out var file))
        {
            files[Key(to)] = (to, file.Bytes);
        }

        return result;
    }
    private void ChangeDirectory(string directory)
    {
        if (native is not null)
        {
            Call(() => { native.ChangeDirectory(directory); return true; });
        }

        if (!ClassicStorage.PathEqual(Path.GetFullPath(directory.Replace('\\', Path.DirectorySeparatorChar)), Root))
        {
            Valid = false;
            if (native is null)
            {
                throw new InvalidDataException("Replay changed to an undeclared storage directory.");
            }
        }
    }
    private void Store(string name, byte[] data)
    {
        long next = bytes - (files.TryGetValue(Key(name), out var previous) ? previous.Bytes.Length : 0) + data.Length;
        if (next > MaximumBytes || !files.ContainsKey(Key(name)) && files.Count == MaximumFiles)
        { Valid = false; return; }
        files[Key(name)] = (name, data);
        bytes = next;
    }
    public byte[] Get(string name) => (byte[])files[Key(name)].Bytes.Clone();
    public Dictionary<string, byte[]> CaptureFiles() => files.Values.ToDictionary(f => f.Name, f => (byte[])f.Bytes.Clone(), StringComparer.Ordinal);

    private sealed class Input(byte[] data) : CoreInput
    {
        private int position;
        protected override ReadResult ReadItem(int size)
        {
            int count = Math.Min(size, data.Length - position);
            var result = new ReadResult(new(data.AsSpan(position, count).ToArray()), count == size);
            position += count;
            return result;
        }
        protected override byte? ReadByte() => position == data.Length ? null : data[position++];
        protected override bool Finish() => true;
    }
    private sealed class Output(ReplayGameStorage owner, string name, CoreOutput? native) : CoreOutput
    {
        private readonly MemoryStream data = new();
        private bool failed;
        protected override bool WriteItem(ReadOnlySpan<byte> bytes)
        {
            bool result;
            try
            { result = native?.Item(bytes) ?? true; }
            catch { failed = true; owner.Valid = false; throw; }
            if (!result)
            { failed = true; owner.Valid = false; }
            if (!failed && data.Length + bytes.Length <= MaximumFileBytes)
            {
                data.Write(bytes);
            }
            else
            { failed = true; owner.Valid = false; }
            return result;
        }
        protected override bool Finish()
        {
            try
            {
                if (Disposing && DesktopRuleSelection.IsContinuation(name))
                { owner.Valid = false; return false; }
                bool result = native is null ? true : owner.Call(native.Close);
                if (!result)
                {
                    owner.Valid = false;
                }

                if (!failed && result)
                {
                    owner.Store(name, data.ToArray());
                }

                return result;
            }
            finally { native?.Dispose(); data.Dispose(); }
        }
    }
}
