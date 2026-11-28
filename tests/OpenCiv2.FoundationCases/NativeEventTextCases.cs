using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // OC2EST01 raw UTF-16 text pool, including distinct empty backings followed
    // by nonempty media names. Shared with the actual native/WASM Lua replay case.
    public static void NativeEventTextRestoration()
    {
        foreach (string last in new[] { "event.wav", "世界\0\ud800", "", "\udc00𝄞" })
        {
            for (int pass = 0; pass < 32; ++pass)
            {
                var source = new EventState { Loaded = true };
                var entry = source.Collection.Append();
                entry.SetString(4, new("世界 %STRING0"));
                entry.SetString(5, new(""));
                entry.SetString(33, new(""));
                entry.SetString(34, new(last));
                byte[] bytes = NativeEventStateCodec.Encode(source);
                var decoded = NativeEventStateCodec.Decode(bytes);
                Sequence(new[] { "世界 %STRING0", "", "", last }, decoded.Collection.Text);
                var target = new EventState(); decoded.Apply(target);
                Sequence(bytes, NativeEventStateCodec.Encode(target));
                var restored = target.Collection.At(0);
                Equal(last, restored.Strings[34].Value);
                var firstEmpty = restored.Strings[5]; firstEmpty.Value = "changed";
                Equal("", restored.Strings[33].Value); Equal(last, restored.Strings[34].Value);
                Equal(last, entry.Strings[34].Value);
            }
        }
    }
}
