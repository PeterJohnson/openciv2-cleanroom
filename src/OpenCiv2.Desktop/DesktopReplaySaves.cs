using OpenCiv2.Contracts;
using OpenCiv2.IO;

/// <summary>Replay external scenario exports as bounded outputs, never as filesystem paths.
/// Ordinary owner storage retains its existing root and access restrictions.</summary>
internal sealed class DesktopReplaySaves(SinglePlayerReplayTape tape, IFileStorage ordinary)
{
    private readonly Queue<SinglePlayerReplayInput.Save> pending = new(tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.Save>());
    internal IFileStorage Next(string path)
    {
        if (!pending.TryDequeue(out var input) || input.Path != path)
        { throw new InvalidDataException("Replay save sequence diverged"); }
        return input.ScenarioExport || input.MapExport ? new Export(input) : ordinary;
    }
    private sealed class Export(SinglePlayerReplayInput.Save input) : IFileStorage
    {
        private bool opened;
        public CoreInput? Read(string path) => throw new InvalidDataException("Scenario export cannot read files");
        public bool Remove(string path) => throw new InvalidDataException("Scenario export cannot remove files");
        public CoreOutput? Replace(string path)
        {
            string expected = input.MapExport || input.Path.Contains('.') ? input.Path : input.Path + ".SCN";
            if (opened || path != expected)
            {
                throw new InvalidDataException("Scenario export output diverged");
            }

            opened = true;
            if (input.Status == ReplaySaveStatus.Output && input.AttemptedSha256 is null)
            {
                return null;
            }

            return new Output(input.Status == ReplaySaveStatus.Success);
        }
        private sealed class Output(bool success) : CoreOutput
        {
            private int length;
            protected override bool WriteItem(ReadOnlySpan<byte> bytes)
            {
                if (bytes.Length > ReplayGameStorage.MaximumFileBytes - length)
                { throw new InvalidDataException("Scenario replay output exceeds its limit"); }
                length += bytes.Length;
                return true;
            }
            protected override bool Finish() => success;
        }
    }
}
