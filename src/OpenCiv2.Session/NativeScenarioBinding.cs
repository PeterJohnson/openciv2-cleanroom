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
        return content with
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
            TutorialText = (kind, values) => NativeTutorialText.Read(Profile.Pack, kind, values),
            CityNoticeText = (kind, values) => NativeCityNoticeText.Read(Profile.Pack, kind, values),
            TurnNoticeText = (kind, values) => NativeTurnNoticeText.Read(Profile.Pack, kind, values),
            GovernmentText = (kind, values) => NativeGovernmentText.Read(Profile.Pack, kind, values),
            RateText = (kind, values) => NativeRateText.Read(Profile.Pack, kind, values),
            ResearchText = new NativeResearchText(Profile.Pack).Read,
            ForeignText = new NativeForeignText(Profile.Pack).Read,
            AudienceText = new NativeAudienceText(Profile.Pack).Read,
            DiplomacyText = new NativeDiplomacyText(Profile.Pack).Read,
            MovementText = new NativeMovementText(Profile.Pack).Read,
            UnitActionText = new NativeUnitActionText(Profile.Pack).Read,
            ProductionText = new NativeProductionText(Profile.Pack).Read,
            SpaceshipText = new NativeSpaceshipText(Profile.Pack).Read,
            ResearchInformationText = new NativeResearchInformationText(Profile.Pack).Read,
            MissionOptions = () => NativeEspionageText.Missions(Profile.Pack),
            RevoltOptions = () => NativeEspionageText.Revolt(Profile.Pack),
            Ransom = new NativeRansomText(Profile.Pack),
            FormatCalendar = (year, monthly) => NativeCalendarText.Format(Profile.Pack, year, monthly),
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

