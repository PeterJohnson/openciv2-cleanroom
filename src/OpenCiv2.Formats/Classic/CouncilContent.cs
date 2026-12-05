using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Formats.Classic;

public sealed record ClassicCouncilSource(CouncilEra Era, CouncilAdvisor Advisor, int Opinion, string Path);
public sealed record ClassicCouncilDefinition(ClassicCouncilSource Source, JsonElement Opinion);
public sealed record ClassicCouncilCatalog(JsonElement Document, OwnedList<ClassicCouncilSource> Sources);

/// <summary>P09 §4 and native content Appendix C. Resolve F03 sections and compile
/// classic cursor/acceptance paths to an acyclic native graph without drawing choices.
/// Unknown retained-category syntax and excessive resources reject before publication.</summary>
public static partial class ClassicCouncilContent
{
    public static ClassicCouncilDefinition? Read(TextReader reader, CouncilEra era, CouncilAdvisor advisor, int opinion, string videoResource)
    {
        _ = CouncilContentNames.Era(era);
        _ = CouncilContentNames.Opinion(advisor, opinion);
        _ = new ContentReader(JsonValue.Create(videoResource), "council/video").Id();
        string file = "COUNCIL" + ((int)era).ToString(CultureInfo.InvariantCulture);
        string key = "MSTFA"[(int)advisor] + opinion.ToString(CultureInfo.InvariantCulture);
        try
        {
            if (!reader.Open(file, Encoding.ASCII.GetBytes(key)))
            {
                return null;
            }

            string source = reader.SourcePath;
            var compiler = new Compiler(reader, source + "/" + key, videoResource);
            var result = compiler.Compile(advisor, opinion);
            using var document = JsonDocument.Parse(result.ToJsonString());
            return new(new(era, advisor, opinion, source), document.RootElement.Clone());
        }
        finally { reader.Close(); }
    }

    /// <summary>Complete native catalog. Anarchy has no required classic text lookup;
    /// its optional authored presentation is separate from these three council files.</summary>
    public static ClassicCouncilCatalog ReadCatalog(TextReader reader, string locale, IReadOnlyList<string> videos)
    {
        ArgumentException.ThrowIfNullOrEmpty(locale);
        if (videos.Count != 3)
        {
            throw new ArgumentException("Council requires three era video identities", nameof(videos));
        }

        var eras = new JsonArray();
        List<ClassicCouncilSource> sources = [];
        foreach (var era in Enum.GetValues<CouncilEra>())
        {
            var opinions = new JsonArray();
            foreach (var advisor in Enum.GetValues<CouncilAdvisor>())
            {
                for (int opinion = 1; opinion <= CouncilContentNames.OpinionCount(advisor); ++opinion)
                {
                    var result = Read(reader, era, advisor, opinion, videos[(int)era])
                        ?? throw new ContentException("invalid-content", "COUNCIL" + (int)era, "missing council opinion " + CouncilContentNames.Advisor(advisor) + "/" + CouncilContentNames.Opinion(advisor, opinion));
                    sources.Add(result.Source);
                    opinions.Add(JsonNode.Parse(result.Opinion.GetRawText()));
                }
            }
            eras.Add((JsonNode)new JsonObject { ["era"] = CouncilContentNames.Era(era), ["opinions"] = opinions });
        }
        var root = new JsonObject { ["format"] = "openciv2-council/1", ["locale"] = locale, ["eras"] = eras, ["anarchy"] = new JsonObject { ["caption"] = null } };
        using var document = JsonDocument.Parse(root.ToJsonString());
        return new(document.RootElement.Clone(), new(sources));
    }

    private readonly record struct Position(int Line, int Cursor, bool Accepted, int Heard, ulong Opinions);
    private sealed record Pending(Position Position, byte Kind, CouncilAdvisor Advisor, int? Opinion, int Tenths, JsonObject? Chapter);
    private sealed class Compiler(TextReader source, string location, string video)
    {
        private const int MaximumBytes = 16 * 1024 * 1024;
        private const int MaximumStates = 65536;
        private const int MaximumTransitions = 4 * 1024 * 1024;
        private readonly List<byte[]> lines = [];
        private readonly TextWorkspace workspace = new();
        private readonly Dictionary<Position, string> positions = [];
        private readonly Queue<(string Id, Pending Value)> pending = [];
        private readonly Dictionary<string, JsonObject> nodes = new(StringComparer.Ordinal) { ["end"] = new() { ["kind"] = "end" } };
        private int bytes, transitions, states;
        private TextReader Tokens => new(workspace, new("", "", ""), new((_, _) => new()), TextCase.Ascii);
        private ContentException Invalid(string message) => new("invalid-content", location, message);
        private void Budget()
        {
            if (++transitions > MaximumTransitions)
            {
                throw new ContentException("resource-limit", location, "council conversion exceeds its transition budget");
            }
        }
        private byte[] Line(int index)
        {
            while (lines.Count <= index)
            {
                if (!source.NextLine())
                {
                    throw Invalid("council continuation has no successful terminator");
                }

                byte[] line = source.Line.ToArray();
                bytes += line.Length + 1;
                if (bytes > MaximumBytes)
                {
                    throw new ContentException("resource-limit", location, "council section scan exceeds 16 MiB");
                }

                lines.Add(line);
            }
            return lines[index];
        }
        private TextReader At(int line, int cursor)
        {
            var bytes = Line(line);
            bytes.CopyTo(workspace.Buffer, 0);
            workspace.Buffer[bytes.Length] = 0;
            workspace.BackedBytes = bytes.Length + 1;
            workspace.Cursor = cursor;
            return Tokens;
        }
        private JsonObject Chapter(TextReader tokens, bool response)
        {
            int start = tokens.NextInteger(), end = tokens.NextInteger();
            var remainder = TextReader.Trim(workspace.BackedString(workspace.Cursor!.Value));
            string? caption = response && !remainder.IsEmpty && remainder[0] == '*' ? null : ClassicText.DecodeWindows1252(remainder, location);
            return new() { ["caption"] = caption, ["clip"] = new JsonObject { ["resource"] = video, ["startFrame"] = start, ["endFrame"] = end } };
        }
        private static Position Next(Position position, bool accepted) => position with { Line = position.Line + 1, Cursor = 0, Accepted = accepted };
        private static int Domain(Position p, CouncilAdvisor advisor) => (int)((p.Opinions >> (7 * (int)advisor)) & 127);
        private static Position Domain(Position p, CouncilAdvisor advisor, int domain)
        {
            int shift = 7 * (int)advisor;
            return p with { Opinions = (p.Opinions & ~(127UL << shift)) | ((ulong)domain << shift) };
        }
        private static string Id(Position p) => string.Create(CultureInfo.InvariantCulture, $"line{p.Line}.cursor{p.Cursor}.accepted{(p.Accepted ? 1 : 0)}.heard{p.Heard}.opinions{p.Opinions:x}");

        // Normalize deterministic cursor directives before interning a real response/chance.
        // Domain constraints make unreachable rejection branches safe without decoding them.
        private string Intern(Position position)
        {
            List<Position> aliases = [];
            string result;
            for (; ; )
            {
                Budget();
                if (BitOperations.PopCount((uint)position.Heard) >= 2)
                { result = "end"; break; }
                if (positions.TryGetValue(position, out result!))
                {
                    break;
                }

                aliases.Add(position);
                var tokens = At(position.Line, position.Cursor);
                byte[] token = tokens.NextToken();
                if (token.Length == 0)
                {
                    throw Invalid("empty council token requires unsupported retained-category state");
                }

                byte initial = token[0] is >= (byte)'a' and <= (byte)'z' ? (byte)(token[0] - 32) : token[0];
                if (initial == 'E')
                { result = "end"; break; }
                if (initial == ';')
                { position = Next(position, position.Accepted); continue; }
                if (initial == '#')
                { position = position.Accepted ? position with { Cursor = workspace.Cursor!.Value } : Next(position, false); continue; }
                Pending item;
                if (initial == 'R')
                {
                    int threshold = TextReader.ParseDecimal(token.AsSpan(1));
                    int tenths = (int)Math.Clamp(10L - threshold, 0, 10);
                    item = new(position with { Cursor = workspace.Cursor!.Value }, initial, default, null, tenths, null);
                }
                else
                {
                    int category = initial switch { (byte)'M' => 0, (byte)'S' => 1, (byte)'T' => 2, (byte)'F' => 3, (byte)'A' => 4, _ => -1 };
                    if (category < 0)
                    {
                        throw Invalid("unrecognized council category requires unsupported retained-category state");
                    }

                    var advisor = (CouncilAdvisor)category;
                    if ((position.Heard & (1 << category)) != 0)
                    { position = Next(position, false); continue; }
                    int? opinion = token.Length == 1 ? null : TextReader.ParseDecimal(token.AsSpan(1));
                    if (opinion is { } number && (number < 1 || number > CouncilContentNames.OpinionCount(advisor) || (Domain(position, advisor) & (1 << (number - 1))) == 0))
                    { position = Next(position, false); continue; }
                    item = new(position, initial, advisor, opinion, 0, Chapter(tokens, true));
                }
                result = Id(position);
                if (++states > MaximumStates)
                {
                    throw new ContentException("resource-limit", location, "council conversion exceeds 65536 response/chance states");
                }

                pending.Enqueue((result, item));
                break;
            }
            foreach (var alias in aliases)
            {
                positions[alias] = result;
            }

            return result;
        }
        public JsonObject Compile(CouncilAdvisor advisor, int opinion)
        {
            var opening = Chapter(At(0, 0), false);
            ulong domains = 0;
            foreach (var category in Enum.GetValues<CouncilAdvisor>())
            { domains |= (ulong)((1 << CouncilContentNames.OpinionCount(category)) - 1) << (7 * (int)category); }
            var initial = Domain(new(1, 0, true, 0, domains), advisor, 1 << (opinion - 1));
            string start = Intern(initial);
            while (pending.TryDequeue(out var work))
            {
                var item = work.Value;
                var p = item.Position;
                if (item.Kind == 'R')
                {
                    nodes.Add(work.Id, new()
                    {
                        ["kind"] = "chance",
                        ["probability"] = new JsonObject { ["numerator"] = item.Tenths, ["denominator"] = 10 },
                        ["onSuccess"] = item.Tenths == 0 ? "end" : Intern(p),
                        ["onFailure"] = item.Tenths == 10 ? "end" : Intern(Next(p, false))
                    });
                }
                else
                {
                    var included = Next(p, true) with { Heard = p.Heard | (1 << (int)item.Advisor) };
                    var skipped = Next(p, false);
                    int remaining = 0;
                    if (item.Opinion is { } expected)
                    {
                        included = Domain(included, item.Advisor, 1 << (expected - 1));
                        remaining = Domain(p, item.Advisor) & ~(1 << (expected - 1));
                        skipped = Domain(skipped, item.Advisor, remaining);
                    }
                    var node = item.Chapter!;
                    node["kind"] = "response";
                    node["advisor"] = CouncilContentNames.Advisor(item.Advisor);
                    node["opinion"] = item.Opinion is { } required ? CouncilContentNames.Opinion(item.Advisor, required) : null;
                    node["whenIncluded"] = Intern(included);
                    node["whenSkipped"] = remaining == 0 ? "end" : Intern(skipped);
                    nodes.Add(work.Id, node);
                }
            }
            // The end sink can be unused when the third-chapter cap ends every path.
            HashSet<string> reachable = [];
            Stack<string> visit = new();
            visit.Push(start);
            while (visit.TryPop(out string? id))
            {
                if (!reachable.Add(id))
                {
                    continue;
                }

                var node = nodes[id];
                string kind = node["kind"]!.GetValue<string>();
                if (kind == "response")
                { visit.Push(node["whenIncluded"]!.GetValue<string>()); visit.Push(node["whenSkipped"]!.GetValue<string>()); }
                else if (kind == "chance")
                { visit.Push(node["onSuccess"]!.GetValue<string>()); visit.Push(node["onFailure"]!.GetValue<string>()); }
            }
            var graph = new JsonObject();
            foreach (string id in reachable.Order(StringComparer.Ordinal))
            {
                graph.Add(id, nodes[id]);
            }

            return new() { ["advisor"] = CouncilContentNames.Advisor(advisor), ["opinion"] = CouncilContentNames.Opinion(advisor, opinion), ["opening"] = opening, ["start"] = start, ["dialogue"] = graph };
        }
    }
}
