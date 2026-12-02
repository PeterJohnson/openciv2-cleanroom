using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Session;

/// <summary>Native S04 owner binding. Accepted state wins over source files. A first
/// import initializes UNITS through bounded classic fallback, without publishing that read.</summary>
internal static class DesktopUnitAssetImporter
{
    internal static IUnitAssetImporter? Bind(SinglePlayerGame game, DesktopClassicGameplayContent? content)
    {
        if (content is null)
        { return null; }
        var storage = new SourceStorage();
        return game.UnitAssetImporter(new(selection =>
        {
            var archive = content.Resources.Graphics;
            if (archive.Family("UNITS") is not null)
            { return archive; }
            var source = ClassicAssetFile.Load(storage, ClassicAssetKind.Unit, selection.Files.Scenario,
                selection.Files.Home, ClassicAssetPalette.Create());
            var palette = Enumerable.Range(0, 256).Select(i => source.Sheet.Color((byte)i)).ToArray();
            return archive.With(new(ClassicAssetFamily.Load(ClassicAssetKind.Unit, source.Sheet), palette));
        }, content.PublishGraphics));
    }
    private sealed class SourceStorage : IBackupFileStorage
    {
        private readonly ClassicStorage storage = new(Directory.GetCurrentDirectory());
        public byte[]? ReadAll(string path)
        {
            using var stream = storage.OpenReadStream("", path, out _);
            if (stream is null)
            { return null; }
            if (stream.Length > ClassicAssetImport.MaximumBytes)
            { throw new InvalidDataException("Asset source exceeds its byte limit"); }
            byte[] bytes = new byte[checked((int)stream.Length)];
            stream.ReadExactly(bytes);
            if (stream.ReadByte() != -1)
            { throw new IOException("Asset source changed during capture"); }
            return bytes;
        }
        public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes)
            => throw new InvalidOperationException("Asset import does not write files");
    }
}
