using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

internal sealed record DesktopNativeEnvironment(string Home, string Working, string StorageRoot,
    byte[] Text, Dictionary<string, byte[]> Storage, DesktopReplayWave[] Waves, SinglePlayerReplayView View)
{
    public DesktopSoundPublication[] SoundPublications { get; init; } = [];
    public ClassicAssetArchive Graphics { get; init; } = ClassicAssetArchive.Empty;
    public ClassicCouncilVideos CouncilVideos { get; init; } = ClassicCouncilVideos.Empty;
}

/// <summary>Desktop resource closure around an owned engine checkpoint. Producer tasks never run during replay.</summary>
internal sealed class DesktopNativeReplay(string engine, string script) : IDisposable
{
    internal const string Profile = "desktop-native-owner/1";
    private ClassicTextCapture? text;
    private ClassicGameplayResources? resources;
    private ClassicTextSnapshot? textInputs;
    private ReplayGameStorage? storage;
    private string? home, working;
    private SessionRuntime? runtime;
    private NativeScenarioReplayRecording? journal;
    private Dictionary<string, byte[]>? initialStorage;
    private SinglePlayerReplayView? initialView;
    private byte[]? completed;
    private string? failure;
    private readonly List<DesktopSoundPublication> soundPublications = [];
    private long soundMetadataBytes;
    private ClassicAssetArchive initialGraphics = ClassicAssetArchive.Empty;
    private ClassicCouncilVideos councilVideos = ClassicCouncilVideos.Empty;
    private DesktopGraphicsJournal? graphics;
    public DesktopReplayWaves? Waves { get; private set; }
    public DesktopGameStorage Initialize(ClassicStorage data, string saveDirectory)
    {
        if (text is not null || resources is not null)
        { throw new InvalidOperationException("Native recording already initialized"); }
        text = new(data);
        Waves = new(data);
        home = ClassicStorage.ClassicPath(data.Working);
        return InitializeStorage(saveDirectory);
    }
    public DesktopGameStorage Initialize(ClassicGameplayResources captured, string saveDirectory)
    {
        if (text is not null || resources is not null)
        { throw new InvalidOperationException("Native recording already initialized"); }
        UseResources(captured);
        return InitializeStorage(saveDirectory);
    }
    public void UseResources(ClassicGameplayResources captured)
    {
        if (journal is not null)
        {
            try
            { textInputs = textInputs is null ? captured.Text : textInputs.RetainFirst(captured.Text); }
            catch (InvalidDataException error) { failure = error.Message; }
            Waves!.RetainInputs(captured);
            graphics!.Observe(captured.Graphics);
        }
        resources = captured;
        home = captured.Context.Home;
        working = captured.Working;
    }
    public void GraphicsPublished(ClassicAssetArchive archive) => graphics?.Announce(archive);
    public void SoundPublished(DesktopSoundPublication publication)
    {
        if (journal is null || failure is not null)
        { return; }
        long size = 8L + 2L * publication.Destination.Length + publication.Paths.Sum(p => 4L + 2L * p.Length);
        if (soundPublications.Count == SinglePlayerReplayCodec.MaximumFrames
            || soundMetadataBytes + size > DesktopNativeReplayCodec.MaximumEnvironmentBytes)
        { failure = "Sound publication metadata exceeds replay limits"; return; }
        soundPublications.Add(publication);
        soundMetadataBytes += size;
    }
    private DesktopGameStorage InitializeStorage(string saveDirectory)
    {
        Directory.CreateDirectory(saveDirectory);
        var native = new ClassicStorage(saveDirectory);
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        long totalBytes = 0;
        foreach (string path in Directory.EnumerateFiles(native.Working).Where(p => ReplayGameStorage.Selected(Path.GetFileName(p)))
            .Take(ReplayGameStorage.MaximumFiles + 1).Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileName(path);
            ReplayGameStorage.Leaf(name);
            using var input = native.OpenReadStream(native.Working, name, out _) ?? throw new IOException("Replay storage input is unavailable");
            if (files.Count == ReplayGameStorage.MaximumFiles || input.Length > ReplayGameStorage.MaximumFileBytes
                || totalBytes + input.Length > ReplayGameStorage.MaximumBytes)
            { throw new InvalidDataException("Replay storage input exceeds its limit"); }
            byte[] bytes = new byte[(int)input.Length];
            input.ReadExactly(bytes);
            if (input.ReadByte() != -1)
            { throw new IOException("Replay storage input changed during capture"); }
            files.Add(name, bytes);
            totalBytes += bytes.Length;
        }
        storage = new(native.Working, files, native);
        return storage.Ports;
    }
    public OpenedText Open(string directory, string name) => text!.Open(directory, name);
    public void Bind(SessionRuntime candidate, string nativeWorking) { runtime = candidate; working = nativeWorking; }
    public void Attach(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation presentation)
    {
        void Begin()
        {
            if (journal is not null || failure is not null || !owner.Game.CanCaptureNativeScenarioOwner)
            { return; }
            try
            {
                initialStorage = storage!.CaptureFiles();
                initialView = presentation.CaptureReplayView();
                if (resources is not null)
                {
                    // Changes before this checkpoint are initial inputs. Once recording
                    // starts, preserve them independently of later live replacements.
                    Waves = new();
                    Waves.RetainInputs(resources);
                    textInputs = resources.Text;
                    initialGraphics = resources.Graphics;
                    councilVideos = resources.CouncilVideos;
                }
                // The external lookup closure is complete only at final capture. Finalization
                // replaces this provisional identity; no command or execution boundary changes.
                graphics = new(initialGraphics);
                journal = owner.Game.BeginNativeReplayRecording(engine, new string('0', 64), script,
                    presentation.CaptureReplayView, compactAdvances: true);
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error.Message; }
        }
        owner.ExecutionBoundary += Begin;
        owner.Disposing += () =>
        {
            Begin();
            try
            {
                if (failure is not null || journal is null || !storage!.Valid)
                { throw new InvalidOperationException(failure ?? "Native recording has no supported checkpoint or its storage failed"); }
                var environment = new DesktopNativeEnvironment(home!, working!, storage.Root,
                    ClassicTextSnapshotCodec.Encode(textInputs ?? resources?.Text ?? text!.Capture()), initialStorage!,
                    Waves!.Capture(), initialView!)
                { SoundPublications = soundPublications.ToArray(), Graphics = initialGraphics, CouncilVideos = councilVideos };
                byte[] external = DesktopNativeReplayCodec.EncodeEnvironment(environment);
                var document = journal.Capture();
                graphics!.Complete(document.Replay.Tape);
                var soundOutputs = document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.UnitSound>()
                    .Where(s => s.Result.Exported == true).Select(s => s.Output.Destination);
                if (!soundOutputs.SequenceEqual(soundPublications.Select(p => p.Destination)))
                { throw new InvalidDataException("Native sound publication capture is incomplete"); }
                var initialization = document.Replay.Initialization with
                { Parameters = new([new("services", new CommandValue.Text(ContentIdentity.Sha256(external)))]) };
                document = document with
                {
                    Replay = document.Replay with
                    {
                        Initialization = initialization,
                        Tape = document.Replay.Tape with { InitializationSha256 = SinglePlayerReplayCodec.InitializationSha256(initialization) }
                    }
                };
                completed = DesktopNativeReplayCodec.Encode(document, external,
                    SHA256.HashData(NativeWorldCodec.Encode(runtime!.World, runtime.Process)));
            }
            catch (Exception error) when (error is not OutOfMemoryException) { failure = error.Message; }
        };
    }
    public byte[] Capture() => completed ?? throw new InvalidOperationException("Native replay recording was not completed: " + failure);
    public void Dispose() { journal?.Dispose(); completed = null; }

    public static byte[] Replay(ReadOnlySpan<byte> bytes, string engine, IRuleHookCompiler? hooks,
        Action<ClassicAssetArchive>? graphicsCompleted = null)
    {
        var (document, external, expectedWorld) = DesktopNativeReplayCodec.Decode(bytes);
        var environment = DesktopNativeReplayCodec.DecodeEnvironment(external);
        var captured = ClassicTextSnapshotCodec.Decode(environment.Text);
        var storage = new ReplayGameStorage(environment.StorageRoot, environment.Storage);
        var presentation = new SinglePlayerDesktopPresentation();
        presentation.RestoreReplayView(environment.View);
        var owner = NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray());
        var bundle = owner.ReadContent().Load().Gameplay.Bundle;
        var workspace = new TextWorkspace();
        var text = new TextFiles((directory, name) => captured.Open(environment.Working, directory, name));
        ClassicFileState? files = null;
        SessionRuntime? runtime = null;
        DesktopCapturedMedia? media = null;
        var sounds = new DesktopSoundReplay(environment);
        var graphics = new DesktopGraphicsReplay(environment.Graphics);
        ClassicReader Reader() => new(workspace, files!.Text, text, TextCase.Ascii);
        var services = new LoadedSinglePlayerServices(environment.Home,
            (_, _) => throw new InvalidOperationException("Owned replay must not invoke F06 loading"), bundle.Values,
            (candidate, selected) =>
            {
                runtime = candidate;
                files = selected;
                var directories = (selected.Text.Working, selected.Text.Search, selected.Text.Home, selected.Text.Extension);
                try
                {
                    return new ClassicGameplayContent(workspace, selected.Text, text, TextCase.Ascii).Load(candidate.Process.Rules,
                        new(), selected.Starts, bundle.Values, selected.RecordBytes!.Map!,
                        media = new DesktopCapturedMedia(environment.Working, selected.ScenarioDirectory, selected.Text.Home, environment.Waves, () => selected.ScenarioDirectory),
                        new ClassicScenarioText(candidate.Process).Prepare, "Food", " (Spy)", selected.GameStem);
                }
                finally { (selected.Text.Working, selected.Text.Search, selected.Text.Home, selected.Text.Extension) = directories; }
            }, new(new(false), 0, 0, "", "Diplomat", ""), new Ransom(Reader), presentation.Create,
            new ClassicPreferenceWriter(storage), new(storage), new(storage.Root, new(storage, storage.Ports.Rename, storage.Ports.ChangeDirectory, () => "Auto")))
        { Bundle = bundle, RuleHooks = hooks };
        using var game = NativeScenarioReplay.Run(document, engine, ContentIdentity.Sha256(external), services,
            DesktopCapturedMedia.PlayNativeWave, _ => { }, owner.Authorizations,
            new(document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.ScenarioBind>()),
            presentation.ReplayViewHost, saveStorage: new DesktopReplaySaves(document.Replay.Tape, storage).Next,
            unitSoundPublished: publication => sounds.Apply(media!, publication), unitAssetPublished: graphics.Apply, ruleAssetPublished: graphics.Apply);
        sounds.Complete();
        graphics.Complete(document.Replay.Tape);
        byte[] world = NativeWorldCodec.Encode(runtime!.World, runtime.Process);
        if (!storage.Valid || !SHA256.HashData(world).AsSpan().SequenceEqual(expectedWorld))
        { throw new InvalidDataException("Native replay final world or storage diverged"); }
        graphicsCompleted?.Invoke(graphics.Current);
        return world;
    }
    private sealed class Ransom(Func<ClassicReader> reader) : IBarbarianRansomText
    { public BarbarianRansomText Read(MapPoint city) => new ClassicRansomText(reader()).Read(city); }
}
