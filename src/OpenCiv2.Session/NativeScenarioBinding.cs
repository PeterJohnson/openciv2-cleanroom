using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

internal sealed record NativeScenarioProfile(ContentArchive Content, ResolvedPack Pack, string Id,
    Action<ResolvedResource> PlayWave, Action<int> PlayMusic, bool EnableScripts = false);
internal sealed record NativeScenarioBinding(NativeScenarioProfile Profile, NativeScenarioEvents Events, bool InitialCityContent = false)
{
    public LoadedContent LoadContent(Func<LoadedContent> host)
        => Profile.Pack.Scenarios.Single(s => s.Id == Profile.Id).RuleSource == ScenarioRuleSource.Package
            ? new(NativeRules.Load(Profile.Pack).Input) : host();

    public SinglePlayerGameplayContent Gameplay(SinglePlayerGameplayContent content, RuleDefinitions rules)
    {
        var names = NativeCityContent.LoadNames(Profile.Pack, rules, TextComparison.AsciiNameEqual);
        var update = NativeCityContent.LoadPreferences(Profile.Pack, rules, TextComparison.AsciiNameEqual, InitialCityContent);
        // Keep caller-owned preferences intact if admission fails. Native owner restoration
        // resolves stable IDs; later improvement renaming is not a new classic conversion.
        var preferences = new CityPreferences { NoDefend = content.CityPreferences.NoDefend, Count = content.CityPreferences.Count };
        content.CityPreferences.BuildOrder.CopyTo(preferences.BuildOrder, 0);
        preferences.Apply(update.Update);
        return NativeGameplayText.Apply(content, Profile.Pack) with
        {
            Names = names.Catalog,
            CityPreferences = preferences,
            Media = Events.WithClassicFallback(content.Media),
            PrepareScenarioText = static lines => lines,
            Council = () => NativeCouncilContent.Load(Profile.Pack),
            Throne = () => NativeThroneContent.Load(Profile.Pack),
            EndingText = null,
            ArrivalText = null,
            NativeEndingText = (kind, values) => OpenCiv2.Formats.Content.NativeEndingText.Read(Profile.Pack, kind, values),
            MissionOptions = () => NativeEspionageText.Missions(Profile.Pack),
            RevoltOptions = () => NativeEspionageText.Revolt(Profile.Pack),
            Ransom = new NativeRansomText(Profile.Pack),
            ProductionAdvice = () => new NativeProductionAdviceText(Profile.Pack)
        };
    }
    public IFileStorage Storage(IFileStorage target, GameRuleIdentity identity, SessionRuntime runtime, bool autosave = false)
        => new ScenarioContinuationStorage(target, identity, Profile.Content, Profile.Id, () => Events.Capture(runtime.World), autosave, () => runtime.Process.Rules);
    public LocalAutosaveTarget Autosave(LocalAutosaveTarget target, GameRuleIdentity identity, SessionRuntime runtime)
    {
        var services = target.Services;
        return target with
        {
            Services = services with
            {
                Storage = Storage(services.Storage, identity, runtime, autosave: true),
                IncludeEvents = false,
                CanSave = () => !Profile.EnableScripts && !runtime.ScenarioAuthorityUsed && services.CanSave?.Invoke() != false,
                Rename = (from, to) => services.Rename(RuleContinuationStorage.AutosavePath(from), RuleContinuationStorage.AutosavePath(to))
            }
        };
    }
}

/// <summary>Shared Modern messages for packaged worlds and classic imports. The owner
/// separately binds rules, events, media and the sources that classic files can override.</summary>
public static class NativeGameplayText
{
    public static SinglePlayerGameplayContent Apply(SinglePlayerGameplayContent content, ResolvedPack pack)
        => content with
        {
            TutorialText = (kind, values) => NativeTutorialText.Read(pack, kind, values),
            CityNoticeText = (kind, values) => NativeCityNoticeText.Read(pack, kind, values),
            TurnNoticeText = (kind, values) => NativeTurnNoticeText.Read(pack, kind, values),
            GovernmentText = (kind, values) => NativeGovernmentText.Read(pack, kind, values),
            RateText = (kind, values) => NativeRateText.Read(pack, kind, values),
            ResearchText = new NativeResearchText(pack).Read,
            ForeignText = new NativeForeignText(pack).Read,
            AudienceText = new NativeAudienceText(pack).Read,
            DiplomacyText = new NativeDiplomacyText(pack).Read,
            MovementText = new NativeMovementText(pack).Read,
            UnitActionText = new NativeUnitActionText(pack).Read,
            ProductionText = new NativeProductionText(pack).Read,
            SpaceshipText = new NativeSpaceshipText(pack).Read,
            ResearchInformationText = new NativeResearchInformationText(pack).Read,
            FormatCalendar = (year, monthly) => NativeCalendarText.Format(pack, year, monthly)
        };
}
