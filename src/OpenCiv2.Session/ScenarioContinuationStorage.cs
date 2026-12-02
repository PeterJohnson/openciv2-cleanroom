using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Wraps a prepared F06 world image and captures native events on the same serialized
/// owner lane. External replacement starts only after complete capsule admission/encoding.</summary>
internal sealed class ScenarioContinuationStorage(IFileStorage inner, GameRuleIdentity identity,
    ContentArchive content, string scenario, Func<NativeEventSnapshot> capture, bool autosave = false, Func<RuleState>? rules = null) : IFileStorage
{
    private string Path(string path) => autosave ? RuleContinuationStorage.AutosavePath(path) : path;
    public CoreInput? Read(string path) => inner.Read(Path(path));
    public bool Remove(string path) => inner.Remove(Path(path));
    public CoreOutput Replace(string path) => new Output(inner, Path(path), identity, content, scenario, capture, rules);
    private sealed class Output(IFileStorage storage, string path, GameRuleIdentity identity,
        ContentArchive content, string scenario, Func<NativeEventSnapshot> capture, Func<RuleState>? rules) : CoreOutput
    {
        private readonly ByteWriter bytes = new();
        private bool failed;
        protected override bool WriteItem(ReadOnlySpan<byte> value)
        {
            if (failed || (long)bytes.Count + value.Length > RuleContinuationCodec.MaximumSaveBytes)
            { failed = true; return false; }
            bytes.Append(value);
            return true;
        }
        protected override bool Finish()
        {
            if (failed)
            { return false; }
            var selected = SinglePlayerRules.Capture(content.Load().Gameplay.Bundle, identity, rules?.Invoke());
            byte[] capsule = ScenarioContinuationCodec.Encode(identity, content, scenario, capture(), bytes.ToArray(), selected.Definitions, selected.Definitions is null ? null : selected.Identity, selected.UnitFlags, selected.Tribes);
            using var output = storage.Replace(path);
            if (output is null)
            { return false; }
            bool written = output.Item(capsule), closed = output.Close();
            return written && closed;
        }
    }
}
