using System;
using LivingNation.Core;

namespace LivingNation.Core.Sim
{
    // Every diplomatic mutation goes through here so the player and AI obey identical rules,
    // values stay clamped to 0..100 and each change leaves a record.
    internal static class DiplomacyEngine
    {
        internal static int Clamp(int v) { return v < 0 ? 0 : v > 100 ? 100 : v; }
        internal static void Credibility(IntegratedWorld w, int n, int delta) { var d = w.Diplomacy; d.credibility[n] = Clamp(d.credibility[n] + delta); }
        internal static void Opinion(IntegratedWorld w, int from, int to, int delta) { var d = w.Diplomacy; int i = from * d.Count + to; d.opinion[i] = Clamp(d.opinion[i] + delta); }
        internal static void Trust(IntegratedWorld w, int from, int to, int delta) { var d = w.Diplomacy; int i = from * d.Count + to; d.trust[i] = Clamp(d.trust[i] + delta); }
        internal static int Tension(IntegratedWorld w, int a, int b, int delta) { var p = w.Diplomacy.Pair(a, b); int before = p.Tension; p.Tension = Clamp(p.Tension + delta); return before; }

        internal static void Record(IntegratedWorld w, string kind, int actor, int target, int credibilityDelta, string text, bool headline)
        {
            var d = w.Diplomacy;
            d.log.Add(new DiplomaticRecord { tick = w.TickCount, kind = kind, actor = actor, target = target, credibility = credibilityDelta, text = text });
            if (d.log.Count > DiplomacyState.LogLimit) d.log.RemoveAt(0);
            w.RememberDiplomacy(kind, actor, target, text);
            if (headline) w.AddNews(kind, actor >= 0 ? w.Nations[actor].Leader.id : null, text, credibilityDelta, target >= 0 ? w.Nations[target].Leader.id : null);
        }
        private static string Cred(int delta) { return delta == 0 ? "" : " · 대외신인도 " + (delta > 0 ? "+" : "") + delta; }

        // ---------------------------------------------------------------- 국력 (전투 전까지의 판단 지표)
        internal static void ComputePower(IntegratedWorld w)
        {
            var r = w.Definition.diplomacy; var d = w.Diplomacy;
            for (int n = 0; n < d.Count; n++) d.power[n] = PowerOf(w, n, r);
        }
        internal static int PowerOf(IntegratedWorld w, int n, DiplomacyRules r)
        {
            var city = w.Nations[n].City;
            double p = city.Units.Count * r.powerPerUnit + city.Stock.Amount("iron") * r.powerPerIron + city.Stock.Amount("gold") * r.powerPerGold;
            return Math.Max(1, (int)Math.Min(1000000, p));
        }

        // ---------------------------------------------------------------- 협정
        internal static bool Evaluate(IntegratedWorld w, int evaluator, int proposer, TreatyKind kind, out string reason)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; var pair = d.Pair(evaluator, proposer);
            int opinion = d.Opinion(evaluator, proposer), trust = d.Trust(evaluator, proposer), cred = d.Credibility(proposer);
            trust -= (int)Math.Round(12*w.Caution(evaluator));
            SanctionTier sanction = d.StrongestSanction(evaluator, proposer);
            if (d.WarBetween(evaluator, proposer) != null) { reason = "거절: 지금은 전쟁 중입니다. 먼저 평화를 맺어야 합니다."; return false; }
            if (sanction == SanctionTier.Embargo) { reason = "거절: 금수 조치 중에는 어떤 협정도 맺지 않습니다."; return false; }
            if (kind == TreatyKind.Trade)
            {
                if (trust < r.tradeTreatyTrust || pair.Tension > r.tradeTreatyTension) { reason = "신뢰 부족 또는 군사 긴장 때문에 거절합니다."; return false; }
                if (sanction == SanctionTier.Tariff) { reason = "거절: 관세 제재 중에는 무역협정을 맺지 않습니다."; return false; }
                if (cred < r.tariffBelow) { reason = "거절: 귀국의 대외신인도(" + cred + ")로는 국제 사회의 눈치가 보입니다."; return false; }
                reason = "상호 교역 기회를 인정해 협정을 수락했습니다. 실제 거래가 기업 실적을 만듭니다."; return true;
            }
            var me = w.CourtPolicy(evaluator);
            if (kind == TreatyKind.NonAggression)
            {
                if (opinion < r.nonAggressionOpinion) { reason = "거절: 귀국을 아직 믿고 등을 맡길 만큼 가깝지 않습니다. (호감 " + opinion + "/" + r.nonAggressionOpinion + ")"; return false; }
                if (cred < r.nonAggressionCredibility) { reason = "거절: 약속을 어겨 온 나라와의 불가침은 종잇조각입니다. (대외신인도 " + cred + ")"; return false; }
                if (me.aggression >= 1 && (long)d.Power(evaluator) * 100 >= (long)d.Power(proposer) * r.powerRatioPercent)
                { reason = "거절: 약한 나라에 스스로 손을 묶을 이유가 없습니다."; return false; }
                reason = "수락: 서로의 국경을 존중하기로 했습니다."; return true;
            }
            if (sanction == SanctionTier.Tariff) { reason = "거절: 제재 중인 나라와는 동맹을 맺지 않습니다."; return false; }
            if (d.Allied(evaluator, proposer)) { reason = "이미 동맹입니다."; return false; }
            if (d.Alliances(evaluator) >= r.maxAlliances) { reason = "거절: 이미 지켜야 할 동맹이 많습니다."; return false; }
            if (d.ActiveWars(proposer) > 0) { reason = "거절: 전쟁 중인 나라와 동맹을 맺으면 곧바로 전쟁에 끌려갑니다."; return false; }
            if (opinion < r.allianceOpinion || trust < r.allianceTrust)
            { reason = "거절: 동맹은 깊은 우호와 신뢰가 필요합니다. (호감 " + opinion + "/" + r.allianceOpinion + " · 신뢰 " + trust + "/" + r.allianceTrust + ")"; return false; }
            if (cred < r.allianceCredibility) { reason = "거절: 귀국의 대외신인도(" + cred + ")로는 동맹 약속을 믿을 수 없습니다."; return false; }
            reason = "수락: 공동 방어를 약속합니다. 한쪽이 침공받으면 다른 쪽에 참전 요청이 갑니다."; return true;
        }

        internal static void Sign(IntegratedWorld w, int a, int b, TreatyKind kind, bool headline)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; var pair = d.Pair(a, b);
            pair.lastChange[(int)kind] = w.TickCount;
            if (kind == TreatyKind.Trade) { pair.Treaties |= TreatyFlags.Trade; Opinion(w, a, b, 2); Opinion(w, b, a, 2); }
            if (kind == TreatyKind.NonAggression)
            { pair.Treaties |= TreatyFlags.NonAggression; pair.NonAggressionUntil = w.TickCount + r.nonAggressionTicks; Tension(w, a, b, -15); Opinion(w, a, b, 3); Opinion(w, b, a, 3); }
            if (kind == TreatyKind.Alliance) { pair.Treaties |= TreatyFlags.Alliance; Tension(w, a, b, -10); Opinion(w, a, b, 5); Opinion(w, b, a, 5); }
            Record(w, "TreatySigned", a, b, 0, TreatyName(kind) + " 체결 · " + w.NationLabel(a) + " ↔ " + w.NationLabel(b), headline);
        }

        // Breaking a treaty early costs credibility. penalize=false for legitimate endings (sanctions, war, expiry).
        internal static int Break(IntegratedWorld w, int breaker, int other, TreatyKind kind, bool penalize, string why)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; var pair = d.Pair(breaker, other); int penalty = 0;
            var flag = Flag(kind); if (!pair.Has(flag)) return 0;
            if(penalize && kind==TreatyKind.Alliance)w.RememberBetrayal(other);
            pair.Treaties &= ~flag; pair.lastChange[(int)kind] = w.TickCount;
            if (penalize)
            {
                if (kind == TreatyKind.Trade) { penalty = r.penaltyCancelTrade; Trust(w, other, breaker, -12); Tension(w, breaker, other, 8); }
                if (kind == TreatyKind.NonAggression && pair.NonAggressionUntil > w.TickCount) { penalty = r.penaltyCancelNonAggression; Trust(w, other, breaker, -25); Tension(w, breaker, other, 15); }
                if (kind == TreatyKind.Alliance) { penalty = r.penaltyLeaveAlliance; Trust(w, other, breaker, -20); Opinion(w, other, breaker, -15); }
                Credibility(w, breaker, -penalty);
            }
            if (kind == TreatyKind.NonAggression) pair.NonAggressionUntil = 0;
            Record(w, "TreatyBroken", breaker, other, -penalty, TreatyName(kind) + " 종료 · " + w.NationLabel(breaker) + " → " + w.NationLabel(other) + (why == null ? "" : " · " + why) + Cred(-penalty), penalize && kind != TreatyKind.Trade);
            return penalty;
        }
        internal static TreatyFlags Flag(TreatyKind kind) { return kind == TreatyKind.Trade ? TreatyFlags.Trade : kind == TreatyKind.NonAggression ? TreatyFlags.NonAggression : TreatyFlags.Alliance; }
        internal static string TreatyName(TreatyKind kind) { return kind == TreatyKind.Trade ? "무역협정" : kind == TreatyKind.NonAggression ? "불가침 조약" : "동맹"; }

        // ---------------------------------------------------------------- 교역
        internal static bool TradeBlocked(IntegratedWorld w, int a, int b, out string reason)
        {
            var d = w.Diplomacy;
            if (d.WarBetween(a, b) != null) { reason = "거절: 전쟁 중인 국가와는 교역할 수 없습니다."; return true; }
            if (d.StrongestSanction(a, b) == SanctionTier.Embargo) { reason = "거절: 금수 조치로 두 나라 사이의 교역이 막혀 있습니다."; return true; }
            reason = null; return false;
        }
        // Extra margin the evaluator demands because of sanctions or the proposer's poor credibility.
        internal static double TradePremium(IntegratedWorld w, int evaluator, int proposer)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; double premium = 0;
            var tier = d.StrongestSanction(evaluator, proposer);
            if (tier == SanctionTier.Warning) premium += r.warningPremium;
            if (tier == SanctionTier.Tariff) premium += r.tariffPremium;
            int deficit = 50 - d.Credibility(proposer); if (deficit > 0) premium += deficit * r.credibilityPremiumPerPoint;
            return premium;
        }
        // proposer gives `give` and receives `receive`; evaluator judges with the same rules for player and AI.
        internal static bool Exchange(IntegratedWorld w, int proposer, int evaluator, string give, int giveAmount, string receive, int receiveAmount, out string reason)
        {
            if(w.HasCouncil)return w.SettleOffer(proposer,evaluator,give,giveAmount,receive,receiveAmount,Concession.None,0,out reason);
            var d = w.Diplomacy; var r = w.Definition.diplomacy; var pair = d.Pair(proposer, evaluator);
            var target = w.Nations[evaluator]; var a = w.Nations[proposer].City.Stock; var b = target.City.Stock;
            if (TradeBlocked(w, proposer, evaluator, out reason)) { pair.LastReason = reason; return false; }
            double offered = w.Value(target, give) * giveAmount, requested = w.Value(target, receive) * receiveAmount;
            double threshold = r.Personality(target.Leader.personality).tradeThreshold;
            threshold += pair.Tension / 250.0; threshold -= pair.Has(TreatyFlags.Trade) ? 0.08 : 0;
            double premium = TradePremium(w, evaluator, proposer);
            if (d.Trust(evaluator, proposer) < r.tradeMinTrust || offered < requested * (threshold + premium))
            {
                bool premiumOnly = premium > 0 && d.Trust(evaluator, proposer) >= r.tradeMinTrust && offered >= requested * threshold;
                reason = premiumOnly ? (d.StrongestSanction(evaluator, proposer) >= SanctionTier.Warning ? "거절: 제재 중이라 평소보다 훨씬 유리한 조건이 필요합니다." : "거절: 귀국의 낮은 대외신인도 때문에 더 확실한 조건을 요구합니다.")
                                     : "거절: 국가의 부족 자원·경제적 가치·성격을 고려하면 조건이 불리합니다.";
                pair.LastReason = reason; return false;
            }
            if (a.Amount(give) < giveAmount || b.Amount(receive) < receiveAmount || b.Capacity(give) - b.Amount(give) < giveAmount || a.Capacity(receive) - a.Amount(receive) < receiveAmount)
            { reason = "재고 또는 수신 저장 공간이 부족합니다."; return false; }
            string missing; a.TrySpend(new[] { new ResourceAmount(give, giveAmount) }, out missing); b.TrySpend(new[] { new ResourceAmount(receive, receiveAmount) }, out missing);
            b.Deposit(give, giveAmount); a.Deposit(receive, receiveAmount);
            pair.TradeVolume += giveAmount + receiveAmount; Opinion(w, evaluator, proposer, 1); pair.PendingFoodRequest = false;
            reason = premium > 0 ? "수락: 제재·신인도 부담을 감수할 만한 조건입니다." : "수락: 필요한 자원과 거래 가치가 국가의 이익에 부합합니다.";
            pair.LastReason = reason; return true;
        }

        // ---------------------------------------------------------------- 원조·선물
        // Moves real stock (never minted). Returns the amount actually delivered.
        internal static int SendAid(IntegratedWorld w, int from, int to, string resource, int amount, bool headline)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; var source = w.Nations[from].City.Stock; var sink = w.Nations[to].City.Stock;
            int sent = Math.Min(amount, Math.Min(source.Amount(resource), sink.Capacity(resource) - sink.Amount(resource)));
            if (sent <= 0) return 0;
            string missing; if (!source.TrySpend(new[] { new ResourceAmount(resource, sent) }, out missing)) return 0;
            sink.Deposit(resource, sent);
            int index = from * d.Count + to;
            int gain = Math.Min(d.giftBudget[index], (int)(w.Value(w.Nations[to], resource) * sent / r.giftValuePerOpinion));
            d.giftBudget[index] -= gain; Opinion(w, to, from, gain); Tension(w, from, to, -Math.Min(2, gain));
            int reward = 0;
            foreach (var war in d.wars)
                if (war.Wronged == to && !war.Involves(from) && war.lastAid[from] + r.aidCooldownTicks <= w.TickCount)
                { reward = r.rewardAidVictim; war.lastAid[from] = w.TickCount; break; }
            Credibility(w, from, reward);
            Record(w, "AidSent", from, to, reward, "원조 · " + w.NationLabel(from) + " → " + w.NationLabel(to) + " · " + ResourceName(resource) + " " + sent + Cred(reward), headline || reward > 0);
            return sent;
        }
        internal static string ResourceName(string id) { return id == "food" ? "식량" : id == "gold" ? "금화" : id == "iron" ? "철" : id; }

        // ---------------------------------------------------------------- 제재
        internal static void SetSanction(IntegratedWorld w, int from, int to, SanctionTier tier, string why)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; int index = from * d.Count + to; int old = d.sanction[index]; int now = (int)tier;
            if (old == now) return;
            d.sanction[index] = now;
            if (now > old) { Opinion(w, to, from, -3 * (now - old)); Tension(w, from, to, 3 * (now - old)); }
            else Opinion(w, to, from, 2 * (old - now));
            if (now >= (int)SanctionTier.Tariff && d.Pair(from, to).Has(TreatyFlags.Trade)) { Break(w, from, to, TreatyKind.Trade, false, "제재"); Trust(w, to, from, -5); }
            Record(w, "SanctionChanged", from, to, 0, "제재 " + SanctionName((SanctionTier)old) + " → " + SanctionName(tier) + " · " + w.NationLabel(from) + " → " + w.NationLabel(to) + (why == null ? "" : " · " + why),
                now >= (int)SanctionTier.Tariff || old >= (int)SanctionTier.Tariff);
            int coalition = d.Sanctioners(to, SanctionTier.Tariff);
            if (coalition >= r.coalitionSize && d.coalitionReported[to] < r.coalitionSize)
                Record(w, "SanctionCoalition", -1, to, 0, "국제 제재 연합 결성 · 대상 " + w.NationLabel(to) + " · " + coalition + "개국 참여", true);
            if (coalition < r.coalitionSize && d.coalitionReported[to] >= r.coalitionSize)
                Record(w, "SanctionCoalitionEnded", -1, to, 0, "국제 제재 연합 해체 · 대상 " + w.NationLabel(to), true);
            d.coalitionReported[to] = coalition;
        }
        internal static string SanctionName(SanctionTier tier)
        { return tier == SanctionTier.Embargo ? "금수" : tier == SanctionTier.Tariff ? "관세" : tier == SanctionTier.Warning ? "경고" : "없음"; }

        // ---------------------------------------------------------------- 전쟁
        // Credibility the attacker would lose; also used for the confirmation preview.
        internal static int WarPenalty(IntegratedWorld w, int attacker, int defender, WarCause cause)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; var pair = d.Pair(attacker, defender); int penalty = 0;
            if (cause == WarCause.Unprovoked) penalty += r.penaltyUnprovokedWar;
            if (pair.Has(TreatyFlags.NonAggression)) penalty += r.penaltyBreakNonAggression;
            if (pair.Has(TreatyFlags.Alliance)) penalty += r.penaltyAttackAlly;
            return penalty;
        }
        internal static WarCause CauseAgainst(IntegratedWorld w, int defender)
        { return w.Diplomacy.Credibility(defender) < w.Definition.diplomacy.punitiveWarBelow ? WarCause.Punitive : WarCause.Unprovoked; }

        internal static War DeclareWar(IntegratedWorld w, int attacker, int defender, WarCause cause)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; var pair = d.Pair(attacker, defender);
            bool pact = pair.Has(TreatyFlags.NonAggression), ally = pair.Has(TreatyFlags.Alliance);
            if(ally)w.RememberBetrayal(defender);
            int penalty = WarPenalty(w, attacker, defender, cause);
            for (int k = 0; k < 3; k++) if (pair.Has(Flag((TreatyKind)k))) pair.lastChange[k] = w.TickCount;
            pair.Treaties = TreatyFlags.None; pair.NonAggressionUntil = 0; pair.PendingFoodRequest = false; pair.Tension = 100;
            Credibility(w, attacker, -penalty); Opinion(w, defender, attacker, -40); Trust(w, defender, attacker, -30);
            if (cause == WarCause.Unprovoked)
                for (int o = 0; o < d.Count; o++)
                    if (o != attacker && o != defender) Opinion(w, o, attacker, -(5 + Math.Max(0, d.Opinion(o, defender) - r.startOpinion) / 5));
            var war = new War(d.nextWarId++, attacker, defender, cause, w.TickCount, d.Count); d.wars.Add(war);
            for (int o = 0; o < d.Count; o++)
                if (o != attacker && o != defender && d.Allied(o, defender))
                    d.calls.Add(new AllianceCall { WarId = war.Id, Ally = o, Caller = defender, Deadline = w.TickCount + r.allianceCallTicks });
            string text = (cause == WarCause.Punitive ? "응징 전쟁 · " : "선전포고 · ") + w.NationLabel(attacker) + " → " + w.NationLabel(defender)
                + (pact ? " · 불가침 조약 파기" : "") + (ally ? " · 동맹 배신" : "") + Cred(-penalty);
            Record(w, "WarDeclared", attacker, defender, -penalty, text, true);
            return war;
        }

        // obligation: answering an ally's call (a defensive duty that legitimately overrides a pact).
        // Voluntary joins that void a non-aggression pact pay the pact-breach penalty once.
        internal static int Join(IntegratedWorld w, War war, int nation, bool attackerSide, string why, bool obligation)
        {
            if (war.Involves(nation)) return 0;
            var d = w.Diplomacy; var r = w.Definition.diplomacy; int penalty = 0;
            if (attackerSide) war.attackers |= War.Bit(nation); else war.defenders |= War.Bit(nation);
            for (int m = 0; m < d.Count; m++)
                if (war.Opposed(nation, m) && d.Pact(nation, m) && !obligation) penalty = r.penaltyBreakNonAggression;
            Credibility(w, nation, -penalty);
            for (int m = 0; m < d.Count; m++)
            {
                if (!war.Opposed(nation, m)) continue;
                var pair = d.Pair(nation, m);
                for (int k = 0; k < 3; k++) if (pair.Has(Flag((TreatyKind)k))) pair.lastChange[k] = w.TickCount;
                pair.Treaties = TreatyFlags.None; pair.NonAggressionUntil = 0; pair.PendingFoodRequest = false;
                if (pair.Tension < 80) pair.Tension = 80;
                Opinion(w, m, nation, -20);
            }
            for (int i = d.calls.Count - 1; i >= 0; i--) if (d.calls[i].WarId == war.Id && d.calls[i].Ally == nation) d.calls.RemoveAt(i);
            Record(w, "WarJoined", nation, war.LeaderOpposing(nation), -penalty, "참전 · " + w.NationLabel(nation) + " → " + w.NationLabel(attackerSide ? war.Attacker : war.Defender) + " 편 · " + why + (penalty > 0 ? " · 불가침 조약 파기" : "") + Cred(-penalty), true);
            return penalty;
        }

        internal static void EndWar(IntegratedWorld w, War war, string why)
        {
            for(int n=0;n<w.Nations.Count;n++)
                if(war.Involves(n) && w.Diplomacy.Weariness(n)>=w.Definition.diplomacy.leaveWeariness)w.RememberDefeat(n);
            var d = w.Diplomacy; var r = w.Definition.diplomacy;
            d.wars.Remove(war);
            for (int i = d.calls.Count - 1; i >= 0; i--) if (d.calls[i].WarId == war.Id) d.calls.RemoveAt(i);
            Truce(w, war.Attacker, war.Defender);
            Opinion(w, war.Attacker, war.Defender, 10); Opinion(w, war.Defender, war.Attacker, 10);
            int reward = 0;
            if (war.Mediator >= 0 && war.MediationDeadline > 0 && !war.Involves(war.Mediator)) { reward = r.rewardMediation; Credibility(w, war.Mediator, reward); }
            Record(w, "PeaceMade", war.Attacker, war.Defender, 0, "평화 협정 · " + w.NationLabel(war.Attacker) + " ↔ " + w.NationLabel(war.Defender) + " · " + why
                + (reward > 0 ? " · 중재국 " + w.NationLabel(war.Mediator) + Cred(reward) : ""), true);
        }
        // A non-leader leaves its side (separate peace). Leaders end the whole war instead.
        internal static void Leave(IntegratedWorld w, War war, int nation, string why)
        {
            if (war.IsLeader(nation)) { EndWar(w, war, why); return; }
            int enemy = war.LeaderOpposing(nation);
            war.attackers &= ~War.Bit(nation); war.defenders &= ~War.Bit(nation); war.left |= War.Bit(nation);
            Truce(w, nation, enemy);
            Record(w, "SeparatePeace", nation, enemy, 0, "단독 강화 · " + w.NationLabel(nation) + " ↔ " + w.NationLabel(enemy) + " · " + why, true);
        }
        private static void Truce(IntegratedWorld w, int a, int b)
        {
            var pair = w.Diplomacy.Pair(a, b); var r = w.Definition.diplomacy;
            pair.Treaties |= TreatyFlags.NonAggression; pair.NonAggressionUntil = w.TickCount + r.truceTicks; pair.lastChange[(int)TreatyKind.NonAggression] = w.TickCount;
            if (pair.Tension > 40) pair.Tension = 40;
        }

        // Would `evaluator` accept peace from `proposer`? pressure: mediation or other outside weight.
        internal static bool PeaceAcceptable(IntegratedWorld w, int evaluator, int proposer, int reparation, int pressure, out string reason)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; var me = w.CourtPolicy(evaluator);
            int score = d.Weariness(evaluator) + reparation / 4 + (int)((1 - Math.Min(1, me.aggression)) * 15) + pressure;
            if ((long)d.Power(evaluator) * 100 > (long)d.Power(proposer) * r.powerRatioPercent) score -= 15;
            var war = d.WarBetween(evaluator, proposer);
            if (war != null && war.Wronged == evaluator && d.Credibility(proposer) < r.tariffBelow) score -= 10;
            int need = r.peaceWeariness * 3 / 4;
            if (score >= need) { reason = "수락: 전쟁 피로와 제시된 조건을 고려해 평화를 받아들입니다."; return true; }
            reason = "거절: 아직 싸울 여력이 있습니다. (전쟁 피로 " + d.Weariness(evaluator) + " · 평화 판단 " + score + "/" + need + ")"; return false;
        }
        // Executes peace between two opposed nations: leaders end the war, a joiner leaves it.
        internal static void MakePeace(IntegratedWorld w, War war, int a, int b, string why)
        {
            if (war.IsLeader(a) && war.IsLeader(b)) EndWar(w, war, why);
            else Leave(w, war, war.IsLeader(a) ? b : a, why);
        }

        // ---------------------------------------------------------------- 중재·동맹 요청
        internal static void StartMediation(IntegratedWorld w, War war, int mediator)
        {
            war.Mediator = mediator; war.MediationDeadline = w.TickCount + w.Definition.diplomacy.mediationTicks;
            Record(w, "MediationStarted", mediator, war.Attacker, 0, "평화 중재 · " + w.NationLabel(mediator) + " → " + w.NationLabel(war.Attacker) + "에 휴전 요구", true);
        }
        internal static void RefuseMediation(IntegratedWorld w, War war)
        {
            var r = w.Definition.diplomacy; int m = war.Mediator; war.MediationDeadline = 0;
            Credibility(w, war.Attacker, -r.penaltyRefuseMediation); Opinion(w, m, war.Attacker, -15); Tension(w, m, war.Attacker, 10);
            war.sanctioners |= War.Bit(m);
            Record(w, "MediationRefused", war.Attacker, m, -r.penaltyRefuseMediation, "중재 거부 · " + w.NationLabel(war.Attacker) + " → " + w.NationLabel(m) + Cred(-r.penaltyRefuseMediation), true);
        }
        internal static void AnswerCall(IntegratedWorld w, AllianceCall call, bool accept, string why)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; d.calls.Remove(call);
            var war = d.FindWar(call.WarId); if (war == null || war.Involves(call.Ally)) return;
            if (accept)
            {
                Credibility(w, call.Ally, r.rewardHonorCall); Opinion(w, call.Caller, call.Ally, 10);
                if (d.Allied(call.Ally, war.LeaderOpposing(call.Caller))) Break(w, call.Ally, war.LeaderOpposing(call.Caller), TreatyKind.Alliance, false, "다른 동맹 방어");
                Join(w, war, call.Ally, war.OnAttackerSide(call.Caller), "동맹 의무 이행" + Cred(r.rewardHonorCall), true);
                return;
            }
            Credibility(w, call.Ally, -r.penaltyRefuseCall); Opinion(w, call.Caller, call.Ally, -25);
            Break(w, call.Ally, call.Caller, TreatyKind.Alliance, false, "참전 거부");
            Record(w, "AllianceCallRefused", call.Ally, call.Caller, -r.penaltyRefuseCall, "동맹 참전 거부 · " + w.NationLabel(call.Ally) + " → " + w.NationLabel(call.Caller) + " · " + why + Cred(-r.penaltyRefuseCall), true);
        }
    }
}
