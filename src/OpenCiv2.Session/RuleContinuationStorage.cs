using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Preserves F06 preparation/failure effects while wrapping its complete ordinary
/// save image. The external output is opened only after the capsule is encoded.</summary>
internal sealed class RuleContinuationStorage(IFileStorage inner, GameRuleIdentity identity, GameplayBundle bundle,
    bool autosave = false, Func<RuleState>? rules = null) : IFileStorage
{
    internal static string AutosavePath(string path)
    {
        string prefix = path.EndsWith(".HOT", StringComparison.OrdinalIgnoreCase) ? "Hotseat-"
            : path.EndsWith(".SAV", StringComparison.OrdinalIgnoreCase) ? "Single-"
            : throw new InvalidOperationException("Custom autosave requires a local classic save name");
        int leaf = path.LastIndexOfAny(['/', '\\']) + 1;
        return path[..leaf] + prefix + path[leaf..^4] + ".oc2save";
    }
    private bool Capsule => !autosave || bundle.CustomMode || SinglePlayerRules.Capture(bundle, identity, rules?.Invoke()).Definitions is not null;
    private string Path(string path) => autosave && Capsule ? AutosavePath(path) : path;
    public CoreInput? Read(string path) => inner.Read(Path(path));
    public bool Remove(string path) => inner.Remove(Path(path));
    public CoreOutput? Replace(string path)
    {
        if (!Capsule)
        { return inner.Replace(path); }
        var selected = SinglePlayerRules.Capture(bundle, identity, rules?.Invoke());
        return new Output(inner, Path(path), identity, bundle, selected.Definitions, selected.Definitions is null ? null : selected.Identity, selected.UnitFlags, selected.Tribes);
    }

    private sealed class Output(IFileStorage storage, string path, GameRuleIdentity identity, GameplayBundle bundle, RuleDefinitions? definitions, GameRuleIdentity? liveIdentity, OwnedList<uint>? unitFlags, OwnedList<TribeRuleParameters>? tribes) : CoreOutput
    {
        private readonly ByteWriter buffer = new();
        private bool failed;
        protected override bool WriteItem(ReadOnlySpan<byte> bytes)
        {
            if (failed || (long)buffer.Count + bytes.Length > RuleContinuationCodec.MaximumSaveBytes)
            { failed = true; return false; }
            buffer.Append(bytes);
            return true;
        }
        protected override bool Finish()
        {
            if (failed)
            {
                return false;
            }

            byte[] capsule = RuleContinuationCodec.Encode(identity, bundle, buffer.ToArray(), definitions, liveIdentity, unitFlags, tribes);
            using var output = storage.Replace(path);
            if (output is null)
            {
                return false;
            }

            bool written = output.Item(capsule), closed = output.Close();
            return written && closed;
        }
    }
}

/// <summary>F06 consumes only the explicitly decoded, owned save image; it cannot substitute
/// another filesystem resource after capsule admission.</summary>
internal sealed class RuleContinuationInput(string selectedPath, byte[] image) : IFileStorage
{
    public CoreInput Read(string path) => path == selectedPath ? new Input(image)
        : throw new InvalidDataException("Continuation attempted to select a different save resource.");
    public CoreOutput Replace(string path) => throw new NotSupportedException();
    public bool Remove(string path) => throw new NotSupportedException();
    private sealed class Input(byte[] image) : CoreInput
    {
        private int offset;
        protected override ReadResult ReadItem(int size)
        {
            int count = Math.Min(size, image.Length - offset);
            var bytes = image.AsSpan(offset, count).ToArray();
            offset += count;
            return new(new(bytes), count == size);
        }
        protected override byte? ReadByte() => offset < image.Length ? image[offset++] : null;
        protected override bool Finish() => true;
    }
}
