using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerGame
{
    private sealed partial class EventEditorPort
    {
        private static readonly EventEditorLimits StorageLimits = new(NativeEventSnapshotCodec.MaximumEvents, 256 * 1024);
        public EventWorldInspection? Inspect()
        {
            game.CheckAlive();
            if (game.eventEditorPort is { } active && !ReferenceEquals(active, this))
            { return active.Inspect(); }
            if (!Admitted && Runtime.EditorStatus is not { Available: true, Enabled: true })
            { return null; }
            var rules = Runtime.Process.Rules.Definitions;
            var media = Admitted ? sounds : game.nativeScenario?.Events.InspectBindings(Runtime.World).ToDictionary(s => s.Identity, s => s.Resource) ?? [];
            var rows = new List<EventWorldRow>();
            var events = Runtime.World.Events.Collection;
            for (int i = 0; i < events.Count; ++i)
            {
                var entry = events.At(i);
                var v = entry.Values;
                string Text(int field) => entry.Strings[field].Present ? entry.Strings[field].Value : "";
                EventTriggerEdit? trigger = v.Trigger switch
                {
                    EventTrigger.UnitKilled => new EventTriggerEdit.UnitKilled(v.UnitType, v.WhoCiv, v.WhomCiv),
                    EventTrigger.CityTaken => new EventTriggerEdit.CityTaken(new(Text(1)), v.WhoCiv, v.WhomCiv),
                    EventTrigger.Turn => new EventTriggerEdit.Turn(v.Turn),
                    EventTrigger.TurnInterval => new EventTriggerEdit.TurnInterval(v.Turn),
                    EventTrigger.Negotiation => new EventTriggerEdit.Negotiation(v.WhoCiv, v.TalkerType, v.WhomCiv, v.ListenerType),
                    EventTrigger.ScenarioLoaded => new EventTriggerEdit.ScenarioLoaded(),
                    EventTrigger.RandomTurn => new EventTriggerEdit.RandomTurn(v.Denominator),
                    EventTrigger.NoSchism => new EventTriggerEdit.NoSchism(v.WhomCiv),
                    EventTrigger.ReceivedTechnology => new EventTriggerEdit.ReceivedTechnology(v.WhomCiv, v.Technology),
                    _ => null
                };
                var actions = new List<EventWorldAction>();
                void Add(bool enabled, EventActionKind kind, Func<EventActionEdit> draft)
                { if (enabled) { actions.Add(new(kind, draft())); } }
                Add(v.Actions.Text, EventActionKind.Text, () => new EventActionEdit.Text(new(Enumerable.Range(4, 20)
                    .Select(f => entry.Strings[f].Present ? entry.Strings[f].Value : null))));
                Add(v.Actions.MoveUnit, EventActionKind.MoveUnit, () => new EventActionEdit.MoveUnit(v.MoveUnitType, v.MoveOwnerCiv,
                    new(Enumerable.Range(0, 4).Select(n => v.MoveRectangle[n])), v.MoveTo, v.MoveCount == -2 ? null : v.MoveCount));
                Add(v.Actions.CreateUnit, EventActionKind.CreateUnit, () => new EventActionEdit.CreateUnit(v.CreateUnitType, v.CreateOwnerCiv,
                    v.CreateVeteran, new(Text(30)), new(Enumerable.Range(0, Math.Clamp(v.CreateLocationCount, 0, 10)).Select(n => v.CreateLocations[n]))));
                Add(v.Actions.ChangeMoney, EventActionKind.ChangeMoney, () => new EventActionEdit.ChangeMoney(v.MoneyReceiverCiv, v.MoneyAmount));
                Add(v.Actions.PlayWaveFile, EventActionKind.PlayWaveFile, () => media.GetValueOrDefault(entry.Identity) is { } resource
                    ? new EventActionEdit.NativeSound(resource) : new EventActionEdit.PlayWaveFile(Text(34)));
                Add(v.Actions.MakeAggression, EventActionKind.MakeAggression, () => new EventActionEdit.MakeAggression(v.AggressionWhoCiv, v.AggressionWhomCiv));
                Add(v.Actions.JustOnce, EventActionKind.JustOnce, () => new EventActionEdit.JustOnce());
                Add(v.Actions.PlayCdTrack, EventActionKind.PlayCdTrack, () => new EventActionEdit.PlayCdTrack(v.CdTrack));
                Add(v.Actions.SuppressWonderMovies, EventActionKind.SuppressWonderMovies, () => new EventActionEdit.SuppressWonderMovies());
                Add(v.Actions.ChangeTerrain, EventActionKind.ChangeTerrain, () => new EventActionEdit.ChangeTerrain(v.TerrainType,
                    new(Enumerable.Range(0, 4).Select(n => v.TerrainRectangle[n]))));
                Add(v.Actions.DestroyCivilization, EventActionKind.DestroyCivilization, () => new EventActionEdit.DestroyCivilization(v.DestroyCiv));
                Add(v.Actions.GiveTechnology, EventActionKind.GiveTechnology, () => new EventActionEdit.GiveTechnology(v.GiveTechCiv, v.GiveTech));
                Add(v.Actions.Consumed, EventActionKind.Consumed, () => new EventActionEdit.Consumed());
                if (v.Actions.CreateUnit)
                {
                    int index = actions.FindIndex(a => a.Kind == EventActionKind.CreateUnit);
                    actions[index] = actions[index] with
                    {
                        StoredLocationCount = v.CreateLocationCount,
                        StoredLocations = new(Enumerable.Range(0, 10).Select(n => v.CreateLocations[n]))
                    };
                }
                rows.Add(new(entry.Identity, v.Trigger.ToString(), trigger, new(actions),
                    new(entry.Strings.ToArray().Select(s => s.Present ? s.Value : null))));
            }
            return new(Runtime.EditorRevision, Open ? sessionId : 0, Open, core?.ClampOccurred == true, new(rows),
                new(Enumerable.Range(0, EntityLimits.Civilizations).Select(CivilizationName)),
                new(Enumerable.Range(0, 62).Select(UnitName)), new(rules.Advances.Select(a => RuleText.Display(a.Identity.Name))),
                new(rules.Terrain.Select(t => RuleText.Display(t.Identity.Name))),
                new(game.nativeScenario?.Profile.Pack.Resources.Where(r => r.Kind == ResourceKind.Audio)
                    .Select(r => new EventAudioResource(r.Id, r.File.Receipt.Path)) ?? []))
            {
                Limits = StorageLimits,
                TextUnits = rows.Sum(row => row.SavedNames.Sum(s => s is null ? 0L : s.Length + 1L)),
                Files = new(game.files.ScenarioDirectory, game.files.Text.Working, game.files.Text.Search, game.files.Text.Home, game.files.Text.Extension)
            };
        }
    }
}

public static partial class NativeScenarioOwnerStateCodec
{
    internal static string EditorEventBindingsSha256(NativeEventBindingState? saved, OwnedList<NativeEventSoundBinding> draft)
    {
        var output = new ByteWriter();
        Write(output, saved, saved?.EditedSounds is not null);
        Count(output, draft.Count);
        foreach (var entry in draft)
        { output.U64(entry.Identity); Write(output, entry.Resource); }
        return Convert.ToHexStringLower(SHA256.HashData(output.ToArray()));
    }
}
