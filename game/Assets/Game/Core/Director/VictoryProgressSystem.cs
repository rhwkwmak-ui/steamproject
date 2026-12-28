using System;
using System.Collections.Generic;
using LivingNation.Core.Sim;

namespace LivingNation.ZeldaDirector
{
    public enum CampaignVictoryKind
    {
        None = 0,
        Conquest = 1,
        Culture = 2,
        Economic = 3
    }

    public struct VictoryProgressReport
    {
        public int ConquestPercent;
        public int CulturePercent;
        public int EconomicPercent;
        public CampaignVictoryKind Achieved;
        public string ConquestDetail;
        public string CultureDetail;
        public string EconomicDetail;
    }

    [Serializable]
    public sealed class VictorySnapshot
    {
        public int AchievedVictory;
        public bool VictoryAcknowledged;
    }

    // Stage 5: Prototype progress tracker for Conquest, Culture, and Economic victory paths.
    // NOTE: Thresholds below are EXPERIMENTAL PROTOTYPE VALUES per docs/40, not final release tuning.
    // Defeat rule invariant: ONLY Capital Castle falling (Tribulation.Fallen) triggers defeat.
    public sealed class VictoryProgressSystem
    {
        public const int PrototypeConquestTribulationGoal = 10;
        public const int PrototypeCultureHappinessGoal = 88;
        public const int PrototypeCultureResearchGoal = 2;
        public const int PrototypeEconomicGoldGoal = 5000;
        public const int PrototypeEconomicResearchGoal = 2;
        public const int PrototypeEconomicTreatyGoal = 2;

        public CampaignVictoryKind Achieved { get; private set; }
        public bool VictoryAcknowledged { get; set; }

        public static string VictoryLabel(CampaignVictoryKind kind)
        {
            switch (kind)
            {
                case CampaignVictoryKind.Conquest: return "정복 승리 (프로토타입)";
                case CampaignVictoryKind.Culture: return "문화 승리 (프로토타입)";
                case CampaignVictoryKind.Economic: return "경제 승리 (프로토타입)";
                default: return "진행 중";
            }
        }

        public VictoryProgressReport Evaluate(
            int playerIndex,
            DirectorWorldCoordinator dir,
            IResourceLedger ledger,
            DiplomacyState diplomacy,
            bool triggerEventIfNew,
            List<DirectorEvent> events,
            long tick)
        {
            var r = new VictoryProgressReport { Achieved = Achieved };
            if (dir == null) return r;

            // 1) Conquest (Experimental): own capture zones + territory Tier 5 or Tribulation Stage 10 cleared
            int totalZones = Math.Max(1, dir.Tactical.Zones.Count);
            int ownedZones = 0;
            for (int i = 0; i < dir.Tactical.Zones.Count; i++)
                if (dir.Tactical.Zones[i].OwnerFaction == playerIndex) ownedZones++;
            int terrTier = dir.Territory != null ? dir.Territory.CurrentTier : 1;
            int tribCleared = dir.Tribulation != null ? dir.Tribulation.HighestClearedStage : 0;
            double conqZone = (double)ownedZones / totalZones;
            double conqReach = Math.Max(
                Math.Min(1.0, (double)terrTier / TerritoryExpansionSystem.MaxTier),
                Math.Min(1.0, (double)tribCleared / PrototypeConquestTribulationGoal));
            bool conquestMet = ownedZones == totalZones &&
                (terrTier >= TerritoryExpansionSystem.MaxTier || tribCleared >= PrototypeConquestTribulationGoal);
            r.ConquestPercent = DisplayPercent(conqZone * 0.5 + conqReach * 0.5, conquestMet);
            r.ConquestDetail = "요충지 " + ownedZones + "/" + dir.Tactical.Zones.Count + " · 영토 " + terrTier + "/" + TerritoryExpansionSystem.MaxTier + " · 고난 " + tribCleared + "/" + PrototypeConquestTribulationGoal;

            // 2) Culture (Experimental): happiness >= 88, civic research >= 2, landmarks cleared
            int totalLandmarks = Math.Max(1, dir.Hero.Landmarks.Count);
            int clearedLandmarks = 0;
            for (int i = 0; i < dir.Hero.Landmarks.Count; i++)
                if (dir.Hero.Landmarks[i].Cleared) clearedLandmarks++;
            double cultHappy = Math.Min(1.0, dir.Civic.Happiness / PrototypeCultureHappinessGoal);
            double cultCivic = Math.Min(1.0, (double)dir.Civic.CivicResearchTier / PrototypeCultureResearchGoal);
            double cultLand = (double)clearedLandmarks / totalLandmarks;
            bool cultureMet = dir.Civic.Happiness >= PrototypeCultureHappinessGoal &&
                dir.Civic.CivicResearchTier >= PrototypeCultureResearchGoal && clearedLandmarks == totalLandmarks;
            r.CulturePercent = DisplayPercent(cultHappy * 0.34 + cultCivic * 0.33 + cultLand * 0.33, cultureMet);
            r.CultureDetail = "민심 " + (int)Math.Floor(dir.Civic.Happiness) + "/" + PrototypeCultureHappinessGoal + " · 내정 연구 " + dir.Civic.CivicResearchTier + "/" + PrototypeCultureResearchGoal + " · 유적 " + clearedLandmarks + "/" + dir.Hero.Landmarks.Count;

            // 3) Economic (Experimental): gold >= 5000, economy research >= 2, trade treaties >= 2
            int gold = ledger != null ? ledger.Amount("gold") : 0;
            int treaties = 0;
            if (diplomacy != null)
            {
                for (int n = 0; n < diplomacy.Count; n++)
                {
                    if (n == playerIndex) continue;
                    var pair = diplomacy.Pair(playerIndex, n);
                    if (pair != null && pair.Has(TreatyFlags.Trade)) treaties++;
                }
            }
            double econGold = Math.Min(1.0, (double)gold / PrototypeEconomicGoldGoal);
            double econRes = Math.Min(1.0, (double)dir.Civic.EconomyResearchTier / PrototypeEconomicResearchGoal);
            double econTrade = Math.Min(1.0, (double)treaties / PrototypeEconomicTreatyGoal);
            bool economicMet = gold >= PrototypeEconomicGoldGoal &&
                dir.Civic.EconomyResearchTier >= PrototypeEconomicResearchGoal && treaties >= PrototypeEconomicTreatyGoal;
            r.EconomicPercent = DisplayPercent(econGold * 0.4 + econRes * 0.3 + econTrade * 0.3, economicMet);
            r.EconomicDetail = "금화 " + gold + "/" + PrototypeEconomicGoldGoal + " · 경제 연구 " + dir.Civic.EconomyResearchTier + "/" + PrototypeEconomicResearchGoal + " · 무역협정 " + treaties + "/" + PrototypeEconomicTreatyGoal;

            if (Achieved == CampaignVictoryKind.None && triggerEventIfNew)
            {
                if (conquestMet) Achieved = CampaignVictoryKind.Conquest;
                else if (cultureMet) Achieved = CampaignVictoryKind.Culture;
                else if (economicMet) Achieved = CampaignVictoryKind.Economic;

                if (Achieved != CampaignVictoryKind.None && events != null)
                {
                    events.Add(new DirectorEvent(
                        tick,
                        DirectorEventKind.CampaignVictory,
                        (int)Achieved,
                        dir.Hero.CastleCell,
                        100,
                        "승리 조건 달성: " + VictoryLabel(Achieved) + "! 계속 플레이하거나 새 캠페인을 시작할 수 있습니다."));
                }
            }

            r.Achieved = Achieved;
            return r;
        }

        private static int DisplayPercent(double progress, bool requirementsMet)
        {
            return requirementsMet ? 100 : Math.Min(99, (int)Math.Round(progress * 100.0));
        }

        public VictorySnapshot Capture()
        {
            return new VictorySnapshot
            {
                AchievedVictory = (int)Achieved,
                VictoryAcknowledged = VictoryAcknowledged
            };
        }

        public void Restore(VictorySnapshot save)
        {
            if (save == null) return;
            if (Enum.IsDefined(typeof(CampaignVictoryKind), save.AchievedVictory))
                Achieved = (CampaignVictoryKind)save.AchievedVictory;
            VictoryAcknowledged = save.VictoryAcknowledged;
        }
    }
}
