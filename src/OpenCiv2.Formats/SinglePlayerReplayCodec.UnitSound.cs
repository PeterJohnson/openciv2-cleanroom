using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public const int MaximumUnitSoundBytes = 32 * 1024 * 1024;
    public static long UnitSoundInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.UnitSound sound)
        { return 0; }
        var writer = new Writer(MaximumTapeBytes);
        WriteUnitSound(writer, sound);
        return writer.Bytes().LongLength * 2;
    }
    private static void WriteUnitSound(Writer w, SinglePlayerReplayInput.UnitSound sound)
    {
        var edit = sound.Edit;
        w.U64(edit.Revision);
        w.U64(edit.Session);
        w.I32(edit.Row);
        w.I32((int)edit.Slot);
        w.Bool(edit.Wave is not null);
        if (edit.Wave is { } bytes)
        { w.Count(bytes.Count, MaximumUnitSoundBytes); w.Raw(bytes.ToArray()); }
        WriteReceipt(w, sound.Result.Receipt);
        OptionalBool(w, sound.Result.Exported);
        w.Bool(sound.Directory is not null);
        if (sound.Directory is { } directory)
        { w.Text(directory.Path); w.Bool(directory.Succeeded); w.Bool(directory.Exists); }
        WriteRuleFileOutput(w, sound.Output);
        w.Hash(sound.WorldSha256);
        w.Hash(sound.DraftSha256);
    }
    private static SinglePlayerReplayInput.UnitSound ReadUnitSound(ref Reader r)
    {
        ulong revision = r.U64(), session = r.U64();
        int row = r.I32();
        var slot = (UnitSoundSlot)r.I32();
        var wave = r.Bool() ? new OpenCiv2.Base.OwnedList<byte>(r.Raw(r.Count(MaximumUnitSoundBytes)).ToArray()) : null;
        var result = new UnitSoundResult(ReadReceipt(ref r), OptionalBool(ref r));
        var directory = r.Bool() ? new UnitSoundDirectory(r.Text(), r.Bool(), r.Bool()) : null;
        return new(new(revision, session, row, slot, wave), result, directory, ReadRuleFileOutput(ref r), r.Hash(), r.Hash());
    }
}
