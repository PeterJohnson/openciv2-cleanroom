using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Preserves F06 preparation/failure effects while wrapping its complete ordinary
/// save image. The external output is opened only after the capsule is encoded.</summary>
internal sealed class RuleContinuationStorage(IFileStorage inner, GameRuleIdentity identity, GameplayBundle bundle,
    bool autosave = false) : IFileStorage
{
    internal static string AutosavePath(string path) => path.EndsWith(".SAV", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".HOT", StringComparison.OrdinalIgnoreCase)
        ? path[..^4] + ".oc2save" : throw new InvalidOperationException("Custom autosave requires a local classic save name");
    private string Path(string path) => autosave ? AutosavePath(path) : path;
    public CoreInput? Read(string path) => inner.Read(Path(path));
    public bool Remove(string path) => inner.Remove(Path(path));
    public CoreOutput Replace(string path) => new Output(inner, Path(path), identity, bundle);

    private sealed class Output(IFileStorage storage, string path, GameRuleIdentity identity, GameplayBundle bundle) : CoreOutput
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

            byte[] capsule = RuleContinuationCodec.Encode(identity, bundle, buffer.ToArray());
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
