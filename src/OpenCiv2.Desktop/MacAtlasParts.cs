using OpenCiv2.IO.Native;

/// <summary>Standalone Mac packaging stores the pinned atlas as eight ordered files.
/// PinnedGraphics checks the length and SHA-256 of the entire stream before parsing.</summary>
internal sealed class MacAtlasParts(ContentDirectory directory) : Stream
{
    internal const string Atlas = "data/atlas-hd.pack";
    private const int PartSize = 32 * 1024 * 1024;
    private const int PartCount = 8;
    private int index;
    private Stream? current;

    public override int Read(byte[] buffer, int offset, int count)
    {
        ValidateBufferArguments(buffer, offset, count);
        if (count == 0)
        {
            return 0;
        }

        while (index < PartCount)
        {
            if (current is null)
            {
                current = directory.OpenRead($"{Atlas}/part-{index}");
                if (current.Length is <= 0 or > PartSize || index < PartCount - 1 && current.Length != PartSize)
                {
                    throw new InvalidDataException($"Invalid atlas part size at index {index}");
                }
            }

            int read = current.Read(buffer, offset, count);
            if (read != 0)
            {
                return read;
            }

            current.Dispose();
            current = null;
            index++;
        }
        return 0;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            current?.Dispose();
        }
        base.Dispose(disposing);
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
