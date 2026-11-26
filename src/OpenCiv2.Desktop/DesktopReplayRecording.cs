using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

/// <summary>Native generated-preset replay capsule. Only declared classic data is captured;
/// replay uses isolated content and memory storage, never recorded filesystem paths.</summary>
public sealed class DesktopReplayRecording(string scriptSha256) : IDisposable
{
    public const int MaximumBytes = 144 * 1024 * 1024;
    private const string Profile = "desktop-generated/1";
    private const int MaximumInputBytes = 64 * 1024 * 1024;
    private static readonly string[] ContentNames = ["RULES.TXT", "LABELS.TXT", "CITY.TXT", "CITYPREF.TXT", "GAME.TXT"];
    private readonly Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal);
    private SinglePlayerReplayDocument? completed;
    private string? failure;
    private string? temporary;
    private bool started, disposed;

    internal SinglePlayerDesktopGame Start(GeneratedGameOptions options, string contentDirectory,
        string saveDirectory, SinglePlayerDesktopPresentation presentation)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (started)
        {
            throw new InvalidOperationException("This recording already owns a generated game.");
        }

        started = true;
        options.Validate();
        var content = new ClassicStorage(contentDirectory);
        Directory.CreateDirectory(saveDirectory);
        var native = new ClassicStorage(saveDirectory);
        var initialStorage = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        long total = 0;
        void Add(string name, byte[] bytes)
        {
            total += bytes.Length;
            if (total > MaximumInputBytes || inputs.Count == ReplayGameStorage.MaximumFiles)
            {
                throw new ArgumentException("Replay initialization exceeds its file or byte budget.");
            }

            inputs.Add(name, bytes);
        }
        foreach (string name in ContentNames)
        {
            using var stream = content.OpenReadStream(content.Working, name, out _);
            if (stream is not null)
            {
                Add("content/" + name, Read(stream, 4 * 1024 * 1024));
            }
        }
        var parameters = new List<NamedValue>
        {
            new("seed", new CommandValue.Text(options.Seed.ToString(CultureInfo.InvariantCulture))),
            new("size", new CommandValue.Integer(options.Size)), new("difficulty", new CommandValue.Integer(options.Difficulty)),
            new("opponents", new CommandValue.Integer(options.Opponents)), new("barbarians", new CommandValue.Integer(options.Barbarians)),
            new("tribe", new CommandValue.Integer(options.Tribe)), new("flat", new CommandValue.Boolean(options.Flat)),
            new("storage-root", new CommandValue.Text(native.Working))
        };
        if (options.Leader is { } leader)
        {
            parameters.Add(new("leader", new CommandValue.Text(leader)));
        }

        foreach (string path in Directory.EnumerateFiles(native.Working).Where(path => ReplayGameStorage.Selected(Path.GetFileName(path))).Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileName(path);
            ReplayGameStorage.Leaf(name);
            using var stream = native.OpenReadStream(native.Working, name, out _)
                ?? throw new IOException("Could not snapshot replay storage input.");
            byte[] bytes = Read(stream, ReplayGameStorage.MaximumFileBytes);
            string id = "storage/" + initialStorage.Count.ToString("D4", CultureInfo.InvariantCulture);
            Add(id, bytes);
            initialStorage.Add(name, bytes);
            parameters.Add(new("storage-name/" + id[8..], new CommandValue.Text(name)));
        }
        var initialization = new SinglePlayerReplayInitialization(Profile, EngineIdentity(), new(inputs.Select(p =>
            new ReplayFileIdentity(p.Key, p.Value.Length, ContentIdentity.Sha256(p.Value)))), new(parameters));
        string identity = SinglePlayerReplayCodec.InitializationSha256(initialization);
        var storage = new ReplayGameStorage(native.Working, initialStorage, native);
        temporary = MaterializeContent(inputs);
        var owner = options.Start(temporary, native.Working, presentation, storage.Ports);
        try
        {
            var recorder = owner.BeginReplayRecording(identity, scriptSha256);
            owner.Disposing += () =>
            {
                try
                {
                    if (!storage.Valid)
                    {
                        throw new InvalidOperationException("Storage changed, failed or exceeded replay limits during recording.");
                    }

                    completed = new(initialization, recorder.Capture());
                }
                catch (Exception error) when (error is not OutOfMemoryException) { failure = error.Message; }
            };
            return owner;
        }
        catch { owner.Dispose(); throw; }
    }

    /// <summary>Call after the desktop owner has been disposed. A busy/failed capture is an
    /// explicit export failure; no accepted inputs are silently dropped.</summary>
    public byte[] Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (completed is null)
        {
            throw new InvalidOperationException("Replay recording was not completed: " + (failure ?? "no settled owner capture"));
        }

        return Encode(completed, inputs);
    }

    public static byte[] Replay(ReadOnlySpan<byte> bytes)
    {
        var (document, inputs) = Decode(bytes);
        if (document.Initialization.Profile != Profile || document.Initialization.EngineSha256 != EngineIdentity())
        {
            throw new InvalidDataException("Replay profile or engine identity does not match this desktop build.");
        }

        var parameters = document.Initialization.Parameters.ToDictionary(p => p.Name, p => p.Value, StringComparer.Ordinal);
        CommandValue Take(string name) => parameters.Remove(name, out var value) ? value : throw new InvalidDataException("Missing replay parameter: " + name);
        string Text(string name) => Take(name) is CommandValue.Text text ? text.Value : throw new InvalidDataException("Invalid replay text parameter.");
        int Number(string name) => Take(name) is CommandValue.Integer number ? number.Value : throw new InvalidDataException("Invalid replay integer parameter.");
        string seedText = Text("seed");
        if (!ulong.TryParse(seedText, NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed)
            || seed.ToString(CultureInfo.InvariantCulture) != seedText)
        {
            throw new InvalidDataException("Invalid replay seed.");
        }

        int size = Number("size"), difficulty = Number("difficulty"), opponents = Number("opponents"), barbarians = Number("barbarians"), tribe = Number("tribe");
        bool flat = Take("flat") is CommandValue.Boolean value ? value.Value : throw new InvalidDataException("Invalid replay topology.");
        string root = Text("storage-root");
        if (!Path.IsPathFullyQualified(root))
        {
            throw new InvalidDataException("Replay storage identity must be absolute.");
        }

        string? leader = parameters.ContainsKey("leader") ? Text("leader") : null;
        var initial = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (name, data) in inputs)
        {
            if (name.StartsWith("storage/", StringComparison.Ordinal))
            {
                string index = name[8..];
                if (index.Length != 4 || index.Any(c => c is < '0' or > '9'))
                {
                    throw new InvalidDataException("Invalid replay storage identity.");
                }

                string leaf = Text("storage-name/" + index);
                ReplayGameStorage.Leaf(leaf);
                if (!initial.TryAdd(leaf, data))
                {
                    throw new InvalidDataException("Duplicate replay storage leaf.");
                }
            }
            else if (!ContentNames.Any(leaf => name == "content/" + leaf))
            {
                throw new InvalidDataException("Unknown replay input resource.");
            }
        }
        if (parameters.Count != 0)
        {
            throw new InvalidDataException("Unknown replay initialization parameters.");
        }

        var options = new GeneratedGameOptions(seed, size, difficulty, opponents, barbarians, tribe, flat, leader);
        options.Validate();
        var storage = new ReplayGameStorage(root, initial);
        string temporary = MaterializeContent(inputs);
        try
        {
            using var owner = options.Start(temporary, root, new(), storage.Ports);
            SinglePlayerReplay.Run(document.Tape, owner.Game, SinglePlayerReplayCodec.InitializationSha256(document.Initialization),
                _ => storage, owner.ReplayViewHost);
            var export = new ReplayGameStorage(root, new Dictionary<string, byte[]>());
            if (!storage.Valid || owner.Game.SaveClassic("Replay.SAV", export) != CoreSaveStatus.Success || !export.Valid)
            {
                throw new InvalidDataException("Replay output could not be produced within its storage bounds.");
            }

            return export.Get("Replay.SAV");
        }
        finally { Directory.Delete(temporary, recursive: true); }
    }

    private static string MaterializeContent(IReadOnlyDictionary<string, byte[]> inputs)
    {
        string temporary = Directory.CreateTempSubdirectory("oc2-replay-content-").FullName;
        try
        {
            foreach (string name in ContentNames)
            {
                if (inputs.TryGetValue("content/" + name, out var bytes))
                {
                    File.WriteAllBytes(Path.Combine(temporary, name), bytes);
                }
            }

            return temporary;
        }
        catch { Directory.Delete(temporary, recursive: true); throw; }
    }

    private static byte[] Read(Stream input, int limit)
    {
        if (input.Length > limit)
        {
            throw new InvalidDataException("Replay input exceeds its byte limit.");
        }

        var bytes = new byte[checked((int)input.Length)];
        input.ReadExactly(bytes);
        if (input.ReadByte() != -1)
        {
            throw new IOException("Replay input changed while reading.");
        }

        return bytes;
    }

    private static byte[] Encode(SinglePlayerReplayDocument document, IReadOnlyDictionary<string, byte[]> inputs)
    {
        byte[] encoded = SinglePlayerReplayCodec.Encode(document);
        long length = 12L + encoded.Length + document.Initialization.Files.Sum(file => file.Length) + 32;
        if (length > MaximumBytes)
        {
            throw new InvalidDataException("Replay capsule exceeds its byte limit.");
        }

        var output = new ByteWriter();
        output.Append("OC2CAPS1"u8);
        output.I32(encoded.Length);
        output.Append(encoded);
        foreach (var file in document.Initialization.Files.OrderBy(file => file.Name, StringComparer.Ordinal))
        {
            output.Append(inputs[file.Name]);
        }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    private static (SinglePlayerReplayDocument Document, Dictionary<string, byte[]> Inputs) Decode(ReadOnlySpan<byte> bytes)
    {
        try
        { return DecodeCore(bytes); }
        catch (DecodeException error) { throw new InvalidDataException("Truncated replay capsule.", error); }
    }

    private static (SinglePlayerReplayDocument Document, Dictionary<string, byte[]> Inputs) DecodeCore(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 44 or > MaximumBytes)
        {
            throw new InvalidDataException("Replay capsule length is invalid.");
        }

        var payload = bytes[..^32];
        if (!SHA256.HashData(payload).AsSpan().SequenceEqual(bytes[^32..]))
        {
            throw new InvalidDataException("Replay capsule integrity failure.");
        }

        var reader = new ByteReader(payload);
        if (!reader.Take(8).SequenceEqual("OC2CAPS1"u8))
        {
            throw new InvalidDataException("Unsupported replay capsule format.");
        }

        int length = reader.I32();
        if (length is < 0 or > SinglePlayerReplayCodec.MaximumBytes)
        {
            throw new InvalidDataException("Replay document exceeds its byte limit.");
        }

        var document = SinglePlayerReplayCodec.Decode(reader.Take(length));
        if (document.Initialization.Files.Count > ReplayGameStorage.MaximumFiles)
        {
            throw new InvalidDataException("Replay capsule file count is invalid.");
        }

        long total = 0;
        foreach (var resource in document.Initialization.Files)
        {
            int limit = resource.Name.StartsWith("content/", StringComparison.Ordinal) ? 4 * 1024 * 1024 : ReplayGameStorage.MaximumFileBytes;
            if (resource.Length < 0 || resource.Length > limit)
            {
                throw new InvalidDataException("Replay resource exceeds its byte limit.");
            }

            total += resource.Length;
            if (total > MaximumInputBytes)
            {
                throw new InvalidDataException("Replay input resource budget exceeded.");
            }
        }
        if (total != reader.Remaining.Length)
        {
            throw new InvalidDataException("Replay resource payload length does not match its manifest.");
        }

        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        // The document codec has already verified canonical ordinal resource order.
        foreach (var resource in document.Initialization.Files)
        {
            var data = reader.Take((int)resource.Length);
            if (ContentIdentity.Sha256(data) != resource.Sha256)
            {
                throw new InvalidDataException("Replay input resource integrity failure.");
            }

            files.Add(resource.Name, data.ToArray());
        }
        return (document, files);
    }

    private static string EngineIdentity()
    {
        Assembly[] assemblies = [typeof(Arithmetic).Assembly, typeof(OpenCiv2.IO.CoreFile).Assembly,
            typeof(CommandRequest).Assembly, typeof(Geometry).Assembly, typeof(StoredSave).Assembly,
            typeof(OpenCiv2.Query.StoredSnapshot).Assembly, typeof(OpenCiv2.Network.Messages).Assembly,
            typeof(SessionRuntime).Assembly, typeof(OpenCiv2.ViewModels.SessionPanel).Assembly,
            typeof(OpenCiv2.Console.CommandText).Assembly, typeof(SeamApp).Assembly,
            typeof(ClassicStorage).Assembly, typeof(OpenCiv2.Platform.Native.NativeAudio).Assembly, typeof(DesktopHost).Assembly];
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add(string text)
        { digest.AppendData(Encoding.UTF8.GetBytes(text)); digest.AppendData([0]); }
        Add(Profile);
        Add(RuntimeInformation.FrameworkDescription);
        Add(RuntimeInformation.RuntimeIdentifier);
        Add(CultureInfo.CurrentCulture.Name);
        Add(CultureInfo.CurrentUICulture.Name);
        foreach (var assembly in assemblies.OrderBy(a => a.GetName().Name, StringComparer.Ordinal))
        {
            var identity = BuildIdentity.Read(assembly);
            Add(identity.Assembly);
            Add(assembly.ManifestModule.ModuleVersionId.ToString("N"));
            Add(identity.Sdk);
            Add(identity.Runtime);
            Add(identity.Target);
            Add(identity.Configuration);
            foreach (var source in identity.Sources.OrderBy(p => p.Key, StringComparer.Ordinal))
            { Add(source.Key); Add(source.Value); }
        }
        return Convert.ToHexStringLower(digest.GetHashAndReset());
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        if (temporary is not null)
        {
            Directory.Delete(temporary, recursive: true);
        }
    }
}
