using System;
using LivingNation.Core;

namespace LivingNation.Core.Sim
{
    // Rule phase of diplomacy, run every DiplomacyRules.intervalTicks regardless of AI.
    // Order: power → gift budgets → war upkeep/weariness → expiries/timeouts → slow drifts.
    internal static class DiplomacySystem
    {
        internal static void Update(IntegratedWorld w)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; int n = d.Count;
            d.intervals++;
            DiplomacyEngine.ComputePower(w);
            for (int i = 0; i < d.giftBudget.Length; i++) d.giftBudget[i] = r.giftOpinionCap;
            WarUpkeep(w, d, r);
            Expiries(w, d, r);
            for (int i = 0; i < d.pairs.Count; i++)
            {
                var p = d.pairs[i];
                if (p.Tension > 0 && d.WarBetween(p.A, p.B) == null) p.Tension = Math.Max(0, p.Tension - r.tensionDecay);
            }
            if (d.intervals % r.opinionDriftIntervals == 0)
                for (int a = 0; a < n; a++)
                    for (int b = 0; b < n; b++)
                    {
                        if (a == b || d.WarBetween(a, b) != null) continue;
                        var pair = d.Pair(a, b);
                        // 교류 효과: 무역협정은 호감의 기준점을 올리고, 협정이 있으면 신뢰가 서서히 쌓인다.
                        int home = pair.Has(TreatyFlags.Trade) || pair.Has(TreatyFlags.Alliance) ? r.treatyOpinion : r.startOpinion;
                        int i = a * n + b;
                        if (d.opinion[i] < home) d.opinion[i]++; else if (d.opinion[i] > home) d.opinion[i]--;
                        if (pair.Treaties != TreatyFlags.None && d.trust[i] < 90) d.trust[i]++;
                    }
            if (d.intervals % r.credibilityRecoveryIntervals == 0)
                for (int a = 0; a < n; a++)
                {
                    if (d.IsAggressor(a)) continue; // 침략 전쟁을 계속하는 나라는 신인도가 회복되지 않는다 (응징받는 쪽은 회복).
                    if (d.credibility[a] < r.credibilityBaseline) d.credibility[a]++;
                    else if (d.credibility[a] > r.credibilityBaseline) d.credibility[a]--;
                }
        }

        private static void WarUpkeep(IntegratedWorld w, DiplomacyState d, DiplomacyRules r)
        {
            for (int a = 0; a < d.Count; a++)
            {
                int wars = d.ActiveWars(a);
                if (wars == 0) { d.weariness[a] = Math.Max(0, d.weariness[a] - r.wearinessRecovery); continue; }
                // 외교·경제 전쟁: 군비는 실제 재고에서 빠진다(소모). 못 낸 만큼 피로가 더 쌓인다.
                var stock = w.Nations[a].City.Stock; string missing;
                int gold = Math.Min(stock.Amount("gold"), r.warGoldCost * wars), food = Math.Min(stock.Amount("food"), r.warFoodCost * wars);
                if (gold > 0) stock.TrySpend(new[] { new ResourceAmount("gold", gold) }, out missing);
                if (food > 0) stock.TrySpend(new[] { new ResourceAmount("food", food) }, out missing);
                bool unpaid = gold < r.warGoldCost * wars || food < r.warFoodCost * wars;
                d.weariness[a] = Math.Min(100, d.weariness[a] + r.wearinessPerInterval * wars + (unpaid ? r.wearinessUnpaid : 0));
            }
            foreach (var war in d.wars)
                for (int a = 0; a < d.Count; a++)
                    for (int b = 0; b < d.Count; b++)
                        if (war.OnAttackerSide(a) && war.OnDefenderSide(b)) { DiplomacyEngine.Opinion(w, a, b, -2); DiplomacyEngine.Opinion(w, b, a, -2); }
        }

        private static void Expiries(IntegratedWorld w, DiplomacyState d, DiplomacyRules r)
        {
            for (int i = 0; i < d.pairs.Count; i++)
            {
                var p = d.pairs[i];
                if (p.Has(TreatyFlags.NonAggression) && p.NonAggressionUntil <= w.TickCount)
                {
                    p.Treaties &= ~TreatyFlags.NonAggression; p.NonAggressionUntil = 0;
                    DiplomacyEngine.Record(w, "TreatyExpired", p.A, p.B, 0, "불가침 기간 만료 · " + w.NationLabel(p.A) + " ↔ " + w.NationLabel(p.B), false);
                }
            }
            for (int i = d.calls.Count - 1; i >= 0; i--)
            {
                var call = d.calls[i];
                if (call.Deadline <= w.TickCount) DiplomacyEngine.AnswerCall(w, call, false, "기한 내 응답 없음");
            }
            for (int i = d.wars.Count - 1; i >= 0; i--)
            {
                var war = d.wars[i];
                if (war.Mediator >= 0 && war.MediationDeadline > 0 && war.MediationDeadline <= w.TickCount) DiplomacyEngine.RefuseMediation(w, war);
            }
        }
    }
}
