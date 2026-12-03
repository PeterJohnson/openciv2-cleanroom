using System.Text.Json.Nodes;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;

internal static partial class ContentCli
{
    private static int ConvertCouncil(string[] args)
    {
        const string usage = "Usage: oc2 content convert-council EARLY_SOURCE MIDDLE_SOURCE LATE_SOURCE CONTENT_MANIFEST NEW_OUTPUT VIDEO_EARLY VIDEO_MIDDLE VIDEO_LATE [--parent MANIFEST]... [--locale LOCALE]";
        if (args.Length < 8)
        {
            throw new ArgumentException(usage);
        }

        List<string> parents = [];
        string? locale = null;
        for (int i = 8; i < args.Length; ++i)
        {
            if (args[i] == "--parent" && i + 1 < args.Length)
            {
                parents.Add(args[++i]);
            }
            else if (args[i] == "--locale" && locale is null && i + 1 < args.Length)
            {
                locale = args[++i];
                if (locale.Length == 0)
                {
                    throw new ArgumentException("Locale must not be empty");
                }
            }
            else
            {
                throw new ArgumentException(usage);
            }
        }
        var report = new JsonObject { ["format"] = "openciv2-content-conversion/1" };
        int status = 0;
        try
        {
            string output = Path.GetFullPath(args[4]);
            NewOutput(output);
            string[] sources = args.Take(3).Select(Path.GetFullPath).ToArray();
            if (sources.Any(s => NativeFiles.CanonicalNewPath(s) == NativeFiles.CanonicalNewPath(output)))
            {
                throw new IOException("Conversion requires a new output distinct from every source");
            }

            var pack = ContentPacks.Resolve(Mount(args[3]), parents.Select(Mount).ToArray(), locale ?? "");
            var converted = ContentConversions.Council(sources.Select(ConversionSource).ToArray(), pack, args.Skip(5).Take(3).ToArray(), TextCase.Ascii);
            report = JsonNode.Parse(converted.Receipt.GetRawText())!.AsObject();
            report["output"]!["path"] = output.Replace(Path.DirectorySeparatorChar, '/');
            report["output"]!["published"] = false;
            NativeFiles.WriteNewFile(output, converted.Component.ToArray());
            report["output"]!["published"] = true;
            report["status"] = "converted";
        }
        catch (ContentException error)
        {
            status = error.Code == "source-error" ? 2 : error.Code == "invalid-json" ? 4 : 1;
            report["status"] = "rejected";
            report["code"] = error.Code;
            report["location"] = error.Location;
            report["message"] = error.Message;
        }
        catch (Exception error)
        { status = 2; report["status"] = "rejected"; report["code"] = "input-output-error"; report["message"] = error.Message; }
        Cli.Write(report.ToJsonString() + "\n");
        return status;
    }
}
