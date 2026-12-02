using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public static long UnitAssetInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.UnitAssetImport asset)
        { return 0; }
        var writer = new Writer(MaximumTapeBytes);
        WriteUnitAsset(writer, asset);
        return writer.Bytes().LongLength * 2;
    }
    private static void WriteUnitAsset(Writer w, SinglePlayerReplayInput.UnitAssetImport input)
    {
        var edit = input.Edit;
        w.U64(edit.Revision);
        w.U64(edit.Session);
        w.I32(edit.Row);
        w.Text(edit.Path);
        w.Bool(edit.Confirmed);
        w.Bool(edit.Image is not null);
        if (edit.Image is { } image)
        { w.Count(image.Count, ClassicAssetImport.MaximumBytes); w.Raw(image.ToArray()); }
        WriteReceipt(w, input.Result.Receipt);
        w.I32(input.Result.Imported);
        ValidateUnitAssetSource(input.Source);
        w.Bool(input.Source is not null);
        if (input.Source is { } source)
        {
            w.Bool(source.Succeeded);
            if (source.Archive is { } bytes)
            { w.Count(bytes.Count, ClassicAssetArchiveCodec.MaximumBytes); w.Raw(bytes.ToArray()); }
        }
        w.Bool(input.PublishedSha256 is not null);
        if (input.PublishedSha256 is { } hash)
        { w.Hash(hash); }
        w.Hash(input.WorldSha256);
        w.Hash(input.DraftSha256);
    }
    private static SinglePlayerReplayInput.UnitAssetImport ReadUnitAsset(ref Reader r)
    {
        ulong revision = r.U64(), session = r.U64();
        int row = r.I32();
        string path = r.Text();
        bool confirmed = r.Bool();
        var image = r.Bool() ? new OwnedList<byte>(r.Raw(r.Count(ClassicAssetImport.MaximumBytes)).ToArray()) : null;
        var result = new UnitAssetImportResult(ReadReceipt(ref r), r.I32());
        UnitAssetRead? source = null;
        if (r.Bool())
        {
            bool succeeded = r.Bool();
            source = new(succeeded, succeeded ? new(r.Raw(r.Count(ClassicAssetArchiveCodec.MaximumBytes)).ToArray()) : null);
        }
        ValidateUnitAssetSource(source);
        return new(new(revision, session, row, path, image, confirmed), result, source,
            r.Bool() ? r.Hash() : null, r.Hash(), r.Hash());
    }
    private static void ValidateUnitAssetSource(UnitAssetRead? source)
    {
        if (source is null)
        { return; }
        if (source.Succeeded != (source.Archive is not null))
        { throw new InvalidDataException("Invalid unit asset read outcome"); }
        if (source.Archive is { } bytes)
        {
            if (bytes.Count > ClassicAssetArchiveCodec.MaximumBytes)
            { throw new InvalidDataException("Recorded asset archive exceeds its limit"); }
            var archive = ClassicAssetArchiveCodec.Decode(bytes.ToArray());
            if (archive.Family("UNITS") is null)
            { throw new InvalidDataException("Expected recorded UNITS state"); }
        }
    }
}
