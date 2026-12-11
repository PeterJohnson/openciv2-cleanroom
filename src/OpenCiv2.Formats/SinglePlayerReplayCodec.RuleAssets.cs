using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public static long RuleAssetInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.RuleAssetImport asset)
        { return 0; }
        var writer = new Writer(MaximumTapeBytes);
        WriteRuleAsset(writer, asset);
        return writer.Bytes().LongLength * 2;
    }
    private static void WriteRuleAsset(Writer w, SinglePlayerReplayInput.RuleAssetImport input)
    {
        var edit = input.Edit;
        var request = edit.Request;
        w.I32((int)request.Parent);
        w.U64(request.Revision);
        w.U64(request.Session);
        w.I32(request.Row);
        w.I32((int)request.Action);
        w.I32(request.Choice);
        w.Text(edit.Path);
        w.Bool(edit.Confirmed);
        w.Bool(edit.Image is not null);
        if (edit.Image is { } image)
        { w.Count(image.Count, ClassicAssetImport.MaximumBytes); w.Raw(image.ToArray()); }
        ValidateRuleAssetTarget(input.Target);
        w.Bool(input.Target is not null);
        if (input.Target is { } target)
        { w.I32((int)target.Kind); w.I32(target.Cell); }
        WriteReceipt(w, input.Result.Receipt);
        w.I32(input.Result.Imported);
        ValidateRuleAssetSource(input.Source, input.Target);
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
    private static SinglePlayerReplayInput.RuleAssetImport ReadRuleAsset(ref Reader r, bool connectedTerrain = false)
    {
        var request = new RuleAssetRequest((RuleAssetParent)r.I32(), r.U64(), r.U64(), r.I32(), (RuleAssetAction)r.I32(), r.I32());
        string path = r.Text();
        bool confirmed = r.Bool();
        var image = r.Bool() ? new OwnedList<byte>(r.Raw(r.Count(ClassicAssetImport.MaximumBytes)).ToArray()) : null;
        ClassicAssetTarget? target = r.Bool() ? new((ClassicAssetKind)r.I32(), r.I32()) : null;
        ValidateRuleAssetTarget(target);
        var result = new RuleAssetImportResult(ReadReceipt(ref r), r.I32());
        AssetArchiveRead? source = null;
        if (r.Bool())
        {
            bool succeeded = r.Bool();
            source = new(succeeded, succeeded ? new(r.Raw(r.Count(ClassicAssetArchiveCodec.MaximumBytes)).ToArray()) : null);
        }
        ValidateRuleAssetSource(source, target);
        return new(new(request, path, image, confirmed), target, result, source,
            r.Bool() ? r.Hash() : null, r.Hash(), r.Hash(), connectedTerrain);
    }
    private static void ValidateRuleAssetTarget(ClassicAssetTarget? target)
    {
        if (target is { } value && (!Enum.IsDefined(value.Kind) || value.Cell < 0 || value.Cell >= ClassicAssetLayout.Count(value.Kind)))
        { throw new InvalidDataException("Invalid recorded asset target"); }
    }
    private static void ValidateRuleAssetSource(AssetArchiveRead? source, ClassicAssetTarget? target)
    {
        if (source is null)
        { return; }
        if (target is null || source.Succeeded != (source.Archive is not null))
        { throw new InvalidDataException("Invalid asset read outcome"); }
        if (source.Archive is { } bytes)
        {
            if (bytes.Count > ClassicAssetArchiveCodec.MaximumBytes)
            { throw new InvalidDataException("Recorded asset archive exceeds its limit"); }
            var archive = ClassicAssetArchiveCodec.Decode(bytes.ToArray());
            if (archive.Family(ClassicAssetLayout.SheetName(target.Value.Kind)) is null)
            { throw new InvalidDataException("Missing recorded asset sheet"); }
        }
    }
}
