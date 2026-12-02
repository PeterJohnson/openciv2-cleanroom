namespace OpenCiv2.IO.Native;

public sealed partial class ClassicStorage : IExportFileStorage
{
    public void ReplaceAll(string path, ReadOnlySpan<byte> bytes)
    {
        string target = Resolve("", path, true) ?? throw new IOException("Cannot resolve export destination");
        if ((File.Exists(target) || Directory.Exists(target)) && !Regular(target))
        { throw new IOException("Export destination must be a regular file"); }
        PublishPrepared(target, bytes, staging => File.Move(staging, target, overwrite: true));
    }

    public byte[]? ReadAll(string path)
    {
        string selected = Resolve("", path, true) ?? throw new IOException("Cannot resolve export input");
        try
        { _ = File.GetAttributes(selected); }
        catch (FileNotFoundException) { return null; }
        if (!Regular(selected))
        { throw new IOException("Export input must be a regular file"); }
        return File.ReadAllBytes(selected);
    }

    /// <summary>X01 safe replacement for prepared exports, separate from F06 Replace.
    /// Staging is flushed and closed before publication; all failures propagate.</summary>
    public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes)
    {
        string target = Resolve("", path, true) ?? throw new IOException("Cannot resolve export destination");
        string backup = Resolve("", backupPath, true) ?? throw new IOException("Cannot resolve export backup");
        bool exists = File.Exists(target);
        if ((exists || Directory.Exists(target)) && !Regular(target))
        { throw new IOException("Export destination must be a regular file"); }
        if ((File.Exists(backup) || Directory.Exists(backup)) && !Regular(backup))
        { throw new IOException("Export backup must be a regular file"); }
        if (PathEqual(target, backup))
        { throw new IOException("Export destination and backup must differ"); }
        if (!exists)
        {
            // S03 discards stale BAK even when there is no old EVENTS file. A failure
            // may retain that accepted removal, but never publishes partial target bytes.
            File.Delete(backup);
            NativeFiles.WriteNewFile(target, bytes);
            return;
        }

        PublishPrepared(target, bytes, staging => File.Replace(staging, target, backup));
    }

    private static void PublishPrepared(string target, ReadOnlySpan<byte> bytes, Action<string> publish)
    {
        string staging = target + ".oc2-tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows())
            { options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite; }
            using (var output = new FileStream(staging, options))
            {
                output.Write(bytes);
                output.Flush(flushToDisk: true);
            }
            // Existing readers retain the old complete file. Publication never exposes
            // an unfinished target, with or without a caller-selected backup.
            publish(staging);
        }
        finally
        {
            try
            { File.Delete(staging); }
            catch { /* Cleanup cannot turn a reported failure into success. */ }
        }
    }
}
