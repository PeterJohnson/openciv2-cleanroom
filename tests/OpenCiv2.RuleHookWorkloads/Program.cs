using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using OpenCiv2.App;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

if (args is ["--prepare", var content, var directory, var output, var cityCount])
{
    using var source = new GeneratedGameOptions(99, Size: 1, Opponents: 6, Barbarians: 0).Start(content, directory, new());
    Pump.ToHuman(source.Game);
    var storage = new ClassicStorage(directory);
    var path = Path.Combine(directory, "generated.SAV");
    if (source.Game.SaveClassic(path, storage) != CoreSaveStatus.Success) throw new InvalidOperationException("Fixture source save failed");
    using var file = new FileStream(output, FileMode.CreateNew);
    file.Write(Fixture.Develop(File.ReadAllBytes(path), int.Parse(cityCount)));
    return;
}
if (args is not ["--measure", var selectedContent, var save, var working, var mode, var manifest, var roundCount])
    throw new ArgumentException("Use --prepare CONTENT STORAGE OUTPUT CITIES or --measure CONTENT SAVE STORAGE MODE MANIFEST ROUNDS");
if (mode is not ("classic" or "data" or "lua")) throw new ArgumentException("Unknown workload mode");

var rows = new List<Measurement>();
WorkloadGame? owner = null;
CountingCompiler? compiler = null;
var pump = new Pump();
try
{
    Measure("cold-load", 1, () =>
    {
        GameplayBundle bundle = GameplayContent.Builtin;
        if (mode != "classic")
        {
            var mount = new ContentDirectory(Path.GetDirectoryName(Path.GetFullPath(manifest))!);
            bundle = GameplayContent.Load(File.ReadAllBytes(manifest), relative =>
            { var resource = mount.Read(relative); return new(resource.Identity, resource.Bytes); });
        }
        if (mode == "lua") compiler = new();
        owner = new(selectedContent, save, working, bundle, compiler);
    });
    var game = owner!.Game;
    pump.Owner = owner;
    pump.Compiler = compiler;
    Measure("initialization", 1, () => pump.ToHuman());
    int initialCities = owner.Runtime.World.Entities.Cities.Scanned.ToArray().Count(c => c.Token.Occupied);
    int initialUnits = owner.Runtime.World.Entities.Units.Scanned.ToArray().Count(u => u.Token.Occupied);
    string before = SaveHash("before-queries.SAV");
    var randomBefore = owner.Runtime.GameplayRandom.Capture();
    long queryChecksum = 0;
    var queryResults = new List<string>();
    Measure("ui-cold", 1, () => Query(queryResults));
    Measure("ui-repeated", 100, () => { for (int i = 0; i < 100; ++i) Query(); });
    if (randomBefore != owner.Runtime.GameplayRandom.Capture() || before != SaveHash("after-queries.SAV"))
        throw new InvalidOperationException("Pure workload observations changed world/RNG");
    var roundHashes = new List<string>();
    for (int round = 0; round < int.Parse(roundCount); ++round)
    {
        Measure("round-" + round, 1, () =>
        {
            long target = game.CompletedRounds + 1;
            pump.Drive(new(SinglePlayerSession.EndTurn, new([])));
            for (int steps = 0; game.CompletedRounds < target || !game.NeedsInput; ++steps)
            {
                if (steps >= 100000) throw new InvalidOperationException("Workload round bound exceeded");
                pump.Drive(new(SinglePlayerSession.Advance, new([])));
            }
        });
        roundHashes.Add(SaveHash("round.SAV"));
    }
    var finalWorld = owner.Runtime.World;
    var assemblies = new[] { typeof(OwnedList<>).Assembly, typeof(OpenCiv2.IO.IFileStorage).Assembly, typeof(IPlayerClient).Assembly,
        typeof(GameplayContent).Assembly, typeof(OpenCiv2.Core.State.GameState).Assembly, typeof(SessionRuntime).Assembly,
        typeof(OpenCiv2.ViewModels.SessionPanel).Assembly, typeof(OpenCiv2.Console.CommandText).Assembly,
        typeof(OpenCiv2.Query.StoredInspection).Assembly, typeof(OpenCiv2.Network.SendQueue).Assembly,
        typeof(SinglePlayerDesktopPresentation).Assembly, typeof(OpenCiv2.MapRendering.MapScene).Assembly,
        typeof(ClassicStorage).Assembly, typeof(OpenCiv2.Platform.Native.ClassicTextFiles).Assembly, typeof(GeneratedGameOptions).Assembly,
        typeof(LuaRuleHook).Assembly, Assembly.GetExecutingAssembly() };
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        Format = "openciv2-rule-workloads/1",
        Mode = mode,
        Profile = compiler?.HasCalculations == true ? RuleCalculationApi.Profile : RuleHookApi.NumericProfile,
        InitialCities = initialCities,
        InitialUnits = initialUnits,
        Civs = Enumerable.Range(1, 7).Count(finalWorld.Globals.CivsAlive.Contains),
        FinalCities = finalWorld.Entities.Cities.Scanned.ToArray().Count(c => c.Token.Occupied),
        FinalUnits = finalWorld.Entities.Units.Scanned.ToArray().Count(u => u.Token.Occupied),
        QueryChecksum = queryChecksum,
        QueryResults = queryResults,
        RoundHashes = roundHashes,
        RandomSha256 = ContentIdentity.Sha256(JsonSerializer.SerializeToUtf8Bytes(owner.Runtime.GameplayRandom.Capture())),
        Measurements = rows,
        Build = assemblies.Select(BuildIdentity.Read).ToArray()
    }));

    void Query(List<string>? audit = null)
    {
        _ = game.Player.ObserveSinglePlayer();
        foreach (var unit in game.Player.OwnUnits().Records)
        {
            audit?.Add("unit:" + unit.Slot.Value + ":" + unit.Token.Value);
            foreach (var option in game.Player.ObserveTerrainWorkChoices(new(unit.Slot, unit.Token))!.Options)
            {
                audit?.Add(option.Id + ":" + (option.Rejection is null));
                queryChecksum = unchecked(queryChecksum + option.Id + (option.Rejection is null ? 100 : 0));
            }
        }
        foreach (var city in game.Player.OwnCities().Records)
        {
            audit?.Add("city:" + city.Slot.Value + ":" + city.Token.Value);
            foreach (var option in game.Player.ObserveProductionChoices(new(city.Slot, city.Token))!.Options)
            {
                audit?.Add(option.Id.ToString());
                queryChecksum = unchecked(queryChecksum + option.Id);
            }
        }
    }
    string SaveHash(string name)
    {
        var path = Path.Combine(working, name);
        if (game.SaveClassic(path, owner.Storage) != CoreSaveStatus.Success) throw new InvalidOperationException("Workload save failed");
        return ContentIdentity.Sha256(File.ReadAllBytes(path));
    }
}
finally { owner?.Dispose(); }

void Measure(string name, int calls, Action action)
{
    var counts = compiler?.Counts.ToDictionary() ?? new Dictionary<string, long>();
    var aiCounts = compiler?.AiCounts.ToDictionary() ?? new Dictionary<string, long>();
    long aiTicks = pump.AiTicks, aiBytes = pump.AiBytes, aiSteps = pump.AiSteps;
    long allocated = GC.GetAllocatedBytesForCurrentThread(), start = Stopwatch.GetTimestamp();
    action();
    double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
    var sites = compiler?.Counts.ToDictionary(pair => pair.Key, pair => pair.Value - counts.GetValueOrDefault(pair.Key)) ?? new();
    var aiSites = compiler?.AiCounts.ToDictionary(pair => pair.Key, pair => pair.Value - aiCounts.GetValueOrDefault(pair.Key)) ?? new();
    rows.Add(new(name, calls, elapsed, bytes, sites, (pump.AiTicks - aiTicks) * 1000.0 / Stopwatch.Frequency,
        pump.AiBytes - aiBytes, pump.AiSteps - aiSteps, aiSites));
}

internal sealed record Measurement(string Name, int Calls, double Milliseconds, long AllocatedBytes,
    Dictionary<string, long> HookCalls, double AiPumpMilliseconds, long AiPumpAllocatedBytes, long AiPumpSteps,
    Dictionary<string, long> AiPumpHookCalls);

internal sealed class CountingCompiler : IRuleHookCompiler, IRuleCalculationCompiler
{
    private readonly LuaRuleHookCompiler compiler = new();
    public string Profile => compiler.Profile;
    public string Identity => compiler.Identity;
    public Dictionary<string, long> Counts { get; } = [];
    public Dictionary<string, long> AiCounts { get; } = [];
    public bool AiLane { get; set; }
    public IRuleHookProgram Compile(RuleHookSignature signature, string source)
    {
        Counts.Add(signature.Site, 0);
        AiCounts.Add(signature.Site, 0);
        return new Program(compiler.Compile(signature, source), () =>
        {
            Counts[signature.Site]++;
            if (AiLane) AiCounts[signature.Site]++;
        });
    }
    public bool HasCalculations { get; private set; }
    public string CalculationProfile => RuleCalculationApi.Profile;
    public IRuleCalculationProgram CompileCalculation(RuleCalculationSignature signature, string source)
    {
        HasCalculations = true;
        string site = RuleCalculationApi.Name(signature.Site);
        Counts.TryAdd(site, 0); AiCounts.TryAdd(site, 0);
        return new Calculation(compiler.CompileCalculation(signature, source), () =>
        { Counts[site]++; if (AiLane) AiCounts[site]++; });
    }
    private sealed class Calculation(IRuleCalculationProgram inner, Action count) : IRuleCalculationProgram
    {
        public RuleCalculationSignature Signature => inner.Signature;
        public OwnedList<int> Invoke(Func<int, RuleHookValue> read, Func<OwnedList<int>> builtin, CancellationToken cancellationToken = default)
        { count(); return inner.Invoke(read, builtin, cancellationToken); }
    }
    private sealed class Program(IRuleHookProgram inner, Action count) : IRuleHookProgram
    {
        public RuleHookSignature Signature => inner.Signature;
        public RuleHookValue Invoke(OwnedList<RuleHookValue> inputs, CancellationToken cancellationToken = default)
        { count(); return inner.Invoke(inputs, cancellationToken); }
    }
}

internal sealed class Pump
{
    public WorkloadGame? Owner;
    public CountingCompiler? Compiler;
    public long AiTicks, AiBytes, AiSteps;
    public static void ToHuman(SinglePlayerGame game)
    {
        var pump = new Pump();
        while (!game.NeedsInput) pump.Drive(new(SinglePlayerSession.Advance, new([])), game);
    }
    public void ToHuman()
    {
        for (int steps = 0; !Owner!.Game.NeedsInput; ++steps)
        {
            if (steps >= 100000) throw new InvalidOperationException("Workload initialization bound exceeded");
            Drive(new(SinglePlayerSession.Advance, new([])));
        }
    }
    public void Drive(CommandRequest request, SinglePlayerGame? supplied = null)
    {
        var game = supplied ?? Owner!.Game;
        var player = game.Player;
        var result = player.Submit(request);
        for (int steps = 0; !result.Status.Terminal(); ++steps)
        {
            if (steps > 100000) throw new InvalidOperationException("Workload step bound exceeded");
            if (result.Interaction is { } interaction)
            {
                var spec = interaction.Spec;
                int choice = spec.TextInput?.SubmitChoice ?? spec.DefaultChoice ?? spec.Choices[0];
                var reply = spec.TextInput is { } text ? player.Reply(interaction.Id, choice, text.InitialText) : player.Reply(interaction.Id, choice);
                if (!reply.Accepted) throw new InvalidOperationException("Workload reply rejected");
            }
            bool ai = Owner is { } owner && owner.Runtime.World.Globals.TurnCiv is > 0 and < 8
                && !owner.Runtime.World.Globals.HumanPlayers.Contains(owner.Runtime.World.Globals.TurnCiv);
            long allocated = GC.GetAllocatedBytesForCurrentThread(), start = Stopwatch.GetTimestamp();
            if (Compiler is { } compiler) compiler.AiLane = ai;
            try
            {
                if (!game.AdvanceOne()) throw new InvalidOperationException("Workload continuation stopped");
            }
            finally { if (Compiler is { } provider) provider.AiLane = false; }
            if (ai) { AiTicks += Stopwatch.GetTimestamp() - start; AiBytes += GC.GetAllocatedBytesForCurrentThread() - allocated; AiSteps++; }
            result = player.Result(result.Correlation.Command)!;
        }
        if (result.Status != CommandStatus.Completed) throw new InvalidOperationException("Workload command failed: " + request.Name + ":" + result.Code);
        _ = player.Updates();
        game.RetireCommand(result.Correlation.Command);
    }
}
