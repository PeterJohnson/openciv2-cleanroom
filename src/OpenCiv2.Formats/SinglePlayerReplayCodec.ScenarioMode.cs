using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    private static void WriteModeOutput(Writer writer, ScenarioModeOutput output)
    {
        Flag(output.Exists);
        Flag(output.DirectoryCreated);
        Flag(output.SoundCreated);
        writer.Bool(output.SaveStatus is not null);
        if (output.SaveStatus is { } status)
        {
            writer.Enum(status);
        }

        writer.Bool(output.AttemptedSha256 is not null);
        if (output.AttemptedSha256 is { } hash)
        {
            writer.Hash(hash);
        }

        void Flag(bool? value)
        {
            writer.Bool(value.HasValue);
            if (value is { } flag)
            {
                writer.Bool(flag);
            }
        }
    }
    private static ScenarioModeOutput ReadModeOutput(ref Reader reader)
    {
        bool? exists = ReadOptionalFlag(ref reader), directory = ReadOptionalFlag(ref reader), sound = ReadOptionalFlag(ref reader);
        ReplaySaveStatus? status = reader.Bool() ? reader.Enum<ReplaySaveStatus>() : null;
        string? hash = reader.Bool() ? reader.Hash() : null;
        return new(exists, directory, sound, status, hash);
    }
    private static bool? ReadOptionalFlag(ref Reader reader) => reader.Bool() ? reader.Bool() : null;
}
