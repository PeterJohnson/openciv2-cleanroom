using System.Globalization;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class EventEditorPanel
{
    private TextBox Text(string key, string label, string value, bool multiline = false)
    {
        var input = new TextBox
        {
            Text = value,
            AcceptsReturn = multiline,
            MinHeight = multiline ? 100 : 32,
            IsUndoEnabled = false,
            TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap
        };
        Field(key, label, input);
        return input;
    }
    private void Field(string key, string label, Control control)
    {
        Add(key, control);
        fieldKeys.Add(key);
        if (label.Length == 0)
        { form.Children.Add(control); }
        else
        {
            Avalonia.Automation.AutomationProperties.SetName(control, label);
            form.Children.Add(RuleEditorField.Row(label, control));
        }
    }
    private Func<int> Number(string key, string label, int value)
    {
        var box = Text(key, label, value.ToString(CultureInfo.InvariantCulture));
        return () => int.TryParse(box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n
            : throw new FormatException(label + ": enter a whole number between -2147483648 and 2147483647.");
    }
    private Func<bool> Check(string key, string label, bool value)
    {
        var box = new CheckBox { Content = label, IsChecked = value };
        Field(key, "", box);
        return () => box.IsChecked == true;
    }
    private Func<int> Choice(string key, string label, IEnumerable<(int Value, string Label)> choices, int value)
    {
        var options = choices.ToArray();
        var box = new ComboBox { ItemsSource = options.Select(o => o.Label).ToArray(), SelectedIndex = Array.FindIndex(options, o => o.Value == value) };
        Field(key, label, box);
        return () => box.SelectedIndex >= 0 ? options[box.SelectedIndex].Value : throw new FormatException("Select " + label + ".");
    }
    private IEnumerable<(int Value, string Label)> Civs => Enumerable.Range(1, 7).Select(i => (i, inspection!.Civilizations[i]));
    private IEnumerable<(int Value, string Label)> Units => Enumerable.Range(0, 62).Select(i => (i, inspection!.Units[i]));
    private IEnumerable<(int Value, string Label)> Technologies => Enumerable.Range(0, Math.Min(100, inspection!.Technologies.Count)).Select(i => (i, inspection.Technologies[i]));
    private Func<int> Civ(string key, string label, int value, bool any = false) => Choice(key, label,
        any ? new[] { (-2, "Anybody") }.Concat(Civs) : Civs, value);
    private int DefaultOwner => Row?.Trigger is EventTriggerEdit.ReceivedTechnology ? -4 : -3;
    private Func<int> Owner(string key, string label, int value) => Choice(key, label,
        (Row?.Trigger is EventTriggerEdit.ReceivedTechnology ? new[] { (-4, "Trigger receiver") }
            : new[] { (-3, "Trigger attacker"), (-4, "Trigger defender") }).Concat(Civs), value);
    private Func<int> Unit(string key, int value, bool any = false) => Choice(key, "Unit type", any ? new[] { (-2, "Any unit") }.Concat(Units) : Units, value);
    private Func<EventCityName> City(string key, string label, EventCityName value)
    {
        var box = Text(key, label + " (up to 23 characters)", value.Value);
        var accept = Check(key + "-unknown", "Accept this name even if it is absent from CITY text", value.AcceptUnknown);
        return () => new(box.Text ?? "", accept());
    }
    private static string Points(IEnumerable<MapPoint> points) => string.Join("; ", points.Select(p => p.X.ToString(CultureInfo.InvariantCulture) + "," + p.Y.ToString(CultureInfo.InvariantCulture)));
    private Func<OwnedList<MapPoint>> Coordinates(string key, string label, IEnumerable<MapPoint> points, int minimum, int maximum)
    {
        var box = Text(key, label + " · x,y pairs separated by semicolons", Points(points));
        if (map is not null)
        {
            string id = key + "-pick";
            fieldKeys.Add(id);
            form.Children.Add(Button(id, key switch
            {
                "rectangle" => "Pick four corners…",
                "destination" => "Pick destination…",
                _ => "Pick locations…"
            }, () => BeginPick(box, minimum, maximum)));
        }
        return () =>
        {
            var pairs = (box.Text ?? "").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (pairs.Length < minimum || pairs.Length > maximum)
            { throw new FormatException(label + $": enter {minimum}–{maximum} coordinate pairs."); }
            var result = new List<MapPoint>();
            foreach (string pair in pairs)
            {
                string[] parts = pair.Split(',', StringSplitOptions.TrimEntries);
                if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
                    || !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
                { throw new FormatException(label + ": use whole-number x,y pairs."); }
                result.Add(new(x, y));
            }
            return new(result);
        };
    }
    private static int TriggerIndex(EventTriggerEdit? value, int fallback) => value switch
    {
        EventTriggerEdit.UnitKilled => 0,
        EventTriggerEdit.CityTaken => 1,
        EventTriggerEdit.Turn => 2,
        EventTriggerEdit.TurnInterval => 3,
        EventTriggerEdit.Negotiation => 4,
        EventTriggerEdit.ScenarioLoaded => 5,
        EventTriggerEdit.RandomTurn => 6,
        EventTriggerEdit.NoSchism => 7,
        EventTriggerEdit.ReceivedTechnology => 8,
        _ => fallback
    };
    private void TriggerForm(EventWorldRow? row)
    {
        if (inspection is not { Open: true })
        { return; }
        var value = row?.Trigger;
        int kind = TriggerIndex(value, triggers.SelectedIndex);
        StartDraft(row is null ? EventWorldEditKind.AddTrigger : EventWorldEditKind.EditTrigger, row?.Identity ?? 0,
            TriggerNames[kind] + ". Numbers and coordinates outside the supported range are limited when applied; Finish reports this.");
        draftTopic = kind;
        actionTopic = false;
        switch (kind)
        {
            case 0:
                var killed = value as EventTriggerEdit.UnitKilled;
                var unit = Unit("unit", killed?.Unit ?? 0);
                var attacker = Civ("attacker", "Attacker", killed?.Attacker ?? -2, true);
                var defender = Civ("defender", "Defender", killed?.Defender ?? -2, true);
                triggerDraft = () => new EventTriggerEdit.UnitKilled(unit(), attacker(), defender());
                break;
            case 1:
                var taken = value as EventTriggerEdit.CityTaken;
                var city = City("city", "City name", taken?.City ?? new(""));
                attacker = Civ("attacker", "Attacker", taken?.Attacker ?? -2, true);
                defender = Civ("defender", "Defender", taken?.Defender ?? -2, true);
                triggerDraft = () => new EventTriggerEdit.CityTaken(city(), attacker(), defender());
                break;
            case 2:
                var turn = Number("turn", "Turn (-1 means every turn)", (value as EventTriggerEdit.Turn)?.Value ?? -1);
                triggerDraft = () => new EventTriggerEdit.Turn(turn());
                break;
            case 3:
                var interval = Number("interval", "Interval in turns", (value as EventTriggerEdit.TurnInterval)?.Value ?? 1);
                triggerDraft = () => new EventTriggerEdit.TurnInterval(interval());
                break;
            case 4:
                var negotiation = value as EventTriggerEdit.Negotiation;
                var talker = Civ("talker", "Talker", negotiation?.Talker ?? -2, true);
                var listener = Civ("listener", "Listener", negotiation?.Listener ?? -2, true);
                var classes = new[] { (1, "Human"), (2, "Computer"), (4, "Either") };
                var talkerClass = Choice("talker-class", "Talker control", classes, negotiation?.TalkerClass ?? 4);
                var listenerClass = Choice("listener-class", "Listener control", classes, negotiation?.ListenerClass ?? 4);
                triggerDraft = () => new EventTriggerEdit.Negotiation(talker(), talkerClass(), listener(), listenerClass());
                break;
            case 5:
                triggerDraft = () => new EventTriggerEdit.ScenarioLoaded();
                break;
            case 6:
                var denominator = Number("denominator", "Random chance: one in", (value as EventTriggerEdit.RandomTurn)?.Denominator ?? 2);
                triggerDraft = () => new EventTriggerEdit.RandomTurn(denominator());
                break;
            case 7:
                defender = Civ("defender", "Defender", (value as EventTriggerEdit.NoSchism)?.Defender ?? -2, true);
                triggerDraft = () => new EventTriggerEdit.NoSchism(defender());
                break;
            case 8:
                var received = value as EventTriggerEdit.ReceivedTechnology;
                var receiver = Civ("receiver", "Receiver", received?.Receiver ?? -2, true);
                var technology = Choice("technology", "Technology", Technologies, received?.Technology ?? 0);
                triggerDraft = () => new EventTriggerEdit.ReceivedTechnology(receiver(), technology());
                break;
        }
        Refresh();
    }
    private void ActionForm(EventWorldAction? row)
    {
        if (inspection is not { Open: true } || Row is not { } entry)
        { return; }
        var value = row?.Draft;
        int kind = value is EventActionEdit.NativeSound ? 13 : row is not null ? (int)row.Kind : kinds.SelectedIndex;
        StartDraft(row is null ? EventWorldEditKind.AddAction : EventWorldEditKind.EditAction, entry.Identity,
            ActionNames[kind] + ". Coordinates are limited to 0–32767 without adjusting map parity or corner order.");
        draftTopic = kind == 13 ? (int)EventActionKind.PlayWaveFile : kind;
        actionTopic = true;
        switch (kind)
        {
            case 0:
                var lines = Text("text", "Message (up to 20 lines; blank lines become absent slots)",
                    value is EventActionEdit.Text text ? string.Join('\n', text.Lines.Select(l => l ?? "")).TrimEnd('\n') : "", true);
                actionDraft = () =>
                {
                    var values = (lines.Text ?? "").Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
                    if (values.Length > 20)
                    { throw new FormatException("Use at most 20 message lines."); }
                    return new EventActionEdit.Text(new(values.Select(v => v.Length == 0 ? null : v)));
                };
                break;
            case 1:
                var move = value as EventActionEdit.MoveUnit;
                var unit = Unit("unit", move?.Unit ?? -2, true);
                var owner = Owner("owner", "Owner", move?.Owner ?? DefaultOwner);
                var rectangle = Coordinates("rectangle", "Four rectangle corners", move?.Rectangle ?? new([default, default, default, default]), 4, 4);
                var destination = Coordinates("destination", "Destination", [move?.Destination ?? default], 1, 1);
                var all = Check("all", "Move all matching units", move?.Quantity is null);
                var quantity = Number("quantity", "Quantity (when not All)", move?.Quantity ?? 1);
                actionDraft = () => new EventActionEdit.MoveUnit(unit(), owner(), rectangle(), destination()[0], all() ? null : quantity());
                break;
            case 2:
                var create = value as EventActionEdit.CreateUnit;
                unit = Unit("unit", create?.Unit ?? 0);
                owner = Owner("owner", "Owner", create?.Owner ?? DefaultOwner);
                var veteran = Check("veteran", "Veteran", create?.Veteran ?? false);
                var home = City("home", "Home city", create?.Home ?? new("NONE"));
                var locations = Coordinates("locations", "One to ten locations (ten accepted pairs retain count nine)",
                    row is { StoredLocationCount: 9, StoredLocations: { } backing } ? backing : create?.Locations ?? new([default(MapPoint)]), 1, 10);
                actionDraft = () => new EventActionEdit.CreateUnit(unit(), owner(), veteran(), home(), locations());
                break;
            case 3:
                var money = value as EventActionEdit.ChangeMoney;
                var receiver = Owner("receiver", "Receiver", money?.Receiver ?? DefaultOwner);
                var amount = Number("amount", "Amount", money?.Amount ?? 0);
                actionDraft = () => new EventActionEdit.ChangeMoney(receiver(), amount());
                break;
            case 4:
                var wave = Text("wave", "Classic filename (up to 10 characters; .WAV is added when absent)", (value as EventActionEdit.PlayWaveFile)?.Filename ?? "");
                actionDraft = () => new EventActionEdit.PlayWaveFile(wave.Text ?? "");
                break;
            case 5:
                var aggression = value as EventActionEdit.MakeAggression;
                var who = Civ("who", "Aggressor", aggression?.Who ?? 1);
                var whom = Civ("whom", "Victim", aggression?.Whom ?? 2);
                actionDraft = () => new EventActionEdit.MakeAggression(who(), whom());
                break;
            case 6:
                actionDraft = () => new EventActionEdit.JustOnce();
                break;
            case 7:
                var track = Number("track", "CD / music track", (value as EventActionEdit.PlayCdTrack)?.Track ?? 1);
                actionDraft = () => new EventActionEdit.PlayCdTrack(track());
                break;
            case 8:
                actionDraft = () => new EventActionEdit.SuppressWonderMovies();
                break;
            case 9:
                var terrain = value as EventActionEdit.ChangeTerrain;
                var terrainType = Choice("terrain", "Terrain", Enumerable.Range(0, Math.Min(11, inspection.Terrain.Count)).Select(i => (i, inspection.Terrain[i])), terrain?.Terrain ?? 0);
                rectangle = Coordinates("rectangle", "Four rectangle corners", terrain?.Rectangle ?? new([default, default, default, default]), 4, 4);
                actionDraft = () => new EventActionEdit.ChangeTerrain(terrainType(), rectangle());
                break;
            case 10:
                var destroy = Owner("receiver", "Civilization to destroy", (value as EventActionEdit.DestroyCivilization)?.Whom ?? DefaultOwner);
                actionDraft = () => new EventActionEdit.DestroyCivilization(destroy());
                break;
            case 11:
                var give = value as EventActionEdit.GiveTechnology;
                receiver = Owner("receiver", "Receiver", give?.Receiver ?? DefaultOwner);
                var technology = Choice("technology", "Technology", Technologies, give?.Technology ?? 0);
                actionDraft = () => new EventActionEdit.GiveTechnology(receiver(), technology());
                break;
            case 13:
                var sound = new ComboBox
                {
                    ItemsSource = inspection.Audio.Select(a => a.Id + " · " + a.Path).ToArray(),
                    SelectedIndex = value is EventActionEdit.NativeSound native ? Enumerable.Range(0, inspection.Audio.Count).FirstOrDefault(i => inspection.Audio[i].Id == native.Resource, -1) : 0
                };
                Field("sound", "Declared sound resource", sound);
                var audio = inspection.Audio;
                actionDraft = () => sound.SelectedIndex >= 0 && sound.SelectedIndex < audio.Count ? new EventActionEdit.NativeSound(audio[sound.SelectedIndex].Id)
                    : throw new FormatException("Select a declared sound resource.");
                break;
        }
        Refresh();
    }
}
