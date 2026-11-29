using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;
/// <summary>Recorded folder outcomes drive isolated replay; no recorded path reaches a filesystem.</summary>
internal static class ScenarioModeReplay
{
    internal static ScenarioFolderServices Services(SinglePlayerReplayInput.ScenarioMode input)
    {
        int directories = 0;
        // The real operation validates names and calls these only after admission. Recorded outcomes
        // are compared with the newly recorded complete input, including unused/absent outcomes.
        return new(_ => input.Output.Exists ?? throw new InvalidDataException("Missing folder existence outcome"),
            _ => ++directories switch
            {
                1 => input.Output.DirectoryCreated ?? throw new InvalidDataException("Missing folder creation outcome"),
                2 => input.Output.SoundCreated ?? throw new InvalidDataException("Missing sound-folder outcome"),
                _ => throw new InvalidDataException("Unexpected folder creation")
            }, new OutputStorage(input.Output));
    }
    private sealed class OutputStorage(ScenarioModeOutput expected) : IFileStorage
    {
        private bool opened;
        public CoreInput? Read(string path) => throw new InvalidDataException("Folder replay cannot read files");
        public bool Remove(string path) => throw new InvalidDataException("Folder replay cannot remove files");
        public CoreOutput? Replace(string path)
        {
            if (opened || expected.SaveStatus is null)
            {
                throw new InvalidDataException("Unexpected folder export");
            }

            opened = true;
            if (expected.SaveStatus == ReplaySaveStatus.Output && expected.AttemptedSha256 is null)
            {
                return null;
            }

            return new Output(expected.SaveStatus == ReplaySaveStatus.Success);
        }
        private sealed class Output(bool success) : CoreOutput
        {
            private int length;
            protected override bool WriteItem(ReadOnlySpan<byte> bytes)
            {
                if (bytes.Length > StoredDocument.MaximumBytes - length)
                {
                    throw new InvalidDataException("Folder export exceeds replay limit");
                }

                length += bytes.Length;
                return true;
            }
            protected override bool Finish() => success;
        }
    }
}
