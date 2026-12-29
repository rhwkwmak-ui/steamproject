using System;
using System.Collections.Generic;

namespace LivingNation.ZeldaDirector
{
    public enum CampaignOathKind
    {
        Standard = 0,
        GoldenAge = 1,
        IronTrial = 2,
        ArcaneStorm = 3
    }

    public enum TribulationMutatorKind
    {
        None = 0,
        IronHide = 1,
        SwiftRaiders = 2,
        RegeneratingHorde = 3,
        BountyCaravan = 4,
        ApexOverlord = 5
    }

    public enum KingdomBoonKind
    {
        None = 0,
        SunCrown = 1,
        CitadelMasonry = 2,
        GoldenCharter = 3,
        GrailFervor = 4,
        HornOfPlenty = 5,
        StormBastion = 6
    }

    public enum DiplomaticIncidentKind
    {
        None = 0,
        MerchantCaravan = 1,
        BorderSkirmish = 2,
        CulturalEnvoy = 3,
        FamineReliefCall = 4,
        RelicExpedition = 5,
        JointManeuver = 6
    }

    public sealed class RacialDoctrineInfo
    {
        public readonly string RaceId;
        public readonly string DoctrineTitle;
        public readonly string BuildingSynergySummary;
        public readonly string MilitaryIdentitySummary;
        public readonly string ApexTechName;
        public readonly string ApexTechEffectSummary;

        public RacialDoctrineInfo(
            string raceId,
            string doctrineTitle,
            string buildingSynergySummary,
            string militaryIdentitySummary,
            string apexTechName,
            string apexTechEffectSummary)
        {
            RaceId = raceId;
            DoctrineTitle = doctrineTitle;
            BuildingSynergySummary = buildingSynergySummary;
            MilitaryIdentitySummary = militaryIdentitySummary;
            ApexTechName = apexTechName;
            ApexTechEffectSummary = apexTechEffectSummary;
        }
    }

    [Serializable]
    public sealed class DiplomaticIncidentSnapshot
    {
        public int Kind;
        public int NationIndex;
        public string LeaderName;
        public string Personality;
        public string Title;
        public string Dialogue;
        public double RemainingSeconds;
    }

    [Serializable]
    public sealed class KingdomProgressionSnapshot
    {
        public int MilestoneStep;
        public int RacialApexTier;
        public int CampaignOath;
        public int PendingBoonChoicesCount;
        public int[] OfferedBoons;
        public int[] UnlockedBoons;
        public int TotalIncidentsResolved;
        public double IncidentCooldownSeconds;
        public DiplomaticIncidentSnapshot ActiveIncident;
    }

    public struct DiplomaticIncidentOption
    {
        public readonly string Label;
        public readonly string EffectPreview;

        public DiplomaticIncidentOption(string label, string effectPreview)
        {
            Label = label;
            EffectPreview = effectPreview;
        }
    }

    public sealed class DiplomaticIncidentResolution
    {
        public int NationIndex;
        public int OpinionDelta;
        public int TrustDelta;
        public int CredibilityDelta;
        public int TensionDelta;
        public int HappinessDelta;
        public int MoraleDelta;
        public bool HealAllUnits;
        public string Summary;
    }

    // Unified progression, racial apex doctrine, diplomatic envoy incidents,
    // late-game relic boons, and replayable campaign oaths.
    // All state lives in an optional snapshot on DirectorWorldSnapshot so older saves remain compatible.
    public sealed class KingdomProgressionSystem
    {
        public const int TotalEarlyMilestones = 5;
        public const int MaxRacialApexTier = 2;
        public const double FirstIncidentDelaySeconds = 110.0;
        public const double RepeatIncidentDelaySeconds = 175.0;
        public const double IncidentLifetimeSeconds = 95.0;

        private readonly List<KingdomBoonKind> unlockedBoons = new List<KingdomBoonKind>();
        private readonly KingdomBoonKind[] offeredBoons = new KingdomBoonKind[3];
        private bool hasPendingBoonOffer;
        private int lastBoonStageAwarded;

        public int MilestoneStep { get; private set; }
        public bool AllMilestonesCompleted { get { return MilestoneStep >= TotalEarlyMilestones; } }
        public int RacialApexTier { get; private set; }
        public CampaignOathKind Oath { get; private set; }
        public int TotalIncidentsResolved { get; private set; }
        public double IncidentCooldownSeconds { get; private set; }
        public DiplomaticIncidentSnapshot ActiveIncident { get; private set; }
        public bool HasPendingIncident { get { return ActiveIncident != null && ActiveIncident.Kind != 0; } }
        public bool HasPendingBoonOffer { get { return hasPendingBoonOffer; } }
        public int UnlockedBoonCount { get { return unlockedBoons.Count; } }

        // Live synergy metrics refreshed from city buildings by IntegratedWorld.Director
        public int RacialSynergyCount { get; internal set; }
        public double SpawnerCooldownMultiplier { get; internal set; }
        public double PassiveUnitRegenPerSecond { get; internal set; }
        public double RacialRangedAttackMultiplier { get; internal set; }
        public double RacialTradeGoldMultiplier { get; internal set; }

        public KingdomProgressionSystem()
        {
            MilestoneStep = 0;
            RacialApexTier = 0;
            Oath = CampaignOathKind.Standard;
            IncidentCooldownSeconds = FirstIncidentDelaySeconds;
            SpawnerCooldownMultiplier = 1.0;
            PassiveUnitRegenPerSecond = 0.0;
            RacialRangedAttackMultiplier = 1.0;
            RacialTradeGoldMultiplier = 1.0;
        }

        public static RacialDoctrineInfo GetRacialDoctrine(string raceId)
        {
            switch (raceId)
            {
                case "elf":
                    return new RacialDoctrineInfo(
                        "elf",
                        "별빛 비전 성소 교리",
                        "일꾼 없이 마법 자동 건설·가동 · 숲(+15%)/물(+10%) 인접 수확 · 태양 정원/샘이 원거리·정예 공격력 +8%(최대 +24%) 증폭",
                        "장거리 사격·기동 카이팅·연쇄 별빛 광선에 특화된 비전 정예군",
                        "에테르 사격술",
                        "단계마다 원거리·정예 공격력 +14%, 영웅 공격 속도 +10%, 마력 조류 반응 강화");
                case "druid":
                    return new RacialDoctrineInfo(
                        "druid",
                        "고대 세계수 공생 교리",
                        "채집 효율 +35% · 영혼수/공중 목욕탕 보유마다 아군 부대 초당 자연 체력 회복(+1.2/초, 최대 +3.6/초)",
                        "속박 가시·자연 재생·맹수 돌격으로 전선을 유지하는 장기전 특화군",
                        "대자연의 가호",
                        "단계마다 전 병력 최대 체력 +15%, 전투 중 자연 재생 강화, 본성 자동 수리 회복");
                case "zerg":
                    return new RacialDoctrineInfo(
                        "zerg",
                        "군체 과진화 촉진 교리",
                        "2배속 자가 변태 건설 · 영양 점막 보유마다 본성·병영 자동 출격 주기 -8% 가속(최대 -24%)",
                        "흡혈·산성 방어력 부식·고속 물량 돌파에 특화된 공세형 군체",
                        "아드레날린 분비샘",
                        "단계마다 병력 이동 속도 +12%, 자동 출격 주기 -12%, 흡혈·공격력 +10% 증폭");
                default:
                    return new RacialDoctrineInfo(
                        "human",
                        "왕실 길드·화약 성채 교리",
                        "서로 다른 식량 시설 다양성 +15% · 상단 시장 교역 수익 +15% · 학당 아군 사기 회복 +20%",
                        "방패벽 전열·중석궁 관통·화승총 일제사격의 균형 잡힌 제식 군단",
                        "왕실 포병 공학",
                        "단계마다 본성 화살 일제사격 피해 +35%, 전 병력 방어력 +3, 공격력 +10% 강화");
            }
        }

        public static string OathName(CampaignOathKind oath)
        {
            switch (oath)
            {
                case CampaignOathKind.GoldenAge: return "황금 시대 서약";
                case CampaignOathKind.IronTrial: return "강철 시련 서약";
                case CampaignOathKind.ArcaneStorm: return "마력 폭풍 서약";
                default: return "표준 왕국";
            }
        }

        public static string OathDescription(CampaignOathKind oath)
        {
            switch (oath)
            {
                case CampaignOathKind.GoldenAge: return "생산·격퇴 보상 +25% · 습격 간격 18% 단축 (빠른 성장전)";
                case CampaignOathKind.IronTrial: return "적 체력 +20% · 공격 +20% · 격퇴 보상 +50% · 유물 축복 가속 (고난도)";
                case CampaignOathKind.ArcaneStorm: return "영웅 공격력 +20% · 본성 일제사격 +25% · 기상 변화 가속 (마법전)";
                default: return "균형 잡힌 표준 왕국 캠페인 규칙";
            }
        }

        public static string MutatorName(TribulationMutatorKind mutator)
        {
            switch (mutator)
            {
                case TribulationMutatorKind.IronHide: return "강철 외피";
                case TribulationMutatorKind.SwiftRaiders: return "질풍 약탈대";
                case TribulationMutatorKind.RegeneratingHorde: return "재생 군단";
                case TribulationMutatorKind.BountyCaravan: return "황금 약탈선단";
                case TribulationMutatorKind.ApexOverlord: return "심연의 대군주";
                default: return "일반 습격";
            }
        }

        public static string MutatorDescription(TribulationMutatorKind mutator)
        {
            switch (mutator)
            {
                case TribulationMutatorKind.IronHide: return "적 방어력 +35% · 격퇴 시 철·석재 보너스 +50%";
                case TribulationMutatorKind.SwiftRaiders: return "적 이동속도 +25% · 격퇴 시 금화 보너스 +45%";
                case TribulationMutatorKind.RegeneratingHorde: return "적 초당 체력 회복 · 격퇴 시 식량·목재 보너스 +50%";
                case TribulationMutatorKind.BountyCaravan: return "보물 수송대 출현 · 격퇴 시 금화 보상 2배!";
                case TribulationMutatorKind.ApexOverlord: return "초대형 마왕수 강림 · 격퇴 시 고대 유물 축복 선택 해금!";
                default: return "표준 외부 몬스터 습격";
            }
        }

        public static string BoonName(KingdomBoonKind boon)
        {
            switch (boon)
            {
                case KingdomBoonKind.SunCrown: return "태양의 왕관";
                case KingdomBoonKind.CitadelMasonry: return "성채 석공술";
                case KingdomBoonKind.GoldenCharter: return "황금 길드 헌장";
                case KingdomBoonKind.GrailFervor: return "성배의 열정";
                case KingdomBoonKind.HornOfPlenty: return "풍요의 뿔";
                case KingdomBoonKind.StormBastion: return "폭풍의 성벽";
                default: return "없음";
            }
        }

        public static string BoonDescription(KingdomBoonKind boon)
        {
            switch (boon)
            {
                case KingdomBoonKind.SunCrown: return "모든 아군 전투 병력 공격력 +15% (중첩 가능)";
                case KingdomBoonKind.CitadelMasonry: return "본성 즉시 수리 +120 & 매 틱 본성 방어·자동 수리 강화";
                case KingdomBoonKind.GoldenCharter: return "고난의 시기 격퇴 보상 +35% 영구 증가";
                case KingdomBoonKind.GrailFervor: return "성배 영웅 공격 속도 +18% & 공격력 +12%";
                case KingdomBoonKind.HornOfPlenty: return "모든 식량·생산 시설 효율 +18% 영구 증가";
                case KingdomBoonKind.StormBastion: return "본성 자동 화살 일제사격 피해 +45%";
                default: return "";
            }
        }

        public void SetCampaignOath(CampaignOathKind oath)
        {
            Oath = oath;
        }

        public int BoonCount(KingdomBoonKind kind)
        {
            int c = 0;
            for (int i = 0; i < unlockedBoons.Count; i++)
                if (unlockedBoons[i] == kind) c++;
            return c;
        }

        public KingdomBoonKind GetOfferedBoon(int slotIndex)
        {
            if (!hasPendingBoonOffer || slotIndex < 0 || slotIndex >= offeredBoons.Length)
                return KingdomBoonKind.None;
            return offeredBoons[slotIndex];
        }

        public IList<KingdomBoonKind> UnlockedBoonsView { get { return unlockedBoons; } }

        // ---- Derived live gameplay multipliers -------------------------------------------------

        public double UnitAttackMultiplier(string raceId, CombatUnitRole role)
        {
            double mul = 1.0 + BoonCount(KingdomBoonKind.SunCrown) * 0.15;
            if (raceId == "elf" && (role == CombatUnitRole.Ranged || role == CombatUnitRole.Elite))
                mul *= RacialRangedAttackMultiplier * (1.0 + RacialApexTier * 0.14);
            else if (raceId == "human")
                mul *= (1.0 + RacialApexTier * 0.10);
            else if (raceId == "zerg")
                mul *= (1.0 + RacialApexTier * 0.10);
            return mul;
        }

        public int UnitDefenseBonus(string raceId)
        {
            return raceId == "human" ? RacialApexTier * 3 : 0;
        }

        public double UnitMaxHpMultiplier(string raceId)
        {
            return raceId == "druid" ? (1.0 + RacialApexTier * 0.15) : 1.0;
        }

        public double UnitMoveSpeedMultiplier(string raceId)
        {
            return raceId == "zerg" ? (1.0 + RacialApexTier * 0.12) : 1.0;
        }

        public double HeroAttackMultiplier()
        {
            double mul = 1.0 + BoonCount(KingdomBoonKind.GrailFervor) * 0.12;
            if (Oath == CampaignOathKind.ArcaneStorm) mul *= 1.20;
            return mul;
        }

        public double HeroCooldownMultiplier(string raceId)
        {
            double mul = 1.0;
            int fervor = BoonCount(KingdomBoonKind.GrailFervor);
            for (int i = 0; i < fervor; i++) mul *= 0.85;
            if (raceId == "elf" && RacialApexTier > 0) mul *= (1.0 - RacialApexTier * 0.10);
            return Math.Max(0.45, mul);
        }

        public double KeepVolleyDamageMultiplier(string raceId)
        {
            double mul = 1.0 + BoonCount(KingdomBoonKind.StormBastion) * 0.45;
            if (raceId == "human") mul *= (1.0 + RacialApexTier * 0.35);
            if (Oath == CampaignOathKind.ArcaneStorm) mul *= 1.25;
            return mul;
        }

        public double EconomyYieldMultiplier()
        {
            double mul = 1.0 + BoonCount(KingdomBoonKind.HornOfPlenty) * 0.18;
            if (Oath == CampaignOathKind.GoldenAge) mul *= 1.25;
            return mul;
        }

        public double WaveRewardMultiplier()
        {
            double mul = 1.0 + BoonCount(KingdomBoonKind.GoldenCharter) * 0.35;
            if (Oath == CampaignOathKind.GoldenAge) mul *= 1.25;
            else if (Oath == CampaignOathKind.IronTrial) mul *= 1.50;
            return mul;
        }

        public double WaveEnemyStatMultiplier()
        {
            return Oath == CampaignOathKind.IronTrial ? 1.20 : 1.0;
        }

        public double WaveCountdownMultiplier()
        {
            return Oath == CampaignOathKind.GoldenAge ? 0.82 : 1.0;
        }

        public double SpawnerCadenceMultiplier(string raceId)
        {
            double mul = SpawnerCooldownMultiplier;
            if (raceId == "zerg" && RacialApexTier > 0)
                mul *= Math.Max(0.65, 1.0 - RacialApexTier * 0.12);
            return Math.Max(0.55, mul);
        }

        // ---- 1. Early 10-Minute Milestone Tracking ---------------------------------------------

        public void DescribeCurrentMilestone(out string title, out string hint, out string reward, out string actionTag)
        {
            switch (MilestoneStep)
            {
                case 0:
                    title = "1장 · 정착 기반 다지기";
                    hint = "식량 생산 시설이나 기반 건물을 1채 이상 건설하세요.";
                    reward = "금화 +60 · 목재 +25";
                    actionTag = "build";
                    break;
                case 1:
                    title = "2장 · 첫 고난의 습격 격퇴";
                    hint = "첫 습격에서 본성을 방어하세요.";
                    reward = "금화 +90 · 철 +15";
                    actionTag = "wave";
                    break;
                case 2:
                    title = "3장 · 문명 기술 개화";
                    hint = "기술 창[F3]에서 종족 농업·생산·민정·군사 중 1종을 연구하세요.";
                    reward = "금화 +100 · 식량 +30";
                    actionTag = "tech";
                    break;
                case 3:
                    title = "4장 · 성배 영웅 소환";
                    hint = "영웅 창[F5]에서 성배를 사용해 첫 수호 영웅을 소환하세요.";
                    reward = "금화 +120 · 철 +20";
                    actionTag = "grail";
                    break;
                case 4:
                    title = "5장 · 대륙 진출과 외교";
                    hint = "변경 요충지 1곳을 점령하거나 이웃 국가와 외교 협정을 맺으세요.";
                    reward = "금화 +180 · 석재 +30 · 철 +25";
                    actionTag = "diplomacy";
                    break;
                default:
                    title = "왕국 초석 완수!";
                    hint = "정복·문화·경제 승리 또는 고난 무한 연대기에 도전하세요.";
                    reward = "모든 초반 목표 달성";
                    actionTag = "economy";
                    break;
            }
        }

        public bool EvaluateMilestones(
            bool hasBuiltStructure,
            int highestWaveCleared,
            bool hasAnyResearch,
            int totalHeroSummons,
            bool hasZoneOrTreaty,
            GridCoord castleCell,
            IResourceLedger ledger,
            List<DirectorEvent> events,
            long tick)
        {
            if (MilestoneStep >= TotalEarlyMilestones) return false;
            bool satisfied = false;
            switch (MilestoneStep)
            {
                case 0: satisfied = hasBuiltStructure; break;
                case 1: satisfied = highestWaveCleared >= 1; break;
                case 2: satisfied = hasAnyResearch; break;
                case 3: satisfied = totalHeroSummons >= 1; break;
                case 4: satisfied = hasZoneOrTreaty; break;
            }
            if (!satisfied) return false;

            string doneTitle, dummyHint, rewardText, dummyTag;
            DescribeCurrentMilestone(out doneTitle, out dummyHint, out rewardText, out dummyTag);

            if (ledger != null)
            {
                switch (MilestoneStep)
                {
                    case 0:
                        ledger.Deposit("gold", 60);
                        ledger.Deposit("wood", 25);
                        break;
                    case 1:
                        ledger.Deposit("gold", 90);
                        ledger.Deposit("iron", 15);
                        break;
                    case 2:
                        ledger.Deposit("gold", 100);
                        ledger.Deposit("food", 30);
                        break;
                    case 3:
                        ledger.Deposit("gold", 120);
                        ledger.Deposit("iron", 20);
                        break;
                    case 4:
                        ledger.Deposit("gold", 180);
                        ledger.Deposit("stone", 30);
                        ledger.Deposit("iron", 25);
                        break;
                }
            }

            MilestoneStep++;
            if (events != null)
            {
                events.Add(new DirectorEvent(
                    tick,
                    DirectorEventKind.MilestoneCompleted,
                    MilestoneStep,
                    castleCell,
                    MilestoneStep,
                    "[성장 목표 달성] " + doneTitle + " 완료! 보상: " + rewardText));
            }
            return true;
        }

        // ---- 2. Racial Apex Technology ---------------------------------------------------------

        public void GetNextRacialApexCost(out int gold, out int iron, out int secondaryAmount, out string secondaryResource)
        {
            if (RacialApexTier <= 0)
            {
                gold = 140;
                iron = 20;
                secondaryAmount = 20;
                secondaryResource = "wood";
            }
            else
            {
                gold = 240;
                iron = 35;
                secondaryAmount = 25;
                secondaryResource = "stone";
            }
        }

        public bool TryResearchRacialApex(
            string raceId,
            bool prerequisiteMet,
            GridCoord castleCell,
            IResourceLedger ledger,
            List<DirectorEvent> events,
            long tick,
            out string message)
        {
            RacialDoctrineInfo info = GetRacialDoctrine(raceId);
            if (RacialApexTier >= MaxRacialApexTier)
            {
                message = "[" + info.ApexTechName + "] 최고 단계(" + MaxRacialApexTier + "단계)에 도달했습니다.";
                return false;
            }
            if (!prerequisiteMet)
            {
                message = "선행 조건 필요: 먼저 기초 기술(농업·생산·군사·정예 중 1종)을 연구하세요.";
                return false;
            }
            int gold, iron, secAmt;
            string secRes;
            GetNextRacialApexCost(out gold, out iron, out secAmt, out secRes);
            var costs = new LedgerCost[]
            {
                new LedgerCost("gold", gold),
                new LedgerCost("iron", iron),
                new LedgerCost(secRes, secAmt)
            };
            string missing = null;
            if (ledger == null || !ledger.TrySpend(costs, out missing))
            {
                message = info.ApexTechName + " 연구 자원 부족 (" + (missing ?? "gold") + ")";
                return false;
            }

            RacialApexTier++;
            message = "종족 고유 기술 완성: [" + info.ApexTechName + " Lv." + RacialApexTier + "] " + info.ApexTechEffectSummary;
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.RaceTechUnlocked, RacialApexTier, castleCell, RacialApexTier, message));
            return true;
        }

        // ---- 3. Late-Game Relic Boons (3-Choice Roguelite Upgrades) ----------------------------

        public void CheckAndOfferBossBoon(int highestClearedStage, bool victoryAchieved, DeterministicRng rng, GridCoord castleCell, List<DirectorEvent> events, long tick)
        {
            if (hasPendingBoonOffer) return;
            int threshold = Oath == CampaignOathKind.IronTrial ? 2 : 3;
            int earnedBucket = highestClearedStage / threshold + (victoryAchieved ? 1 : 0);
            if (earnedBucket <= lastBoonStageAwarded) return;

            lastBoonStageAwarded = earnedBucket;
            OfferThreeBoons(rng, castleCell, events, tick);
        }

        public void OfferThreeBoons(DeterministicRng rng, GridCoord castleCell, List<DirectorEvent> events, long tick)
        {
            KingdomBoonKind[] pool =
            {
                KingdomBoonKind.SunCrown,
                KingdomBoonKind.CitadelMasonry,
                KingdomBoonKind.GoldenCharter,
                KingdomBoonKind.GrailFervor,
                KingdomBoonKind.HornOfPlenty,
                KingdomBoonKind.StormBastion
            };
            // Deterministic Fisher-Yates shuffle of 6 boons, take first 3
            for (int i = pool.Length - 1; i > 0; i--)
            {
                int j = rng != null ? rng.NextInt(0, i + 1) : (i % 3);
                KingdomBoonKind tmp = pool[i];
                pool[i] = pool[j];
                pool[j] = tmp;
            }
            for (int i = 0; i < 3; i++) offeredBoons[i] = pool[i];
            hasPendingBoonOffer = true;

            if (events != null)
            {
                events.Add(new DirectorEvent(
                    tick,
                    DirectorEventKind.BoonOffered,
                    lastBoonStageAwarded,
                    castleCell,
                    3,
                    "[고대 유물 축복 해금!] 3가지 왕국 축복 중 1가지를 선택하세요!"));
            }
        }

        public bool PickBoon(int slotIndex, ManagedStructure keep, GridCoord castleCell, List<DirectorEvent> events, long tick, out string message)
        {
            if (!hasPendingBoonOffer || slotIndex < 0 || slotIndex >= 3)
            {
                message = "선택 가능한 유물 축복이 없습니다.";
                return false;
            }
            KingdomBoonKind picked = offeredBoons[slotIndex];
            if (picked == KingdomBoonKind.None)
            {
                message = "유효하지 않은 축복입니다.";
                return false;
            }
            unlockedBoons.Add(picked);
            hasPendingBoonOffer = false;
            for (int i = 0; i < 3; i++) offeredBoons[i] = KingdomBoonKind.None;

            if (picked == KingdomBoonKind.CitadelMasonry && keep != null)
                keep.Durability = Math.Min(keep.MaxDurability, keep.Durability + 120);

            message = "[유물 축복 적용] " + BoonName(picked) + " — " + BoonDescription(picked);
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.BoonSelected, (int)picked, castleCell, unlockedBoons.Count, message));
            return true;
        }

        // ---- 4. Diplomatic Incidents & Leader Personality Events -------------------------------

        public void TickIncidentTimer(
            double dt,
            int candidateNationIndex,
            string candidateLeaderName,
            string candidatePersonality,
            bool candidateAtWar,
            bool candidateRebuilding,
            bool candidateAllied,
            DeterministicRng rng,
            GridCoord castleCell,
            List<DirectorEvent> events,
            long tick)
        {
            if (dt <= 0.0) return;
            if (HasPendingIncident)
            {
                ActiveIncident.RemainingSeconds -= dt;
                if (ActiveIncident.RemainingSeconds <= 0.0)
                    ActiveIncident = null;
                return;
            }

            IncidentCooldownSeconds -= dt;
            if (IncidentCooldownSeconds > 0.0) return;

            IncidentCooldownSeconds = RepeatIncidentDelaySeconds;
            if (candidateNationIndex < 0 || string.IsNullOrEmpty(candidateLeaderName)) return;

            TriggerIncident(
                candidateNationIndex,
                candidateLeaderName,
                candidatePersonality ?? "cautious",
                candidateAtWar,
                candidateRebuilding,
                candidateAllied,
                rng,
                castleCell,
                events,
                tick);
        }

        public void TriggerIncident(
            int nationIndex,
            string leaderName,
            string personality,
            bool atWar,
            bool rebuilding,
            bool allied,
            DeterministicRng rng,
            GridCoord castleCell,
            List<DirectorEvent> events,
            long tick)
        {
            DiplomaticIncidentKind kind;
            if (atWar)
                kind = DiplomaticIncidentKind.BorderSkirmish;
            else if (rebuilding)
                kind = DiplomaticIncidentKind.FamineReliefCall;
            else if (allied)
                kind = (rng != null && rng.NextInt(0, 2) == 0) ? DiplomaticIncidentKind.JointManeuver : DiplomaticIncidentKind.CulturalEnvoy;
            else if (personality == "merchant")
                kind = DiplomaticIncidentKind.MerchantCaravan;
            else if (personality == "aggressive" || personality == "opportunistic" || personality == "military")
                kind = (rng != null && rng.NextInt(0, 2) == 0) ? DiplomaticIncidentKind.BorderSkirmish : DiplomaticIncidentKind.RelicExpedition;
            else if (personality == "honorable" || personality == "peaceful")
                kind = (rng != null && rng.NextInt(0, 2) == 0) ? DiplomaticIncidentKind.CulturalEnvoy : DiplomaticIncidentKind.JointManeuver;
            else
            {
                int roll = rng != null ? rng.NextInt(1, 7) : 1;
                kind = (DiplomaticIncidentKind)roll;
                // Only a realm that is really in need asks for relief (see `rebuilding`).
                if (kind == DiplomaticIncidentKind.FamineReliefCall) kind = DiplomaticIncidentKind.CulturalEnvoy;
            }

            ActiveIncident = new DiplomaticIncidentSnapshot
            {
                Kind = (int)kind,
                NationIndex = nationIndex,
                LeaderName = leaderName,
                Personality = personality,
                Title = IncidentTitle(kind),
                Dialogue = BuildPersonalityDialogue(kind, leaderName, personality),
                RemainingSeconds = IncidentLifetimeSeconds
            };

            if (events != null)
            {
                events.Add(new DirectorEvent(
                    tick,
                    DirectorEventKind.DiplomaticIncidentArrived,
                    nationIndex,
                    castleCell,
                    (int)kind,
                    "[외교 사절 도착] " + leaderName + " — " + ActiveIncident.Title));
            }
        }

        public static string IncidentTitle(DiplomaticIncidentKind kind)
        {
            switch (kind)
            {
                case DiplomaticIncidentKind.MerchantCaravan: return "대규모 상단 관세 협상";
                case DiplomaticIncidentKind.BorderSkirmish: return "국경 순찰대 마찰 사건";
                case DiplomaticIncidentKind.CulturalEnvoy: return "왕실 학술·문화 사절단";
                case DiplomaticIncidentKind.FamineReliefCall: return "이웃 왕국 긴급 식량 구호 요청";
                case DiplomaticIncidentKind.RelicExpedition: return "변경 고대 유물 공동 발굴";
                case DiplomaticIncidentKind.JointManeuver: return "연합 군사 합동 훈련 제의";
                default: return "외교 사절";
            }
        }

        public static string PersonalityVoiceLabel(string personality)
        {
            switch (personality)
            {
                case "honorable": return "명예 중시";
                case "peaceful": return "평화 우호";
                case "military": return "군사 강경";
                case "pragmatic": return "실용 균형";
                case "merchant": return "통상 실리";
                case "aggressive": return "패권 강경";
                case "opportunistic": return "기회주의";
                case "cautious": return "신중 방어";
                default: return "외교 사절";
            }
        }

        private static string BuildPersonalityDialogue(DiplomaticIncidentKind kind, string leader, string personality)
        {
            string tone = personality == "aggressive" || personality == "military"
                ? "\"힘으로 증명하는 것이 대륙의 이치요. "
                : personality == "merchant"
                    ? "\"서로 금화가 돌면 국경도 평온해지는 법이지. "
                    : personality == "honorable" || personality == "peaceful"
                        ? "\"신의와 명예를 지키는 군주께 경의를 표하오. "
                        : personality == "opportunistic" || personality == "pragmatic"
                            ? "\"지금이야말로 양국 모두 실익을 챙길 절호의 순간이오. "
                            : "\"신중한 합의가 오래가는 평화를 만듭니다. ";

            switch (kind)
            {
                case DiplomaticIncidentKind.MerchantCaravan:
                    return tone + leader + "의 상단이 귀국 관문을 통과하려 합니다. 통관 조건을 정해 주시오.\"";
                case DiplomaticIncidentKind.BorderSkirmish:
                    return tone + "국경 초소에서 양국 순찰대가 대치 중입니다. 어떻게 대응하시겠소?\"";
                case DiplomaticIncidentKind.CulturalEnvoy:
                    return tone + "양국 학자들이 공동 도감과 기술을 교류하길 청합니다.\"";
                case DiplomaticIncidentKind.FamineReliefCall:
                    return tone + "최근 흉작으로 백성들이 굶주리고 있소. 귀국의 잉여 식량을 나눠 주실 수 있겠소?\"";
                case DiplomaticIncidentKind.RelicExpedition:
                    return tone + "국경 지대 고대 유적에서 귀한 보물이 발견됐소. 소유권을 협의합시다.\"";
                default:
                    return tone + "다가오는 고난의 시기에 대비해 합동 기동 훈련을 제안합니다.\"";
            }
        }

        public static DiplomaticIncidentOption[] GetIncidentOptions(DiplomaticIncidentKind kind)
        {
            switch (kind)
            {
                case DiplomaticIncidentKind.MerchantCaravan:
                    return new[]
                    {
                        new DiplomaticIncidentOption("우대 통관 승인", "금화 +90 · 호감 +8 · 신뢰 +4"),
                        new DiplomaticIncidentOption("고율 관세 징수", "금화 +160 · 호감 -6 · 긴장 +4"),
                        new DiplomaticIncidentOption("검문 후 정중 사절", "신뢰 +4 · 긴장 -4")
                    };
                case DiplomaticIncidentKind.BorderSkirmish:
                    return new[]
                    {
                        new DiplomaticIncidentOption("강경 무력 시위", "아군 사기 +12 · 긴장 +10 · 호감 -5"),
                        new DiplomaticIncidentOption("배상금으로 외교 진정", "금화 -40 · 긴장 -14 · 신인도 +5 · 호감 +5"),
                        new DiplomaticIncidentOption("국경 요새화 집중", "철 +25 · 석재 +15 · 호감 -3")
                    };
                case DiplomaticIncidentKind.CulturalEnvoy:
                    return new[]
                    {
                        new DiplomaticIncidentOption("왕실 학술 후원", "금화 -60 · 민심 +8 · 신뢰 +8 · 호감 +6"),
                        new DiplomaticIncidentOption("실용 자재 교환", "목재 +35 · 석재 +25 · 호감 +4"),
                        new DiplomaticIncidentOption("국내 민생 집중", "식량 +35 · 민심 +3")
                    };
                case DiplomaticIncidentKind.FamineReliefCall:
                    return new[]
                    {
                        new DiplomaticIncidentOption("인도적 식량 원조", "식량 -45 · 대외신인도 +10 · 호감 +14 · 신뢰 +8"),
                        new DiplomaticIncidentOption("공정가 유상 매각", "식량 -35 · 금화 +115 · 호감 +3"),
                        new DiplomaticIncidentOption("비축량 보존 거절", "호감 -6 · 식량 보존")
                    };
                case DiplomaticIncidentKind.RelicExpedition:
                    return new[]
                    {
                        new DiplomaticIncidentOption("공정하게 공동 분배", "금화 +80 · 철 +20 · 신뢰 +6 · 호감 +5"),
                        new DiplomaticIncidentOption("왕실 단독 확보", "금화 +165 · 호감 -10 · 신인도 -3"),
                        new DiplomaticIncidentOption("유물 기증으로 선의", "민심 +10 · 호감 +12 · 신인도 +4")
                    };
                default:
                    return new[]
                    {
                        new DiplomaticIncidentOption("연합 합동 훈련", "금화 -50 · 아군 전원 체력 회복 & 사기 +15 · 신뢰 +8"),
                        new DiplomaticIncidentOption("군수 장비 교류", "철 +30 · 호감 +5"),
                        new DiplomaticIncidentOption("본성 수비 유지", "식량 +25 · 민심 +2")
                    };
            }
        }

        public bool ResolveActiveIncident(
            int choiceIndex,
            IResourceLedger ledger,
            GridCoord castleCell,
            List<DirectorEvent> events,
            long tick,
            out DiplomaticIncidentResolution resolution)
        {
            resolution = null;
            if (!HasPendingIncident || choiceIndex < 0 || choiceIndex > 2) return false;

            DiplomaticIncidentKind kind = (DiplomaticIncidentKind)ActiveIncident.Kind;
            int nationIndex = ActiveIncident.NationIndex;
            string leaderName = ActiveIncident.LeaderName;
            string missing;

            var res = new DiplomaticIncidentResolution { NationIndex = nationIndex };
            switch (kind)
            {
                case DiplomaticIncidentKind.MerchantCaravan:
                    if (choiceIndex == 0)
                    {
                        if (ledger != null) ledger.Deposit("gold", 90);
                        res.OpinionDelta = 8; res.TrustDelta = 4;
                        res.Summary = leaderName + " 상단 우대 통관: 금화 +90 · 호감 +8";
                    }
                    else if (choiceIndex == 1)
                    {
                        if (ledger != null) ledger.Deposit("gold", 160);
                        res.OpinionDelta = -6; res.TensionDelta = 4;
                        res.Summary = leaderName + " 상단 고율 과세: 금화 +160 · 호감 -6";
                    }
                    else
                    {
                        res.TrustDelta = 4; res.TensionDelta = -4;
                        res.Summary = leaderName + " 상단 정중 사절: 신뢰 +4 · 긴장 -4";
                    }
                    break;

                case DiplomaticIncidentKind.BorderSkirmish:
                    if (choiceIndex == 0)
                    {
                        res.MoraleDelta = 12; res.TensionDelta = 10; res.OpinionDelta = -5;
                        res.Summary = leaderName + " 국경 강경 대응: 아군 사기 +12 · 긴장 +10";
                    }
                    else if (choiceIndex == 1)
                    {
                        if (ledger != null && !ledger.TrySpend(new[] { new LedgerCost("gold", 40) }, out missing))
                        {
                            res.Summary = "금화가 부족합니다 (필요: 금화 40).";
                            resolution = res;
                            return false;
                        }
                        res.TensionDelta = -14; res.CredibilityDelta = 5; res.OpinionDelta = 5;
                        res.Summary = leaderName + " 국경 진정 합의: 금화 -40 · 긴장 -14 · 신인도 +5";
                    }
                    else
                    {
                        if (ledger != null) { ledger.Deposit("iron", 25); ledger.Deposit("stone", 15); }
                        res.OpinionDelta = -3;
                        res.Summary = "국경 요새화 물자 징발: 철 +25 · 석재 +15";
                    }
                    break;

                case DiplomaticIncidentKind.CulturalEnvoy:
                    if (choiceIndex == 0)
                    {
                        if (ledger != null && !ledger.TrySpend(new[] { new LedgerCost("gold", 60) }, out missing))
                        {
                            res.Summary = "금화가 부족합니다 (필요: 금화 60).";
                            resolution = res;
                            return false;
                        }
                        res.HappinessDelta = 8; res.TrustDelta = 8; res.OpinionDelta = 6;
                        res.Summary = leaderName + " 학술 사절 후원: 민심 +8 · 신뢰 +8 · 호감 +6";
                    }
                    else if (choiceIndex == 1)
                    {
                        if (ledger != null) { ledger.Deposit("wood", 35); ledger.Deposit("stone", 25); }
                        res.OpinionDelta = 4;
                        res.Summary = leaderName + " 자재 교류 완료: 목재 +35 · 석재 +25";
                    }
                    else
                    {
                        if (ledger != null) ledger.Deposit("food", 35);
                        res.HappinessDelta = 3;
                        res.Summary = "국내 민생 집중: 식량 +35 · 민심 +3";
                    }
                    break;

                case DiplomaticIncidentKind.FamineReliefCall:
                    if (choiceIndex == 0)
                    {
                        if (ledger != null && !ledger.TrySpend(new[] { new LedgerCost("food", 45) }, out missing))
                        {
                            res.Summary = "식량이 부족합니다 (필요: 식량 45).";
                            resolution = res;
                            return false;
                        }
                        res.CredibilityDelta = 10; res.OpinionDelta = 14; res.TrustDelta = 8;
                        res.Summary = leaderName + " 인도적 식량 원조: 신인도 +10 · 호감 +14 · 신뢰 +8";
                    }
                    else if (choiceIndex == 1)
                    {
                        if (ledger != null && !ledger.TrySpend(new[] { new LedgerCost("food", 35) }, out missing))
                        {
                            res.Summary = "식량이 부족합니다 (필요: 식량 35).";
                            resolution = res;
                            return false;
                        }
                        if (ledger != null) ledger.Deposit("gold", 115);
                        res.OpinionDelta = 3;
                        res.Summary = leaderName + " 식량 유상 공급: 식량 -35 · 금화 +115";
                    }
                    else
                    {
                        res.OpinionDelta = -6;
                        res.Summary = "국내 식량 비축 유지 (호감 -6)";
                    }
                    break;

                case DiplomaticIncidentKind.RelicExpedition:
                    if (choiceIndex == 0)
                    {
                        if (ledger != null) { ledger.Deposit("gold", 80); ledger.Deposit("iron", 20); }
                        res.TrustDelta = 6; res.OpinionDelta = 5;
                        res.Summary = leaderName + " 유물 공동 분배: 금화 +80 · 철 +20 · 신뢰 +6";
                    }
                    else if (choiceIndex == 1)
                    {
                        if (ledger != null) ledger.Deposit("gold", 165);
                        res.OpinionDelta = -10; res.CredibilityDelta = -3;
                        res.Summary = "고대 유물 단독 확보: 금화 +165 · 호감 -10";
                    }
                    else
                    {
                        res.HappinessDelta = 10; res.OpinionDelta = 12; res.CredibilityDelta = 4;
                        res.Summary = "유물 기증: 민심 +10 · 호감 +12 · 신인도 +4";
                    }
                    break;

                default:
                    if (choiceIndex == 0)
                    {
                        if (ledger != null && !ledger.TrySpend(new[] { new LedgerCost("gold", 50) }, out missing))
                        {
                            res.Summary = "금화가 부족합니다 (필요: 금화 50).";
                            resolution = res;
                            return false;
                        }
                        res.HealAllUnits = true; res.MoraleDelta = 15; res.TrustDelta = 8;
                        res.Summary = leaderName + " 연합 합동 훈련: 아군 전원 회복 · 사기 +15 · 신뢰 +8";
                    }
                    else if (choiceIndex == 1)
                    {
                        if (ledger != null) ledger.Deposit("iron", 30);
                        res.OpinionDelta = 5;
                        res.Summary = leaderName + " 군수 장비 교류: 철 +30 · 호감 +5";
                    }
                    else
                    {
                        if (ledger != null) ledger.Deposit("food", 25);
                        res.HappinessDelta = 2;
                        res.Summary = "본성 수비 태세 유지: 식량 +25 · 민심 +2";
                    }
                    break;
            }

            ActiveIncident = null;
            TotalIncidentsResolved++;
            resolution = res;
            if (events != null)
            {
                events.Add(new DirectorEvent(
                    tick,
                    DirectorEventKind.DiplomaticIncidentResolved,
                    nationIndex,
                    castleCell,
                    choiceIndex,
                    "[외교 결정] " + res.Summary));
            }
            return true;
        }

        // ---- Snapshot Persistence --------------------------------------------------------------

        public KingdomProgressionSnapshot Capture()
        {
            var unlocked = new int[unlockedBoons.Count];
            for (int i = 0; i < unlockedBoons.Count; i++) unlocked[i] = (int)unlockedBoons[i];
            int[] offered = null;
            if (hasPendingBoonOffer)
            {
                offered = new int[3];
                for (int i = 0; i < 3; i++) offered[i] = (int)offeredBoons[i];
            }
            DiplomaticIncidentSnapshot incCopy = null;
            if (HasPendingIncident)
            {
                incCopy = new DiplomaticIncidentSnapshot
                {
                    Kind = ActiveIncident.Kind,
                    NationIndex = ActiveIncident.NationIndex,
                    LeaderName = ActiveIncident.LeaderName,
                    Personality = ActiveIncident.Personality,
                    Title = ActiveIncident.Title,
                    Dialogue = ActiveIncident.Dialogue,
                    RemainingSeconds = ActiveIncident.RemainingSeconds
                };
            }
            return new KingdomProgressionSnapshot
            {
                MilestoneStep = MilestoneStep,
                RacialApexTier = RacialApexTier,
                CampaignOath = (int)Oath,
                PendingBoonChoicesCount = lastBoonStageAwarded,
                OfferedBoons = offered,
                UnlockedBoons = unlocked,
                TotalIncidentsResolved = TotalIncidentsResolved,
                IncidentCooldownSeconds = IncidentCooldownSeconds,
                ActiveIncident = incCopy
            };
        }

        public void Restore(KingdomProgressionSnapshot save)
        {
            if (save == null) return;
            MilestoneStep = Math.Max(0, Math.Min(TotalEarlyMilestones, save.MilestoneStep));
            RacialApexTier = Math.Max(0, Math.Min(MaxRacialApexTier, save.RacialApexTier));
            Oath = Enum.IsDefined(typeof(CampaignOathKind), save.CampaignOath)
                ? (CampaignOathKind)save.CampaignOath
                : CampaignOathKind.Standard;
            lastBoonStageAwarded = Math.Max(0, save.PendingBoonChoicesCount);
            TotalIncidentsResolved = Math.Max(0, save.TotalIncidentsResolved);
            IncidentCooldownSeconds = Math.Max(0.0, save.IncidentCooldownSeconds);

            unlockedBoons.Clear();
            if (save.UnlockedBoons != null)
            {
                for (int i = 0; i < save.UnlockedBoons.Length; i++)
                {
                    if (Enum.IsDefined(typeof(KingdomBoonKind), save.UnlockedBoons[i]) && save.UnlockedBoons[i] != 0)
                        unlockedBoons.Add((KingdomBoonKind)save.UnlockedBoons[i]);
                }
            }

            hasPendingBoonOffer = false;
            for (int i = 0; i < 3; i++) offeredBoons[i] = KingdomBoonKind.None;
            if (save.OfferedBoons != null && save.OfferedBoons.Length == 3)
            {
                bool any = false;
                for (int i = 0; i < 3; i++)
                {
                    if (Enum.IsDefined(typeof(KingdomBoonKind), save.OfferedBoons[i]) && save.OfferedBoons[i] != 0)
                    {
                        offeredBoons[i] = (KingdomBoonKind)save.OfferedBoons[i];
                        any = true;
                    }
                }
                hasPendingBoonOffer = any;
            }

            if (save.ActiveIncident != null && save.ActiveIncident.Kind != 0)
            {
                ActiveIncident = new DiplomaticIncidentSnapshot
                {
                    Kind = save.ActiveIncident.Kind,
                    NationIndex = save.ActiveIncident.NationIndex,
                    LeaderName = save.ActiveIncident.LeaderName,
                    Personality = save.ActiveIncident.Personality,
                    Title = save.ActiveIncident.Title,
                    Dialogue = save.ActiveIncident.Dialogue,
                    RemainingSeconds = Math.Max(1.0, save.ActiveIncident.RemainingSeconds)
                };
            }
            else
            {
                ActiveIncident = null;
            }
        }
    }
}
