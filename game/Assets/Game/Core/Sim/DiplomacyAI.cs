using System;

namespace LivingNation.Core.Sim
{
    // Rule-based leader diplomacy (SOURCE-004 13장: 상태 분석 → 위험 → 가능한 행동 → 성격 평가 → 선택 → 반영).
    // Each AI nation thinks once per diplomacy interval, in an order rotated every interval for fairness.
    // Scores use credibility (world reputation) and opinion (personal relation), scaled by personality.
    // Extension point: add a new step method and call it from Think; actions go through DiplomacyEngine.
    internal static class DiplomacyAI
    {
        internal static void Update(IntegratedWorld w)
        {
            var d = w.Diplomacy; int start = (int)(d.intervals % d.Count);
            for (int k = 0; k < d.Count; k++)
            {
                int n = (start + k) % d.Count;
                if (n != w.PlayerIndex) Think(w, n);
            }
        }

        private static void Think(IntegratedWorld w, int n)
        {
            var me = w.CourtPolicy(n);
            AnswerCalls(w, n);
            AnswerMediation(w, n);
            SeekPeace(w, n);
            BuyFood(w, n);
            w.FundAgriculture(n);
            if(w.Rebuilding(n))return;
            SupportWronged(w, n, me);
            UpdateSanctions(w, n, me);
            ProposeTreaty(w, n, me);
            BorderFriction(w, n, me);
            ConsiderWar(w, n, me);
        }

        // ------------------------------------------------------------ 공통 평가식
        // How strongly n wants to fight on the wronged side of `war`.
        internal static double JoinScore(IntegratedWorld w, int n, War war)
        {
            var d = w.Diplomacy; var me = w.CourtPolicy(n);
            int culprit = war.Culprit, wronged = war.Wronged;
            if (war.HasLeft(n)) return -100; // a separate peace is final for this war
            double favor = (d.Opinion(n, wronged) - 50) / 25.0, hostility = (50 - d.Opinion(n, culprit)) / 25.0, disrepute = Disrepute(w, war);
            double s = me.loyalty * (favor * 0.6 + hostility * 0.4) + disrepute * 0.5;
            if (d.Allied(n, wronged)) s += 2;
            if (d.Allied(n, culprit)) s -= 3;
            s -= d.Weariness(n) / 40.0;
            if (d.ActiveWars(n) > 0) s -= 1.5;
            if ((long)d.Power(n) * 100 < (long)d.Power(culprit) * 60) s -= 1;
            return s;
        }
        private static double Disrepute(IntegratedWorld w, War war)
        {
            var r = w.Definition.diplomacy; double v = (r.credibilityBaseline - w.Diplomacy.Credibility(war.Culprit)) / 20.0;
            return war.Cause == WarCause.Punitive ? Math.Max(1, v) : v;
        }
        private static double Dependency(IntegratedWorld w, int n, int other)
        { var d = w.Diplomacy; return d.Pair(n, other).TradeVolume / (double)(d.TradeVolume(n) + 100); }

        // ------------------------------------------------------------ 요청 응답
        private static void AnswerCalls(IntegratedWorld w, int n)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            for (int i = d.calls.Count - 1; i >= 0; i--)
            {
                if (i >= d.calls.Count) continue;
                var call = d.calls[i]; if (call.Ally != n) continue;
                var war = d.FindWar(call.WarId);
                if (war == null) { d.calls.RemoveAt(i); continue; }
                // 거절하면 신인도를 잃는다는 점도 판단에 넣는다.
                double score = JoinScore(w, n, war) + r.penaltyRefuseCall / 20.0;
                DiplomacyEngine.AnswerCall(w, call, score >= r.joinThreshold, "호감·전쟁 피로·국력을 따져 참전하지 않기로 함");
            }
        }

        private static void AnswerMediation(IntegratedWorld w, int n)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            for (int i = d.wars.Count - 1; i >= 0; i--)
            {
                if (i >= d.wars.Count) continue;
                var war = d.wars[i];
                if (war.Attacker != n || war.Mediator < 0 || war.MediationDeadline <= 0) continue;
                string reason;
                if (DiplomacyEngine.PeaceAcceptable(w, n, war.Defender, 0, MediationPressure(w, war), out reason)) DiplomacyEngine.EndWar(w, war, "중재 수락");
                else DiplomacyEngine.RefuseMediation(w, war);
            }
        }
        internal static int MediationPressure(IntegratedWorld w, War war)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            return (d.Power(war.Mediator) >= d.Power(war.Attacker) ? 15 : 5) + (d.Credibility(war.Attacker) < r.tariffBelow ? 10 : 0);
        }

        // ------------------------------------------------------------ 평화
        private static void SeekPeace(IntegratedWorld w, int n)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            for (int i = d.wars.Count - 1; i >= 0; i--)
            {
                if (i >= d.wars.Count) continue;
                var war = d.wars[i]; if (!war.Involves(n)) continue;
                if (!war.IsLeader(n)) { if (d.Weariness(n) >= r.leaveWeariness) DiplomacyEngine.Leave(w, war, n, "전쟁 피로"); continue; }
                if (d.Weariness(n) < r.peaceWeariness) continue;
                int enemy = war.LeaderOpposing(n);
                if (enemy == w.PlayerIndex)
                {
                    if (war.PeaceOfferFrom < 0)
                    {
                        war.PeaceOfferFrom = n;
                        DiplomacyEngine.Record(w, "PeaceOffered", n, enemy, 0, "평화 제안 · " + w.NationLabel(n) + " → " + w.NationLabel(enemy), true);
                    }
                    continue;
                }
                string reason;
                if (DiplomacyEngine.PeaceAcceptable(w, enemy, n, 0, 0, out reason)) DiplomacyEngine.EndWar(w, war, "전쟁 피로");
            }
        }

        // ------------------------------------------------------------ AI끼리의 식량 교역 (제재·전쟁이 실제로 막는다)
        private static void BuyFood(IntegratedWorld w, int n)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            if (w.Nations[n].City.Stock.Amount("food") >= r.foodShortage) return;
            int best = -1;
            for (int p = 0; p < d.Count; p++)
            {
                if (p == n || p == w.PlayerIndex) continue;
                string blocked; if (DiplomacyEngine.TradeBlocked(w, n, p, out blocked)) continue;
                if (w.Nations[p].City.Stock.Amount("food") < r.foodShortage + r.aiFoodAmount * 2) continue;
                if (best < 0 || d.Opinion(n, p) > d.Opinion(n, best)) best = p;
            }
            if (best < 0) return;
            int gold = (int)Math.Ceiling(r.aiFoodGold * (1 + DiplomacyEngine.TradePremium(w, best, n)));
            string reason;
            if (DiplomacyEngine.Exchange(w, n, best, "gold", gold, "food", r.aiFoodAmount, out reason))
                DiplomacyEngine.Record(w, "AiTrade", n, best, 0, "식량 수입 · " + w.NationLabel(n) + " ← " + w.NationLabel(best) + " · 식량 " + r.aiFoodAmount + " / 금화 " + gold, false);
        }

        // ------------------------------------------------------------ 피침국 지원: 공동 참전·물자 원조·침략국 제재·평화 중재
        private static void SupportWronged(IntegratedWorld w, int n, PersonalityWeights me)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            for (int i = 0; i < d.wars.Count; i++)
            {
                var war = d.wars[i]; if (war.Involves(n)) continue;
                int culprit = war.Culprit, wronged = war.Wronged;
                double favor = (d.Opinion(n, wronged) - 50) / 25.0, hostility = (50 - d.Opinion(n, culprit)) / 25.0, disrepute = Disrepute(w, war);
                // Voluntary joining: never against a pact partner, never while tired, never twice.
                if (d.ActiveWars(n) == 0 && !d.Pact(n, culprit) && d.Weariness(n) < r.peaceWeariness / 2 && JoinScore(w, n, war) >= r.joinThreshold)
                {
                    if (d.Allied(n, culprit)) DiplomacyEngine.Break(w, n, culprit, TreatyKind.Alliance, false, "침략국과 결별");
                    DiplomacyEngine.Join(w, war, n, war.OnAttackerSide(wronged), war.Cause == WarCause.Punitive ? "응징 연합 (대외신인도)" : "피침국 지원 (대외신인도·호감)", false);
                    continue;
                }
                var stock = w.Nations[n].City.Stock;
                if (war.lastAid[n] + r.aidCooldownTicks <= w.TickCount && me.generosity * (favor + disrepute * 0.5) >= r.supportThreshold)
                {
                    int sent = 0;
                    if (stock.Amount("food") >= r.foodShortage + r.aidFood * 2) sent += DiplomacyEngine.SendAid(w, n, wronged, "food", r.aidFood, true);
                    if (stock.Amount("gold") >= r.aidGold * 5) sent += DiplomacyEngine.SendAid(w, n, wronged, "gold", r.aidGold, true);
                    if (sent > 0) war.lastAid[n] = w.TickCount;
                }
                if (!war.SanctionedBy(n) && me.sanctionZeal * (disrepute + hostility * 0.5) - me.tradeAppetite * Dependency(w, n, culprit) * 2 >= r.supportThreshold)
                    war.sanctioners |= War.Bit(n); // 실제 단계는 UpdateSanctions가 한 단계씩 올린다.
                if (war.Cause == WarCause.Unprovoked && war.Mediator < 0 && d.ActiveWars(n) == 0 && !d.Mediating(n) && (long)d.Power(n) * 100 >= (long)d.Power(culprit) * 80
                    && me.mediation * (1 + favor * 0.3) - Math.Abs(hostility) * 0.3 >= r.supportThreshold)
                    DiplomacyEngine.StartMediation(w, war, n);
            }
        }

        // ------------------------------------------------------------ 단계적 제재 (경고 → 관세 → 금수, 한 번에 한 단계)
        private static void UpdateSanctions(IntegratedWorld w, int n, PersonalityWeights me)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            for (int x = 0; x < d.Count; x++)
            {
                if (x == n || d.WarBetween(n, x) != null) continue;
                int cred = d.Credibility(x); int current = (int)d.Sanction(n, x);
                int tier = (int)DiplomacyState.BandTier(cred, r);
                if (tier < current && cred < Threshold(current, r) + r.sanctionLiftMargin) tier = current; // 해제는 여유를 두고
                double bandwagon = d.Count > 2 ? (d.Sanctioners(x, SanctionTier.Warning) - (current >= 1 ? 1 : 0)) / (double)(d.Count - 2) : 0;
                double willing = me.sanctionZeal + bandwagon * 0.8 - (d.Opinion(n, x) - 50) / 50.0 - me.tradeAppetite * Dependency(w, n, x) * 2 - (d.Allied(n, x) ? 1.5 : 0);
                int desired = willing >= 0.5 ? tier : willing >= 0 ? tier - 1 : tier - 2;
                foreach (var war in d.wars)
                    if (war.Culprit == x && war.SanctionedBy(n) && !war.Involves(n)) desired = Math.Max(desired, cred < r.embargoBelow ? 3 : 2);
                desired = Math.Max(0, Math.Min(3, desired));
                if (desired == current) continue;
                int step = desired > current ? current + 1 : current - 1;
                DiplomacyEngine.SetSanction(w, n, x, (SanctionTier)step, desired > current ? "대외신인도 " + cred + " · " + DiplomacyState.BandName(cred, r) : "신인도 회복");
            }
        }
        private static int Threshold(int tier, DiplomacyRules r)
        { return tier >= 3 ? r.embargoBelow : tier == 2 ? r.tariffBelow : r.warnBelow; }

        // ------------------------------------------------------------ 협정 제안 (AI끼리; 플레이어에게는 아직 제안하지 않음)
        private static void ProposeTreaty(IntegratedWorld w, int n, PersonalityWeights me)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            if (d.Next(100) >= r.treatyProposalPercent) return;
            int bestAlly = -1, threat = -1, partner = -1;
            for (int x = 0; x < d.Count; x++)
            {
                if (x == n || x == w.PlayerIndex || d.WarBetween(n, x) != null || d.StrongestSanction(n, x) >= SanctionTier.Tariff) continue;
                var pair = d.Pair(n, x);
                if (!pair.Has(TreatyFlags.Alliance) && d.Opinion(n, x) >= r.allianceOpinion && (bestAlly < 0 || d.Opinion(n, x) > d.Opinion(n, bestAlly))) bestAlly = x;
                if (!pair.Has(TreatyFlags.NonAggression) && (pair.Tension >= 50 || (long)d.Power(x) * 100 >= (long)d.Power(n) * r.powerRatioPercent) && (threat < 0 || pair.Tension > d.Pair(n, threat).Tension)) threat = x;
                if (!pair.Has(TreatyFlags.Trade) && me.tradeAppetite >= 1 && d.Opinion(n, x) >= r.startOpinion && (partner < 0 || d.Opinion(n, x) > d.Opinion(n, partner))) partner = x;
            }
            int target = bestAlly >= 0 && d.Alliances(n) < r.maxAlliances ? bestAlly : threat >= 0 ? threat : partner;
            if (target < 0) return;
            TreatyKind kind = target == bestAlly && d.Alliances(n) < r.maxAlliances ? TreatyKind.Alliance : target == threat ? TreatyKind.NonAggression : TreatyKind.Trade;
            if (w.TickCount - d.Pair(n, target).LastChange(kind) < w.Definition.treatyCooldownTicks) return;
            string reason;
            if (DiplomacyEngine.Evaluate(w, target, n, kind, out reason)) DiplomacyEngine.Sign(w, n, target, kind, kind != TreatyKind.Trade);
        }

        // ------------------------------------------------------------ 국경 긴장 (군사형): 전쟁 전 신호가 쌓여 보인다
        private static void BorderFriction(IntegratedWorld w, int n, PersonalityWeights me)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            if (me.aggression < 1 || d.ActiveWars(n) > 0) return;
            // Least liked neighbour; ties keep pressure on the pair that is already tense, then the weaker one.
            int target = -1;
            for (int x = 0; x < d.Count; x++)
            {
                if (x == n || d.Allied(n, x) || d.Pact(n, x)) continue;
                if (target < 0) { target = x; continue; }
                int a = d.Opinion(n, x), b = d.Opinion(n, target), ta = d.Pair(n, x).Tension, tb = d.Pair(n, target).Tension;
                if (a < b || (a == b && (ta > tb || (ta == tb && d.Power(x) < d.Power(target))))) target = x;
            }
            if (target < 0) return;
            int before = DiplomacyEngine.Tension(w, n, target, r.borderTension); DiplomacyEngine.Opinion(w, target, n, -1);
            // The warning appears exactly when war becomes possible (warTensionMin), once per pair per truce period.
            if (before < r.warTensionMin && d.Pair(n, target).Tension >= r.warTensionMin && !RecentlyLogged(w, "TensionRising", n, target, r.truceTicks))
                DiplomacyEngine.Record(w, "TensionRising", n, target, 0, "국경 긴장 고조 · " + w.NationLabel(n) + " ↔ " + w.NationLabel(target), true);
        }
        private static bool RecentlyLogged(IntegratedWorld w, string kind, int a, int b, long window)
        {
            foreach (var e in w.Diplomacy.log)
                if (e.kind == kind && e.tick + window > w.TickCount && ((e.actor == a && e.target == b) || (e.actor == b && e.target == a))) return true;
            return false;
        }

        // ------------------------------------------------------------ 전쟁 개시: 기회주의 침공 또는 신인도 붕괴국 응징
        private static void ConsiderWar(IntegratedWorld w, int n, PersonalityWeights me)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            if (d.ActiveWars(n) > 0 || d.Weariness(n) > 30 || d.wars.Count >= r.maxActiveWars) return;
            int best = -1; double bestScore = 0; WarCause bestCause = WarCause.Unprovoked;
            for (int x = 0; x < d.Count; x++)
            {
                // A nation already blamed in a war is handled by joining that war (one coalition, not many wars).
                if (x == n || d.WarBetween(n, x) != null || d.WarBlaming(x) != null) continue;
                WarCause cause = d.Credibility(x) < r.punitiveWarBelow && d.Sanctioners(x, SanctionTier.Tariff) >= 2 ? WarCause.Punitive : WarCause.Unprovoked;
                var pair = d.Pair(n, x);
                if (cause == WarCause.Punitive && (d.Pact(n, x) || d.Allied(n, x))) continue;
                if (cause == WarCause.Unprovoked && (me.aggression <= 0 || pair.Tension < r.warTensionMin)) continue;
                if ((long)d.Power(n) * 100 < (long)d.Power(x) * (cause == WarCause.Punitive ? 80 : 100)) continue;
                double ratio = d.Power(n) / (double)Math.Max(1, d.Power(x));
                double s;
                if (cause == WarCause.Punitive)
                    s = (r.punitiveWarBelow - d.Credibility(x)) / 10.0 + 0.8 + me.sanctionZeal * 0.5 + (50 - d.Opinion(n, x)) / 50.0;
                else
                {
                    int friends = 0; for (int o = 0; o < d.Count; o++) if (o != x && o != n && (d.Allied(o, x) || d.Opinion(o, x) >= 60)) friends++;
                    double isolation = 1 - friends / (double)Math.Max(1, d.Count - 2);
                    s = me.aggression * (ratio - 1) * 2 + (pair.Tension - 50) / 50.0 + (50 - d.Opinion(n, x)) / 50.0 + isolation * 0.5
                        - DiplomacyEngine.WarPenalty(w, n, x, cause) / 40.0 * (1.5 - Math.Min(1, me.aggression) * 0.5)
                        - Math.Max(0, r.warnBelow - d.Credibility(n)) / 30.0 - d.Alliances(x) * 0.5;
                }
                if (s > bestScore) { bestScore = s; best = x; bestCause = cause; }
            }
            if (best < 0 || bestScore < r.warScoreThreshold || d.Next(100) >= r.warChancePercent) return;
            DiplomacyEngine.DeclareWar(w, n, best, bestCause);
        }
    }
}
