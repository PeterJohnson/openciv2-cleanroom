using System.Text.Json;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>Native S02 turn event bound to the authored encounter's real location
    /// and installed unit identity. Its treasury/text tail follows retained creation.</summary>
    public static (byte[] Save, string Events, RuleConversion Rules) DesktopScenarioCreationEvent(byte[] input, string rulesText, bool intelligence = false)
    {
        byte[] bytes = DesktopScenarioCreationEntry(input, rulesText, intelligence);
        var saved = ClassicFiles.DecodeStoredSave(bytes);
        int human = saved.Globals.SavedCurrentCiv;
        var unit = saved.Units.First(u => u.Token.Occupied && u.Owner.Value == human && u.X >= 0);
        var conversion = ContentConversions.Rules(new("authored/rules.txt", new(ClassicText.EncodeWindows1252(rulesText, "authored/rules.txt"))), TextCase.Ascii);
        var rules = ConvertedRules(conversion).Input.Definitions;
        string events = JsonSerializer.Serialize(new
        {
            format = "openciv2-events/1",
            events = new[] { new {
                id = "event.creation", trigger = new { type = "turn", turn = saved.Globals.Turn }, once = true,
                actions = new {
                    createUnit = new { unit = rules.Units[0].Identity.Id, owner = new { civilizationSlot = human },
                        veteran = true, homeCityName = "NONE", locations = new[] { new[] { (int)unit.X, (int)unit.Y } } },
                    changeTreasury = new { receiver = new { civilizationSlot = human }, amount = 31 },
                    showText = new { lines = new[] { "Creation event tail 世界" } }
                }
            } }
        });
        return (bytes, events, conversion);
    }

    /// <summary>Authored S02/U01/W03 first-contact encounter for desktop checkpoint
    /// qualification. Creating a unit on the sole human army's tile meets the adjacent rival.</summary>
    public static byte[] DesktopScenarioCreationEntry(byte[] input, string rulesText, bool intelligence = false)
    {
        var text = new ClassicTextInput(); text.Files["scenario/RULES.TXT"] = rulesText;
        using var reader = text.Reader();
        var rules = Installed(new RuleLoader(reader, TextCase.Ascii).Load("RULES"));
        var saved = ClassicFiles.DecodeStoredSave(DesktopScenarioEntry(DesktopConquestGame(input, true)));
        int human = saved.Globals.SavedCurrentCiv;
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Globals = saved.Globals with { Turn = 10, RevealMap = 0 },
            Names = new(saved.Names.Select((names, c) =>
            {
                if (c != human) { return names; }
                var plural = new byte[24];
                ClassicText.EncodeField(rules.Leaders[saved.Civilizations[c].Tribe].Plural.Text).CopyTo(plural, 0);
                return names with { Tribe = new(plural) };
            })),
            Civilizations = new(saved.Civilizations.Select((stored, c) =>
            {
                var live = StateConversion.ToLive(stored);
                live.Treaties = default;
                for (int other = 0; other < 8; ++other)
                {
                    live.LastContactTurn[other] = -1;
                    // V05 admits intelligence through a pre-existing embassy even
                    // when this imported encounter has not established contact.
                    if (intelligence && c == human && other > 0 && other != human)
                    { live.Treaties[other].Embassy = true; }
                }
                return StateConversion.PreserveOpaque(StateConversion.ToStored(live), stored);
            }))
        });
    }
}
