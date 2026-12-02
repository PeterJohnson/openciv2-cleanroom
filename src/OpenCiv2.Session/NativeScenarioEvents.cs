using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed record NativeEventBindingState(PackIdentity Owner, FileReceipt Source, OwnedList<string> Events,
    RuleDefinitions Rules, OwnedList<string> CivilizationNames)
{
    public OwnedList<string?>? EditedSounds { get; init; }
}

/// <summary>An explicit editor sound choice for a live logical event. Null selects classic files.</summary>
public sealed record NativeEventSoundBinding(ulong Identity, string? Resource);

/// <summary>Explicit native event selection for one candidate world. Stages definitions
/// before publication and binds media to the actual installed records, not their filenames.
/// Fresh definition installation is separate from restoration of saved event state.</summary>
public sealed class NativeScenarioEvents(ResolvedPack pack, Action<ResolvedResource> playWave, Action<int> playMusic)
{
    private readonly Action<ResolvedResource> wave = playWave ?? throw new ArgumentNullException(nameof(playWave));
    private readonly Action<int> music = playMusic ?? throw new ArgumentNullException(nameof(playMusic));
    private EventCollection? collection;
    private sealed record Binding(string Id, ResolvedResource? Sound, bool ClassicWaveFallback);
    private Dictionary<Event, Binding> entries = [];
    private OwnedList<string> boundIds = OwnedList<string>.Empty;
    private bool edited;
    private RuleDefinitions? bindingRules;
    private OwnedList<string>? bindingNames;
    public NativeEventCatalog? Catalog { get; private set; }

    public NativeEventBindingState CaptureBindings(GameState world)
    {
        var saved = Capture(world);
        return new(saved.Owner, saved.Source, new(saved.Events.Select(e => e.Id)), bindingRules!, bindingNames!)
        { EditedSounds = saved.EditedSounds };
    }

    /// <summary>Rebind source/media identities to an exact restored event collection without
    /// installing definitions, renewing IDs, normalizing values or breaking string aliases.</summary>
    public void Rebind(GameState world, NativeEventBindingState saved)
    {
        RequireUnbound();
        var catalog = NativeEventContent.Load(pack, saved.Rules, saved.CivilizationNames);
        if (!world.Events.Loaded || saved.Owner != catalog.Source.Owner || saved.Source != catalog.Source.Receipt
            || world.Events.Collection.Count != saved.Events.Count)
        { throw new InvalidDataException("Restored native event bindings do not match the selected source"); }
        var bindings = PrepareBindings(catalog, saved.Events, saved.EditedSounds,
            new(Enumerable.Range(0, world.Events.Collection.Count).Select(i => Input(world.Events.Collection.At(i)))));
        Bind(world, catalog, saved.Rules, saved.CivilizationNames, bindings, saved.EditedSounds is not null);
    }

    /// <summary>Validate a draft graph without publishing new bindings or closing the editor.</summary>
    public void ValidateEditorChanges(GameState world, OwnedList<NativeEventSoundBinding> sounds)
        => _ = PrepareEditorChanges(world, sounds);

    /// <summary>Accept a completed S03 editor transaction while gameplay remains stopped. The host
    /// supplies every event's explicit sound choice in current order. Preparation precedes binding;
    /// rejected choices preserve prior bindings. Call before file export; an export failure must
    /// retain these accepted bindings. Cancelled editor sessions do not call this method.</summary>
    public void AcceptEditorChanges(GameState world, OwnedList<NativeEventSoundBinding> sounds)
    {
        var prepared = PrepareEditorChanges(world, sounds);
        Bind(world, Catalog!, bindingRules!, bindingNames!, prepared, true);
    }

    /// <summary>S04 name propagation may also change an aliased wave filename. Keep
    /// matching declared resources; changed filenames use the existing classic fallback.
    /// Rebinding retains event handles, numeric selectors and shared string identities.</summary>
    public void AcceptUnitRuleChanges(GameState world)
    {
        _ = Capture(world);
        var sounds = new OwnedList<NativeEventSoundBinding>(Enumerable.Range(0, collection!.Count).Select(i =>
        {
            var entry = collection.At(i);
            var sound = entries[entry].Sound;
            var name = entry.Strings[ScenarioPresentationActions.WaveNameField];
            return new NativeEventSoundBinding(entry.Identity, name.Present && name.Value == sound?.File.Receipt.Path ? sound?.Id : null);
        }));
        AcceptEditorChanges(world, sounds);
    }

    /// <summary>Classic wave names after an S04 string preview, excluding unchanged declared sounds.</summary>
    public OwnedList<string> PreviewClassicWaves(GameState world, EventCollection preview)
    {
        _ = Capture(world);
        if (preview.Count != collection!.Count)
        { throw new ArgumentException("Unit preview must retain event order", nameof(preview)); }
        return new(Enumerable.Range(0, preview.Count).Where(i => preview.At(i).Values.Actions.PlayWaveFile
            && preview.At(i).Strings[ScenarioPresentationActions.WaveNameField].Present
            && preview.At(i).Strings[ScenarioPresentationActions.WaveNameField].Value != entries[collection.At(i)].Sound?.File.Receipt.Path)
            .Select(i => preview.At(i).Strings[ScenarioPresentationActions.WaveNameField].Value));
    }

    private OwnedList<Binding> PrepareEditorChanges(GameState world, OwnedList<NativeEventSoundBinding> sounds)
    {
        if (!ReferenceEquals(collection, world.Events.Collection) || !world.Events.Loaded || Catalog is null)
        { throw new InvalidOperationException("Native events are not bound to this world"); }
        if (sounds.Count != collection.Count)
        { throw new InvalidDataException("Editor sound choices must cover every current event"); }
        var used = new HashSet<string>(Catalog.Events.Select(e => e.Id), StringComparer.Ordinal);
        used.UnionWith(entries.Values.Select(e => e.Id));
        var ids = new List<string>();
        for (int i = 0; i < collection.Count; ++i)
        {
            var entry = collection.At(i);
            if (sounds[i].Identity != entry.Identity)
            { throw new InvalidDataException("Stale editor sound selection"); }
            if (entries.TryGetValue(entry, out var binding))
            { ids.Add(binding.Id); }
            else
            {
                string stem = "editor.event." + entry.Identity.ToString(System.Globalization.CultureInfo.InvariantCulture);
                string id = stem;
                for (int suffix = 1; !used.Add(id); ++suffix)
                { id = stem + "." + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture); }
                ids.Add(id);
            }
        }
        return PrepareBindings(Catalog, new(ids), new(sounds.Select(s => s.Resource)),
            new(Enumerable.Range(0, collection.Count).Select(i => Input(collection.At(i)))));
    }

    /// <summary>Current resource choices, without guessing bindings for externally changed records.</summary>
    public OwnedList<NativeEventSoundBinding> InspectBindings(GameState world)
    {
        _ = Capture(world);
        return new(Enumerable.Range(0, collection!.Count).Select(i =>
        {
            var entry = collection.At(i);
            return new NativeEventSoundBinding(entry.Identity, entries[entry].Sound?.Id);
        }));
    }

    private void RequireUnbound()
    {
        if (collection is not null)
        { throw new InvalidOperationException("Native event selection is already bound to a candidate world"); }
    }

    public void Install(GameState world, RuleDefinitions rules, OwnedList<string> civilizationNames)
    {
        RequireUnbound();
        if (world.Events.Loaded)
        {
            throw new InvalidOperationException("Fresh native definitions cannot replace saved event state");
        }
        var catalog = NativeEventContent.Load(pack, rules, civilizationNames);
        world.Events.Collection.Install(catalog.Inputs);
        Bind(world, catalog, rules, civilizationNames, new(catalog.Events.Select(e => new Binding(e.Id, e.Sound, false))), false);
    }

    /// <summary>Capture owned runtime records. The session owner must first establish a
    /// quiescent save boundary or separately persist the pending event operation.</summary>
    public NativeEventSnapshot Capture(GameState world)
    {
        if (!ReferenceEquals(collection, world.Events.Collection) || !world.Events.Loaded || Catalog is null
            || collection.Count != boundIds.Count)
        { throw new InvalidOperationException("Native event state is not bound to this world"); }
        var saved = new List<NativeSavedEvent>();
        for (int i = 0; i < collection.Count; ++i)
        {
            var entry = collection.At(i);
            if (!entries.TryGetValue(entry, out var definition) || definition.Id != boundIds[i])
            { throw new InvalidOperationException("Native event collection changed outside its content owner"); }
            saved.Add(new(definition.Id, Input(entry)));
        }
        return new(Catalog.Source.Owner, Catalog.Source.Receipt, new(saved))
        { EditedSounds = edited ? new(Enumerable.Range(0, collection.Count).Select(i => entries[collection.At(i)].Sound?.Id)) : null };
    }

    /// <summary>Restore explicit saved runtime records into a candidate whose F06 import
    /// did not install an event block. Validates all source/ID/media bindings before publication.
    /// Fresh definition values never overwrite consumed flags, wildcard bindings or stored text.</summary>
    public void Restore(GameState world, RuleDefinitions rules, OwnedList<string> civilizationNames, NativeEventSnapshot saved)
    {
        RequireUnbound();
        if (world.Events.Loaded || world.Events.Collection.Count != 0)
        { throw new InvalidOperationException("Native event restoration requires an empty, unloaded candidate event state"); }
        var catalog = NativeEventContent.Load(pack, rules, civilizationNames);
        if (saved.Owner != catalog.Source.Owner || saved.Source != catalog.Source.Receipt)
        { throw new InvalidDataException("Saved native events do not match the selected source"); }
        var inputs = new OwnedList<EventInput>(saved.Events.Select(e => e.State));
        var bindings = PrepareBindings(catalog, new(saved.Events.Select(e => e.Id)), saved.EditedSounds, inputs);
        world.Events.Collection.Install(inputs);
        Bind(world, catalog, rules, civilizationNames, bindings, saved.EditedSounds is not null);
    }

    private static EventInput Input(Event entry) => new(entry.Values,
        new(entry.Strings.ToArray().Select(s => s.Present ? s.Value : null)));

    private OwnedList<Binding> PrepareBindings(NativeEventCatalog catalog, OwnedList<string> ids,
        OwnedList<string?>? sounds, OwnedList<EventInput> inputs)
    {
        NativeEventSnapshotCodec.ValidateBindings(ids, sounds);
        if (inputs.Count != ids.Count || sounds is null && !ids.SequenceEqual(catalog.Events.Select(e => e.Id)))
        { throw new InvalidDataException("Native event identity/order is inconsistent"); }
        var result = new List<Binding>();
        for (int i = 0; i < ids.Count; ++i)
        {
            var input = inputs[i];
            if (input.Strings.Count != Event.StringCount)
            { throw new InvalidDataException("Native event requires all retained string slots"); }
            ResolvedResource? sound = sounds is null ? catalog.Events[i].Sound : sounds[i] is { } id
                ? pack.Resources.FirstOrDefault(r => r.Id == id && r.Kind == ResourceKind.Audio)
                    ?? throw new InvalidDataException("Edited event sound is not a declared audio resource")
                : null;
            bool classic = sounds is not null && sound is null;
            if (input.Values.Actions.PlayWaveFile && !classic
                && (sound is null || input.Strings[ScenarioPresentationActions.WaveNameField] != sound.File.Receipt.Path)
                || input.Values.Actions.PlayCdTrack && input.Values.CdTrack <= 0)
            { throw new InvalidDataException("Native event media is outside its declared binding"); }
            result.Add(new(ids[i], sound, classic));
        }
        return new(result);
    }

    private void Bind(GameState world, NativeEventCatalog catalog, RuleDefinitions rules, OwnedList<string> civilizationNames,
        OwnedList<Binding> prepared, bool isEdited)
    {
        var bindings = new Dictionary<Event, Binding>();
        for (int i = 0; i < prepared.Count; ++i)
        { bindings.Add(world.Events.Collection.At(i), prepared[i]); }
        var ids = new OwnedList<string>(prepared.Select(e => e.Id));
        collection = world.Events.Collection;
        entries = bindings;
        boundIds = ids;
        edited = isEdited;
        Catalog = catalog;
        bindingRules = rules;
        bindingNames = civilizationNames;
        world.Events.Loaded = true;
    }

    public IScenarioMedia WithClassicFallback(IScenarioMedia classic) => new Media(this, classic);

    private bool Find(Event entry, out Binding definition)
    {
        if (collection is not null && !collection.Contains(entry))
        {
            throw new InvalidOperationException("Native event media binding was invalidated");
        }
        return entries.TryGetValue(entry, out definition!);
    }

    private sealed class Media(NativeScenarioEvents owner, IScenarioMedia classic) : IScenarioMedia, IBoundScenarioMedia
    {
        public bool TryPlayWave(Event entry)
        {
            if (!owner.Find(entry, out var definition))
            {
                return false;
            }
            if (definition.ClassicWaveFallback)
            { return false; }
            var sound = definition.Sound;
            if (sound is null || !entry.Strings[ScenarioPresentationActions.WaveNameField].Present
                || entry.Strings[ScenarioPresentationActions.WaveNameField].Value != sound.File.Receipt.Path)
            {
                throw new InvalidOperationException("Native event sound requires an explicit matching resource binding");
            }
            owner.wave(sound);
            return true;
        }

        public bool TryPlayMusic(Event entry)
        {
            if (!owner.Find(entry, out _))
            {
                return false;
            }
            if (entry.Values.CdTrack <= 0)
            {
                throw new InvalidOperationException("Native event music requires a positive logical track");
            }
            owner.music(entry.Values.CdTrack);
            return true;
        }

        public string ScenarioDirectory => classic.ScenarioDirectory;
        public string HomeDirectory => classic.HomeDirectory;
        public bool WaveExists(string path) => classic.WaveExists(path);
        public void PlayWave(string path) => classic.PlayWave(path);
        public int CdTrackCount() => classic.CdTrackCount();
        public void CloseCd() => classic.CloseCd();
        public void PlayCdTrack(int track, bool forced) => classic.PlayCdTrack(track, forced);
    }
}
