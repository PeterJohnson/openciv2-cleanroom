using System.Text.Json;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats.Content;

public sealed record NativeEventDefinition(string Id, EventInput Input, ResolvedResource? Sound);
public sealed record NativeEventCatalog(OwnedList<NativeEventDefinition> Events, ResolvedFile Source)
{
    public OwnedList<EventInput> Inputs => new(Events.Select(e => e.Input));
}

/// <summary>Native content §8 / S02: fresh definitions, not saved event continuations.
/// Admission does not mutate a world. Names and resource ownership are captured at binding.
/// The scenario owner installs Inputs only for fresh definitions; ordinary resume retains F06 state.</summary>
public static class NativeEventContent
{
    public static NativeEventCatalog Load(ResolvedPack pack, RuleDefinitions rules, OwnedList<string> civilizationNames)
    {
        if (civilizationNames.Count != EntityLimits.Civilizations)
        {
            throw new ArgumentException("Event binding requires all eight current civilization names", nameof(civilizationNames));
        }
        if (!pack.Components.TryGetValue("events", out var document))
        {
            throw new ContentException("invalid-content", "events", "missing selected component");
        }
        var root = new ContentReader(document.Read(), "events");
        root.Fields(["format", "events"], true);
        root.At("format").Constant("openciv2-events/1");
        var rows = root.At("events");
        var classicUnits = new Lazy<RuleDefinitions>(() => NativeRules.Load(pack).Input.Definitions);
        HashSet<string> ids = new(StringComparer.Ordinal);
        List<NativeEventDefinition> entries = [];
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            row.Fields(["id", "trigger", "once", "actions"]);
            string id = row.At("id").Id();
            if (!ids.Add(id))
            {
                row.At("id").Error("duplicate event identity");
            }
            var binding = new Binding(rules, civilizationNames, pack.Resources, pack.Compatibility, classicUnits);
            binding.Values.Actions.JustOnce = Boolean(row.At("once"));
            binding.Trigger(row.At("trigger"));
            binding.Actions(row.At("actions"));
            entries.Add(new(id, new(binding.Values, new(binding.Strings)), binding.Sound));
        }
        return new(new(entries), document.File);
    }

    private static bool Boolean(ContentReader field)
    {
        if (field.Value?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
        {
            field.Error("expected Boolean");
        }
        return field.Value!.GetValue<bool>();
    }

    private sealed class Binding(RuleDefinitions rules, OwnedList<string> names, OwnedList<ResolvedResource> resources,
        ResolvedDocument? compatibility, Lazy<RuleDefinitions> classicUnits)
    {
        public EventValues Values;
        public string?[] Strings { get; } = new string?[Event.StringCount];
        public ResolvedResource? Sound { get; private set; }

        private int Civilization(ContentReader field, int? text = null)
        {
            int value;
            string name;
            if (field.Has("civilizationSlot"))
            {
                field.Fields(["civilizationSlot"]);
                value = field.At("civilizationSlot").Integer(0, 7);
                name = names[value];
            }
            else
            {
                field.Fields(["special"]);
                (value, name) = field.At("special").Text() switch
                {
                    "anybody" => (-2, "Anybody"),
                    "trigger-attacker" => (-3, "TriggerAttacker"),
                    "trigger-defender" => (-4, "TriggerDefender"),
                    _ => throw new ContentException("invalid-content", field.Path, "unknown civilization selector")
                };
            }
            if (text is { } index)
            {
                Strings[index] = name;
            }
            return value;
        }

        private static int Reference(ContentReader field, IEnumerable<RuleName> definitions, int? canonical = null)
        {
            string id = field.Id();
            var catalog = definitions.ToArray();
            var matches = catalog.Select((definition, index) => (definition, index))
                .Where(pair => pair.definition.Id == id).ToArray();
            if (canonical is { } slot)
            {
                if (slot >= catalog.Length || matches.Any(pair => pair.index != slot))
                { field.Error("canonical advance identity conflicts with installed definitions"); }
                return slot;
            }
            if (matches.Length != 1)
            {
                field.Error("rule identity must resolve to one installed definition");
            }
            return matches[0].index;
        }

        // The registered profile's government advances keep their fixed meanings
        // with classic (unnamed), localized or custom-ID rule catalogs.
        private int Advance(ContentReader field) => Reference(field,
            rules.Advances.Select(a => a.Identity), NativeRules.CanonicalAdvance(field.Id()));

        private int Unit(ContentReader field, int text, bool wildcard)
        {
            if (wildcard && field.Value?.GetValueKind() == JsonValueKind.Object)
            {
                field.Fields(["special"]);
                field.At("special").Constant("any-unit");
                Strings[text] = "AnyUnit";
                return -2;
            }
            string id = field.Id();
            int slot;
            if (rules.Units.Any(u => u.Identity.Id == id) || compatibility is null)
            { slot = Reference(field, rules.Units.Select(u => u.Identity)); }
            else
            {
                // Hybrid imports have no native IDs. Only an explicit, validated
                // compatibility mapping may identify their installed classic slot.
                var declared = classicUnits.Value;
                var mappings = new ContentReader(compatibility.Read(), "compatibility").At("ruleSlots").At("units");
                var matches = Enumerable.Range(0, mappings.ArraySize())
                    .Select(i => mappings.Element(i)).Where(row => row.At("id").Id() == id).ToArray();
                if (matches.Length != 1)
                { field.Error("unit identity requires an installed definition or one explicit classic mapping"); }
                slot = matches[0].At("slot").Integer(0, RuleLimits.UnitTypes - 1);
                if (declared.Units[slot].Identity.Id != id || slot >= rules.Units.Count || rules.Units[slot].Identity.Id.Length != 0)
                { field.Error("classic unit mapping conflicts with installed identity"); }
            }
            Strings[text] = rules.Units[slot].Identity.Name;
            return slot;
        }

        private static int Control(ContentReader field) => field.Text() switch
        {
            "human" => 1,
            "computer" => 2,
            "either" => 4,
            _ => throw new ContentException("invalid-content", field.Path, "unknown control class")
        };

        private static int NumberOr(ContentReader field, string sentinel, int value)
        {
            if (field.Value?.GetValueKind() != JsonValueKind.String)
            {
                return field.Integer(0);
            }
            field.Constant(sentinel);
            return value;
        }

        public void Trigger(ContentReader trigger)
        {
            string kind = trigger.At("type").Text();
            switch (kind)
            {
                case "unitKilled":
                    trigger.Fields(["type", "unit", "attacker", "defender"]);
                    Values.Trigger = EventTrigger.UnitKilled;
                    Values.UnitType = Unit(trigger.At("unit"), 0, false);
                    Values.WhoCiv = Civilization(trigger.At("attacker"), 2);
                    Values.WhomCiv = Civilization(trigger.At("defender"), 3);
                    break;
                case "cityTaken":
                    trigger.Fields(["type", "cityName", "attacker", "defender"]);
                    Values.Trigger = EventTrigger.CityTaken;
                    Strings[1] = trigger.At("cityName").Text(false);
                    Values.WhoCiv = Civilization(trigger.At("attacker"), 2);
                    Values.WhomCiv = Civilization(trigger.At("defender"), 3);
                    break;
                case "turn":
                    trigger.Fields(["type", "turn"]);
                    Values.Trigger = EventTrigger.Turn;
                    Values.Turn = NumberOr(trigger.At("turn"), "every", -1);
                    break;
                case "turnInterval":
                    trigger.Fields(["type", "interval"]);
                    Values.Trigger = EventTrigger.TurnInterval;
                    Values.Turn = trigger.At("interval").Integer(0);
                    break;
                case "randomTurn":
                    trigger.Fields(["type", "denominator"]);
                    Values.Trigger = EventTrigger.RandomTurn;
                    Values.Denominator = trigger.At("denominator").Integer(1, 1000);
                    break;
                case "negotiation":
                    trigger.Fields(["type", "talker", "talkerType", "listener", "listenerType"]);
                    Values.Trigger = EventTrigger.Negotiation;
                    Values.WhoCiv = Civilization(trigger.At("talker"), 2);
                    Values.WhomCiv = Civilization(trigger.At("listener"), 3);
                    Values.TalkerType = Control(trigger.At("talkerType"));
                    Values.ListenerType = Control(trigger.At("listenerType"));
                    Values.DenyNegotiation = true;
                    break;
                case "scenarioLoaded":
                    trigger.Fields(["type"]);
                    Values.Trigger = EventTrigger.ScenarioLoaded;
                    break;
                case "noSchism":
                    trigger.Fields(["type", "defender"]);
                    Values.Trigger = EventTrigger.NoSchism;
                    Values.WhomCiv = Civilization(trigger.At("defender"), 3);
                    break;
                case "receivedTechnology":
                    trigger.Fields(["type", "receiver", "technology"]);
                    Values.Trigger = EventTrigger.ReceivedTechnology;
                    Values.WhomCiv = Civilization(trigger.At("receiver"), 3);
                    Values.Technology = Advance(trigger.At("technology"));
                    break;
                default:
                    trigger.Error("unknown event trigger");
                    break;
            }
        }

        private static MapPoint Point(ContentReader field)
        {
            if (field.ArraySize() != 2)
            {
                field.Error("expected doubled-coordinate pair");
            }
            return new(field.Element(0).Integer(), field.Element(1).Integer());
        }

        private static Fixed4<MapPoint> Rectangle(ContentReader field)
        {
            if (field.ArraySize() != 4)
            {
                field.Error("expected four ordered corners");
            }
            Fixed4<MapPoint> result = default;
            for (int i = 0; i < 4; ++i)
            {
                result[i] = Point(field.Element(i));
            }
            return result;
        }

        public void Actions(ContentReader actions)
        {
            actions.Members([], ["playSound", "playMusic", "createUnit", "moveUnit", "changeTerrain", "makeAggression",
                "changeTreasury", "destroyCivilization", "grantTechnology", "showText", "suppressWonderMovies"]);
            // Parsing order does not execute actions. S02's dispatcher owns the fixed live order.
            foreach (string name in actions.Object().Select(p => p.Key).ToArray())
            {
                var action = actions.At(name);
                switch (name)
                {
                    case "playSound":
                        action.Fields(["sound"]);
                        string id = action.At("sound").Id();
                        Sound = resources.SingleOrDefault(r => r.Id == id && r.Kind == ResourceKind.Audio);
                        if (Sound is null)
                        {
                            action.Error("sound must resolve to a declared audio resource");
                        }
                        Strings[34] = Sound!.File.Receipt.Path;
                        Values.Actions.PlayWaveFile = true;
                        break;
                    case "playMusic":
                        action.Fields(["track"]);
                        Values.CdTrack = action.At("track").Integer(1);
                        Values.Actions.PlayCdTrack = true;
                        break;
                    case "createUnit":
                        action.Fields(["unit", "owner", "veteran", "homeCityName", "locations"]);
                        Values.CreateUnitType = Unit(action.At("unit"), 29, true);
                        Values.CreateOwnerCiv = Civilization(action.At("owner"), 28);
                        Values.CreateVeteran = Boolean(action.At("veteran"));
                        Strings[30] = action.At("homeCityName").Text(false);
                        var locations = action.At("locations");
                        Values.CreateLocationCount = locations.ArraySize();
                        if (Values.CreateLocationCount is < 1 or > 10)
                        {
                            locations.Error("creation requires one through ten ordered locations");
                        }
                        for (int i = 0; i < Values.CreateLocationCount; ++i)
                        {
                            Values.CreateLocations[i] = Point(locations.Element(i));
                        }
                        Values.Actions.CreateUnit = true;
                        break;
                    case "moveUnit":
                        action.Fields(["unit", "owner", "rectangle", "destination", "quantity"]);
                        Values.MoveUnitType = Unit(action.At("unit"), 25, true);
                        Values.MoveOwnerCiv = Civilization(action.At("owner"), 24);
                        Values.MoveRectangle = Rectangle(action.At("rectangle"));
                        Values.MoveTo = Point(action.At("destination"));
                        Values.MoveCount = NumberOr(action.At("quantity"), "all", -2);
                        Values.Actions.MoveUnit = true;
                        break;
                    case "changeTerrain":
                        action.Fields(["terrain", "rectangle"]);
                        Values.TerrainType = Reference(action.At("terrain"), rules.Terrain.Take(RuleLimits.BaseTerrains).Select(t => t.Identity));
                        Values.TerrainRectangle = Rectangle(action.At("rectangle"));
                        Values.Actions.ChangeTerrain = true;
                        break;
                    case "makeAggression":
                        action.Fields(["who", "whom"]);
                        Values.AggressionWhoCiv = Civilization(action.At("who"), 27);
                        Values.AggressionWhomCiv = Civilization(action.At("whom"), 26);
                        Values.Actions.MakeAggression = true;
                        break;
                    case "changeTreasury":
                        action.Fields(["receiver", "amount"]);
                        Values.MoneyReceiverCiv = Civilization(action.At("receiver"), 33);
                        Values.MoneyAmount = action.At("amount").Integer();
                        Values.Actions.ChangeMoney = true;
                        break;
                    case "destroyCivilization":
                        action.Fields(["whom"]);
                        Values.DestroyCiv = Civilization(action.At("whom"));
                        Values.Actions.DestroyCivilization = true;
                        break;
                    case "grantTechnology":
                        action.Fields(["receiver", "technology"]);
                        Values.GiveTechCiv = Civilization(action.At("receiver"));
                        Values.GiveTech = Advance(action.At("technology"));
                        Values.Actions.GiveTechnology = true;
                        break;
                    case "showText":
                        action.Fields(["lines"]);
                        var lines = action.At("lines");
                        if (lines.ArraySize() > 20)
                        {
                            lines.Error("at most twenty event text lines are supported");
                        }
                        for (int i = 0; i < lines.ArraySize(); ++i)
                        {
                            Strings[Event.TextBegin + i] = lines.Element(i).Text(false);
                        }
                        Values.Actions.Text = true;
                        break;
                    case "suppressWonderMovies":
                        if (!Boolean(action))
                        {
                            action.Error("omit disabled actions; suppression must be true");
                        }
                        Values.Actions.SuppressWonderMovies = true;
                        break;
                }
            }
        }
    }
}
