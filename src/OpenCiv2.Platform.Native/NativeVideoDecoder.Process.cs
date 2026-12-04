using System.Diagnostics;

namespace OpenCiv2.Platform.Native;

public sealed partial class NativeVideoDecoder
{
    private static async Task<T> Run<T>(string executable, IEnumerable<string> arguments,
        Func<Stream, CancellationToken, Task<T>> read, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var info = new ProcessStartInfo(executable)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string value in arguments)
        {
            info.ArgumentList.Add(value);
        }

        using var process = Process.Start(info) ?? throw new IOException("Video decoder could not start.");
        using var registration = cancellation.Register(() => Stop(process));
        var diagnostic = DrainDiagnostic(process.StandardError);
        try
        {
            T result = await read(process.StandardOutput.BaseStream, cancellation).ConfigureAwait(false);
            await process.WaitForExitAsync(cancellation).ConfigureAwait(false);
            string message = await diagnostic.ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                throw new InvalidDataException("Video decoder rejected the resource: " + message);
            }

            return result;
        }
        catch (Exception) when (cancellation.IsCancellationRequested)
        { throw new OperationCanceledException(cancellation); }
        finally
        {
            Stop(process);
            await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            await diagnostic.ConfigureAwait(false);
        }
    }

    private static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException) { } // Process won the exit race.
    }

    private static async Task<string> DrainDiagnostic(StreamReader reader)
    {
        char[] buffer = new char[2048];
        var text = new System.Text.StringBuilder();
        int count;
        while ((count = await reader.ReadAsync(buffer).ConfigureAwait(false)) != 0)
        {
            if (text.Length < 8192)
            {
                text.Append(buffer, 0, Math.Min(count, 8192 - text.Length));
            }
        }
        return text.ToString();
    }

    private static async Task<byte[]> Capture(Stream stream, int maximum, CancellationToken cancellation)
    {
        using var result = new MemoryStream();
        byte[] buffer = new byte[16384];
        int count;
        while ((count = await stream.ReadAsync(buffer, cancellation).ConfigureAwait(false)) != 0)
        {
            if (result.Length + count > maximum)
            {
                throw new InvalidDataException("Video decoder output exceeds its admission limit.");
            }

            result.Write(buffer, 0, count);
        }
        return result.ToArray();
    }
}
