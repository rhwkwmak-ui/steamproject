using System;
using System.Collections.Generic;
using System.Text;
using LivingNation.Core.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    // Horizontal value bar (0..100) with a caption. Used for 대외신인도, 호감, 신뢰, 긴장.
    internal sealed class Meter : VisualElement
    {
        private readonly VisualElement fill;
        private readonly Label label;
        private readonly string caption;
        public Meter(string caption, Color color, float width, float labelWidth)
        {
            this.caption = caption; style.flexDirection = FlexDirection.Row; style.alignItems = Align.Center; style.marginTop = 2; style.marginBottom = 2;
            label = new Label(); label.style.width = labelWidth; label.style.fontSize = 13; label.style.color = new Color(.86f, .92f, .9f); Add(label);
            var track = new VisualElement(); track.style.width = width; track.style.height = 9; track.style.backgroundColor = new Color(.2f, .26f, .28f); Add(track);
            fill = new VisualElement(); fill.style.height = 9; fill.style.backgroundColor = color; track.Add(fill);
        }
        public void Set(int value, string suffix) { fill.style.width = Length.Percent(Mathf.Clamp(value, 0, 100)); label.text = caption + " " + value + (suffix ?? ""); }
        public void Tint(Color color) { fill.style.backgroundColor = color; }
    }

    // 정치 메뉴의 외교 화면. 규칙·판정은 Core(IntegratedWorld 명령)에만 있고 여기서는 상태를 보여 주고 명령을 보낸다.
    // 버튼은 상태 서명이 바뀔 때만 다시 만들고, 글자·막대는 overlay의 10Hz Refresh에서 갱신한다.
    internal sealed class DiplomacyPanel
    {
        private sealed class NationRow { public Button root; public Label name, chips; public Meter credibility; public int index; }
        private static readonly Color Ink = new Color(.9f, .95f, .92f), Dim = new Color(.62f, .72f, .7f), Card = new Color(.07f, .12f, .14f), Accent = new Color(1f, .85f, .4f);
        private static readonly string[] Categories = { "talk", "treaty", "aid", "war", "world" };
        private static readonly string[] CategoryNames = { "대화·거래", "협정", "원조·제재", "전쟁·평화", "세계 외교 현황" };

        public readonly VisualElement Root;
        private readonly IntegratedWorld world;
        private readonly Action<string, Action> confirm;
        private readonly Action<string> say;
        private readonly Func<NationState, Sprite> portrait;
        private readonly List<NationRow> rows = new List<NationRow>();
        private readonly Label playerLine, header, mood, stocks, status, history, worldView, pendingText;
        private readonly Meter playerCredibility, opinion, trust, tension, credibility;
        private readonly VisualElement face, detail, actions, pending, pendingButtons;
        private readonly Dictionary<string, Button> categoryButtons = new Dictionary<string, Button>();
        private readonly StringBuilder text = new StringBuilder();
        private int selected;
        private string category = "talk";
        private int signature = int.MinValue;

        public DiplomacyPanel(IntegratedWorld world, Action<string, Action> confirm, Action<string> say, Func<NationState, Sprite> portrait)
        {
            this.world = world; this.confirm = confirm; this.say = say; this.portrait = portrait;
            Root = new VisualElement { name = "diplomacy-panel" };
            // 우리나라 요약 줄
            var top = Row(); top.style.backgroundColor = Card; Pad(top, 6);
            playerCredibility = new Meter("우리 대외신인도", new Color(.95f, .8f, .3f), 160, 140); top.Add(playerCredibility);
            playerLine = Label("", 13, Dim); playerLine.style.flexGrow = 1; playerLine.style.marginLeft = 10; top.Add(playerLine);
            Root.Add(top);
            // 결정이 필요한 요청 (동맹 참전 요청·휴전 요구·평화 제안)
            pending = new VisualElement { name = "diplomacy-pending" }; pending.style.backgroundColor = new Color(.32f, .22f, .08f); Pad(pending, 6); pending.style.marginTop = 4;
            pendingText = Label("", 14, Accent); pending.Add(pendingText); pendingButtons = Row(); pending.Add(pendingButtons); Root.Add(pending);

            var columns = Row(); columns.style.alignItems = Align.FlexStart; columns.style.marginTop = 6; Root.Add(columns);
            // 왼쪽: 국가 목록
            var list = new VisualElement(); list.style.width = 290; list.style.marginRight = 10; columns.Add(list);
            list.Add(Label("세계 지도자", 15, Ink));
            for (int i = 0; i < world.Nations.Count; i++)
            {
                if (i == world.PlayerIndex) continue;
                int index = i; var row = new NationRow { index = i };
                row.root = new Button(() => Select(index)) { text = "" }; row.root.style.flexDirection = FlexDirection.Column; row.root.style.alignItems = Align.Stretch;
                row.root.style.backgroundColor = Card; row.root.style.marginTop = 3; Pad(row.root, 5);
                row.name = Label("", 14, Ink); row.root.Add(row.name);
                row.credibility = new Meter("신인도", new Color(.95f, .8f, .3f), 110, 80); row.root.Add(row.credibility);
                row.chips = Label("", 12, Dim); row.root.Add(row.chips);
                list.Add(row.root); rows.Add(row);
            }
            selected = rows[0].index;
            // 오른쪽: 선택한 지도자
            detail = new VisualElement(); detail.style.flexGrow = 1; columns.Add(detail);
            var who = Row(); face = new VisualElement(); face.style.width = 72; face.style.height = 72; face.style.marginRight = 10; who.Add(face);
            var names = new VisualElement(); names.style.flexGrow = 1; header = Label("", 18, Ink); mood = Label("", 14, Accent); names.Add(header); names.Add(mood); who.Add(names);
            detail.Add(who);
            opinion = new Meter("호감 (그들 → 우리)", new Color(.45f, .85f, .55f), 200, 170); detail.Add(opinion);
            trust = new Meter("신뢰 (그들 → 우리)", new Color(.45f, .7f, .95f), 200, 170); detail.Add(trust);
            tension = new Meter("군사 긴장", new Color(.95f, .45f, .35f), 200, 170); detail.Add(tension);
            credibility = new Meter("그들의 대외신인도", new Color(.95f, .8f, .3f), 200, 170); detail.Add(credibility);
            status = Label("", 13, Ink); detail.Add(status);
            stocks = Label("", 13, Dim); detail.Add(stocks);
            var tabs = Row(); tabs.style.marginTop = 8;
            for (int i = 0; i < Categories.Length; i++)
            {
                string id = Categories[i]; var b = Button(CategoryNames[i], () => { confirm("",null);category = id; signature = int.MinValue; Refresh(); });
                categoryButtons[id] = b; tabs.Add(b);
            }
            detail.Add(tabs);
            actions = Row(); actions.name = "diplomacy-actions"; detail.Add(actions);
            worldView = Label("", 13, Ink); detail.Add(worldView);
            history = Label("", 12, Dim); history.style.marginTop = 8; detail.Add(history);
            Refresh();
        }

        // ------------------------------------------------------------------ 갱신
        public void Refresh()
        {
            var d = world.Diplomacy; var r = world.Definition.diplomacy; int p = world.PlayerIndex;
            playerCredibility.Set(d.Credibility(p), " · " + DiplomacyState.BandName(d.Credibility(p), r)); playerCredibility.Tint(CredColor(d.Credibility(p), r));
            playerLine.text = "전쟁 피로 " + d.Weariness(p) + " · 동맹 " + d.Alliances(p) + " · 받는 제재 경고 " + Count(p, SanctionTier.Warning) + " / 관세 " + Count(p, SanctionTier.Tariff) + " / 금수 " + Count(p, SanctionTier.Embargo)
                + " · 국력 " + d.Power(p);
            foreach (var row in rows)
            {
                var n = world.Nations[row.index]; int c = d.Credibility(row.index);
                row.name.text = (row.index == selected ? "▶ " : "") + world.NationLabel(row.index) + " · " + (world.HasCouncil?world.CourtName(row.index):Personality(n.Leader.personality));
                row.credibility.Set(c, " " + DiplomacyState.BandName(c, r)); row.credibility.Tint(CredColor(c, r));
                row.chips.text = Chips(row.index);
                row.root.style.backgroundColor = row.index == selected ? new Color(.13f, .22f, .24f) : Card;
            }
            int sig = Signature();
            if (sig != signature) { signature = sig; RebuildPending(); RebuildActions(); }
            UpdatePendingText();
            var other = world.Nations[selected]; var pair = d.Pair(p, selected);
            face.style.backgroundImage = new StyleBackground(portrait(other));
            header.text = world.NationLabel(selected) + " · " + other.Race.name + " · " + (world.HasCouncil?world.CourtName(selected):Personality(other.Leader.personality))
                + (world.Rebuilding(selected)?" · 전후 복구":"") + (world.Caution(selected)>0?" · 배신 경계":"");
            var relation = world.Relation(other.Leader.id);
            mood.text = relation == null ? "" : world.Greet(other.Leader.id);
            if(world.FounderStake(p,selected)>0)mood.text+=" · 귀국 기업 지분 "+world.FounderStake(p,selected)+"주";
            if(world.AgricultureLevel(selected)>0)mood.text+=" · 농정 연구 "+world.AgricultureLevel(selected)+"단계";
            if(world.PortExpiry(p,selected)>world.TickCount)mood.text+=" · 귀국 통상항 우대 중";
            opinion.Set(d.Opinion(selected, p), null); trust.Set(d.Trust(selected, p), null); tension.Set(pair.Tension, null);
            credibility.Set(d.Credibility(selected), " · " + DiplomacyState.BandName(d.Credibility(selected), r)); credibility.Tint(CredColor(d.Credibility(selected), r));
            status.text = "관계: " + Relationship(selected) + "   ·   기억·태도: " + world.LeaderMemorySummary(selected);
            stocks.text = "식량 " + other.City.Stock.Amount("food") + " · 철 " + other.City.Stock.Amount("iron") + " · 금화 " + other.City.Stock.Amount("gold") + " · 국력 " + d.Power(selected) + " · 전쟁 피로 " + d.Weariness(selected);
            worldView.style.display = category == "world" ? DisplayStyle.Flex : DisplayStyle.None;
            if (category == "world") worldView.text = WorldSummary();
            history.text = History(selected);
            foreach (var pairButton in categoryButtons) pairButton.Value.style.backgroundColor = pairButton.Key == category ? Accent : new Color(.85f, .91f, .86f);
        }

        private int Signature()
        {
            unchecked
            {
                var d = world.Diplomacy; int p = world.PlayerIndex; var pair = d.Pair(p, selected);
                int h = selected * 397 + category.GetHashCode();
                h = h * 31 + (int)pair.Treaties; h = h * 31 + (pair.PendingFoodRequest ? 1 : 0);
                h = h * 31 + (int)d.Sanction(p, selected); h = h * 31 + (int)d.Sanction(selected, p);
                foreach (var w in d.Wars) { h = h * 31 + w.Id; h = h * 31 + w.Mediator; h = h * 31 + w.PeaceOfferFrom; h = h * 31 + (w.Involves(p) ? 1 : 0); h = h * 31 + w.CountSide(true) * 7 + w.CountSide(false); h = h * 31 + (w.MediationDeadline > 0 ? 1 : 0); }
                var call = world.PlayerCall(); h = h * 31 + (call == null ? 0 : call.WarId);
                h = h * 31 + (world.MediationOnPlayer() == null ? 0 : 1); h = h * 31 + (world.PeaceOfferToPlayer() == null ? 0 : 2);
                return h;
            }
        }

        // ------------------------------------------------------------------ 결정 요청
        private void RebuildPending()
        {
            pendingButtons.Clear();
            var r = world.Definition.diplomacy; string reason;
            var call = world.PlayerCall(); var mediation = world.MediationOnPlayer(); var peace = world.PeaceOfferToPlayer();
            pending.style.display = call != null || mediation != null || peace != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (call != null)
            {
                pendingButtons.Add(Button("동맹 의무 이행 · 참전 (신인도 +" + r.rewardHonorCall + ")", () => Done(world.AnswerAllianceCall(true, out reason), reason)));
                pendingButtons.Add(Button("참전 거절 (신인도 -" + r.penaltyRefuseCall + ", 동맹 해체)", () => confirm("동맹의 참전 요청을 거절하면 동맹이 깨지고 대외신인도가 떨어집니다. 거절할까요?", () => Done(world.AnswerAllianceCall(false, out reason), reason))));
            }
            if (mediation != null)
            {
                pendingButtons.Add(Button("휴전 수락", () => Done(world.AnswerMediation(true, out reason), reason)));
                pendingButtons.Add(Button("중재 거부 (신인도 -" + r.penaltyRefuseMediation + ")", () => confirm("중재를 거부하면 대외신인도가 떨어지고 중재국이 제재에 나섭니다. 거부할까요?", () => Done(world.AnswerMediation(false, out reason), reason))));
            }
            if (peace != null)
            {
                pendingButtons.Add(Button("평화 제안 수락", () => Done(world.AnswerPeaceOffer(true, out reason), reason)));
                pendingButtons.Add(Button("평화 제안 거절", () => Done(world.AnswerPeaceOffer(false, out reason), reason)));
            }
        }
        private void UpdatePendingText()
        {
            var tps = 1.0 / world.Player.City.TickSeconds; text.Length = 0;
            var call = world.PlayerCall();
            if (call != null)
            {
                var war = world.Diplomacy.FindWar(call.WarId);
                text.Append("동맹 참전 요청 · ").Append(world.NationLabel(call.Caller)).Append("이(가) ").Append(war == null ? "?" : world.NationLabel(war.LeaderOpposing(call.Caller)))
                    .Append("의 공격을 받았습니다 · 남은 시간 ").Append(Seconds(call.Deadline - world.TickCount, tps)).Append("초 (응답하지 않으면 거절)\n");
            }
            var mediation = world.MediationOnPlayer();
            if (mediation != null)
                text.Append(world.NationLabel(mediation.Mediator)).Append("이(가) ").Append(world.NationLabel(mediation.Defender)).Append("와의 전쟁을 멈추라고 요구합니다 · 남은 시간 ")
                    .Append(Seconds(mediation.MediationDeadline - world.TickCount, tps)).Append("초\n");
            var peace = world.PeaceOfferToPlayer();
            if (peace != null) text.Append(world.NationLabel(peace.PeaceOfferFrom)).Append("이(가) 전쟁에 지쳐 평화를 제안했습니다.\n");
            pendingText.text = text.ToString().TrimEnd('\n');
        }

        // ------------------------------------------------------------------ 행동 버튼 (선택 국가·분류별로 가능한 것만)
        private void RebuildActions()
        {
            actions.Clear();
            var d = world.Diplomacy; var r = world.Definition.diplomacy; int p = world.PlayerIndex; var pair = d.Pair(p, selected);
            string id = world.Nations[selected].Leader.id, name = world.NationLabel(selected), reason;
            var atWar = d.WarBetween(p, selected);
            if (category == "talk")
            {
                Add("인사 · 국가 사정 듣기", () => say(world.Greet(id)));
                if (atWar != null) { Hint("전쟁 중에는 교역할 수 없습니다."); return; }
                if (d.StrongestSanction(p, selected) == SanctionTier.Embargo) { Hint("금수 조치로 교역이 막혀 있습니다."); return; }
                if (pair.PendingFoodRequest) Add("식량 요청 수락 · 식량 20 ↔ 철 5", () => Trade("food", 20, "iron", 5));
                Add("식량 20 → 금화 10", () => Trade("food",20,"gold",10));
                Add("식량 20 → 철 5", () => Trade("food",20,"iron",5));
                Add("금화 20 → 식량 20", () => Trade("gold",20,"food",20));
                if (d.StrongestSanction(p, selected) >= SanctionTier.Warning) Hint("제재 중이라 상대가 더 유리한 조건을 요구합니다.");
            }
            else if (category == "treaty")
            {
                if (atWar != null) { Hint("전쟁 중에는 협정을 맺을 수 없습니다. 먼저 평화를 맺으세요."); return; }
                TreatyButtons(id, name, TreatyKind.Trade, pair.Has(TreatyFlags.Trade), "무역협정", "교역 조건이 좋아지고 기업 위험이 줄어듭니다.", r.penaltyCancelTrade);
                TreatyButtons(id, name, TreatyKind.NonAggression, pair.Has(TreatyFlags.NonAggression), "불가침 조약", "기간 동안 서로 공격하지 않기로 약속합니다. 어기면 큰 신인도 손실.", r.penaltyCancelNonAggression);
                TreatyButtons(id, name, TreatyKind.Alliance, pair.Has(TreatyFlags.Alliance), "동맹", "한쪽이 침공받으면 다른 쪽에 참전 요청이 갑니다. 거절하면 신인도 손실.", r.penaltyLeaveAlliance);
                if (pair.Has(TreatyFlags.NonAggression)) Hint("불가침 남은 시간 " + Seconds(pair.NonAggressionUntil - world.TickCount, 1.0 / world.Player.City.TickSeconds) + "초");
            }
            else if (category == "aid")
            {
                if (atWar == null)
                {
                    Add("식량 30 원조", () => Aid(id, "food", 30)); Add("금화 50 원조", () => Aid(id, "gold", 50)); Add("철 10 원조", () => Aid(id, "iron", 10));
                    Hint("원조는 실제 재고가 넘어갑니다. 호감 상승은 주기마다 한도가 있고, 침공받는 나라를 도우면 대외신인도도 오릅니다.");
                }
                var tier = d.Sanction(p, selected);
                Hint("우리의 제재: " + Sanction(tier) + " · 상대의 제재: " + Sanction(d.Sanction(selected, p)));
                if (tier < SanctionTier.Embargo) { var next = (SanctionTier)((int)tier + 1); Add("제재 강화 → " + Sanction(next), () => confirm(name + "에 대한 제재를 " + Sanction(next) + "(으)로 올릴까요? 상대의 호감이 떨어지고 긴장이 오릅니다." + (next >= SanctionTier.Tariff ? " 무역협정이 정지됩니다." : ""), () => Done(world.SetSanction(id, next, out reason), reason))); }
                if (tier > SanctionTier.None) { var prev = (SanctionTier)((int)tier - 1); Add("제재 완화 → " + Sanction(prev), () => Done(world.SetSanction(id, prev, out reason), reason)); }
            }
            else if (category == "war")
            {
                if (atWar == null)
                {
                    Add("선전포고", () =>
                    {
                        WarCause cause; int called; bool joins; int penalty = world.PreviewWar(id, out cause, out called, out joins);
                        string seconds = (r.intervalTicks * world.Player.City.TickSeconds).ToString("0");
                        string message = joins ? name + "은(는) 이미 다른 나라를 침공한 책임국입니다. 피침국 편으로 기존 전쟁에 참전합니다." + (penalty > 0 ? " 불가침 조약 파기로 대외신인도 -" + penalty : " 침략이 아니므로 신인도 감점이 없습니다.")
                            : (cause == WarCause.Punitive ? name + "의 대외신인도가 무너져 응징 전쟁으로 인정됩니다. 신인도 감점이 없습니다." : "침략 전쟁입니다. 대외신인도 -" + penalty + " 예상" + (pair.Has(TreatyFlags.NonAggression) ? " (불가침 조약 파기 포함)" : "") + (pair.Has(TreatyFlags.Alliance) ? " (동맹 배신 포함)" : "") + ". 주변국이 제재·중재·참전으로 대응할 수 있습니다.")
                              + (called > 0 ? " 상대 동맹 " + called + "곳에 참전 요청이 갑니다." : "");
                        confirm(message + " 교역이 끊기고 " + seconds + "초마다 금화 " + r.warGoldCost + "·식량 " + r.warFoodCost + "의 전쟁 비용이 듭니다. 선전포고할까요?", () => Done(world.DeclareWar(id, out reason), reason));
                    });
                    Hint("전투 시스템 전 단계의 외교·경제 전쟁입니다. 실제 부대 전투·약탈·함락은 아직 없습니다.");
                }
                else
                {
                    Add("백기 평화 제안", () => Done(world.ProposePeace(id, 0, out reason), reason));
                    Add("배상금 100 금화로 평화 제안", () => confirm("평화가 받아들여지면 금화 100을 지급합니다. 제안할까요?", () => Done(world.ProposePeace(id, 100, out reason), reason)));
                    Add("배상금 300 금화로 평화 제안", () => confirm("평화가 받아들여지면 금화 300을 지급합니다. 제안할까요?", () => Done(world.ProposePeace(id, 300, out reason), reason)));
                    Hint("상대 전쟁 피로 " + d.Weariness(selected) + " · 우리 전쟁 피로 " + d.Weariness(p) + " · 피로가 쌓이면 평화를 받아들이기 쉬워집니다.");
                }
            }
            else
            {
                foreach (var w in d.Wars)
                {
                    if (w.Involves(p)) continue;
                    var war = w;
                    if (war.Cause == WarCause.Unprovoked && war.Mediator < 0 && d.ActiveWars(p) == 0)
                        Add("중재: " + world.NationLabel(war.Attacker) + "에 휴전 요구", () => Done(world.Mediate(war.Id, out reason), reason));
                    if (!war.HasLeft(p))
                        Add("참전: " + world.NationLabel(war.Wronged) + " 편", () => confirm(world.NationLabel(war.Culprit) + "에 맞서 " + world.NationLabel(war.Wronged) + " 편으로 참전할까요? 침략이 아니므로 신인도 감점은 없지만 전쟁 비용이 듭니다.",
                            () => Done(world.DeclareWar(world.Nations[war.Culprit].Leader.id, out reason), reason)));
                }
                if (d.Wars.Count == 0) Hint("현재 진행 중인 전쟁이 없습니다.");
            }
        }

        private void TreatyButtons(string id, string name, TreatyKind kind, bool active, string title, string effect, int penalty)
        {
            string reason;
            if (!active) Add(title + " 제안", () => confirm(name + "에 " + title + "을(를) 제안할까요? " + effect, () => Done(world.ProposeTreaty(id, kind, out reason), reason)));
            else Add(title + (kind == TreatyKind.Alliance ? " 탈퇴" : kind == TreatyKind.Trade ? " 종료" : " 파기"),
                () => confirm(title + "을(를) 끝내면 대외신인도 -" + penalty + (kind == TreatyKind.Trade ? "과 상대 신뢰 감소" : "") + "가 예상됩니다. 진행할까요?", () => Done(world.CancelTreaty(id, kind, out reason), reason)));
        }

        // ------------------------------------------------------------------ 명령 실행
        private void Trade(string give, int amount, string receive, int count)
        {
            int from=world.PlayerIndex,to=selected;
            string summary=world.NationLabel(to)+" · "+GameText.ResourceName(world.Player.City.Definitions,give)+" "+amount+
                " 제공 / "+GameText.ResourceName(world.Player.City.Definitions,receive)+" "+count+" 수령";
            if(world.HasCouncil){
                var offer=world.AssessOffer(from,to,give,amount,receive,count);
                if(offer.Decision==OfferDecision.Refuse){confirm("",null);say(summary+" · 거절 · "+offer.Explanation);return;}
                confirm(summary+(offer.Decision==OfferDecision.Counter?" · 역제안 · ":" · 수락 · ")+offer.Explanation,()=>{
                    string reason;
                    bool settled=world.SettleOffer(from,to,give,amount,receive,count,offer.Term,offer.Amount,out reason);
                    Done(settled,reason);
                });
                return;
            }
            confirm(summary,()=>{string reason;bool ok=world.Trade(world.Nations[to].Leader.id,give,amount,receive,count,out reason);Done(ok,reason);});
        }
        private void Aid(string id, string resource, int amount) { string reason; Done(world.SendAid(id, resource, amount, out reason), reason); }
        private void Done(bool ok, string reason) { say((ok ? "" : "실패 · ") + reason); signature = int.MinValue; Refresh(); }
        private void Select(int index) { confirm("",null);selected = index; signature = int.MinValue; Refresh(); }
        public void SelectNation(string id) { int i = world.IndexOf(id); if (i >= 0 && i != world.PlayerIndex) Select(i); }

        // ------------------------------------------------------------------ 표시용 문자열
        private string Chips(int n)
        {
            var d = world.Diplomacy; int p = world.PlayerIndex; var pair = d.Pair(p, n); text.Length = 0;
            if (d.WarBetween(p, n) != null) text.Append("[전쟁] ");
            if (pair.Has(TreatyFlags.Alliance)) text.Append("[동맹] ");
            if (pair.Has(TreatyFlags.NonAggression)) text.Append("[불가침] ");
            if (pair.Has(TreatyFlags.Trade)) text.Append("[무역] ");
            if (d.Sanction(n, p) > SanctionTier.None) text.Append("[우리를 ").Append(Sanction(d.Sanction(n, p))).Append("] ");
            if (d.Sanction(p, n) > SanctionTier.None) text.Append("[우리가 ").Append(Sanction(d.Sanction(p, n))).Append("] ");
            if (d.ActiveWars(n) > 0 && d.WarBetween(p, n) == null) text.Append("[교전 중] ");
            if (pair.PendingFoodRequest) text.Append("[식량 요청] ");
            if (pair.Tension >= world.Definition.diplomacy.warTensionMin && d.WarBetween(p, n) == null) text.Append("[긴장] ");
            return text.Length == 0 ? "특별한 관계 없음" : text.ToString();
        }
        private string Relationship(int n)
        {
            string chips = Chips(n); var r = world.Definition.diplomacy;
            return chips + " · " + (world.Diplomacy.Opinion(n, world.PlayerIndex) >= r.allianceOpinion ? "동맹을 고려할 만큼 가까움" : world.Diplomacy.Opinion(n, world.PlayerIndex) < r.nonAggressionOpinion ? "적대적" : "보통");
        }
        private string WorldSummary()
        {
            var d = world.Diplomacy; var r = world.Definition.diplomacy; var b = new StringBuilder(); double tps = 1.0 / world.Player.City.TickSeconds;
            b.Append("진행 중인 전쟁 ").Append(d.Wars.Count).Append("건\n");
            foreach (var w in d.Wars)
            {
                b.Append("· ").Append(world.NationLabel(w.Attacker)).Append(" → ").Append(world.NationLabel(w.Defender)).Append(w.Cause == WarCause.Punitive ? " [응징]" : " [침략]")
                 .Append(" · 공격측 ").Append(w.CountSide(true)).Append(" / 방어측 ").Append(w.CountSide(false)).Append(" · ").Append(Seconds(world.TickCount - w.StartTick, tps)).Append("초째");
                if (w.Mediator >= 0) b.Append(" · 중재 ").Append(world.NationLabel(w.Mediator)).Append(w.MediationDeadline > 0 ? " (응답 대기)" : " (거부됨)");
                b.Append('\n');
            }
            b.Append("\n제재 현황 (관세 이상)\n");
            bool any = false;
            for (int n = 0; n < d.Count; n++)
            {
                int c = d.Sanctioners(n, SanctionTier.Tariff); if (c == 0) continue; any = true;
                b.Append("· ").Append(world.NationLabel(n)).Append(" ← ").Append(c).Append("개국").Append(c >= r.coalitionSize ? " (국제 제재 연합)" : "").Append(" · 금수 ").Append(d.Sanctioners(n, SanctionTier.Embargo)).Append('\n');
            }
            if (!any) b.Append("· 없음\n");
            b.Append("\n대외신인도: ");
            for (int n = 0; n < d.Count; n++) b.Append(world.NationLabel(n)).Append(' ').Append(d.Credibility(n)).Append(n + 1 < d.Count ? " · " : "");
            return b.ToString();
        }
        private string History(int n)
        {
            var log = world.Diplomacy.Log; var b = new StringBuilder("최근 외교 기록\n"); int shown = 0; double tps = 1.0 / world.Player.City.TickSeconds;
            for (int i = log.Count - 1; i >= 0 && shown < 6; i--)
            {
                var e = log[i]; if (e.actor != n && e.target != n) continue;
                long s = (long)(e.tick / tps); b.Append((s / 60).ToString("00")).Append(':').Append((s % 60).ToString("00")).Append("  ").Append(e.text).Append('\n'); shown++;
            }
            if (shown == 0) b.Append("아직 기록이 없습니다.");
            return b.ToString();
        }
        private int Count(int target, SanctionTier tier)
        { int c = 0; for (int n = 0; n < world.Diplomacy.Count; n++) if (n != target && world.Diplomacy.Sanction(n, target) == tier) c++; return c; }
        private static string Seconds(long ticks, double tps) { return Math.Max(0, (int)Math.Ceiling(ticks / tps)).ToString(); }
        private static string Sanction(SanctionTier tier) { return tier == SanctionTier.Embargo ? "금수" : tier == SanctionTier.Tariff ? "관세" : tier == SanctionTier.Warning ? "경고" : "없음"; }
        internal static string Personality(string value) { return value == "merchant" ? "상인형" : value == "military" ? "군사형" : value == "peaceful" ? "평화형" : "실리형"; }
        private static Color CredColor(int value, DiplomacyRules r)
        {
            if (value < r.embargoBelow) return new Color(.9f, .25f, .25f);
            if (value < r.tariffBelow) return new Color(.95f, .5f, .25f);
            if (value < r.warnBelow) return new Color(.95f, .75f, .3f);
            return value >= r.credibilityBaseline ? new Color(.45f, .85f, .55f) : new Color(.75f, .85f, .4f);
        }

        // ------------------------------------------------------------------ 작은 UI 도우미
        private void Add(string caption, Action action) { var b = Button(caption, action); b.AddToClassList("diplomacy-action"); actions.Add(b); }
        private void Hint(string value) { var l = Label(value, 12, Dim); l.style.width = Length.Percent(100); actions.Add(l); }
        private static VisualElement Row() { var row = new VisualElement(); row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.Center; row.style.flexWrap = Wrap.Wrap; return row; }
        private static void Pad(VisualElement e, float v) { e.style.paddingLeft = v; e.style.paddingRight = v; e.style.paddingTop = v; e.style.paddingBottom = v; }
        private static Label Label(string value, int size, Color color) { var l = new Label(value); l.style.whiteSpace = WhiteSpace.Normal; l.style.fontSize = size; l.style.color = color; l.style.marginTop = 2; l.style.marginBottom = 2; return l; }
        private static Button Button(string caption, Action action)
        {
            var b = new Button(action) { text = caption }; b.style.minHeight = 28; b.style.marginLeft = 4; b.style.marginTop = 4;
            b.style.color = new Color(.06f, .1f, .12f); b.style.backgroundColor = new Color(.85f, .91f, .86f); return b;
        }
    }
}
