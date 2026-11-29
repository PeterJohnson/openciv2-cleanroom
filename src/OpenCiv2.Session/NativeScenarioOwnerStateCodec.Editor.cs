using System.Security.Cryptography;
using OpenCiv2.Core.State;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    internal static string EditorFilesSha256(ClassicFileState files, GameState world)
    {
        var bytes = new ByteWriter();
        Write(bytes, ClassicFileSnapshot.Capture(files, world));
        return Convert.ToHexStringLower(SHA256.HashData(bytes.ToArray()));
    }
}
