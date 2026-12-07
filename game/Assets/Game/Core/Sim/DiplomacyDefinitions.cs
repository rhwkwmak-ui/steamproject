using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // 성격별 외교 판단 배율. 숫자는 Resources/Diplomacy.json의 실험값이며 본편 밸런스 확정이 아니다.
    [Serializable] public sealed class PersonalityWeights
    {
        public string id;
        public double aggression;     // 국경 긴장 조성·선제 전쟁 (0이면 선제 전쟁 안 함)
        public double loyalty;        // 동맹 의무·공동 참전
        public double generosity;     // 피침국 물자 원조
        public double sanctionZeal;   // 제재 참여
        public double mediation;      // 평화 중재
        public double tradeAppetite;  // 교역 손실 회피 (높을수록 제재·전쟁을 꺼림)
        public double tradeThreshold; // 거래 수락 기준 배율 (기존: 상인 1.05, 평화 0.90, 그 외 1.0)
    }

    // Authoring DTO for every diplomacy number. Loaded/validated once and never mutated by gameplay.
    // Credibility, opinion, trust and tension are integers on a 0..100 scale.
    [Serializable] public sealed class DiplomacyRules
    {
        public int intervalTicks, maxAlliances, maxActiveWars;
        // 대외신인도(국가 단위, 세계 전체가 보는 평판)와 쌍별 호감도·신뢰
        public int startCredibility, credibilityBaseline, credibilityRecoveryIntervals;
        public int startOpinion, treatyOpinion, startTrust, opinionDriftIntervals;
        // 단계적 제재: 경고 → 관세 → 금수
        public int warnBelow, tariffBelow, embargoBelow, sanctionLiftMargin, coalitionSize;
        public double warningPremium, tariffPremium, credibilityPremiumPerPoint;
        // 전쟁 개시
        public int punitiveWarBelow, warTensionMin, borderTension, tensionDecay, powerRatioPercent, warChancePercent;
        public double warScoreThreshold, joinThreshold, supportThreshold;
        // 외교·경제 전쟁의 비용과 종료
        public int warGoldCost, warFoodCost, wearinessPerInterval, wearinessUnpaid, wearinessRecovery, peaceWeariness, leaveWeariness;
        public int truceTicks, nonAggressionTicks, allianceCallTicks, mediationTicks;
        // 대외신인도 변화량 (양수로 적고 부호는 코드가 적용)
        public int penaltyUnprovokedWar, penaltyBreakNonAggression, penaltyAttackAlly, penaltyCancelTrade, penaltyCancelNonAggression, penaltyLeaveAlliance, penaltyRefuseCall, penaltyRefuseMediation;
        public int rewardHonorCall, rewardAidVictim, rewardMediation;
        // 협정 수락 조건
        public int tradeMinTrust, tradeTreatyTrust, tradeTreatyTension, nonAggressionOpinion, nonAggressionCredibility, allianceOpinion, allianceTrust, allianceCredibility, treatyProposalPercent;
        // 원조·선물
        public int aidFood, aidGold, aidCooldownTicks, giftValuePerOpinion, giftOpinionCap;
        // AI끼리의 식량 거래
        public int foodShortage, aiFoodAmount, aiFoodGold;
        // 국력(전투 시스템 전까지의 판단용 지표)과 시장 위험
        public double powerPerUnit, powerPerIron, powerPerGold;
        public double warRisk, sanctionRisk, credibilityRisk;
        public PersonalityWeights[] personalities;

        public PersonalityWeights Personality(string id)
        {
            if (personalities != null) foreach (var p in personalities) if (p != null && p.id == id) return p;
            return null;
        }

        public void Validate(WorldDefinition world)
        {
            Positive(intervalTicks, 100000, "intervalTicks"); Positive(maxAlliances, 64, "maxAlliances"); Positive(maxActiveWars, 64, "maxActiveWars");
            Positive(credibilityRecoveryIntervals, 10000, "credibilityRecoveryIntervals"); Positive(opinionDriftIntervals, 10000, "opinionDriftIntervals");
            foreach (int v in new[] { startCredibility, credibilityBaseline, startOpinion, treatyOpinion, startTrust, warnBelow, tariffBelow, embargoBelow, punitiveWarBelow, warTensionMin, peaceWeariness, leaveWeariness,
                                      tradeMinTrust, tradeTreatyTrust, tradeTreatyTension, nonAggressionOpinion, nonAggressionCredibility, allianceOpinion, allianceTrust, allianceCredibility, treatyProposalPercent, warChancePercent })
                if (v < 0 || v > 100) throw new ArgumentException("Diplomacy threshold outside 0..100.");
            if (!(embargoBelow < tariffBelow && tariffBelow < warnBelow) || punitiveWarBelow > embargoBelow) throw new ArgumentException("Sanction thresholds must be embargo < tariff < warning and punitive <= embargo.");
            foreach (int v in new[] { sanctionLiftMargin, borderTension, tensionDecay, wearinessPerInterval, wearinessUnpaid, wearinessRecovery, warGoldCost, warFoodCost, coalitionSize,
                                      penaltyUnprovokedWar, penaltyBreakNonAggression, penaltyAttackAlly, penaltyCancelTrade, penaltyCancelNonAggression, penaltyLeaveAlliance, penaltyRefuseCall, penaltyRefuseMediation,
                                      rewardHonorCall, rewardAidVictim, rewardMediation, aidFood, aidGold, giftOpinionCap, foodShortage, aiFoodAmount, aiFoodGold })
                if (v < 0 || v > 10000) throw new ArgumentException("Diplomacy amount outside 0..10000.");
            foreach (int v in new[] { truceTicks, nonAggressionTicks, allianceCallTicks, mediationTicks, aidCooldownTicks, giftValuePerOpinion, powerRatioPercent })
                if (v < 1 || v > 100000000) throw new ArgumentException("Diplomacy duration/ratio must be positive.");
            foreach (double v in new[] { warningPremium, tariffPremium, credibilityPremiumPerPoint, warScoreThreshold, joinThreshold, supportThreshold, powerPerUnit, powerPerIron, powerPerGold, warRisk, sanctionRisk, credibilityRisk })
                if (!WorldDefinition.Finite(v) || v < 0 || v > 1000) throw new ArgumentException("Invalid diplomacy rate.");
            if (personalities == null || personalities.Length == 0) throw new ArgumentException("Diplomacy personalities missing.");
            var ids = new HashSet<string>();
            foreach (var p in personalities)
            {
                if (p == null || string.IsNullOrEmpty(p.id) || !ids.Add(p.id)) throw new ArgumentException("Duplicate or empty personality.");
                foreach (double v in new[] { p.aggression, p.loyalty, p.generosity, p.sanctionZeal, p.mediation, p.tradeAppetite })
                    if (!WorldDefinition.Finite(v) || v < 0 || v > 10) throw new ArgumentException("Invalid personality weight " + p.id);
                if (!WorldDefinition.Finite(p.tradeThreshold) || p.tradeThreshold < 0.1 || p.tradeThreshold > 10) throw new ArgumentException("Invalid trade threshold " + p.id);
            }
            foreach (var leader in world.leaders)
                if (Personality(leader.personality) == null) throw new ArgumentException("No diplomacy personality for " + leader.id);
        }

        private static void Positive(int value, int max, string name)
        { if (value < 1 || value > max) throw new ArgumentException("Invalid diplomacy " + name); }
    }
}
