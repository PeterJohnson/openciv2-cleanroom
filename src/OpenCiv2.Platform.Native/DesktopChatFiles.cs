using System.Globalization;
using System.Text;

namespace OpenCiv2.Platform.Native;

/// <summary>P07 §21. Files are private to a local profile and never come from the network image.</summary>
public sealed class DesktopChatFiles(string storage, string player, int civilization)
{
    public string DirectoryPath { get; } = Path.Combine(storage, "chat", Convert.ToHexString(Encoding.UTF8.GetBytes(player)), civilization.ToString(CultureInfo.InvariantCulture));

    private static bool Unavailable(Exception error) => error is IOException or UnauthorizedAccessException;

    public int Capacity()
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            string path = Path.Combine(DirectoryPath, "CIV.INI");
            var lines = File.Exists(path) ? File.ReadAllLines(path, Encoding.Latin1).ToList() : [];
            int section = lines.FindIndex(s => s.Trim().Equals("[Civilization Gold]", StringComparison.OrdinalIgnoreCase));
            if (section < 0)
            {
                section = lines.Count;
                lines.Add("[Civilization Gold]");
            }
            int index = section + 1;
            int capacity = -1;
            bool found = false;
            while (index < lines.Count && !lines[index].TrimStart().StartsWith('['))
            {
                string[] fields = lines[index].Split('=', 2);
                if (fields.Length == 2 && fields[0].Trim().Equals("ChatShowSize", StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out capacity);
                    break;
                }
                index++;
            }
            if (capacity is >= 8192 and < 57344)
            { return capacity; }
            capacity = Math.Clamp(capacity, 8192, 57344);
            if (found)
            { lines.RemoveAt(index); }
            lines.Insert(index, $"ChatShowSize={capacity}");
            try
            { File.WriteAllLines(path, lines, Encoding.Latin1); }
            catch (Exception error) when (Unavailable(error)) { }
            return capacity;
        }
        catch (Exception error) when (Unavailable(error)) { return 8192; }
    }

    public string History(int capacity)
    {
        try
        {
            using var file = File.OpenRead(Path.Combine(DirectoryPath, "chatlog.txt"));
            file.Position = Math.Max(0, file.Length - capacity);
            byte[] bytes = new byte[capacity];
            int count = file.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
            return Encoding.Latin1.GetString(bytes, 0, count).Split('\0', 2)[0];
        }
        catch (Exception error) when (Unavailable(error)) { return ""; }
    }

    public void Write(string history)
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            File.WriteAllText(Path.Combine(DirectoryPath, "chatlog.txt"), history, Encoding.Latin1);
        }
        catch (Exception error) when (Unavailable(error)) { }
    }

    public (string Text, int Next)? Macro(int number, int offset)
    {
        if (number is < 1 or > 3)
        { return null; }
        try
        {
            using var file = File.OpenRead(Path.Combine(DirectoryPath, $"chatmac{number}.txt"));
            if (offset < 0)
            { return null; }
            if (file.Length <= offset)
            { offset = 0; }
            file.Position = offset;
            Span<byte> bytes = stackalloc byte[256];
            int n = 0;
            while (n < bytes.Length)
            {
                int value = file.ReadByte();
                if (value is <= 0 or 10 or 13)
                { break; }
                bytes[n++] = (byte)value;
            }
            return (Encoding.Latin1.GetString(bytes[..n]), unchecked(offset + n + 2));
        }
        catch (Exception error) when (Unavailable(error)) { return null; }
    }
}
