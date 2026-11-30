using System.Globalization;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static readonly string[] EventWriterNames = Enumerable.Range(0, 8).Select(i => "Civ" + i).ToArray();
    private static string WrittenEvents(EventCollection events) => ClassicText.DecodeWindows1252(ClassicEventWriter.Encode(events, EventWriterNames));
    private static string EventLines(string value) => value.Replace("\n", "\r\n", StringComparison.Ordinal);

    // S03 §12 exact authored output, independent of the parser's spellings/order.
    private static void ClassicEventWriterTriggers()
    {
        var events = new EventCollection();
        foreach (var kind in new[] { EventTrigger.UnitKilled, EventTrigger.CityTaken, EventTrigger.Turn,
            EventTrigger.TurnInterval, EventTrigger.Negotiation, EventTrigger.ScenarioLoaded,
            EventTrigger.RandomTurn, EventTrigger.NoSchism, EventTrigger.ReceivedTechnology })
        {
            var entry = events.Append(); entry.Values.Trigger = kind;
            entry.Values.Turn = -1; entry.Values.Denominator = 1000; entry.Values.Technology = 99;
            entry.Values.TalkerType = 1; entry.Values.ListenerType = 4;
            entry.SetString(0, new("Unit3")); entry.SetString(1, new("Café"));
            entry.SetString(2, new("Anybody")); entry.SetString(3, new("Civ7"));
        }
        string expected = """
            @BEGINEVENTS

            @IF
            UNITKILLED
            unit=Unit3
            attacker=Anybody
            defender=Civ7
            @THEN
            @ENDIF

            @IF
            CITYTAKEN
            city=Café
            attacker=Anybody
            defender=Civ7
            @THEN
            @ENDIF

            @IF
            TURN
            turn=-1
            @THEN
            @ENDIF

            @IF
            TURNINTERVAL
            interval=-1
            @THEN
            @ENDIF

            @IF
            NEGOTIATION
            talker=Anybody
            talkertype=Human
            listener=Civ7
            listenertype=HumanOrComputer
            @THEN
            @ENDIF

            @IF
            SCENARIOLOADED
            @THEN
            @ENDIF

            @IF
            RANDOMTURN
            denominator=1000
            @THEN
            @ENDIF

            @IF
            NOSCHISM
            defender=Civ7
            @THEN
            @ENDIF

            @IF
            RECEIVEDTECHNOLOGY
            technology=99
            receiver=Civ7
            @THEN
            @ENDIF

            @ENDEVENTS
            """ + "\n";
        var before = events.Capture(); var culture = CultureInfo.CurrentCulture;
        var unusual = (CultureInfo)CultureInfo.InvariantCulture.Clone(); unusual.NumberFormat.NegativeSign = "minus";
        try { CultureInfo.CurrentCulture = unusual; Equal(EventLines(expected), WrittenEvents(events)); }
        finally { CultureInfo.CurrentCulture = culture; }
        Equal(before, events.Capture());
        var (parsed, restored) = ParseEvents(WrittenEvents(events));
        Equal(true, parsed.Success); Equal(9, restored.Count);
        Sequence(Enumerable.Range(0, events.Count).Select(i => events.At(i).Values.Trigger),
            Enumerable.Range(0, restored.Count).Select(i => restored.At(i).Values.Trigger));
        Equal(-1, restored.At(2).Values.Turn); Equal(true, restored.At(4).Values.DenyNegotiation);
    }

    private static void ClassicEventWriterActions()
    {
        var events = new EventCollection(); var e = events.Append();
        e.Values = new()
        {
            Trigger = EventTrigger.Turn,
            Turn = 3,
            Actions = new()
            {
                Text = true,
                MoveUnit = true,
                CreateUnit = true,
                ChangeMoney = true,
                PlayWaveFile = true,
                MakeAggression = true,
                JustOnce = true,
                PlayCdTrack = true,
                SuppressWonderMovies = true,
                ChangeTerrain = true,
                DestroyCivilization = true,
                GiveTechnology = true,
                Consumed = true
            },
            MoveTo = new(65537, -65538),
            MoveCount = -2,
            CreateLocationCount = 2,
            CreateVeteran = true,
            MoneyAmount = -30000,
            CdTrack = 24,
            TerrainType = 10,
            DestroyCiv = -3,
            GiveTechCiv = 7,
            GiveTech = 99
        };
        for (int i = 0; i < 4; ++i) { e.Values.MoveRectangle[i] = e.Values.TerrainRectangle[i] = new(2 * i + 1, 2 * i + 2); }
        e.Values.MoveRectangle[0] = new(-1, 2); e.Values.CreateLocations[0] = new(2, 4); e.Values.CreateLocations[1] = new(6, 8);
        foreach (var (field, text) in new[] { (4, "First %STRING0"), (5, ""), (6, "Third"), (24, "Civ1"), (25, "AnyUnit"),
            (26, "Civ2"), (27, "Civ1"), (28, "Civ3"), (29, "Unit4"), (30, "NONE"), (33, "TriggerDefender"), (34, "sound.wav") })
        { e.SetString(field, new(text)); }
        Equal(EventLines("""
            @BEGINEVENTS

            @IF
            TURN
            turn=3
            @THEN
            TEXT
            First %STRING0

            Third
            ENDTEXT
            MOVEUNIT
            unit=AnyUnit
            owner=Civ1
            maprect
            -1,2,3,4,5,6,7,8
            moveto
            65537,-65538
            numbertomove=ALL
            CREATEUNIT
            unit=Unit4
            owner=Civ3
            veteran=yes
            homecity=NONE
            locations
            2,4
            6,8
            endlocations
            CHANGEMONEY
            receiver=TriggerDefender
            amount=-30000
            PLAYWAVEFILE
            sound.wav
            MAKEAGGRESSION
            who=Civ1
            whom=Civ2
            JUSTONCE
            PLAYCDTRACK
            24
            DONTPLAYWONDERS
            CHANGETERRAIN
            terraintype=10
            maprect
            1,2,3,4,5,6,7,8
            DESTROYACIVILIZATION
            whom=TRIGGERATTACKER
            GIVETECHNOLOGY
            receiver=Civ7
            technology=99
            HASTRIGGERED
            @ENDIF

            @ENDEVENTS
            """ + "\n"), WrittenEvents(events));
        var (result, restored) = ParseEvents(WrittenEvents(events)); Equal(true, result.Success);
        var value = restored.At(0).Values;
        Equal(e.Values.Actions with { Consumed = false }, value.Actions);
        Equal(e.Values.MoveRectangle, value.MoveRectangle); Equal(e.Values.MoveTo, value.MoveTo); Equal(-2, value.MoveCount);
        Equal(2, value.CreateLocationCount); Equal(new MapPoint(6, 8), value.CreateLocations[1]);
        Equal(-30000, value.MoneyAmount); Equal(24, value.CdTrack); Equal(-3, value.DestroyCiv); Equal(7, value.GiveTechCiv);
        Equal("First %STRING0", restored.At(0).Strings[4].Value); Equal("", restored.At(0).Strings[5].Value); Equal("Third", restored.At(0).Strings[6].Value);
    }

    private static void ClassicEventWriterEnvelope()
    {
        var events = new EventCollection();
        byte[] prior = [0x81, .. "; preserve\n  @beginevents \t\nold events\n\t@endevents \r\ntrailer\r\n"u8, 0x8d];
        byte[] before = prior.ToArray();
        BytesEqual([0x81, .. "; preserve\n  @beginevents \t\n\r\n@ENDEVENTS\r\ntrailer\r\n"u8, 0x8d], ClassicEventWriter.Encode(events, EventWriterNames, prior));
        BytesEqual(before, prior);
        Equal("@BEGINEVENTS\r\n\r\n@ENDEVENTS\r\n", WrittenEvents(events));
        foreach (byte[] invalid in new[] { Array.Empty<byte>(), "@ENDEVENTS\n"u8.ToArray(), "@BEGINEVENTS\n"u8.ToArray() })
        { Throws<InvalidDataException>(() => ClassicEventWriter.Encode(events, EventWriterNames, invalid)); }
        byte[] chunks = [.. Enumerable.Repeat((byte)'x', 255), .. "@BEGINEVENTS\nold\n@ENDEVENTS\nlast"u8];
        BytesEqual([.. Enumerable.Repeat((byte)'x', 255), .. "@BEGINEVENTS\n\r\n@ENDEVENTS\r\nlast"u8], ClassicEventWriter.Encode(events, EventWriterNames, chunks));
    }

    private static void ClassicEventWriterRetainedValues()
    {
        var events = new EventCollection(); var e = events.Append();
        e.Values = new()
        {
            Trigger = EventTrigger.UnitKilled,
            WhoCiv = 3,
            Actions = new() { Text = true, Consumed = true, DestroyCivilization = true, GiveTechnology = true },
            DestroyCiv = -4,
            GiveTechCiv = -3
        };
        e.SetString(0, new("Unit1")); e.SetString(2, new("Anybody")); e.SetString(3, new("Civ1"));
        e.SetString(4, new("before hole")); e.SetString(6, new("after hole"));
        var before = events.Capture(); string text = WrittenEvents(events);
        Equal(false, text.Contains("after hole", StringComparison.Ordinal));
        var (result, parsed) = ParseEvents(text); Equal(true, result.Success);
        Equal(-2, parsed.At(0).Values.WhoCiv); Equal(false, parsed.At(0).Values.Actions.Consumed);
        Equal(false, parsed.At(0).Strings[6].Present); Equal(before, events.Capture());
        e.Values.Trigger = EventTrigger.ReceivedTechnology;
        text = WrittenEvents(events); Equal(2, text.Split("TRIGGERRECEIVER", StringSplitOptions.None).Length - 1);
        e.Values.Trigger = EventTrigger.Negotiation; e.Values.TalkerType = 0; e.Values.ListenerType = 2;
        Equal(true, WrittenEvents(events).Contains("talkertype=listener=Civ1\r\nlistenertype=Computer\r\n", StringComparison.Ordinal));
        e.Values.Trigger = EventTrigger.Unrecognized;
        Equal("@BEGINEVENTS\r\n\r\n@IF\r\n@ENDIF\r\n\r\n@ENDEVENTS\r\n", WrittenEvents(events));
        e.Values.Trigger = EventTrigger.NoSchism; e.SetString(3, default);
        Equal(true, WrittenEvents(events).Contains("defender=(null)\r\n", StringComparison.Ordinal));
        e.Values.DestroyCiv = 8; Throws<InvalidDataException>(() => WrittenEvents(events)); e.Values.DestroyCiv = 0;
        e.Values.Actions.CreateUnit = true; e.Values.CreateLocationCount = 11;
        Throws<InvalidDataException>(() => WrittenEvents(events)); e.Values.CreateLocationCount = 10;
        Equal(true, WrittenEvents(events).Contains("veteran=no\r\n", StringComparison.Ordinal));
        e.Values.Actions.MoveUnit = true; e.Values.MoveCount = int.MinValue;
        Equal(true, WrittenEvents(events).Contains("numbertomove=-2147483648\r\n", StringComparison.Ordinal));
        e.SetString(4, new("first\nsecond"));
        Equal(true, WrittenEvents(events).Contains("TEXT\r\nfirst\r\nsecond\r\nENDTEXT\r\n", StringComparison.Ordinal));
        e.SetString(4, new("世界")); Throws<ContentException>(() => WrittenEvents(events));
        e.SetString(4, new("bad\0text")); Throws<InvalidDataException>(() => WrittenEvents(events));
    }
}
