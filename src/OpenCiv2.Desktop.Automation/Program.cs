using System.Text;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--lua-worker"])
        {
            return LuaWorker.Run(System.Console.OpenStandardInput(), System.Console.OpenStandardOutput());
        }
        try
        {
            if (args is ["--replay", var hotseatTrace, "--output", var hotseatOutput,
                "--hotseat-credentials", var credentialPath, "--approve-scenario-commands", .. var authority])
            {
                bool approvePlayers = authority is ["--approve-player-commands"];
                if (authority.Length != 0 && !approvePlayers)
                { throw new ArgumentException("Unexpected private replay authority option"); }
                var credentials = System.Text.Json.JsonSerializer.Deserialize<string[]>(ReadBounded(credentialPath, 65536))
                    ?? throw new ArgumentException("Expected a JSON array of passwords in replay prompt order");
                if (credentials.Length > 1024 || credentials.Any(value => value is null || value.Length > 256))
                { throw new ArgumentException("Invalid replay credential list"); }
                int next = 0;
                byte[] result = DesktopReplayRecording.Replay(ReadBounded(hotseatTrace, DesktopReplayRecording.MaximumBytes),
                    new LuaRuleHookCompiler(), new((_, _) => true, _ => next < credentials.Length ? credentials[next++]
                        : throw new InvalidDataException("Replay needs another credential"), _ => approvePlayers));
                if (next != credentials.Length)
                { throw new InvalidDataException("Replay did not consume the entire credential list"); }
                WriteNew(hotseatOutput, result);
                return 0;
            }
            if (args is ["--replay", var trace, "--output", var output])
            {
                byte[] recording = ReadBounded(trace, DesktopReplayRecording.MaximumBytes);
                WriteNew(output, recording.AsSpan().StartsWith("OC2CAPS1"u8) || recording.AsSpan().StartsWith("OC2MULT1"u8) || recording.AsSpan().StartsWith("OC2DNR01"u8) || recording.AsSpan().StartsWith("OC2DHR01"u8) || recording.AsSpan().StartsWith("OC2DHR02"u8)
                    ? DesktopReplayRecording.Replay(recording, new LuaRuleHookCompiler()) : LocalReplay.Run(LocalReplayCodec.Decode(recording)));
                return 0;
            }
            if (args is ["--human", ..])
            {
                string[] options = args[1..];
                string? humanRecordingPath = options is ["--record", var destination, ..] ? destination : null;
                if (humanRecordingPath is not null && File.Exists(humanRecordingPath))
                { throw new IOException("The replay output already exists."); }
                var hooks = new LuaRuleHookCompiler();
                using var recording = humanRecordingPath is null ? null : new DesktopReplayRecording(ContentIdentity.Sha256("desktop-human/1"u8), hooks);
                string[] desktopOptions = humanRecordingPath is null ? options : options[2..];
                if (recording is not null && !desktopOptions.Contains("--game"))
                { desktopOptions = ["--game", "new", .. desktopOptions]; }
                int result = DesktopHost.Run(desktopOptions, singlePlayerReplay: recording, ruleHooks: hooks,
                    scenarioAutomation: (game, panel) => new DesktopScenarioScripts(game, panel),
                    scenarioPersistence: new DesktopScenarioPersistence(), hotseatPersistence: new DesktopHotseatTaskPersistence(),
                    optionalAssemblies: [typeof(Program).Assembly, typeof(ScriptTask).Assembly]);
                if (result == 0 && humanRecordingPath is not null)
                { WriteNew(humanRecordingPath, recording!.Capture()); }
                return result;
            }
            if (args is not ["--script", var path, ..])
            {
                System.Console.Error.WriteLine("Usage: OpenCiv2.Desktop.Automation --script PATH [--steps VERSION | --record TRACE] [desktop options]");
                System.Console.Error.WriteLine("       OpenCiv2.Desktop.Automation --replay TRACE --output SAVE");
                System.Console.Error.WriteLine("       For private hotseat replay add --hotseat-credentials FILE --approve-scenario-commands");
                System.Console.Error.WriteLine("       Initial player tasks also require --approve-player-commands");
                System.Console.Error.WriteLine("       OpenCiv2.Desktop.Automation --human [--record TRACE] [desktop options]");
                return 2;
            }
            return RunScript(path, args[2..]);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
            or InvalidOperationException or ContentException or InvalidDataException or RuleHookException
            or OpenCiv2.Formats.Classic.TextException or ComparisonUnavailableException or System.Text.Json.JsonException)
        {
            System.Console.Error.WriteLine(error.Message);
            return 2;
        }
    }

    private static int RunScript(string path, string[] options)
    {
        byte[] bytes = ReadBounded(path, 65536);
        int start = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
        string source = new UTF8Encoding(false, true).GetString(bytes.AsSpan(start));
        if (options is ["--steps", var version, ..])
        {
            if (!uint.TryParse(version, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out uint schema) || schema == 0)
            { throw new ArgumentException("Step scripts require a positive state version"); }
            return RunSteps(new(Path.GetFileName(path), source, schema), options[2..]);
        }
        bool record = options is ["--record", _, ..];
        string? recordPath = record ? options[1] : null;
        if (recordPath is not null && File.Exists(recordPath))
        {
            throw new IOException("The replay output already exists.");
        }
        string[] desktopOptions = record ? options[2..] : options;
        if (!desktopOptions.Contains("--game"))
        { desktopOptions = ["--game", "alder-valley", .. desktopOptions]; }
        int mode = Array.IndexOf(desktopOptions, "--game");
        if (mode + 1 >= desktopOptions.Length || desktopOptions[mode + 1] is not ("alder-valley" or "new" or "generated" or "loaded"))
        { throw new ArgumentException("Scripts support --game alder-valley, new, generated or loaded; recording supports ordinary setup and native scenario owners."); }
        var recorder = record && desktopOptions[mode + 1] == "alder-valley" ? new LocalReplayRecorder(ContentIdentity.Sha256(bytes)) : null;
        var ruleHooks = new LuaRuleHookCompiler();
        using var fullRecorder = record && desktopOptions[mode + 1] is "new" or "generated" or "loaded" ? new DesktopReplayRecording(ContentIdentity.Sha256(bytes), ruleHooks) : null;
        int result = DesktopHost.Run(desktopOptions,
            (game, panel) => new DesktopScript(game, panel, source, Path.GetFileName(path)), recorder,
            (game, panel) => new DesktopScript(game, panel, source, Path.GetFileName(path)), fullRecorder, ruleHooks,
            (game, panel) => new DesktopScenarioScripts(game, panel), new DesktopScenarioPersistence(),
            (game, panel) => new DesktopHotseatScripts(game, panel, source, Path.GetFileName(path)),
            new DesktopHotseatTaskPersistence(coroutine: source, coroutineName: Path.GetFileName(path)),
            record ? null : (game, panel) => new DesktopScript(game, panel, source, Path.GetFileName(path)),
            typeof(Program).Assembly, typeof(ScriptTask).Assembly);
        if (result == 0 && recordPath is not null)
        {
            WriteNew(recordPath, fullRecorder is not null ? fullRecorder.Capture() : LocalReplayCodec.Encode(recorder!.Capture()));
        }
        return result;
    }

    private static int RunSteps(PlayerStepSource definition, string[] options)
    {
        PlayerScenarioCheckpointCodec.ValidateSource(definition);
        if (options.Contains("--record"))
        { throw new ArgumentException("Player step recording is not supported yet"); }
        if (!options.Contains("--game"))
        { options = ["--game", "new", .. options]; }
        int mode = Array.IndexOf(options, "--game");
        if (mode + 1 >= options.Length || options[mode + 1] is not ("new" or "generated" or "loaded"))
        { throw new ArgumentException("Player steps support --game new, generated or loaded"); }
        OpenCiv2.App.IDesktopAutomation Attach(SinglePlayerGame game, OpenCiv2.ViewModels.SessionPanel panel)
            => new DesktopPlayerScenarioScripts(game, panel, new(game, definition,
                (source, limits, profile) => new IsolatedLuaMachine(source, limits, profile)));
        return DesktopHost.Run(options, singlePlayerAutomation: Attach, ruleHooks: new LuaRuleHookCompiler(),
            scenarioAutomation: Attach, scenarioPersistence: new DesktopScenarioPersistence(definition),
            hotseatPersistence: new DesktopHotseatTaskPersistence(definition),
            networkAutomation: (game, panel) => new DesktopScript(game, panel, definition.Source, definition.Name, definition.StateVersion),
            optionalAssemblies: [typeof(Program).Assembly, typeof(ScriptTask).Assembly]);
    }

    private static byte[] ReadBounded(string path, int limit)
    {
        using var file = File.OpenRead(path);
        long length = file.Length;
        if (length > limit)
        {
            throw new ArgumentException($"Input exceeds the {limit}-byte limit.");
        }
        var bytes = new byte[(int)length];
        file.ReadExactly(bytes);
        if (file.ReadByte() != -1)
        {
            throw new IOException("Input changed while reading.");
        }
        return bytes;
    }

    private static void WriteNew(string path, ReadOnlySpan<byte> bytes)
    {
        string destination = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".oc2-{Guid.NewGuid():N}.tmp");
        bool created = false;
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew))
            {
                created = true;
                file.Write(bytes);
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite: false);
            created = false;
        }
        finally
        {
            if (created)
            {
                File.Delete(temporary);
            }
        }
    }
}
