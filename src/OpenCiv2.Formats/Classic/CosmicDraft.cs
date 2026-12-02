using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Classic;

public sealed record CosmicRuleDescription(CosmicRuleParameter Parameter, string Text);
public sealed record ClassicCosmicDraft(CosmicRuleEditor Editor, OwnedList<CosmicRuleDescription> Descriptions)
{
    /// <summary>S04 §7/F03. Load unpublished defaults through the real F03 reader,
    /// preserving its resource selection/workspace effects without installing live values.
    /// DEBUG descriptions stop at a trimmed line shorter than three bytes or 22 rows.</summary>
    public static ClassicCosmicDraft Load(TextReader reader, TextCase comparison, CosmicRules live,
        string rulesFile = "RULES", string descriptionsFile = "DEBUG")
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(comparison);
        ArgumentNullException.ThrowIfNull(live);
        ArgumentException.ThrowIfNullOrEmpty(rulesFile);
        ArgumentException.ThrowIfNullOrEmpty(descriptionsFile);
        try
        {
            if (!reader.Open(rulesFile, "COSMIC"u8.ToArray()))
            { throw new InvalidDataException("Rules resource has no COSMIC section"); }
            var loader = new RuleLoader(reader, comparison);
            loader.Cosmic();
            var editor = new CosmicRuleEditor(live, loader.Snapshot().Definitions.Cosmic);
            if (!reader.Open(descriptionsFile, "EDITCOSMIC"u8.ToArray()))
            { throw new InvalidDataException("Debug resource has no EDITCOSMIC section"); }
            var descriptions = new List<CosmicRuleDescription>();
            while (descriptions.Count < CosmicConversion.Count)
            {
                // F03 clears the line and closes on EOF/read failure. Do not invent
                // descriptions or bypass that boundary with a second read.
                reader.NextLine();
                if (reader.Line.Length < 3)
                { break; }
                descriptions.Add(new(CosmicConversion.Parameters[descriptions.Count],
                    ClassicText.DecodeWindows1252(reader.Line, "EDITCOSMIC")));
            }
            reader.Close();
            return new(editor, new(descriptions));
        }
        finally { reader.Dispose(); }
    }
}
