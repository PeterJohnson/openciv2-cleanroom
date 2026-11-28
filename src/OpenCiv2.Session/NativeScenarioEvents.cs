using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed record NativeEventBindingState(PackIdentity Owner, FileReceipt Source, OwnedList<string> Events,
    RuleDefinitions Rules, OwnedList<string> CivilizationNames);

/// <summary>Explicit native event selection for one candidate world. Stages definitions
/// before publication and binds media to the actual installed records, not their filenames.
/// Fresh definition installation is separate from restoration of saved event state.</summary>
public sealed class NativeScenarioEvents(ResolvedPack pack, Action<ResolvedResource> playWave, Action<int> playMusic)
{
    private readonly Action<ResolvedResource> wave = playWave ?? throw new ArgumentNullException(nameof(playWave));
    private readonly Action<int> music = playMusic ?? throw new ArgumentNullException(nameof(playMusic));
    private EventCollection? collection;
    private Dictionary<Event, NativeEventDefinition> entries = [];
    private RuleDefinitions? bindingRules;
    private OwnedList<string>? bindingNames;
    public NativeEventCatalog? Catalog { get; private set; }

    public NativeEventBindingState CaptureBindings(GameState world)
    {
        var saved = Capture(world);
        return new(saved.Owner, saved.Source, new(saved.Events.Select(e => e.Id)), bindingRules!, bindingNames!);
    }

    /// <summary>Rebind source/media identities to an exact restored event collection without
    /// installing definitions, renewing IDs, normalizing values or breaking string aliases.</summary>
    public void Rebind(GameState world, NativeEventBindingState saved)
    {
        RequireUnbound();
        var catalog = NativeEventContent.Load(pack, saved.Rules, saved.CivilizationNames);
        if (!world.Events.Loaded || saved.Owner != catalog.Source.Owner || saved.Source != catalog.Source.Receipt
            || !saved.Events.SequenceEqual(catalog.Events.Select(e => e.Id)) || world.Events.Collection.Count != catalog.Events.Count)
        { throw new InvalidDataException("Restored native event bindings do not match the selected source"); }
        for (int i = 0; i < catalog.Events.Count; ++i)
        {
            var definition = catalog.Events[i];
            var entry = world.Events.Collection.At(i);
            if (entry.Values.Actions.PlayWaveFile && (definition.Sound is null
                || !entry.Strings[ScenarioPresentationActions.WaveNameField].Present
                || entry.Strings[ScenarioPresentationActions.WaveNameField].Value != definition.Sound.File.Receipt.Path)
                || entry.Values.Actions.PlayCdTrack && entry.Values.CdTrack <= 0)
            { throw new InvalidDataException("Restored native event media is outside its declared resources"); }
        }
        Bind(world, catalog, saved.Rules, saved.CivilizationNames);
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
        Bind(world, catalog, rules, civilizationNames);
    }

    /// <summary>Capture owned runtime records. The session owner must first establish a
    /// quiescent save boundary or separately persist the pending event operation.</summary>
    public NativeEventSnapshot Capture(GameState world)
    {
        if (!ReferenceEquals(collection, world.Events.Collection) || !world.Events.Loaded || Catalog is null
            || collection.Count != Catalog.Events.Count)
        { throw new InvalidOperationException("Native event state is not bound to this world"); }
        var saved = new List<NativeSavedEvent>();
        for (int i = 0; i < collection.Count; ++i)
        {
            var entry = collection.At(i);
            if (!entries.TryGetValue(entry, out var definition) || definition.Id != Catalog.Events[i].Id)
            { throw new InvalidOperationException("Native event collection changed outside its content owner"); }
            saved.Add(new(definition.Id, new(entry.Values,
                new(Enumerable.Range(0, Event.StringCount).Select(field => entry.Strings[field].Present ? entry.Strings[field].Value : null)))));
        }
        return new(Catalog.Source.Owner, Catalog.Source.Receipt, new(saved));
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
        if (saved.Owner != catalog.Source.Owner || saved.Source != catalog.Source.Receipt
            || saved.Events.Count != catalog.Events.Count)
        { throw new InvalidDataException("Saved native events do not match the selected source"); }
        for (int i = 0; i < catalog.Events.Count; ++i)
        {
            var definition = catalog.Events[i];
            var entry = saved.Events[i];
            if (entry.Id != definition.Id || entry.State.Strings.Count != Event.StringCount)
            { throw new InvalidDataException("Saved native event identity/order is inconsistent"); }
            if (entry.State.Values.Actions.PlayWaveFile && (definition.Sound is null
                || entry.State.Strings[ScenarioPresentationActions.WaveNameField] != definition.Sound.File.Receipt.Path))
            { throw new InvalidDataException("Saved native event sound has no matching declared resource"); }
            if (entry.State.Values.Actions.PlayCdTrack && entry.State.Values.CdTrack <= 0)
            { throw new InvalidDataException("Saved native event music requires a positive logical track"); }
        }
        world.Events.Collection.Install(new(saved.Events.Select(e => e.State)));
        Bind(world, catalog, rules, civilizationNames);
    }

    private void Bind(GameState world, NativeEventCatalog catalog, RuleDefinitions rules, OwnedList<string> civilizationNames)
    {
        var bindings = new Dictionary<Event, NativeEventDefinition>();
        for (int i = 0; i < catalog.Events.Count; ++i)
        {
            bindings.Add(world.Events.Collection.At(i), catalog.Events[i]);
        }
        collection = world.Events.Collection;
        entries = bindings;
        Catalog = catalog;
        bindingRules = rules;
        bindingNames = civilizationNames;
        world.Events.Loaded = true;
    }

    public IScenarioMedia WithClassicFallback(IScenarioMedia classic) => new Media(this, classic);

    private bool Find(Event entry, out NativeEventDefinition definition)
    {
        if (!entries.TryGetValue(entry, out definition!))
        {
            return false;
        }
        if (!collection!.Contains(entry))
        {
            throw new InvalidOperationException("Native event media binding was invalidated");
        }
        return true;
    }

    private sealed class Media(NativeScenarioEvents owner, IScenarioMedia classic) : IScenarioMedia, IBoundScenarioMedia
    {
        public bool TryPlayWave(Event entry)
        {
            if (!owner.Find(entry, out var definition))
            {
                return false;
            }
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
