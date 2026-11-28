using OpenCiv2.Base;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO.Native;

namespace OpenCiv2.Platform.Native;

/// <summary>Native F03 text adapter. Physical seeks, CRLF translation and byte windows; no locale decoding.</summary>
public sealed class ClassicTextFiles(ClassicStorage storage)
{
    public OpenedText Open(string directory, string name)
    {
        var stream = storage.OpenReadStream(directory, name, out string path);
        return stream is null ? new() : new(ClassicStorage.ClassicPath(path), new NativeText(stream));
    }

    // Keep captured input on the same physical-seek and text-mode implementation as native files.
    internal static OpenedText Captured(string path, ReadOnlySpan<byte> bytes)
        => new(path, new NativeText(new CapturedBytes(bytes.ToArray())));

    // MemoryStream limits seek positions to Int32. Native physical offsets are Int64,
    // including positions beyond EOF; reading there returns End without allocating padding.
    private sealed class CapturedBytes(byte[] bytes) : Stream
    {
        private long position;
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => bytes.Length;
        public override long Position
        {
            get => position;
            set { if (value < 0) { throw new IOException("Negative text offset"); } position = value; }
        }
        public override int ReadByte() => position >= bytes.Length ? -1 : bytes[(int)position++];
        public override int Read(byte[] buffer, int offset, int count)
        {
            var target = buffer.AsSpan(offset, count);
            int length = position >= bytes.Length ? 0 : Math.Min(count, bytes.Length - (int)position);
            if (length != 0)
            { bytes.AsSpan((int)position, length).CopyTo(target); position += length; }
            return length;
        }
        public override long Seek(long offset, SeekOrigin origin)
        {
            Position = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => checked(position + offset),
                SeekOrigin.End => checked(bytes.Length + offset),
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            };
            return Position;
        }
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class NativeText(Stream stream) : ITextStream
    {
        private bool closed;

        private void RequireOpen() => ObjectDisposedException.ThrowIf(closed, this);

        public TextRead Read()
        {
            RequireOpen();
            var bytes = new List<byte>();
            try
            {
                while (bytes.Count < 254)
                {
                    int c = stream.ReadByte();
                    if (c < 0)
                    {
                        break;
                    }

                    if (c is 0 or 26)
                    {
                        stream.Seek(-1, SeekOrigin.Current);
                        throw new TextException(
                            TextFault.UnsupportedControl,
                            "NUL/control-Z needs supplied classic text semantics");
                    }
                    if (c == 13)
                    {
                        int next = stream.ReadByte();
                        if (next == 10)
                        {
                            c = 10;
                        }
                        else if (next >= 0)
                        {
                            stream.Seek(-1, SeekOrigin.Current);
                        }
                    }
                    bytes.Add((byte)c);
                    if (c == 10)
                    {
                        break;
                    }
                }
            }
            catch (IOException)
            {
                return new(TextReadStatus.Failure, OwnedList<byte>.Empty);
            }
            return new(bytes.Count == 0 ? TextReadStatus.End : TextReadStatus.Line, new(bytes));
        }

        public bool Seek(long physicalOffset)
        {
            RequireOpen();
            if (physicalOffset < 0)
            {
                return false;
            }

            try
            {
                stream.Seek(physicalOffset, SeekOrigin.Begin);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        }

        public void Close()
        {
            if (closed)
            {
                return;
            }

            closed = true;
            stream.Dispose();
        }
    }
}
