using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.IO;

/// <summary>Bounded initialization inputs for actual F05 desktop questions and the
/// premade-map pattern clock. Question digests bind replies to the exact setup flow.</summary>
internal sealed class DesktopSetupReplay
{
    public const int MaximumBytes = 4 * 1024 * 1024;
    private const int MaximumSteps = 4096, MaximumText = 16384, MaximumValues = 32;
    private readonly Writer recorded = new(MaximumBytes - 12);
    private readonly List<Step>? steps;
    private int count, position;
    private string? failure;
    private sealed record Step(byte[]? Question, SetupReply? Reply, uint Seed);

    public DesktopSetupReplay() { }
    private DesktopSetupReplay(List<Step> steps) => this.steps = steps;

    public async Task<SetupReply> Record(SetupPrompt prompt, Func<SetupPrompt, Task<SetupReply>> ask)
    {
        byte[]? digest = null;
        Record(() => digest = Question(prompt));
        var reply = await ask(prompt).ConfigureAwait(false);
        Record(() =>
        {
            AdmitStep();
            recorded.U8(0);
            recorded.Raw(digest!);
            recorded.I32(reply.Choice);
            recorded.Count(reply.Fields.Count, MaximumValues);
            foreach (var (key, value) in reply.Fields.OrderBy(p => p.Key, StringComparer.Ordinal))
            { recorded.Text(key); recorded.Text(value); }
            recorded.Count(reply.Checks.Count, MaximumValues);
            foreach (var (key, value) in reply.Checks.OrderBy(p => p.Key, StringComparer.Ordinal))
            { recorded.Text(key); recorded.U8(value ? (byte)1 : (byte)0); }
        });
        return reply;
    }

    public uint RecordSeed()
    {
        uint seed = unchecked((uint)Environment.TickCount);
        Record(() => { AdmitStep(); recorded.U8(1); recorded.U32(seed); });
        return seed;
    }
    private void AdmitStep()
    {
        if (++count > MaximumSteps)
        { throw new InvalidDataException("Setup replay step limit exceeded."); }
    }
    private void Record(Action action)
    {
        if (failure is not null)
        { return; }
        try
        { action(); }
        catch (Exception error) when (error is not OutOfMemoryException) { failure = error.Message; }
    }
    public byte[] Encode()
    {
        if (failure is not null)
        { throw new InvalidDataException("Setup recording failed: " + failure); }
        var output = new Writer(MaximumBytes);
        output.Raw("OC2SETU1"u8);
        output.I32(count);
        output.Raw(recorded.Bytes());
        return output.Bytes();
    }

    public static DesktopSetupReplay Decode(ReadOnlySpan<byte> bytes)
    {
        try
        {
            if (bytes.Length is < 12 or > MaximumBytes)
            { throw new InvalidDataException("Invalid setup replay length."); }
            var reader = new ByteReader(bytes);
            if (!reader.Take(8).SequenceEqual("OC2SETU1"u8))
            { throw new InvalidDataException("Unsupported setup replay format."); }
            int count = Count(ref reader, MaximumSteps);
            var steps = new List<Step>();
            for (int i = 0; i < count; ++i)
            {
                byte kind = reader.U8();
                if (kind == 1)
                { steps.Add(new(null, null, reader.U32())); continue; }
                if (kind != 0)
                { throw new InvalidDataException("Unknown setup replay input."); }
                byte[] question = reader.Take(32).ToArray();
                int choice = reader.I32();
                var fields = new Dictionary<string, string>(StringComparer.Ordinal);
                int values = Count(ref reader, MaximumValues);
                for (int j = 0; j < values; ++j)
                {
                    string name = Text(ref reader), value = Text(ref reader);
                    if (!fields.TryAdd(name, value))
                    { throw new InvalidDataException("Duplicate setup replay field."); }
                }
                var checks = new Dictionary<string, bool>(StringComparer.Ordinal);
                values = Count(ref reader, MaximumValues);
                for (int j = 0; j < values; ++j)
                {
                    string name = Text(ref reader);
                    byte value = reader.U8();
                    if (value > 1 || !checks.TryAdd(name, value == 1))
                    { throw new InvalidDataException("Invalid setup replay check."); }
                }
                steps.Add(new(question, new(choice, fields, checks), 0));
            }
            if (!reader.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing setup replay bytes."); }
            return new(steps);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated setup replay.", error); }
    }
    private Step Next()
    {
        if (steps is null || position == steps.Count)
        { throw new InvalidDataException("Missing setup replay input."); }
        return steps[position++];
    }
    public Task<SetupReply> Reply(SetupPrompt prompt)
    {
        var step = Next();
        if (step.Reply is null || !Question(prompt).AsSpan().SequenceEqual(step.Question))
        { throw new InvalidDataException("Setup replay question does not match."); }
        bool admittedChoice = step.Reply.Choice == -1 && prompt.CancelLabel.Length > 0
            || prompt.Options.Length == 0 && step.Reply.Choice == 0
            || prompt.Options.Any(option => option.Id == step.Reply.Choice)
            || (prompt.Actions ?? []).Any(action => action.Id == step.Reply.Choice);
        if (!admittedChoice)
        { throw new InvalidDataException("Invalid setup replay choice."); }
        // A rehashed malformed reply must fail here, before the actual setup consumes it.
        if (!(prompt.Fields ?? []).Select(field => field.Id).Order(StringComparer.Ordinal).SequenceEqual(step.Reply.Fields.Keys.Order(StringComparer.Ordinal))
            || !(prompt.Checks ?? []).Select(check => check.Id).Order(StringComparer.Ordinal).SequenceEqual(step.Reply.Checks.Keys.Order(StringComparer.Ordinal)))
        { throw new InvalidDataException("Setup replay reply fields do not match."); }
        return Task.FromResult(step.Reply);
    }
    public uint Seed()
    {
        var step = Next();
        if (step.Question is not null)
        { throw new InvalidDataException("Setup replay expected a pattern seed."); }
        return step.Seed;
    }
    public void Complete()
    {
        if (steps is null || position != steps.Count)
        { throw new InvalidDataException("Unused setup replay inputs."); }
    }

    private static byte[] Question(SetupPrompt prompt)
    {
        var writer = new Writer(256 * 1024);
        writer.Text(prompt.Id);
        writer.Text(prompt.Title);
        writer.Text(prompt.Description);
        writer.I32(prompt.Selected);
        writer.Text(prompt.CancelLabel);
        void Options(SetupOption[]? options)
        {
            if (options is null)
            { writer.I32(-1); return; }
            writer.Count(options.Length, 256);
            foreach (var option in options)
            { writer.I32(option.Id); writer.Text(option.Label); }
        }
        Options(prompt.Options);
        Options(prompt.Actions);
        writer.Count(prompt.Fields?.Length ?? 0, MaximumValues);
        foreach (var field in prompt.Fields ?? [])
        {
            writer.Text(field.Id);
            writer.Text(field.Label);
            writer.Text(field.Value);
            writer.U8(field.MaximumLength is null ? (byte)0 : (byte)1);
            if (field.MaximumLength is { } maximum)
            { writer.I32(maximum); }
        }
        writer.Count(prompt.Checks?.Length ?? 0, MaximumValues);
        foreach (var check in prompt.Checks ?? [])
        { writer.Text(check.Id); writer.Text(check.Label); writer.U8(check.Value ? (byte)1 : (byte)0); }
        return SHA256.HashData(writer.Bytes());
    }
    private static int Count(ref ByteReader reader, int maximum)
    {
        int value = reader.I32();
        if (value < 0 || value > maximum)
        { throw new InvalidDataException("Setup replay count exceeds its limit."); }
        return value;
    }
    private static string Text(ref ByteReader reader)
    {
        int count = Count(ref reader, MaximumText);
        var input = new ByteReader(reader.Take(count * 2));
        var chars = new char[count];
        for (int i = 0; i < count; ++i)
        { chars[i] = (char)input.U16(); }
        return new(chars);
    }
    private sealed class Writer(int maximum)
    {
        private readonly ByteWriter writer = new();
        private void Reserve(int bytes)
        {
            if (bytes > maximum - writer.Count)
            { throw new InvalidDataException("Setup replay byte limit exceeded."); }
        }
        public void U8(byte value) { Reserve(1); writer.U8(value); }
        public void U32(uint value) { Reserve(4); writer.U32(value); }
        public void I32(int value) { Reserve(4); writer.I32(value); }
        public void Raw(ReadOnlySpan<byte> value) { Reserve(value.Length); writer.Append(value); }
        public void Count(int count, int limit)
        {
            if (count < 0 || count > limit)
            { throw new InvalidDataException("Setup replay count exceeds its limit."); }
            I32(count);
        }
        public void Text(string value)
        {
            Count(value.Length, MaximumText);
            Reserve(value.Length * 2);
            foreach (char c in value)
            { writer.U16(c); }
        }
        public byte[] Bytes() => writer.ToArray();
    }
}
