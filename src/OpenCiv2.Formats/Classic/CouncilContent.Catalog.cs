using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Formats.Classic;

public static partial class ClassicCouncilContent
{
    /// <summary>Admit captured classic dialogue for the shared session selector. This
    /// retains original era/frame operands and optionally binds captured era movies.</summary>
    public static NativeCouncilCatalog Prepare(TextReader reader, string locale, Func<CouncilEra, ResolvedResource?>? video = null)
    {
        string[] videos = ["classic.council.early", "classic.council.middle", "classic.council.late"];
        var compiled = ReadCatalog(reader, locale, videos);
        byte[] bytes = Encoding.UTF8.GetBytes(compiled.Document.GetRawText());
        string hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var file = new ResolvedFile(new("classic.council", "1", hash),
            new("council.compiled.json", "classic-council/1", hash), new(bytes));
        return NativeCouncilContent.Load(new(file, JsonNode.Parse(bytes)!), locale, (field, advisor, nullable) =>
        {
            string? caption = nullable && field.At("caption").Value is null ? null : field.At("caption").Text(false);
            ClassicCouncilFrames? frames = null;
            if (field.Has("clip"))
            {
                var clip = field.At("clip");
                clip.Fields(["resource", "startFrame", "endFrame"]);
                int era = Array.IndexOf(videos, clip.At("resource").Id());
                if (era < 0)
                { clip.Error("Unknown classic council era"); }
                frames = new((CouncilEra)era, clip.At("startFrame").Integer(), clip.At("endFrame").Integer());
            }
            var movie = frames is null ? null : video?.Invoke(frames.Era);
            return new(advisor, caption, movie is null ? null : new(movie, frames!.StartFrame, frames.EndFrame)) { ClassicFrames = frames };
        });
    }
}
