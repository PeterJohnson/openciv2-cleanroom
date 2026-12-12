using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats.Content;

/// <summary>Re-author S03 definitions in collection order. Consumption and operation
/// cursors belong to continuations. Audio references retain their declared IDs.</summary>
public static class NativeEventExport
{
    public static OwnedList<byte> Encode(NativeEventSnapshot snapshot, RuleDefinitions rules)
    {
        if (snapshot.EditedSounds is not { } sounds || sounds.Count != snapshot.Events.Count)
        { throw new InvalidDataException("Select a sound binding for each edited event."); }
        var rows = new JsonArray();
        for (int i = 0; i < snapshot.Events.Count; ++i)
        {
            var entry = snapshot.Events[i];
            var v = entry.State.Values;
            var strings = entry.State.Strings;
            ContentException Invalid(string detail) => new("unsupported-native-event", entry.Id, detail);
            JsonNode Unit(int slot) => slot == -2 ? new JsonObject { ["special"] = "any-unit" }
                : (uint)slot < rules.Units.Count ? JsonValue.Create(rules.Units[slot].Identity.Id)! : throw Invalid("Unknown unit");
            string Advance(int slot) => (uint)slot < rules.Advances.Count ? rules.Advances[slot].Identity.Id : throw Invalid("Unknown advance");
            JsonObject Civ(int slot) => slot is >= 0 and < 8 ? new() { ["civilizationSlot"] = slot }
                : new() { ["special"] = slot switch { -2 => "anybody", -3 => "trigger-attacker", -4 => "trigger-defender", _ => throw Invalid("Unknown civilization") } };
            string Control(int code) => code switch { 1 => "human", 2 => "computer", 4 => "either", _ => throw Invalid("Unknown control type") };
            var trigger = v.Trigger switch
            {
                EventTrigger.UnitKilled => new JsonObject { ["type"] = "unitKilled", ["unit"] = Unit(v.UnitType), ["attacker"] = Civ(v.WhoCiv), ["defender"] = Civ(v.WhomCiv) },
                EventTrigger.CityTaken => new JsonObject { ["type"] = "cityTaken", ["cityName"] = strings[1], ["attacker"] = Civ(v.WhoCiv), ["defender"] = Civ(v.WhomCiv) },
                EventTrigger.Turn => new JsonObject { ["type"] = "turn", ["turn"] = v.Turn == -1 ? JsonValue.Create("every") : JsonValue.Create(v.Turn) },
                EventTrigger.TurnInterval => new JsonObject { ["type"] = "turnInterval", ["interval"] = v.Turn },
                EventTrigger.RandomTurn => new JsonObject { ["type"] = "randomTurn", ["denominator"] = v.Denominator },
                EventTrigger.ScenarioLoaded => new JsonObject { ["type"] = "scenarioLoaded" },
                EventTrigger.Negotiation => new JsonObject { ["type"] = "negotiation", ["talker"] = Civ(v.WhoCiv), ["talkerType"] = Control(v.TalkerType), ["listener"] = Civ(v.WhomCiv), ["listenerType"] = Control(v.ListenerType) },
                EventTrigger.NoSchism => new JsonObject { ["type"] = "noSchism", ["defender"] = Civ(v.WhomCiv) },
                EventTrigger.ReceivedTechnology => new JsonObject { ["type"] = "receivedTechnology", ["receiver"] = Civ(v.WhomCiv), ["technology"] = Advance(v.Technology) },
                _ => throw Invalid("Unknown trigger")
            };
            var a = v.Actions;
            var actions = new JsonObject();
            if (a.PlayWaveFile)
            { actions["playSound"] = new JsonObject { ["sound"] = sounds[i] ?? throw Invalid("Select declared package audio instead of an external wave file.") }; }
            if (a.PlayCdTrack)
            { actions["playMusic"] = new JsonObject { ["track"] = v.CdTrack }; }
            if (a.CreateUnit)
            {
                if (v.CreateLocationCount is < 1 or > 10)
                {
                    throw Invalid("Expected one to ten creation locations");
                }

                var locations = new JsonArray();
                for (int j = 0; j < v.CreateLocationCount; ++j)
                {
                    locations.Add((JsonNode)Point(v.CreateLocations[j]));
                }

                actions["createUnit"] = new JsonObject
                {
                    ["unit"] = Unit(v.CreateUnitType),
                    ["owner"] = Civ(v.CreateOwnerCiv),
                    ["veteran"] = v.CreateVeteran,
                    ["homeCityName"] = strings[30],
                    ["locations"] = locations
                };
            }
            if (a.MoveUnit)
            {
                actions["moveUnit"] = new JsonObject
                {
                    ["unit"] = Unit(v.MoveUnitType),
                    ["owner"] = Civ(v.MoveOwnerCiv),
                    ["rectangle"] = Rectangle(v.MoveRectangle),
                    ["destination"] = Point(v.MoveTo),
                    ["quantity"] = v.MoveCount == -2 ? JsonValue.Create("all") : JsonValue.Create(v.MoveCount)
                };
            }

            if (a.ChangeTerrain)
            {
                if ((uint)v.TerrainType >= RuleLimits.BaseTerrains)
                {
                    throw Invalid("Unknown terrain");
                }

                actions["changeTerrain"] = new JsonObject { ["terrain"] = rules.Terrain[v.TerrainType].Identity.Id, ["rectangle"] = Rectangle(v.TerrainRectangle) };
            }
            if (a.MakeAggression)
            {
                actions["makeAggression"] = new JsonObject { ["who"] = Civ(v.AggressionWhoCiv), ["whom"] = Civ(v.AggressionWhomCiv) };
            }

            if (a.ChangeMoney)
            {
                actions["changeTreasury"] = new JsonObject { ["receiver"] = Civ(v.MoneyReceiverCiv), ["amount"] = v.MoneyAmount };
            }

            if (a.DestroyCivilization)
            {
                actions["destroyCivilization"] = new JsonObject { ["whom"] = Civ(v.DestroyCiv) };
            }

            if (a.GiveTechnology)
            {
                actions["grantTechnology"] = new JsonObject { ["receiver"] = Civ(v.GiveTechCiv), ["technology"] = Advance(v.GiveTech) };
            }

            if (a.Text)
            {
                var lines = new JsonArray();
                for (int j = 0; j < 20; ++j)
                {
                    if (strings[Event.TextBegin + j] is not { } text)
                    {
                        continue;
                    }

                    if (j != lines.Count)
                    {
                        throw Invalid("Remove gaps between event text lines before exporting.");
                    }

                    lines.Add((JsonNode)JsonValue.Create(text));
                }
                actions["showText"] = new JsonObject { ["lines"] = lines };
            }
            if (a.SuppressWonderMovies)
            {
                actions["suppressWonderMovies"] = true;
            }

            rows.Add((JsonNode)new JsonObject { ["id"] = entry.Id, ["trigger"] = trigger, ["once"] = a.JustOnce, ["actions"] = actions });
        }
        return new(ContentJson.CanonicalBytes(new JsonObject { ["format"] = "openciv2-events/1", ["events"] = rows }));
    }

    private static JsonArray Point(MapPoint p) => new(p.X, p.Y);
    private static JsonArray Rectangle(Fixed4<MapPoint> corners) => new(Point(corners[0]), Point(corners[1]), Point(corners[2]), Point(corners[3]));
}
