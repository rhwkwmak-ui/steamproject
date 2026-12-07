using System;

namespace LivingNation.Core.Sim
{
    // Player diplomacy commands. Each validates, applies the same DiplomacyEngine rules the AI uses,
    // and explains the outcome. Failed commands leave the world unchanged.
    public sealed partial class IntegratedWorld
    {
        public string NationLabel(int n)
        {
            if (n == PlayerIndex) return "우리나라";
            var leader = Nations[n].Leader; return Nations[n].Race.name + "(" + (leader.gender == "f" ? "여" : "남") + ")";
        }

        private bool Target(string other, out int o, out string reason)
        {
            o = IndexOf(other);
            if (o < 0 || o == PlayerIndex) { reason = "외교 상대가 없습니다."; return false; }
            reason = null; return true;
        }

        public bool ProposeTreaty(string other, TreatyKind kind, out string reason)
        {
            int o; if (!Target(other, out o, out reason)) return false;
            if (kind == TreatyKind.Trade) return NegotiateTreaty(other, true, out reason);
            var pair = Diplomacy.Pair(PlayerIndex, o);
            if (pair.Has(DiplomacyEngine.Flag(kind))) { reason = "이미 " + DiplomacyEngine.TreatyName(kind) + " 관계입니다."; return false; }
            if (TickCount - pair.LastChange(kind) < Definition.treatyCooldownTicks) { reason = "협정 변경 대기 중입니다."; return false; }
            bool ok = DiplomacyEngine.Evaluate(this, o, PlayerIndex, kind, out reason);
            pair.LastReason = reason;
            if (ok) DiplomacyEngine.Sign(this, PlayerIndex, o, kind, true);
            return ok;
        }

        public bool CancelTreaty(string other, TreatyKind kind, out string reason)
        {
            int o; if (!Target(other, out o, out reason)) return false;
            if (kind == TreatyKind.Trade) return NegotiateTreaty(other, false, out reason);
            var pair = Diplomacy.Pair(PlayerIndex, o);
            if (!pair.Has(DiplomacyEngine.Flag(kind))) { reason = DiplomacyEngine.TreatyName(kind) + " 관계가 아닙니다."; return false; }
            int penalty = DiplomacyEngine.Break(this, PlayerIndex, o, kind, true, "우리나라가 파기");
            reason = DiplomacyEngine.TreatyName(kind) + "을(를) 파기했습니다." + (penalty > 0 ? " 대외신인도 -" + penalty : "");
            pair.LastReason = reason; return true;
        }

        // If `o` is already blamed in a war we are not part of, attacking it means joining that coalition.
        private War CoalitionAgainst(int o)
        { var war = Diplomacy.WarBlaming(o); return war != null && !war.Involves(PlayerIndex) && !war.HasLeft(PlayerIndex) ? war : null; }

        // Credibility the player would lose and the war's cause, for the confirmation dialog.
        // joinsCoalition: the declaration joins an existing war against a blamed nation instead of starting one.
        public int PreviewWar(string other, out WarCause cause, out int alliesCalled, out bool joinsCoalition)
        {
            int o = IndexOf(other); cause = WarCause.Unprovoked; alliesCalled = 0; joinsCoalition = false;
            if (o < 0 || o == PlayerIndex) return 0;
            var coalition = CoalitionAgainst(o);
            if (coalition != null) { joinsCoalition = true; cause = coalition.Cause; return Diplomacy.Pact(PlayerIndex, o) ? Definition.diplomacy.penaltyBreakNonAggression : 0; }
            cause = DiplomacyEngine.CauseAgainst(this, o);
            for (int i = 0; i < Diplomacy.Count; i++) if (i != PlayerIndex && i != o && Diplomacy.Allied(i, o)) alliesCalled++;
            return DiplomacyEngine.WarPenalty(this, PlayerIndex, o, cause);
        }
        public int PreviewWar(string other, out WarCause cause, out int alliesCalled)
        { bool joins; return PreviewWar(other, out cause, out alliesCalled, out joins); }

        public bool DeclareWar(string other, out string reason)
        {
            int o; if (!Target(other, out o, out reason)) return false;
            if (Diplomacy.WarBetween(PlayerIndex, o) != null) { reason = "이미 전쟁 중입니다."; return false; }
            var coalition = CoalitionAgainst(o);
            if (coalition != null)
            {
                int joinPenalty = DiplomacyEngine.Join(this, coalition, PlayerIndex, coalition.OnAttackerSide(coalition.Wronged), "우리나라 참전", false);
                reason = NationLabel(coalition.Wronged) + " 편으로 기존 전쟁에 참전했습니다. 침략이 아니므로 신인도 감점이 없습니다." + (joinPenalty > 0 ? " (불가침 조약 파기 -" + joinPenalty + ")" : "");
                return true;
            }
            var cause = DiplomacyEngine.CauseAgainst(this, o);
            int penalty = DiplomacyEngine.WarPenalty(this, PlayerIndex, o, cause);
            DiplomacyEngine.DeclareWar(this, PlayerIndex, o, cause);
            reason = (cause == WarCause.Punitive ? "신인도가 무너진 나라에 대한 응징 전쟁을 시작했습니다." : "선전포고했습니다. 교역이 끊기고 전쟁 비용이 듭니다.") + (penalty > 0 ? " 대외신인도 -" + penalty : "");
            return true;
        }

        public bool ProposePeace(string other, int reparationGold, out string reason)
        {
            int o; if (!Target(other, out o, out reason)) return false;
            var war = Diplomacy.WarBetween(PlayerIndex, o);
            if (war == null) { reason = "전쟁 중이 아닙니다."; return false; }
            if (!war.IsLeader(o) && !war.IsLeader(PlayerIndex)) { reason = "양측 모두 참전국입니다. 전쟁 주도국과 협상하세요."; return false; }
            if (reparationGold < 0 || reparationGold > 100000) { reason = "잘못된 배상금입니다."; return false; }
            var mine = Player.City.Stock; var theirs = Nations[o].City.Stock;
            if (reparationGold > 0 && (mine.Amount("gold") < reparationGold || theirs.Capacity("gold") - theirs.Amount("gold") < reparationGold))
            { reason = "배상금을 낼 금화 또는 상대 금고 공간이 부족합니다."; return false; }
            if (!DiplomacyEngine.PeaceAcceptable(this, o, PlayerIndex, reparationGold, 0, out reason)) { Diplomacy.Pair(PlayerIndex, o).LastReason = reason; return false; }
            if (reparationGold > 0)
            { string missing; mine.TrySpend(new[] { new ResourceAmount("gold", reparationGold) }, out missing); theirs.Deposit("gold", reparationGold); }
            DiplomacyEngine.MakePeace(this, war, PlayerIndex, o, reparationGold > 0 ? "배상금 " + reparationGold : "백기 평화");
            if(reparationGold>=Definition.diplomacy.aidGold)RememberDefeat(PlayerIndex);
            Diplomacy.Pair(PlayerIndex, o).LastReason = reason; return true;
        }

        public War PeaceOfferToPlayer()
        { foreach (var w in Diplomacy.Wars) if (w.PeaceOfferFrom >= 0 && w.Opposed(w.PeaceOfferFrom, PlayerIndex)) return w; return null; }

        public bool AnswerPeaceOffer(bool accept, out string reason)
        {
            var war = PeaceOfferToPlayer(); if (war == null) { reason = "받은 평화 제안이 없습니다."; return false; }
            int from = war.PeaceOfferFrom;
            if (!accept) { war.PeaceOfferFrom = -1; reason = "평화 제안을 거절했습니다. 전쟁이 계속됩니다."; DiplomacyEngine.Record(this, "PeaceRejected", PlayerIndex, from, 0, "평화 제안 거절 · 우리나라 → " + NationLabel(from), false); return true; }
            DiplomacyEngine.MakePeace(this, war, PlayerIndex, from, "제안 수락");
            reason = "평화 제안을 받아들였습니다. 일정 기간 휴전(불가침)이 이어집니다."; return true;
        }

        public bool SendAid(string other, string resource, int amount, out string reason)
        {
            int o; if (!Target(other, out o, out reason)) return false;
            if ((resource != "food" && resource != "gold" && resource != "iron") || amount <= 0 || amount > 10000) { reason = "잘못된 원조입니다."; return false; }
            if (Diplomacy.WarBetween(PlayerIndex, o) != null) { reason = "전쟁 중인 나라에는 원조할 수 없습니다."; return false; }
            int before = Diplomacy.Opinion(o, PlayerIndex), credBefore = Diplomacy.Credibility(PlayerIndex);
            int sent = DiplomacyEngine.SendAid(this, PlayerIndex, o, resource, amount, false);
            if (sent <= 0) { reason = "보낼 재고 또는 상대의 저장 공간이 부족합니다."; return false; }
            int gain = Diplomacy.Opinion(o, PlayerIndex) - before, cred = Diplomacy.Credibility(PlayerIndex) - credBefore;
            reason = DiplomacyEngine.ResourceName(resource) + " " + sent + " 원조 · 호감 +" + gain + (gain == 0 ? " (이번 주기 호감 상승 한도)" : "") + (cred > 0 ? " · 피침국 지원으로 대외신인도 +" + cred : "");
            Diplomacy.Pair(PlayerIndex, o).LastReason = reason; return true;
        }

        public bool SetSanction(string other, SanctionTier tier, out string reason)
        {
            int o; if (!Target(other, out o, out reason)) return false;
            if (tier < SanctionTier.None || tier > SanctionTier.Embargo) { reason = "잘못된 제재 단계입니다."; return false; }
            if (Diplomacy.Sanction(PlayerIndex, o) == tier) { reason = "이미 같은 제재 단계입니다."; return false; }
            DiplomacyEngine.SetSanction(this, PlayerIndex, o, tier, "우리나라 결정");
            reason = "제재 단계를 " + DiplomacyEngine.SanctionName(tier) + "(으)로 바꿨습니다." + (tier >= SanctionTier.Tariff ? " 교역 조건이 나빠지고 무역협정이 정지됩니다." : "");
            return true;
        }

        // Player mediates an unprovoked war it is not part of. The attacker answers at once.
        public bool Mediate(int warId, out string reason)
        {
            var war = Diplomacy.FindWar(warId);
            if (war == null) { reason = "그 전쟁은 이미 끝났습니다."; return false; }
            if (war.Involves(PlayerIndex) || Diplomacy.ActiveWars(PlayerIndex) > 0) { reason = "전쟁 중인 나라는 중재할 수 없습니다."; return false; }
            if (war.Cause != WarCause.Unprovoked) { reason = "응징 전쟁은 중재 대상이 아닙니다."; return false; }
            if (war.Mediator >= 0) { reason = "이미 다른 나라가 중재했습니다."; return false; }
            DiplomacyEngine.StartMediation(this, war, PlayerIndex);
            if (DiplomacyEngine.PeaceAcceptable(this, war.Attacker, war.Defender, 0, DiplomacyAI.MediationPressure(this, war), out reason))
            { DiplomacyEngine.EndWar(this, war, "우리나라 중재"); reason = "중재 성공: " + NationLabel(war.Attacker) + "이(가) 휴전에 동의했습니다."; return true; }
            DiplomacyEngine.RefuseMediation(this, war);
            reason = "중재 거부: " + reason + " 거부한 나라의 대외신인도가 떨어지고 우리가 제재에 나섭니다."; return true;
        }

        public War MediationOnPlayer()
        { foreach (var w in Diplomacy.Wars) if (w.Attacker == PlayerIndex && w.Mediator >= 0 && w.MediationDeadline > TickCount) return w; return null; }

        public bool AnswerMediation(bool accept, out string reason)
        {
            var war = MediationOnPlayer(); if (war == null) { reason = "받은 중재 요구가 없습니다."; return false; }
            if (accept) { DiplomacyEngine.EndWar(this, war, "중재 수락"); reason = "중재를 받아들여 전쟁을 끝냈습니다."; return true; }
            DiplomacyEngine.RefuseMediation(this, war); reason = "중재를 거부했습니다. 대외신인도 -" + Definition.diplomacy.penaltyRefuseMediation; return true;
        }

        public AllianceCall PlayerCall() { return Diplomacy.CallFor(PlayerIndex); }

        public bool AnswerAllianceCall(bool accept, out string reason)
        {
            var call = PlayerCall(); if (call == null) { reason = "받은 참전 요청이 없습니다."; return false; }
            DiplomacyEngine.AnswerCall(this, call, accept, "우리나라 결정");
            reason = accept ? "동맹 의무를 지켜 참전했습니다. 대외신인도 +" + Definition.diplomacy.rewardHonorCall
                            : "참전을 거부했습니다. 동맹이 깨지고 대외신인도 -" + Definition.diplomacy.penaltyRefuseCall;
            return true;
        }
    }

    // Choice-based leader lines (SOURCE-004 6장). Game rules decide; text only explains the current state.
    internal static class DiplomacyText
    {
        internal static string Mood(IntegratedWorld w, int o)
        {
            var d = w.Diplomacy; var r = w.Definition.diplomacy; int p = w.PlayerIndex;
            var personality = w.Nations[o].Leader.personality;
            var war = d.WarBetween(o, p);
            if (war != null)
                return d.Weariness(o) >= r.peaceWeariness ? "이 전쟁은 양국 모두를 지치게 합니다. 조건이 맞으면 평화를 논의하겠습니다."
                     : personality == "military" ? "말이 아니라 결과로 답하겠습니다. 평화를 원한다면 대가를 준비하십시오." : "귀국이 이 전쟁의 책임을 져야 합니다.";
            var tier = d.Sanction(o, p);
            if (tier == SanctionTier.Embargo) return "국제 사회와 함께 귀국과의 교역을 끊었습니다. 신뢰를 회복하기 전에는 거래하지 않겠습니다.";
            if (tier == SanctionTier.Tariff) return "귀국의 행보가 우려됩니다. 거래하려면 평소보다 확실한 조건을 내야 합니다.";
            if (d.Credibility(p) < r.warnBelow) return "솔직히 말씀드리면, 요즘 귀국의 약속을 믿기 어렵다는 말이 돕니다.";
            if (d.Allied(o, p)) return "동맹으로서 귀국의 안위를 함께 지키겠습니다.";
            if (d.Pair(o, p).Tension >= 50) return personality == "military" ? "우리 국경을 시험하지 마십시오." : "국경의 긴장이 높아지고 있습니다. 대화로 풀기를 바랍니다.";
            if (d.Opinion(o, p) >= r.allianceOpinion) return "귀국과의 우정은 각별합니다. 더 깊은 약속도 생각해 볼 수 있겠군요.";
            return null;
        }
    }
}
