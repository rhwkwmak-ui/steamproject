using System;
using System.Collections.Generic;

namespace LivingNation.ZeldaDirector
{
    [Serializable]
    public sealed class TerritorySnapshot
    {
        public int CurrentTier;
        public int UnlockedRadius;
    }

    // StarCraft "Marine Raising (마린키우기)" style territory progression:
    // Start inside a cozy, restricted homeland village; expand your borders outward to uncover
    // richer resources, external monster camps, and neighboring kingdoms!
    public sealed class TerritoryExpansionSystem
    {
        public const int MaxTier = 5;

        public int CurrentTier { get; private set; }
        public int UnlockedRadius { get; private set; }

        public TerritoryExpansionSystem()
        {
            CurrentTier = 1;
            UnlockedRadius = RadiusForTier(1);
        }

        public static int RadiusForTier(int tier)
        {
            switch (tier)
            {
                case 1: return 10;  // 안전한 초기 마을
                case 2: return 16;  // 변경 개척지
                case 3: return 24;  // 야생 국경지대 (몬스터 전초기지 조우)
                case 4: return 38;  // 이웃 왕국 접경
                case 5: return 56;  // 대륙 패권
                default: return 10;
            }
        }

        public static string TierTitle(int tier)
        {
            switch (tier)
            {
                case 1: return "1단계: 제한된 시작 마을";
                case 2: return "2단계: 변경 개척지";
                case 3: return "3단계: 야생 국경지대 (몬스터 조우)";
                case 4: return "4단계: 이웃 왕국 접경";
                case 5: return "5단계: 대륙 패권 개방";
                default: return "초기 마을";
            }
        }

        public static LedgerCost[] ExpansionCost(int nextTier)
        {
            switch (nextTier)
            {
                case 2: return new[] { new LedgerCost("gold", 150), new LedgerCost("wood", 80) };
                case 3: return new[] { new LedgerCost("gold", 300), new LedgerCost("stone", 60), new LedgerCost("wood", 120) };
                case 4: return new[] { new LedgerCost("gold", 500), new LedgerCost("iron", 50), new LedgerCost("stone", 100) };
                case 5: return new[] { new LedgerCost("gold", 850), new LedgerCost("iron", 90), new LedgerCost("stone", 160) };
                default: return new LedgerCost[0];
            }
        }

        public bool IsWithinTerritory(GridCoord center, GridCoord target)
        {
            int dx = target.X - center.X;
            int dy = target.Y - center.Y;
            return (dx * dx + dy * dy) <= (UnlockedRadius * UnlockedRadius);
        }

        public bool TryExpand(IResourceLedger ledger, GridCoord center, List<DirectorEvent> events, long tick, out string message)
        {
            if (CurrentTier >= MaxTier)
            {
                message = "이미 모든 대륙 영토가 완전히 개방되었습니다!";
                return false;
            }
            int next = CurrentTier + 1;
            LedgerCost[] costs = ExpansionCost(next);
            string missing;
            if (!ledger.TrySpend(costs, out missing))
            {
                message = TierTitle(next) + " 확장 자원 부족 (" + missing + ")";
                return false;
            }
            CurrentTier = next;
            UnlockedRadius = RadiusForTier(next);
            message = "영토 확장 완료! [" + TierTitle(next) + "] (반경 " + UnlockedRadius + "칸 개방)";
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.TerritoryExpanded, CurrentTier, center, UnlockedRadius, message));
            return true;
        }

        public TerritorySnapshot Capture()
        {
            return new TerritorySnapshot { CurrentTier = CurrentTier, UnlockedRadius = UnlockedRadius };
        }

        public void Restore(TerritorySnapshot save)
        {
            if (save == null) return;
            CurrentTier = Math.Max(1, Math.Min(MaxTier, save.CurrentTier));
            UnlockedRadius = Math.Max(RadiusForTier(1), save.UnlockedRadius);
        }
    }
}
