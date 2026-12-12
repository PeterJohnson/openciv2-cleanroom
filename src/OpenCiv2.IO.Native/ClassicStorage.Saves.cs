using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("OpenCiv2.MapProbe")]

namespace OpenCiv2.IO.Native;

public sealed partial class ClassicStorage
{
    internal enum SaveStage { Write, Flush, Publish }
    internal Action<SaveStage>? SaveProbe { get; init; }

    // Keep the classic transfer/status interface for recording and replay. Only
    // a successful explicit close may replace a native continuation.
    private sealed class SaveOutput : CoreOutput
    {
        private readonly string target, staging;
        private readonly FileStream stream;
        private readonly Action<SaveStage>? probe;
        private bool written, failed;

        internal SaveOutput(string target, Action<SaveStage>? probe)
        {
            this.target = target;
            this.probe = probe;
            staging = Path.Combine(Path.GetDirectoryName(target)!, ".oc2-" + Guid.NewGuid().ToString("N") + ".tmp");
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows())
            { options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite; }
            stream = new FileStream(staging, options);
        }

        protected override bool WriteItem(ReadOnlySpan<byte> bytes)
        {
            if (failed)
            {
                return false;
            }

            try
            {
                stream.Write(bytes);
                probe?.Invoke(SaveStage.Write);
                written |= !bytes.IsEmpty;
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            { failed = true; return false; }
        }

        protected override bool Finish()
        {
            try
            {
                using (stream)
                {
                    if (Disposing || failed || !written)
                    {
                        return false;
                    }

                    probe?.Invoke(SaveStage.Flush);
                    stream.Flush(flushToDisk: true);
                }
                probe?.Invoke(SaveStage.Publish);
                File.Move(staging, target, overwrite: true);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            { return false; }
            finally
            {
                try
                { File.Delete(staging); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
