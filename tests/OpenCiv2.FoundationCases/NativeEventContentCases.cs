using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Native content §8 / S02: independently authored definitions and actual mechanic integrations.
    private static RuleDefinitions NativeEventRules()
    {
        var rules = new RuleTables();
        for (int i = 0; i < rules.Units.Length; ++i) rules.Units[i] = rules.Units[i] with { Identity = new("unit." + i, "Unit" + i) };
        for (int i = 0; i < rules.Advances.Length; ++i) rules.Advances[i] = rules.Advances[i] with { Identity = new("advance." + i, "Advance" + i) };
        for (int i = 0; i < rules.Terrain.Length; ++i) rules.Terrain[i] = rules.Terrain[i] with { Identity = new("terrain." + i, "Terrain" + i) };
        return rules.Snapshot();
    }
    private static NativeEventCatalog NativeEvents(JsonArray events, RuleDefinitions? rules = null)
        => NativeEventContent.Load(NativeEventPack(events), rules ?? NativeEventRules(),
            new(Enumerable.Range(0, 8).Select(i => "Civ" + i)));

    private static ResolvedPack NativeEventPack(JsonArray events, string owner = "authored.root", byte[]? soundBytes = null)
    {
        var pack = new PackInput(owner);
        pack.Manifest["files"]!["events"] = pack.Source("events.json", new JsonObject
        { ["format"] = "openciv2-events/1", ["events"] = events.DeepClone() }.ToJsonString());
        var sound = pack.Source("event.wav", soundBytes ?? [1, 2, 3]); sound["id"] = "sound.event"; sound["kind"] = "audio";
        pack.Manifest["resources"] = new JsonArray(sound);
        return ContentPacks.Resolve(pack.Mount());
    }
    private static JsonObject NativeEventRow(string trigger, string actions = "{}", bool once = false) => new()
    {
        ["id"] = "event.authored",
        ["trigger"] = JsonNode.Parse(trigger),
        ["once"] = once,
        ["actions"] = JsonNode.Parse(actions)
    };

    private static void CheckEventExport(NativeEventCatalog catalog)
    {
        var snapshot = new NativeEventSnapshot(catalog.Source.Owner, catalog.Source.Receipt,
            new(catalog.Events.Select(e => new NativeSavedEvent(e.Id, e.Input))))
        { EditedSounds = new(catalog.Events.Select(e => e.Sound?.Id)) };
        var document = NativeEventExport.Encode(snapshot, NativeEventRules());
        var reopened = NativeEvents(JsonNode.Parse(document.ToArray())!["events"]!.AsArray());
        // Canonical JSON changes the owning manifest hash. Compare the definitions and audio themselves.
        Sequence(catalog.Inputs, reopened.Inputs);
        Sequence(catalog.Events.Select(e => (e.Id, e.Sound?.Id, e.Sound?.File.Receipt.Sha256)),
            reopened.Events.Select(e => (e.Id, e.Sound?.Id, e.Sound?.File.Receipt.Sha256)));
    }

    private static void NativeEventTriggers()
    {
        string[] triggers = [
            """{"type":"unitKilled","unit":"unit.61","attacker":{"special":"anybody"},"defender":{"special":"trigger-defender"}}""",
            """{"type":"cityTaken","cityName":"","attacker":{"civilizationSlot":0},"defender":{"civilizationSlot":7}}""",
            """{"type":"turn","turn":"every"}""", """{"type":"turnInterval","interval":0}""",
            """{"type":"randomTurn","denominator":1000}""",
            """{"type":"negotiation","talker":{"civilizationSlot":1},"listener":{"special":"anybody"},"talkerType":"human","listenerType":"either"}""",
            """{"type":"scenarioLoaded"}""", """{"type":"noSchism","defender":{"special":"trigger-attacker"}}""",
            """{"type":"receivedTechnology","receiver":{"special":"trigger-defender"},"technology":"advance.99"}"""
        ];
        string[] classic = [
            "UnitKilled\nUnit=Unit61\nAttacker=Anybody\nDefender=TriggerDefender",
            "CityTaken\nCity=\nAttacker=Civ0\nDefender=Civ7", "Turn\nTurn=Every", "TurnInterval\nInterval=0",
            "RandomTurn\nDenominator=1000", "Negotiation\nTalker=Civ1\nListener=Anybody\nTalkerType=Human\nListenerType=HumanOrComputer",
            "ScenarioLoaded", "NoSchism\nDefender=TriggerAttacker", "ReceivedTechnology\nReceiver=TriggerDefender\nTechnology=99"
        ];
        var rows = new JsonArray();
        for (int i = 0; i < triggers.Length; ++i)
        {
            var row = NativeEventRow(triggers[i]); row["id"] = "event." + i; rows.Add((JsonNode)row);
        }
        var native = NativeEvents(rows); Equal(9, native.Events.Count); Equal("events.json", native.Source.Receipt.Path);
        var text = ParseEvents(string.Join('\n', classic.Select(t => "@IF\n" + t + "\n@THEN\n@ENDIF")) + "\n@ENDEVENTS");
        Equal(true, text.Result.Success);
        for (int i = 0; i < triggers.Length; ++i)
        {
            Equal("event." + i, native.Events[i].Id);
            Equal(text.Events.At(i).Values, native.Inputs[i].Values);
            Sequence(text.Events.At(i).Strings.ToArray().Select(s => s.Present ? s.Value : null), native.Inputs[i].Strings);
            Equal(false, native.Inputs[i].Values.Actions.Consumed);
        }
        CheckEventExport(native);
        Equal(0, NativeEvents(new()).Events.Count);
    }

    private static void NativeEventCanonicalAdvances()
    {
        // Native content §§8/Appendix A and gameplay/governments: registered
        // identities retain fixed slots without native IDs in classic-loaded rules.
        foreach (var (id, slot) in new[] { ("monarchy", 54), ("communism", 15), ("fundamentalism", 31), ("republic", 71), ("democracy", 21) })
        {
            string key = "advance." + id;
            var row = NativeEventRow("""{"type":"receivedTechnology","receiver":{"civilizationSlot":1},"technology":"ID"}""".Replace("ID", key),
                """{"grantTechnology":{"receiver":{"civilizationSlot":2},"technology":"ID"}}""".Replace("ID", key));
            var definitions = NativeEventRules();
            foreach (bool classic in new[] { false, true })
            {
                var rules = definitions with
                {
                    Advances = new(definitions.Advances.Select(a => a with
                    { Identity = new(classic ? "" : a.Identity.Id, "同じ名前") }))
                };
                var entry = NativeEvents(new(row.DeepClone()), rules).Inputs[0];
                Equal(slot, entry.Values.Technology); Equal(slot, entry.Values.GiveTech);
            }
            var names = definitions.Advances.ToArray();
            names[slot] = names[slot] with { Identity = new(key, "Custom title") };
            Equal(slot, NativeEvents(new(row.DeepClone()), definitions with { Advances = new(names) }).Inputs[0].Values.GiveTech);
            // Reject both a duplicate and a sole claim at the wrong fixed index.
            names[0] = names[0] with { Identity = new(key, "Misplaced") };
            ContentError("invalid-content", () => NativeEvents(new(row.DeepClone()), definitions with { Advances = new(names) }));
            names[slot] = definitions.Advances[slot];
            ContentError("invalid-content", () => NativeEvents(new(row.DeepClone()), definitions with { Advances = new(names) }));
            ContentError("invalid-content", () => NativeEvents(new(row.DeepClone()), definitions with { Advances = new(names.Take(slot)) }));
        }
    }

    private static void NativeEventClassicUnitMappings()
    {
        var input = new RulesInput();
        var rules = Installed(input.Load().Input).Definitions.Snapshot();
        rules = rules with { Units = new(rules.Units.Select(u => u with { Identity = new("", "同じ名前") })) };
        var before = rules;
        NativeEventCatalog Load(RuleDefinitions? installed = null, Action<PackInput>? edit = null)
        {
            var pack = input.Pack();
            var row = NativeEventRow("""{"type":"unitKilled","unit":"units.authored.10","attacker":{"civilizationSlot":1},"defender":{"civilizationSlot":2}}""",
                """{"createUnit":{"unit":"units.authored.10","owner":{"civilizationSlot":1},"veteran":true,"homeCityName":"NONE","locations":[[4,2]]}}""");
            pack.Manifest["files"]!["events"] = pack.Source("events.json", new JsonObject
            { ["format"] = "openciv2-events/1", ["events"] = new JsonArray(row) }.ToJsonString());
            edit?.Invoke(pack);
            return NativeEventContent.Load(ContentPacks.Resolve(pack.Mount()), installed ?? rules,
                new(Enumerable.Range(0, 8).Select(i => "Civ" + i)));
        }
        var entry = Load().Inputs[0];
        Equal(10, entry.Values.UnitType); Equal(10, entry.Values.CreateUnitType);
        Equal("同じ名前", entry.Strings[0]); Equal("同じ名前", entry.Strings[29]); Equal(before, rules);
        input.Rules["units"] = new JsonArray(input.Rules["units"]!.AsArray().Reverse().Select(n => n!.DeepClone()).ToArray());
        input.Compatibility["ruleSlots"]!["units"] = new JsonArray(input.Compatibility["ruleSlots"]!["units"]!.AsArray().Reverse().Select(n => n!.DeepClone()).ToArray());
        Equal(10, Load().Inputs[0].Values.CreateUnitType);
        ContentError("invalid-content", () => Load(edit: pack => pack.Manifest["compatibility"] = null));
        var units = rules.Units.ToArray(); units[10] = units[10] with { Identity = new("different.id", "Same") };
        ContentError("invalid-content", () => Load(rules with { Units = new(units) }));
        ContentError("invalid-content", () => Load(rules with { Units = new(rules.Units.Take(10)) }));
        input.Compatibility["ruleSlots"]!["units"]![0]!["slot"] = 10;
        ContentError("invalid-content", () => Load());
    }

    private static void NativeEventActionPayloads()
    {
        var row = NativeEventRow("""{"type":"scenarioLoaded"}""", """
            {
              "suppressWonderMovies":true,
              "showText":{"lines":["Authored","","最後"]},
              "grantTechnology":{"receiver":{"special":"trigger-defender"},"technology":"advance.54"},
              "destroyCivilization":{"whom":{"civilizationSlot":7}},
              "changeTreasury":{"receiver":{"special":"trigger-attacker"},"amount":-2147483648},
              "makeAggression":{"who":{"civilizationSlot":1},"whom":{"civilizationSlot":2}},
              "changeTerrain":{"terrain":"terrain.1","rectangle":[[2,0],[8,0],[8,6],[2,6]]},
              "moveUnit":{"unit":{"special":"any-unit"},"owner":{"special":"anybody"},"rectangle":[[0,0],[10,0],[10,8],[0,8]],"destination":[6,4],"quantity":"all"},
              "createUnit":{"unit":"unit.10","owner":{"civilizationSlot":3},"veteran":true,"homeCityName":"NONE","locations":[[4,2],[6,4]]},
              "playMusic":{"track":2},"playSound":{"sound":"sound.event"}
            }
            """, true);
        var catalog = NativeEvents(new(row.DeepClone())); var e = catalog.Inputs[0]; var v = e.Values;
        CheckEventExport(catalog);
        Equal(true, v.Actions.JustOnce); Equal(false, v.Actions.Consumed);
        Equal(10, v.CreateUnitType); Equal(3, v.CreateOwnerCiv); Equal(true, v.CreateVeteran); Equal(2, v.CreateLocationCount);
        Equal(new MapPoint(4, 2), v.CreateLocations[0]); Equal(new MapPoint(6, 4), v.CreateLocations[1]); Equal(default(MapPoint), v.CreateLocations[2]);
        Equal(-2, v.MoveOwnerCiv); Equal(-2, v.MoveUnitType); Equal(-2, v.MoveCount); Equal(new MapPoint(6, 4), v.MoveTo);
        Equal(new MapPoint(0, 8), v.MoveRectangle[3]); Equal(new MapPoint(2, 6), v.TerrainRectangle[3]); Equal(1, v.TerrainType);
        Equal(1, v.AggressionWhoCiv); Equal(2, v.AggressionWhomCiv); Equal(-3, v.MoneyReceiverCiv); Equal(int.MinValue, v.MoneyAmount);
        Equal(7, v.DestroyCiv); Equal(54, v.GiveTech); Equal(-4, v.GiveTechCiv); Equal(2, v.CdTrack);
        var expected = new string?[35]; expected[4] = "Authored"; expected[5] = ""; expected[6] = "最後";
        expected[24] = "Anybody"; expected[25] = "AnyUnit"; expected[26] = "Civ2"; expected[27] = "Civ1";
        expected[28] = "Civ3"; expected[29] = "Unit10"; expected[30] = "NONE"; expected[33] = "TriggerAttacker"; expected[34] = "event.wav";
        Sequence(expected, e.Strings); Equal("sound.event", catalog.Events[0].Sound!.Id);
        Sequence(new byte[] { 1, 2, 3 }, catalog.Events[0].Sound!.File.Bytes);
        var events = new EventCollection(); events.Install(catalog.Inputs); List<ScenarioAction> order = [];
        Equal(1, ScenarioActions.Execute(events.At(0), (action, current) =>
        { Equal(false, current.Values.Actions.Consumed); order.Add(action); return 1; }));
        Sequence(Enum.GetValues<ScenarioAction>(), order); Equal(true, events.At(0).Values.Actions.Consumed);
        // Object order cannot change the input records or S02's dispatch order.
        row["actions"] = new JsonObject(row["actions"]!.AsObject().Reverse().Select(p => KeyValuePair.Create<string, JsonNode?>(p.Key, p.Value!.DeepClone())));
        Equal(e, NativeEvents(new(row.DeepClone())).Inputs[0]);
        events.At(0).Strings[4].Value = "Changed in world";
        Equal("Authored", catalog.Inputs[0].Strings[4]); // The catalog is owned, not live alias storage.
    }

    private static void NativeEventAdmission()
    {
        var valid = NativeEventRow("""{"type":"turn","turn":0}""");
        foreach (var mutate in new Action<JsonObject>[]
        {
            r => r["Consumed"] = false, r => r["once"] = 1, r => r["id"] = "bad id",
            r => r["trigger"]!["type"] = "none", r => r["trigger"]!["turn"] = -1,
            r => r["trigger"]!["who"] = 1,
            r => r["trigger"] = JsonNode.Parse("""{"type":"randomTurn","denominator":0}"""),
            r => r["trigger"] = JsonNode.Parse("""{"type":"randomTurn","denominator":1001}"""),
            r => r["trigger"] = JsonNode.Parse("""{"type":"unitKilled","unit":{"special":"any-unit"},"attacker":{"civilizationSlot":1},"defender":{"civilizationSlot":2}}"""),
            r => r["trigger"] = JsonNode.Parse("""{"type":"noSchism","defender":{"civilizationSlot":8}}"""),
            r => r["actions"] = JsonNode.Parse("""{"changeTreasury":{"receiver":{"special":"unknown"},"amount":1}}"""),
            r => r["actions"] = JsonNode.Parse("""{"changeTreasury":{"receiver":{"civilizationSlot":1,"special":"anybody"},"amount":1}}"""),
            r => r["actions"] = JsonNode.Parse("""{"grantTechnology":{"receiver":{"civilizationSlot":1},"technology":"advance.missing"}}"""),
            r => r["actions"] = JsonNode.Parse("""{"changeTerrain":{"terrain":"terrain.11","rectangle":[[0,0],[2,0],[2,2],[0,2]]}}"""),
            r => r["actions"] = JsonNode.Parse("""{"createUnit":{"unit":"unit.1","owner":{"civilizationSlot":1},"veteran":false,"homeCityName":"NONE","locations":[]}}"""),
            r => r["actions"] = JsonNode.Parse("""{"playSound":{"sound":"sound.missing"}}"""),
            r => r["actions"] = JsonNode.Parse("""{"playMusic":{"track":0}}"""),
            r => r["actions"] = JsonNode.Parse("""{"suppressWonderMovies":false}"""),
            r => r["actions"] = JsonNode.Parse("""{"changeTreasury":{"amount":1}}"""),
            r => r["actions"] = JsonNode.Parse("""{"playVideo":{}}"""),
            r => r["actions"] = new JsonObject { ["showText"] = new JsonObject { ["lines"] = new JsonArray(Enumerable.Repeat("line", 21).Select(s => (JsonNode)JsonValue.Create(s)!).ToArray()) } }
        })
        {
            var bad = valid.DeepClone().AsObject(); mutate(bad);
            ContentError("invalid-content", () => NativeEvents(new(bad)));
        }
        ContentError("invalid-content", () => NativeEvents(new(valid.DeepClone(), valid.DeepClone())));
        var fraction = valid.DeepClone().AsObject(); fraction["trigger"]!["turn"] = JsonNode.Parse("0.00000000000000000001");
        ContentError("invalid-integer", () => NativeEvents(new(fraction)));
        var existing = new EventCollection(); var before = existing.Append(); before.Values.Actions.Consumed = true;
        ContentError("invalid-content", () => existing.Install(NativeEvents(new(valid.DeepClone(), valid.DeepClone())).Inputs));
        Equal(1, existing.Count); Equal(true, ReferenceEquals(before, existing.At(0))); Equal(true, before.Values.Actions.Consumed);
    }

    private static void NativeEventMechanics()
    {
        foreach (string trigger in new[] { """{"type":"scenarioLoaded"}""", """{"type":"turn","turn":"every"}""",
            """{"type":"turnInterval","interval":0}""", """{"type":"randomTurn","denominator":1}""" })
        {
            var f = new EventFixture();
            var catalog = NativeEvents(new(NativeEventRow(trigger, """
                {"suppressWonderMovies":true,"showText":{"lines":["After treasury"]},
                 "changeTreasury":{"receiver":{"civilizationSlot":1},"amount":13}}
                """, true)));
            f.World.Events.Collection.Install(catalog.Inputs); var e = f.World.Events.Collection.At(0);
            int gold = f.World.Civilizations[1].Gold;
            ScenarioTriggers.Operation Begin() => e.Values.Trigger switch
            {
                EventTrigger.ScenarioLoaded => f.Triggers.BeginLoaded("native"),
                EventTrigger.Turn => f.Triggers.BeginTurn(17, "native"),
                EventTrigger.TurnInterval => f.Triggers.BeginInterval(17, "native"),
                _ => f.Triggers.BeginRandom("native")
            };
            using var op = Begin(); Equal(true, op.Resume() is ScenarioText);
            Equal(gold + 13, f.World.Civilizations[1].Gold); Equal(false, e.Values.Actions.Consumed); Equal(0, f.Suppressed);
            Equal(true, op.Resume() is ScenarioText); Equal(gold + 13, f.World.Civilizations[1].Gold);
            Equal(null, op.Resume(new(0))); Equal(1, op.Result); Equal(true, e.Values.Actions.Consumed); Equal(1, f.Suppressed);
            using var again = Begin(); Equal(null, again.Resume()); Equal(gold + 13, f.World.Civilizations[1].Gold);
            // The F06 record codec preserves consumption and live selectors, rather than reinstalling definitions.
            Equal(e.Values, StateConversion.ToLive(ClassicRecords.DecodeEventRecord(ClassicRecords.Encode(StateConversion.ToStored(e.Values)))));
            f.Consumed();
        }
        var reactive = new EventFixture();
        reactive.World.Events.Collection.Install(NativeEvents(new(NativeEventRow(
            """{"type":"cityTaken","cityName":"Authored City","attacker":{"special":"anybody"},"defender":{"special":"anybody"}}""",
            """{"changeTreasury":{"receiver":{"special":"trigger-attacker"},"amount":7}}"""))).Inputs);
        int initial = reactive.World.Civilizations[1].Gold;
        using var taken = reactive.Triggers.BeginTaken(() => "AUTHORED CITY", 1, 2, "native-taken");
        Equal(null, taken.Resume()); Equal(initial + 7, reactive.World.Civilizations[1].Gold);
        var bound = reactive.World.Events.Collection.At(0);
        Equal(1, bound.Values.WhoCiv); Equal(2, bound.Values.WhomCiv); Equal("Anybody", bound.Strings[2].Value);
        using var different = reactive.Triggers.BeginTaken(() => "Authored City", 2, 1, "native-other");
        Equal(null, different.Resume()); Equal(0, different.Result); Equal(initial + 7, reactive.World.Civilizations[1].Gold);
        reactive.Consumed();
        var failed = new EventFixture(prepareText: _ => throw new IOException("Authored text unavailable"));
        failed.World.Events.Collection.Install(NativeEvents(new(NativeEventRow("""{"type":"scenarioLoaded"}""",
            """{"showText":{"lines":["Later failure"]},"changeTreasury":{"receiver":{"civilizationSlot":1},"amount":9}}""", true))).Inputs);
        int before = failed.World.Civilizations[1].Gold;
        using var failure = failed.Triggers.BeginLoaded("native-failure");
        Throws<IOException>(() => failure.Resume()); Equal(before + 9, failed.World.Civilizations[1].Gold);
        Equal(false, failed.World.Events.Collection.At(0).Values.Actions.Consumed);
        Throws<InvalidOperationException>(() => failure.Resume()); Equal(before + 9, failed.World.Civilizations[1].Gold);
        failed.Consumed();
    }

    private static void NativeEventGameplayActions()
    {
        var f = new EventFixture(); var w = f.World; var data = f.Data;
        foreach (ref var unit in w.Entities.Units.Storage) unit.Token = default;
        w.Entities.Units.SetEnd(0);
        foreach (ref var city in w.Entities.Cities.Storage) city.Token = default;
        w.Entities.Cities.SetEnd(0);
        foreach (ref var tile in w.Map.Tiles) { tile.Features = default; tile.Owner = 0; }
        for (int owner = 0; owner < 8; ++owner)
        { data.AddCity(owner, owner, new(32, 2 + 2 * owner)); w.Civilizations[owner].CityCount = 1; }
        w.Globals.Turn = 0; w.Globals.CivsAlive = CivilizationSet.Only(1).With(2); w.Globals.HumanPlayers = CivilizationSet.Only(1);
        var catalog = NativeEvents(new(NativeEventRow("""{"type":"scenarioLoaded"}""", """
            {
              "showText":{"lines":["All earlier effects committed"]},
              "grantTechnology":{"receiver":{"civilizationSlot":2},"technology":"advance.54"},
              "destroyCivilization":{"whom":{"civilizationSlot":1}},
              "changeTreasury":{"receiver":{"civilizationSlot":2},"amount":10},
              "makeAggression":{"who":{"civilizationSlot":1},"whom":{"civilizationSlot":2}},
              "changeTerrain":{"terrain":"terrain.1","rectangle":[[4,2],[4,2],[0,0],[4,2]]},
              "moveUnit":{"unit":{"special":"any-unit"},"owner":{"civilizationSlot":2},"rectangle":[[0,0],[39,0],[39,23],[0,23]],"destination":[18,10],"quantity":"all"},
              "createUnit":{"unit":"unit.10","owner":{"civilizationSlot":2},"veteran":true,"homeCityName":"NONE","locations":[[20,12]]},
              "suppressWonderMovies":true
            }
            """, true)));
        w.Events.Collection.Install(catalog.Inputs); int gold = w.Civilizations[2].Gold;
        using var op = f.Triggers.BeginLoaded("native-all"); Equal(true, op.Resume() is ScenarioText);
        int created = data.Stacks.FirstAt(new(20, 12)); Equal(true, created >= 0);
        Equal(10, (int)data.Unit(created).Type.Value); Equal(UnitOrder.GoTo, data.Unit(created).Orders);
        Equal(new MapPoint(18, 10), data.Unit(created).Destination);
        Equal(Terrain.Plains, w.Map.TileAt(new(4, 2)).Terrain); Equal(true, w.Civilizations[1].Treaties[2].War);
        Equal(gold + 10, w.Civilizations[2].Gold); Equal(false, w.Globals.CivsAlive.Contains(1)); Equal(true, w.Civilizations[2].Advances.Contains(54));
        Equal(false, w.Events.Collection.At(0).Values.Actions.Consumed);
        Equal(null, op.Resume(new(0))); Equal(1, f.Suppressed); Equal(true, w.Events.Collection.At(0).Values.Actions.Consumed);
        f.Consumed();
    }
}
