using Avalonia.Controls;
using Avalonia.Platform.Storage;
using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

/// <summary>Desktop chooser with owned, bounded image bytes and full path admission.</summary>
internal sealed class AvaloniaAssetPicker(Func<TopLevel?> owner) : IClassicAssetPicker
{
    public async Task<ClassicAssetSelection?> PickAsync(ClassicAssetKind kind, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var provider = owner()?.StorageProvider ?? throw new IOException("File selection is unavailable");
        if (!provider.CanOpen)
        { throw new IOException("This platform cannot select files"); }
        var files = await provider.OpenFilePickerAsync(new() { Title = "Choose " + ClassicAssetLayout.SheetName(kind) + " BMP or GIF", AllowMultiple = false });
        try
        {
            cancellation.ThrowIfCancellationRequested();
            if (files.Count == 0)
            { return null; }
            string path = files[0].TryGetLocalPath() ?? throw new IOException("Select a local image file");
            string classic = path.Replace('/', '\\');
            _ = ClassicAssetImport.InspectPath(kind, classic);
            await using var input = await files[0].OpenReadAsync();
            return await CaptureAsync(input, classic, cancellation);
        }
        finally { foreach (var file in files) { file.Dispose(); } }
    }
    // The caller owns and disposes the stream, including failure and cancellation.
    internal static async Task<ClassicAssetSelection> CaptureAsync(Stream input, string classic, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (input.CanSeek && input.Length > ClassicAssetImport.MaximumBytes)
        { throw new InvalidDataException("Images must be at most 4 MiB"); }
        using var output = new MemoryStream();
        byte[] buffer = new byte[65536];
        int count;
        while ((count = await input.ReadAsync(buffer, cancellation)) != 0)
        {
            if (output.Length + count > ClassicAssetImport.MaximumBytes)
            { throw new InvalidDataException("Images must be at most 4 MiB"); }
            output.Write(buffer, 0, count);
        }
        cancellation.ThrowIfCancellationRequested();
        return new(classic, new(output.ToArray()));
    }
}
