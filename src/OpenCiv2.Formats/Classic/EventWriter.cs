using System.Globalization;
using System.Text;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats.Classic;

/// <summary>S03 §12 classic EVENTS content. Produces Windows-1252/CRLF records,
/// preserving the readable backup's preamble and trailer. File replacement, backup
/// operations and their failures belong to the host; encoding does not change events.</summary>
public static class ClassicEventWriter
{
    public static byte[] Encode(EventCollection events, IReadOnlyList<string> civilizationNames, byte[]? previous = null)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(civilizationNames);
        var output = new StringBuilder();
        void Line(string text = "") => output.Append(text.Replace("\n", "\r\n", StringComparison.Ordinal)).Append("\r\n");
        static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
        static string Point(MapPoint point) => Number(point.X) + "," + Number(point.Y);
        static string Rectangle(Fixed4<MapPoint> points) => string.Join(',', Enumerable.Range(0, 4).Select(i => Point(points[i])));
        static string Name(Event entry, int field) => entry.Strings[field].Present ? entry.Strings[field].Value : "(null)";
        string Recipient(Event entry, int civilization)
        {
            if (civilization < 0)
            { return entry.Values.Trigger == EventTrigger.ReceivedTechnology ? "TRIGGERRECEIVER" : civilization == -3 ? "TRIGGERATTACKER" : "TRIGGERDEFENDER"; }
            if (civilization >= EntityLimits.Civilizations || civilization >= civilizationNames.Count || civilizationNames[civilization] is not { } name)
            { throw new InvalidDataException("Event recipient has no civilization name"); }
            return name;
        }
        void Control(string key, int value)
        {
            output.Append(key);
            // S03's file output has no class spelling or newline for other values.
            if (value is 1 or 2 or 4)
            { Line(value == 1 ? "Human" : value == 2 ? "Computer" : "HumanOrComputer"); }
        }
        for (int i = 0; i < events.Count; ++i)
        {
            var entry = events.At(i);
            var value = entry.Values;
            Line();
            Line("@IF");
            bool known = true;
            switch (value.Trigger)
            {
                case EventTrigger.UnitKilled:
                    Line("UNITKILLED");
                    Line("unit=" + Name(entry, 0));
                    Line("attacker=" + Name(entry, 2));
                    Line("defender=" + Name(entry, 3));
                    break;
                case EventTrigger.CityTaken:
                    Line("CITYTAKEN");
                    Line("city=" + Name(entry, 1));
                    Line("attacker=" + Name(entry, 2));
                    Line("defender=" + Name(entry, 3));
                    break;
                case EventTrigger.Turn:
                    Line("TURN");
                    Line("turn=" + Number(value.Turn));
                    break;
                case EventTrigger.TurnInterval:
                    Line("TURNINTERVAL");
                    Line("interval=" + Number(value.Turn));
                    break;
                case EventTrigger.Negotiation:
                    Line("NEGOTIATION");
                    Line("talker=" + Name(entry, 2));
                    Control("talkertype=", value.TalkerType);
                    Line("listener=" + Name(entry, 3));
                    Control("listenertype=", value.ListenerType);
                    break;
                case EventTrigger.ScenarioLoaded:
                    Line("SCENARIOLOADED");
                    break;
                case EventTrigger.RandomTurn:
                    Line("RANDOMTURN");
                    Line("denominator=" + Number(value.Denominator));
                    break;
                case EventTrigger.NoSchism:
                    Line("NOSCHISM");
                    Line("defender=" + Name(entry, 3));
                    break;
                case EventTrigger.ReceivedTechnology:
                    Line("RECEIVEDTECHNOLOGY");
                    Line("technology=" + Number(value.Technology));
                    Line("receiver=" + Name(entry, 3));
                    break;
                default:
                    known = false;
                    break;
            }
            if (known)
            {
                Line("@THEN");
                var actions = value.Actions;
                // File flag order differs from S02 execution order.
                if (actions.Text)
                {
                    Line("TEXT");
                    for (int field = Event.TextBegin; field < Event.OtherBegin && entry.Strings[field].Present; ++field)
                    { Line(entry.Strings[field].Value); }
                    Line("ENDTEXT");
                }
                if (actions.MoveUnit)
                {
                    Line("MOVEUNIT");
                    Line("unit=" + Name(entry, 25));
                    Line("owner=" + Name(entry, 24));
                    Line("maprect");
                    Line(Rectangle(value.MoveRectangle));
                    Line("moveto");
                    Line(Point(value.MoveTo));
                    Line("numbertomove=" + (value.MoveCount == -2 ? "ALL" : Number(value.MoveCount)));
                }
                if (actions.CreateUnit)
                {
                    if (value.CreateLocationCount > 10)
                    { throw new InvalidDataException("Event creation locations exceed their backing"); }
                    Line("CREATEUNIT");
                    Line("unit=" + Name(entry, 29));
                    Line("owner=" + Name(entry, 28));
                    Line("veteran=" + (value.CreateVeteran ? "yes" : "no"));
                    Line("homecity=" + Name(entry, 30));
                    Line("locations");
                    for (int location = 0; location < value.CreateLocationCount; ++location)
                    { Line(Point(value.CreateLocations[location])); }
                    Line("endlocations");
                }
                if (actions.ChangeMoney)
                { Line("CHANGEMONEY"); Line("receiver=" + Name(entry, 33)); Line("amount=" + Number(value.MoneyAmount)); }
                if (actions.PlayWaveFile)
                { Line("PLAYWAVEFILE"); Line(Name(entry, 34)); }
                if (actions.MakeAggression)
                { Line("MAKEAGGRESSION"); Line("who=" + Name(entry, 27)); Line("whom=" + Name(entry, 26)); }
                if (actions.JustOnce)
                { Line("JUSTONCE"); }
                if (actions.PlayCdTrack)
                { Line("PLAYCDTRACK"); Line(Number(value.CdTrack)); }
                if (actions.SuppressWonderMovies)
                { Line("DONTPLAYWONDERS"); }
                if (actions.ChangeTerrain)
                { Line("CHANGETERRAIN"); Line("terraintype=" + Number(value.TerrainType)); Line("maprect"); Line(Rectangle(value.TerrainRectangle)); }
                if (actions.DestroyCivilization)
                { Line("DESTROYACIVILIZATION"); Line("whom=" + Recipient(entry, value.DestroyCiv)); }
                if (actions.GiveTechnology)
                { Line("GIVETECHNOLOGY"); Line("receiver=" + Recipient(entry, value.GiveTechCiv)); Line("technology=" + Number(value.GiveTech)); }
                if (actions.Consumed)
                { Line("HASTRIGGERED"); }
            }
            Line("@ENDIF");
        }
        Line();
        Line("@ENDEVENTS");
        string text = output.ToString();
        if (text.Contains('\0'))
        { throw new InvalidDataException("Event text contains NUL"); }
        byte[] body = ClassicText.EncodeWindows1252(text, "EVENTS");
        if (previous is null)
        { return [.. "@BEGINEVENTS\r\n"u8, .. body]; }
        int begin = MarkerEnd(previous, 0, "@BEGINEVENTS"u8);
        int end = MarkerEnd(previous, begin, "@ENDEVENTS"u8);
        return [.. previous.AsSpan(0, begin), .. body, .. previous.AsSpan(end)];
    }

    // S03 §12 reads/copies at most 255 bytes at a time, including a terminating LF.
    // Preserve uninterpreted outer bytes; they need not be decodable Windows-1252.
    private static int MarkerEnd(ReadOnlySpan<byte> text, int start, ReadOnlySpan<byte> marker)
    {
        while (start < text.Length)
        {
            int count = Math.Min(255, text.Length - start);
            int newline = text.Slice(start, count).IndexOf((byte)'\n');
            if (newline >= 0)
            { count = newline + 1; }
            var chunk = text.Slice(start, count);
            if (!chunk.IsEmpty && chunk[^1] == '\n')
            { chunk = chunk[..^1]; }
            if (!chunk.IsEmpty && chunk[^1] == '\r')
            { chunk = chunk[..^1]; }
            start += count;
            if (TextCase.Ascii.Equal(TextReader.Trim(chunk), marker))
            { return start; }
        }
        throw new InvalidDataException("Existing event text is missing a required marker");
    }
}
