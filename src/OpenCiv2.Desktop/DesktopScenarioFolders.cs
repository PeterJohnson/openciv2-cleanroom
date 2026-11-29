using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

internal static class DesktopScenarioFolders
{
    internal static IScenarioModeEditor Bind(SinglePlayerGame game)
    {
        // An absolute game home/candidate path is resolved by ClassicStorage; this working
        // directory is only the native adapter's explicit base, never a process cwd change.
        var storage = new ClassicStorage(Path.GetPathRoot(Path.GetFullPath("."))!);
        return game.ScenarioModeEditor(new(storage.EntryExists, storage.CreateDirectory, new NewOutput(storage)));
    }
    private sealed class NewOutput(ClassicStorage storage) : IFileStorage
    {
        public CoreInput? Read(string path) => throw new NotSupportedException("Scenario folder creation does not read files");
        public bool Remove(string path) => throw new NotSupportedException("Scenario folder creation does not remove files");
        public CoreOutput? Replace(string path) => storage.CreateNew(path);
    }
}
