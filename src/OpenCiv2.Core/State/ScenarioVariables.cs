using OpenCiv2.Base;

namespace OpenCiv2.Core.State;

/// <summary>Native extension scalar. Exactly one field is present; no mutable script object enters the world.</summary>
public sealed record ScenarioValue(int? Integer = null, bool? Boolean = null, string? Text = null)
{
    public const int MaximumTextLength = 256;
    public void Validate()
    {
        if ((Integer.HasValue ? 1 : 0) + (Boolean.HasValue ? 1 : 0) + (Text is not null ? 1 : 0) != 1
            || Text?.Length > MaximumTextLength)
        { throw new ArgumentException("Scenario values require one bounded integer, Boolean or text scalar"); }
    }
    public bool SameType(ScenarioValue other) => Integer.HasValue == other.Integer.HasValue
        && Boolean.HasValue == other.Boolean.HasValue && (Text is null) == (other.Text is null);
}
public sealed record ScenarioVariableDefinition(string Id, ScenarioValue Initial);
public sealed record ScenarioVariableSchema(uint Version, OwnedList<ScenarioVariableDefinition> Definitions)
{
    public const int MaximumVariables = 128, MaximumIdLength = 128;
    public void Validate()
    {
        if (Version is 0 or > int.MaxValue || Definitions is null || Definitions.Count is < 1 or > MaximumVariables)
        { throw new ArgumentException("Invalid scenario variable schema"); }
        string? previous = null;
        foreach (var definition in Definitions)
        {
            if (definition is null || !ValidId(definition.Id) || definition.Initial is null
                || previous is not null && StringComparer.Ordinal.Compare(previous, definition.Id) >= 0)
            { throw new ArgumentException("Scenario variables require distinct ordinally sorted identities"); }
            definition.Initial.Validate();
            previous = definition.Id;
        }
    }
    public static bool ValidId(string id) => id is { Length: > 0 and <= MaximumIdLength }
        && char.IsAsciiLetterLower(id[0]) && id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-');
}
public sealed record ScenarioVariableState(ScenarioVariableSchema Schema, ulong Revision, OwnedList<ScenarioValue> Values);

/// <summary>Per-world native scenario facts. Only owning scenario operations mutate them; rule reads are pure.</summary>
public sealed class ScenarioVariables
{
    private ScenarioVariableSchema? schema;
    private ScenarioValue[] values = [];
    private readonly Dictionary<string, int> indices = new(StringComparer.Ordinal);
    public ScenarioVariableSchema? Schema => schema;
    public ulong Revision { get; private set; }
    public int Count => values.Length;
    public int Find(string id) => indices.GetValueOrDefault(id, -1);
    public ScenarioValue Read(int index) => values[index];
    public void Initialize(ScenarioVariableSchema definition)
        => Restore(new(definition, 0, new(definition.Definitions.Select(d => d.Initial))));
    public ScenarioVariableState? Capture() => schema is null ? null : new(schema, Revision, new(values));
    public static void Validate(ScenarioVariableState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(saved.Schema);
        saved.Schema.Validate();
        if (saved.Values is null || saved.Values.Count != saved.Schema.Definitions.Count)
        { throw new ArgumentException("Scenario values do not match their schema"); }
        for (int i = 0; i < saved.Values.Count; ++i)
        {
            ArgumentNullException.ThrowIfNull(saved.Values[i]);
            saved.Values[i].Validate();
            if (!saved.Schema.Definitions[i].Initial.SameType(saved.Values[i]))
            { throw new ArgumentException("Scenario value type changed"); }
        }
    }
    public void Restore(ScenarioVariableState saved)
    {
        Validate(saved);
        var staged = saved.Values.ToArray();
        var keys = saved.Schema.Definitions.Select((d, i) => new KeyValuePair<string, int>(d.Id, i)).ToArray();
        indices.Clear();
        foreach (var pair in keys)
        { indices.Add(pair.Key, pair.Value); }
        schema = saved.Schema;
        values = staged;
        Revision = saved.Revision;
    }
    public bool Set(int index, ScenarioValue value)
    {
        value.Validate();
        if (!values[index].SameType(value))
        { throw new ArgumentException("Scenario value type changed"); }
        if (values[index] == value)
        { return false; }
        if (Revision == ulong.MaxValue)
        { throw new InvalidOperationException("Scenario variable revision exhausted"); }
        values[index] = value;
        ++Revision;
        return true;
    }
}
