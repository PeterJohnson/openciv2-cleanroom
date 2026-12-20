using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

public enum CitySpyAction { Embassy, Investigation, Theft, Detected, Building, Production, Water }

/// <summary>Remote human decisions and one-way notifications. The session owns peer mapping.</summary>
public interface INetworkDecisions
{
    void TradeSound(City.CaravanSound sound);
    void Delivery(City.CaravanDeliveryNotice notice);
    void Reciprocal(City.CaravanReciprocalNotice notice);
    void ProductionChange(City.ProductionWonderNotice notice);
    void Upgrade(City.LeonardoUpgradeNotice notice);
    void GoldenAge(GoldenAgeNotice notice);
    void WonderExpired(WonderExpiryNotice notice, string advance, string wonder);
    void AlmostWonder(City.AlmostWonderNotice notice);
    void Built(City.ImprovementCompletionNotice notice);
    void CapitalMoved(string city, string adjective);
    void Manhattan(int viewer, CitySlot city);
    void Historian();
    void Schism(CivilWarNotice notice);
    void Destroyed(CivilizationDestroyedNotice notice);
    void UnlockNation(int owner);
    void PublishMap();
    IEnumerator<bool> FlushPending();
    IEnumerator<bool> PublishRelations();
    void Uprising(BarbarianUprisingNotice notice);
    void RaiderLanding(BarbarianLandingNotice notice);
    void Warming(WarmingNotice notice);
    void Landing(int viewer, int civilization);
    void Launch(SpaceshipLaunchNotice notice);
    void ShipLost(SpaceshipLossNotice notice);
    void GovernmentChanged(int viewer, GovernmentChangeNotice notice, GovernmentAnnouncement names);
    void AllyNotice(DiplomaticWarNotice notice);
    void PublishDiplomacy();
    void MercenaryWar(int viewer, DiplomaticParty partner, DiplomaticParty target);
    void WarEnded(int viewer, int first, int second);
    void NuclearNotice(NuclearNotice notice);
    void TakenTechnology(TakenTechnologyNotice notice);
    void PlantedDevice(PlantedNuclearNotice notice);
    void BeginBlast();
    void BlastFeature(MapPoint point, MapFeatures feature, bool set);
    Func<bool>? EndBlast();
    void ShowNuke(int viewer, MapPoint target);
    void CombatOpening(int viewer, Units.CombatOpeningNotice notice);
    void Promotion(Units.CombatPromotionNotice notice);
    void CombatReports();
    void EndCombat(int viewer, MapPoint origin);
    void CombatLosses(int viewer, bool lost, int count);
    void Ransom(int viewer, int gold);
    void CombatAlert(Units.CombatFinalNoticeKind kind, int viewer, string defender, string attacker);
    void AskAlly(int viewer, int ally, int enemy);
    void CombatTreaty(Units.CombatTreatyNotice warning);
    void RequestApollo();
    void PublishApollo();
    void BarracksSound();
    void PartisanSound(int newOwner, int oldOwner);
    void PartisanNotice(City.CapturePartisansNotice notice);
    void DrawSquare(int viewer, MapPoint point);
    Func<bool> CaptureStatus();
    void CaptureNotice(City.CaptureNotice notice, MapPoint center);
    Func<int?> AskPalace(string capital, City.PalaceEscapeChoice offer);
    void PalaceMoved(string capital, City.PalaceEscapeChoice offer);
    void Incorruptible(int actor);
    Func<int?> AskBribe(int actor, int target, int price, bool affordable);
    Func<bool> RequestBribe(int target, int actor, int price);
    void ChatSpySound();
    void CitySpy(CityMissionContext mission, CitySpyAction action, int item = 0, string? name = null);
    void SpyRelocated(MapPoint origin, MapPoint destination);
    void SpyNotice(Units.SpyNotice notice);
    void UnitSabotage(UnitMissionSubject actor, UnitMissionSubject target);
    void SpyExplosion(MapPoint position);
    void SabotageRedraw(MapPoint position);
    void PublishBribe();
    void BribeNotices(int target, int actor, int victim);
    void Defeat(int civilization);
    void ScenarioStateChanged();
    void ScenarioLines(IReadOnlyList<string> lines);
    void Politics(int ai, int human, bool seekAlly);
    void Advance(int owner, int advance, int source, bool skipPedia);
    void Rates(int owner, bool check);
    void Government(int owner, bool all);
    bool Meet(int first, int second);
    bool Invite(int target);
    void Audience(int human, int ai, MapPoint focus);
    void Attitude(int actor, int target, int value);
    void Pretext(int actor, int victim);
}
