using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    // OC2CMD03 embeds the bounded contact tree and the exact prepared private prompt.
    internal static void WriteScenarioCreation(ByteWriter output, ScenarioCreationCommandState? value)
    {
        Flag(output, value is not null);
        if (value is not null)
        {
            Block(output, NativeContactStateCodec.Encode(value.Creation), NativeContactStateCodec.MaximumBytes);
            Write(output, value.Prepared);
        }
    }
    internal static ScenarioCreationCommandState? ReadScenarioCreation(ref ByteReader input) => !Flag(ref input) ? null :
        new(NativeContactStateCodec.DecodeScenarioCreation(Block(ref input, NativeContactStateCodec.MaximumBytes)),
            Required(ReadInteractionSpec(ref input)));
}
