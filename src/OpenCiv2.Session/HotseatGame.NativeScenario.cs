using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed partial class HotseatGame
{
    /// <summary>Explicit native package over a declared Classic world. S01/N04 still owns
    /// load-time authentication, local options and the final roster. Scripts require a separate
    /// session-authority host; rejecting EnableScripts never silently starts a recovery game.</summary>
    public static (CoreLoadStatus? Status, HotseatGame? Game) StartNativeScenario(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, NativeScenarioSelection selection, ScenarioHotseatServices services,
        Func<bool>? retry = null, CancellationToken cancellation = default, string call = "native-hotseat-scenario")
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(selection.PlayWave);
        ArgumentNullException.ThrowIfNull(selection.PlayMusic);
        if (selection.EnableScripts)
        { throw new NotSupportedException("Native hotseat scenario tasks require their session-authority host"); }
        var pack = selection.Content.Load();
        var selected = pack.Scenarios.SingleOrDefault(s => s.Id == selection.ScenarioId)
            ?? throw new InvalidDataException("Selected native scenario is not declared in the pack");
        if (selected.World is null)
        { throw new InvalidDataException("Native scenario entry requires its declared starting world"); }
        var stored = ClassicFiles.DecodeStoredSave(selected.World.Bytes.ToArray());
        var globals = StateConversion.ToLive(stored.Globals);
        if (!globals.Status.HasScenario || globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat) || stored.Events is not null)
        { throw new InvalidDataException("Native hotseat scenario entry requires a local scenario world without saved events"); }
        var common = services.Loading.Common with { Bundle = pack.Gameplay.Bundle, Values = pack.Gameplay.Bundle.Values };
        string path = common.HomeDirectory.TrimEnd('\\') + "\\native-" + selected.Id + ".SCN";
        bool first = true;
        string? Choose()
        {
            if (!first && retry?.Invoke() != true)
            { return null; }
            first = false;
            return path;
        }
        var profile = new NativeScenarioProfile(selection.Content, pack, selected.Id, selection.PlayWave, selection.PlayMusic);
        return StartScenarioCore(identity, seeds, preferences,
            services with { Loading = services.Loading with { Common = common }, ChooseFile = Choose }, cancellation, call, profile);
    }

    /// <summary>Restore the native event catalog and its saved runtime state before F06
    /// completion. Like Classic HOT loading, this profile uses explicitly supplied RNG seeds.</summary>
    public static (CoreLoadStatus Status, HotseatGame? Game) LoadScenarioContinuation(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, string path, ReadOnlySpan<byte> capsule, LoadedHotseatServices services,
        Action<ResolvedResource> playWave, Action<int> playMusic, string call = "native-hotseat-continuation")
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(playWave);
        ArgumentNullException.ThrowIfNull(playMusic);
        var saved = ScenarioContinuationCodec.Decode(capsule);
        if (ClassicFiles.DecodeStoredSave(saved.ClassicWorld.ToArray()).Globals.Multiplayer != (short)GameMode.Hotseat)
        { throw new InvalidDataException("Native hotseat continuation requires a hotseat world"); }
        var common = services.Common;
        var configured = common with
        {
            Bundle = saved.Pack.Gameplay.Bundle,
            Values = saved.Pack.Gameplay.Bundle.Values,
            Input = (runtime, files) =>
            {
                var input = common.Input(runtime, files);
                return input with { Input = input.Input with { Storage = new RuleContinuationInput(path, saved.ClassicWorld.ToArray()) } };
            }
        };
        return Load(identity, seeds, preferences, path, services with { Common = configured }, call, saved.Identity,
            new(saved.Content, saved.Pack, saved.ScenarioId, playWave, playMusic), saved.Events);
    }
}
