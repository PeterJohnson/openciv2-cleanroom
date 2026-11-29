using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats.Content;

public enum ScenarioScriptExecution { Coroutine, Steps }

public sealed record ScenarioScript(string Id, uint ApiVersion, ResolvedFile File, string Source,
    ScenarioReadScope Read, OwnedList<string> Operations, OwnedList<CivilizationSlot> RecipientCivilizations)
{
    public ScenarioScriptExecution Execution { get; init; }
    public uint StateVersion { get; init; }
}

/// <summary>Explicit source declarations and requested grants; loading does not authorize execution.</summary>
public static class ScenarioScripts
{
    public const int MaximumTasks = 32, MaximumSourceBytes = 65536;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    internal static OwnedList<ScenarioScript> Load(ResolvedDocument document, Func<string, string, ResolvedFile> read)
    {
        var root = new ContentReader(document.Read(), document.File.Receipt.Path);
        root.Fields(["format", "tasks"]);
        root.At("format").Constant("openciv2-scenario-scripts/1");
        var tasks = root.At("tasks");
        int count = tasks.ArraySize();
        if (count is < 1 or > MaximumTasks)
        { tasks.Error("expected 1..32 scenario tasks"); }
        List<ScenarioScript> result = [];
        HashSet<string> ids = new(StringComparer.Ordinal);
        for (int i = 0; i < count; ++i)
        {
            var task = tasks.Element(i);
            task.Members(["id", "api", "source", "read", "operations", "recipients"], ["execution", "stateVersion"]);
            var execution = task.Has("execution") ? task.At("execution").Text() switch
            {
                "coroutine" => ScenarioScriptExecution.Coroutine,
                "steps" => ScenarioScriptExecution.Steps,
                _ => throw new ContentException("invalid-content", task.Path, "unknown scenario execution profile")
            } : ScenarioScriptExecution.Coroutine;
            if ((execution == ScenarioScriptExecution.Steps) != task.Has("stateVersion"))
            { task.Error("only steps require a stateVersion"); }
            uint version = execution == ScenarioScriptExecution.Steps ? (uint)task.At("stateVersion").Integer(1, int.MaxValue) : 0;
            string id = task.At("id").Id();
            if (!ids.Add(id))
            { task.Error("duplicate scenario task identity"); }
            uint api = (uint)task.At("api").Integer(1, 1);
            var source = task.At("source");
            source.Fields(["path", "sha256"]);
            string path = source.At("path").Text();
            ContentPaths.ValidateRelative(path);
            string hash = source.At("sha256").Sha256();
            ScenarioReadScope scope = ScenarioReadScope.None;
            foreach (string name in Names(task.At("read")))
            {
                scope |= name switch
                {
                    "units" => ScenarioReadScope.Units,
                    "cities" => ScenarioReadScope.Cities,
                    "civilizations" => ScenarioReadScope.Civilizations,
                    "map" => ScenarioReadScope.Map,
                    "variables" => ScenarioReadScope.Variables,
                    _ => throw new ContentException("invalid-content", task.Path, "unknown scenario read scope")
                };
            }
            var operations = Names(task.At("operations"));
            if (operations.Any(n => n is not ("scenario.change-money" or "scenario.make-aggression" or "scenario.give-technology" or "scenario.create-unit" or "scenario.dialog" or "scenario.order-unit" or "scenario.set-integer" or "scenario.set-boolean" or "scenario.set-text")))
            { task.At("operations").Error("unknown scenario operation for API 1"); }
            var recipients = task.At("recipients");
            var civilizations = new OwnedList<CivilizationSlot>(Enumerable.Range(0, recipients.ArraySize())
                .Select(n => new CivilizationSlot((byte)recipients.Element(n).Integer(1, 7))));
            if (civilizations.Distinct().Count() != civilizations.Count)
            { recipients.Error("duplicate scenario recipient"); }
            var file = read(path, hash);
            if (file.Bytes.Count > MaximumSourceBytes)
            { source.Error("scenario source must be at most 65536 bytes"); }
            var bytes = file.Bytes.ToArray();
            if (bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble))
            { source.Error("scenario source must not contain a UTF-8 BOM"); }
            string text;
            try
            { text = Utf8.GetString(bytes); }
            catch (DecoderFallbackException) { throw new ContentException("invalid-content", source.Path, "scenario source is not UTF-8"); }
            result.Add(new(id, api, file, text, scope, operations, civilizations) { Execution = execution, StateVersion = version });
        }
        return new(result);
    }
    private static OwnedList<string> Names(ContentReader array)
    {
        var values = new OwnedList<string>(Enumerable.Range(0, array.ArraySize()).Select(i => array.Element(i).Text()));
        if (values.Distinct(StringComparer.Ordinal).Count() != values.Count)
        { array.Error("duplicate grant name"); }
        return values;
    }
}
