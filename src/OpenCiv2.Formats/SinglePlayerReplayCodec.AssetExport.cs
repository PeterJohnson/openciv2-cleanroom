using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public static long RuleAssetExportInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.RuleAssetExport export)
        {
            return 0;
        }

        var writer = new Writer(MaximumTapeBytes);
        WriteRuleAssetExport(writer, export, 4);
        return writer.Bytes().LongLength * 2;
    }
    private static void WriteRuleAssetExport(Writer w, SinglePlayerReplayInput.RuleAssetExport input, int maximumReads)
    {
        var request = input.Edit.Request;
        w.I32((int)request.Parent);
        w.U64(request.Revision);
        w.U64(request.Session);
        w.I32(request.Row);
        w.I32((int)request.Action);
        w.I32(request.Choice);
        w.Bool(input.Edit.Confirmed);
        ValidateRuleAssetTarget(input.Target);
        w.Bool(input.Target is not null);
        if (input.Target is { } target)
        { w.I32((int)target.Kind); w.I32(target.Cell); }
        WriteReceipt(w, input.Result.Receipt);
        OptionalBool(w, input.Result.Exported);
        ValidateRuleAssetSource(input.Source, input.Target);
        w.Bool(input.Source is not null);
        if (input.Source is { } source)
        {
            w.Bool(source.Succeeded);
            if (source.Archive is { } bytes)
            { w.Count(bytes.Count, ClassicAssetArchiveCodec.MaximumBytes); w.Raw(bytes.ToArray()); }
        }
        WriteRuleFileOutput(w, input.Output, maximumReads);
        w.Hash(input.WorldSha256);
        w.Hash(input.DraftSha256);
    }
    private static SinglePlayerReplayInput.RuleAssetExport ReadRuleAssetExport(ref Reader r, int maximumReads, bool connectedTerrain = false)
    {
        var request = new RuleAssetRequest((RuleAssetParent)r.I32(), r.U64(), r.U64(), r.I32(), (RuleAssetAction)r.I32(), r.I32());
        bool confirmed = r.Bool();
        ClassicAssetTarget? target = r.Bool() ? new((ClassicAssetKind)r.I32(), r.I32()) : null;
        ValidateRuleAssetTarget(target);
        var result = new RuleAssetExportResult(ReadReceipt(ref r), OptionalBool(ref r));
        AssetArchiveRead? source = null;
        if (r.Bool())
        {
            bool succeeded = r.Bool();
            source = new(succeeded, succeeded ? new(r.Raw(r.Count(ClassicAssetArchiveCodec.MaximumBytes)).ToArray()) : null);
        }
        ValidateRuleAssetSource(source, target);
        return new(new(request, confirmed), target, result, source, ReadRuleFileOutput(ref r, maximumReads), r.Hash(), r.Hash(), connectedTerrain);
    }
}
