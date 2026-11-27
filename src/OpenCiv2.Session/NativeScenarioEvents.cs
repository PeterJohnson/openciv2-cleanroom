using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Explicit native event selection for one candidate world. Stages definitions
/// before publication and binds media to the actual installed records, not their filenames.
/// Fresh definition installation is separate from restoration of saved event state.</summary>
public sealed class NativeScenarioEvents(ResolvedPack pack, Action<ResolvedResource> playWave, Action<int> playMusic)
{
    private readonly Action<ResolvedResource> wave = playWave ?? throw new ArgumentNullException(nameof(playWave));
    private readonly Action<int> music = playMusic ?? throw new ArgumentNullException(nameof(playMusic));
    private EventCollection? collection;
    private Dictionary<Event, NativeEventDefinition> entries = [];
    public NativeEventCatalog? Catalog { get; private set; }

    public void Install(GameState world, RuleDefinitions rules, OwnedList<string> civilizationNames)
    {
        if (collection is not null)
        {
            throw new InvalidOperationException("Native event selection is already bound to a candidate world");
        }
        if (world.Events.Loaded)
        {
            throw new InvalidOperationException("Fresh native definitions cannot replace saved event state");
        }
        var catalog = NativeEventContent.Load(pack, rules, civilizationNames);
        world.Events.Collection.Install(catalog.Inputs);
        var bindings = new Dictionary<Event, NativeEventDefinition>();
        for (int i = 0; i < catalog.Events.Count; ++i)
        {
            bindings.Add(world.Events.Collection.At(i), catalog.Events[i]);
        }
        collection = world.Events.Collection;
        entries = bindings;
        Catalog = catalog;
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
