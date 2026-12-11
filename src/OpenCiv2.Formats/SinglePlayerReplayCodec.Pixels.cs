using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public static long PixelAssetInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.PixelAsset pixel)
        {
            return 0;
        }

        var writer = new Writer(MaximumTapeBytes);
        WritePixelAsset(writer, pixel);
        return writer.Bytes().LongLength * 2;
    }
    private static void WritePixelAsset(Writer w, SinglePlayerReplayInput.PixelAsset input)
    {
        var e = input.Edit;
        var r = e.Request;
        w.I32((int)r.Parent);
        w.U64(r.Revision);
        w.U64(r.Session);
        w.I32(r.Row);
        w.I32((int)r.Action);
        w.I32(r.Choice);
        w.Text(e.SourceSha256);
        w.I32(e.Width);
        w.I32(e.Height);
        w.U8(e.Key);
        w.Bool(e.Pixels is not null);
        if (e.Pixels is { } pixels)
        { w.Count(pixels.Count, 640 * 480); w.Raw(pixels.ToArray()); }
        w.Bool(e.Palette is not null);
        if (e.Palette is { } palette)
        {
            w.Count(palette.Count, 256);
            foreach (uint value in palette)
            {
                w.U32(value);
            }
        }
        w.I32(e.Marker.X);
        w.I32(e.Marker.Y);
        w.Bool(e.Confirmed);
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
        w.Bool(input.PublishedSha256 is not null);
        if (input.PublishedSha256 is { } hash)
        {
            w.Hash(hash);
        }

        // Scenario BMP, scenario GIF, home GIF: all three can be absent.
        WriteRuleFileOutput(w, input.Output, 3);
        w.Hash(input.WorldSha256);
        w.Hash(input.DraftSha256);
    }
    private static SinglePlayerReplayInput.PixelAsset ReadPixelAsset(ref Reader r, bool sampledKey, bool connectedTerrain = false)
    {
        var request = new RuleAssetRequest((RuleAssetParent)r.I32(), r.U64(), r.U64(), r.I32(), (RuleAssetAction)r.I32(), r.I32());
        string identity = r.Text();
        int width = r.I32(), height = r.I32();
        byte key = r.U8();
        var pixels = r.Bool() ? new OwnedList<byte>(r.Raw(r.Count(640 * 480)).ToArray()) : null;
        OwnedList<uint>? palette = null;
        if (r.Bool())
        { uint[] values = new uint[r.Count(256)]; for (int i = 0; i < values.Length; i++) { values[i] = r.U32(); } palette = new(values); }
        PixelAssetMarker marker = new(r.I32(), r.I32());
        bool confirmed = r.Bool();
        ClassicAssetTarget? target = r.Bool() ? new((ClassicAssetKind)r.I32(), r.I32()) : null;
        ValidateRuleAssetTarget(target);
        var result = new PixelAssetResult(ReadReceipt(ref r), OptionalBool(ref r));
        AssetArchiveRead? source = null;
        if (r.Bool())
        { bool succeeded = r.Bool(); source = new(succeeded, succeeded ? new(r.Raw(r.Count(ClassicAssetArchiveCodec.MaximumBytes)).ToArray()) : null); }
        ValidateRuleAssetSource(source, target);
        return new(new(request, identity, width, height, key, pixels, palette, marker, confirmed), target, result, source,
            r.Bool() ? r.Hash() : null, ReadRuleFileOutput(ref r, 3), r.Hash(), r.Hash(), sampledKey, connectedTerrain);
    }
}
