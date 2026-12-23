using System;
using System.Collections.Generic;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    public sealed partial class PrototypeBootstrap
    {
        private int ledgerTab = -1;
        private int lastEconomySecond = -1;
        private VisualElement economyBody;
        private VisualElement victoryCurtain;
        private readonly Button[] economyTabButtons = new Button[3];
        private bool VictoryOpen { get { return victoryCurtain != null && victoryCurtain.style.display.value == DisplayStyle.Flex; } }

        internal void ShowVictoryEnding()
        {
            if (world == null || !world.HasDirector || world.Director.Victory == null) return;
            CampaignVictoryKind kind = world.Director.Victory.Achieved;
            if (kind == CampaignVictoryKind.None) return;

            if (CommandOpen) CloseCommand();
            if (victoryCurtain != null && victoryCurtain.parent != null)
                victoryCurtain.parent.Remove(victoryCurtain);

            victoryCurtain = new VisualElement { name = "campaign-victory-modal" };
            victoryCurtain.style.position = Position.Absolute;
            victoryCurtain.style.top = victoryCurtain.style.bottom = victoryCurtain.style.left = victoryCurtain.style.right = 0;
            victoryCurtain.style.backgroundColor = new Color(0.03f, 0.06f, 0.09f, 0.92f);
            victoryCurtain.style.alignItems = Align.Center;
            victoryCurtain.style.justifyContent = Justify.Center;

            var card = new VisualElement();
            card.style.width = 640;
            card.style.paddingLeft = 28;
            card.style.paddingRight = 28;
            card.style.paddingTop = 24;
            card.style.paddingBottom = 24;
            card.style.alignItems = Align.Center;
            PrototypeHud.ApplyNineSlice(card, Resources.Load<Texture2D>("CrownFrame"), 21);

            card.Add(Caption("왕국 연대기 · " + VictoryProgressSystem.VictoryLabel(kind), 28, true));

            string epilogue = kind == CampaignVictoryKind.Conquest
                ? "변경 요충지와 대륙 영토를 제패하고 밀려오는 고난의 군세를 꺾어 패권을 세웠습니다."
                : kind == CampaignVictoryKind.Culture
                    ? "고대 유적의 지혜와 풍요로운 내정으로 만민이 칭송하는 문화 왕국을 이룩했습니다."
                    : "부강한 국고와 국제 무역망, 생산 혁신으로 대륙 경제를 주도하는 통상 제국이 되었습니다.";
            var desc = Caption(epilogue, 16, false);
            desc.style.whiteSpace = WhiteSpace.Normal;
            desc.style.marginTop = 12;
            desc.style.color = new Color(0.88f, 0.94f, 0.90f);
            card.Add(desc);

            string stats = FormatCivilizationYear(sim)
                + "   ·   최고 격퇴 " + world.Director.Tribulation.HighestClearedStage + "차"
                + "   ·   처치 몬스터 " + world.Director.Tribulation.TotalMonstersDefeated + "기"
                + "   ·   보유 금화 " + sim.Stock.Amount("gold")
                + "   ·   민심 " + Mathf.RoundToInt((float)world.Director.Civic.Happiness);
            var statLbl = Caption(stats, 14, true);
            statLbl.style.marginTop = 14;
            statLbl.style.marginBottom = 18;
            card.Add(statLbl);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            var contBtn = ActionKey("계속 통치하기", "victory-continue", () =>
            {
                world.Director.Victory.VictoryAcknowledged = true;
                victoryCurtain.style.display = DisplayStyle.None;
                clock.SetPaused(false);
                hud.Root.Q("world-input")?.Focus();
            });
            contBtn.style.marginRight = 10;
            var restartBtn = ActionKey("새 왕국 시작하기", "victory-restart", () =>
            {
                victoryCurtain.style.display = DisplayStyle.None;
                NewSession(world.PlayerIndex);
            });
            btnRow.Add(contBtn);
            btnRow.Add(restartBtn);
            card.Add(btnRow);

            victoryCurtain.Add(card);
            hud.Root.Add(victoryCurtain);
        }

        private void OpenEconomy(int tab = 0)
        {
            if (world == null || !world.HasDirector) return;
            input.OnFocusLost();
            ledgerTab = Mathf.Clamp(tab, 0, 2);
            lastEconomySecond = -1;

            commandCard.Clear();
            commandCurtain.style.display = DisplayStyle.Flex;
            commandCurtain.Focus();

            var header = new VisualElement();
            header.AddToClassList("command-heading");
            header.Add(ArtIcon(1, 42));
            header.Add(Caption("왕국 경제 · 자원 수지 · 장관 보고", 22, true));
            var closeBtn = ActionKey("닫기 (Esc)", "economy-close", CloseCommand);
            closeBtn.style.marginLeft = 18;
            header.Add(closeBtn);
            commandCard.Add(header);

            var tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.justifyContent = Justify.Center;
            tabs.style.marginTop = 8;
            tabs.style.marginBottom = 8;
            string[] names = { "자원 수지", "시설 가동", "장관 보고" };
            string[] ids = { "economy-tab-ledger", "economy-tab-facilities", "economy-tab-ministers" };
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var btn = ActionKey(names[i], ids[i], () => { ledgerTab = idx; RefreshEconomy(true); });
                btn.style.marginLeft = 4;
                btn.style.marginRight = 4;
                economyTabButtons[i] = btn;
                tabs.Add(btn);
            }
            commandCard.Add(tabs);

            var scroll = new ScrollView();
            scroll.style.maxHeight = 420;
            scroll.style.minWidth = 640;
            economyBody = new VisualElement { name = "economy-body" };
            economyBody.style.paddingLeft = 10;
            economyBody.style.paddingRight = 10;
            economyBody.style.paddingTop = 6;
            economyBody.style.paddingBottom = 8;
            scroll.Add(economyBody);
            commandCard.Add(scroll);

            RefreshEconomy(true);
        }

        private void RefreshEconomy(bool force)
        {
            if (economyBody == null || world == null || !world.HasDirector || ledgerTab < 0) return;
            int sec = world.Ledger != null ? world.Ledger.Seconds : 0;
            if (!force && sec == lastEconomySecond && Time.frameCount % 20 != 0) return;
            lastEconomySecond = sec;

            for (int i = 0; i < 3; i++)
            {
                if (economyTabButtons[i] == null) continue;
                bool active = i == ledgerTab;
                economyTabButtons[i].style.opacity = active ? 1f : 0.70f;
                economyTabButtons[i].style.backgroundColor = active
                    ? new Color(0.24f, 0.34f, 0.22f, 0.96f)
                    : new Color(0.11f, 0.16f, 0.21f, 0.92f);
            }

            economyBody.Clear();
            switch (ledgerTab)
            {
                case 0: BuildLedgerTab(); break;
                case 1: BuildFacilitiesTab(); break;
                default: BuildMinistersTab(); break;
            }
        }

        private void BuildLedgerTab()
        {
            Stockpile stock = world.Player.City.Stock;
            KingdomLedger ledger = world.Ledger;
            CivicVitalityAndMinisterSystem civic = world.Director.Civic;

            int foodStock = stock.Amount("food");
            string forecast;
            Color forecastColor = new Color(0.62f, 0.94f, 0.68f);
            if (ledger == null)
            {
                forecast = "장부 준비 중";
                forecastColor = new Color(0.84f, 0.88f, 0.92f);
            }
            else
            {
                double leftSec = ledger.FoodSecondsLeft(foodStock);
                if (double.IsNaN(leftSec))
                {
                    forecast = "식량 추세 측정 중 (" + ledger.Seconds + "/15초)";
                    forecastColor = new Color(0.95f, 0.86f, 0.56f);
                }
                else if (double.IsPositiveInfinity(leftSec))
                {
                    forecast = "안정 (식량 유지 또는 증가 중)";
                    forecastColor = new Color(0.55f, 0.94f, 0.65f);
                }
                else if (leftSec <= 0.1)
                {
                    forecast = "식량 고갈! 즉시 식량 확보 또는 수입이 필요합니다.";
                    forecastColor = new Color(1f, 0.45f, 0.40f);
                }
                else
                {
                    int mins = Mathf.FloorToInt((float)leftSec / 60f);
                    int rem = Mathf.FloorToInt((float)leftSec) % 60;
                    forecast = "예상 고갈: 약 " + (mins > 0 ? (mins + "분 ") : "") + rem + "초 후";
                    forecastColor = leftSec < 120.0 ? new Color(1f, 0.48f, 0.40f) : new Color(1f, 0.82f, 0.42f);
                }
            }

            var summaryBox = EconomyRowBox(new Color(0.08f, 0.14f, 0.18f, 0.95f));
            var fLabel = new Label("식량 전망: " + forecast) { name = "economy-food-forecast" };
            fLabel.style.fontSize = 15;
            fLabel.style.color = forecastColor;
            fLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            summaryBox.Add(fLabel);

            var upkeep = new Label("예정 주기 유지비:  군사 금화 -" + world.ArmyGoldDue + "   ·   건물 금화 -" + world.BuildingGoldDue);
            upkeep.style.fontSize = 13;
            upkeep.style.color = new Color(0.96f, 0.86f, 0.62f);
            upkeep.style.marginTop = 4;
            summaryBox.Add(upkeep);
            economyBody.Add(summaryBox);

            // Resource flow table (last 60s)
            string[] ids = { "food", "gold", "wood", "stone", "iron" };
            string[] labels = { "식량", "금화", "목재", "석재", "철" };
            for (int i = 0; i < ids.Length; i++)
            {
                string rid = ids[i];
                int cur = stock.Amount(rid);
                int cap = stock.Capacity(rid);
                long gained = 0, spent = 0;
                double netPerMin = 0;
                if (ledger != null)
                {
                    ledger.Totals(rid, out gained, out spent);
                    netPerMin = ledger.NetPerMinute(rid);
                }

                var row = EconomyRowBox(i % 2 == 0 ? new Color(0.06f, 0.10f, 0.14f, 0.92f) : new Color(0.075f, 0.12f, 0.165f, 0.92f));
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.alignItems = Align.Center;

                var nameLbl = new Label(labels[i] + "  " + cur + " / " + cap);
                nameLbl.style.fontSize = 14;
                nameLbl.style.color = Color.white;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                nameLbl.style.minWidth = 175;

                string netText = (netPerMin >= 0 ? "+" : "") + netPerMin.ToString("0.0") + "/분";
                var flowLbl = new Label("최근 " + (ledger != null ? ledger.Seconds : 0) + "초   +" + gained + "  /  -" + spent + "   (" + netText + ")");
                flowLbl.name = "economy-flow-" + rid;
                flowLbl.style.fontSize = 13;
                flowLbl.style.color = netPerMin > 0.01 ? new Color(0.55f, 0.94f, 0.65f)
                    : (netPerMin < -0.01 ? new Color(1f, 0.56f, 0.48f) : new Color(0.84f, 0.88f, 0.92f));

                row.Add(nameLbl);
                row.Add(flowLbl);
                economyBody.Add(row);
            }

            // Happiness factor breakdown
            var moodBox = EconomyRowBox(new Color(0.08f, 0.13f, 0.17f, 0.95f));
            moodBox.style.marginTop = 6;
            var moodTitle = new Label("민심 요인 분해 · 현재 " + Mathf.RoundToInt((float)civic.Happiness) + " (목표 " + Mathf.RoundToInt((float)civic.HappinessTarget) + ")");
            moodTitle.style.fontSize = 14;
            moodTitle.style.color = new Color(0.99f, 0.88f, 0.56f);
            moodTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            var moodDetail = new Label(
                "식량 " + FormatSigned(civic.FoodMood)
                + "   ·   주거 " + FormatSigned(civic.HousingMood)
                + "   ·   전쟁 피로 " + FormatSigned(civic.WarMood)
                + "   ·   성역 축복 " + FormatSigned(civic.SanctuaryMood)
                + "   ·   생산 효율 " + Mathf.RoundToInt((float)(civic.ProductivityFactor * 100)) + "%");
            moodDetail.style.fontSize = 13;
            moodDetail.style.color = new Color(0.88f, 0.92f, 0.95f);
            moodDetail.style.marginTop = 3;
            moodBox.Add(moodTitle);
            moodBox.Add(moodDetail);
            economyBody.Add(moodBox);

            // Stage 5: Campaign Victory Progress (experimental prototype goals; defeat ONLY on keep fall)
            if (world.Director.Victory != null)
            {
                VictoryProgressReport vp = world.Director.Victory.Evaluate(
                    world.PlayerIndex, world.Director, world.PlayerDirectorLedger, world.Diplomacy, false, null, world.Director.TickCount);
                var vBox = EconomyRowBox(new Color(0.08f, 0.13f, 0.19f, 0.96f));
                vBox.style.marginTop = 5;
                string vHead = vp.Achieved != CampaignVictoryKind.None
                    ? ("승리 달성: " + VictoryProgressSystem.VictoryLabel(vp.Achieved))
                    : "캠페인 승리 진행도 (프로토타입 실험 기준 · 본성 함락 시에만 패배)";
                var vTitle = new Label(vHead) { name = "economy-victory-header" };
                vTitle.style.fontSize = 13;
                vTitle.style.color = vp.Achieved != CampaignVictoryKind.None ? new Color(0.55f, 0.98f, 0.65f) : new Color(0.99f, 0.88f, 0.56f);
                vTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                var vDetail = new Label(
                    "정복 " + vp.ConquestPercent + "% (" + vp.ConquestDetail + ")"
                    + "\n문화 " + vp.CulturePercent + "% (" + vp.CultureDetail + ")"
                    + "\n경제 " + vp.EconomicPercent + "% (" + vp.EconomicDetail + ")");
                vDetail.style.fontSize = 12;
                vDetail.style.color = new Color(0.86f, 0.92f, 0.96f);
                vDetail.style.marginTop = 3;
                vDetail.style.whiteSpace = WhiteSpace.Normal;
                vBox.Add(vTitle);
                vBox.Add(vDetail);
                if (vp.Achieved != CampaignVictoryKind.None)
                {
                    var openVic = ActionKey("승리 헌장 다시 보기", "economy-open-victory", ShowVictoryEnding);
                    openVic.style.marginTop = 6;
                    openVic.style.alignSelf = Align.FlexStart;
                    vBox.Add(openVic);
                }
                economyBody.Add(vBox);
            }
        }

        private void BuildFacilitiesTab()
        {
            IList<Building> buildings = world.Player.City.Buildings;
            int shown = 0;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                string report = world.FacilityReport(b);
                if (string.IsNullOrEmpty(report)) continue;
                shown++;

                var row = EconomyRowBox(shown % 2 == 0 ? new Color(0.06f, 0.10f, 0.14f, 0.92f) : new Color(0.075f, 0.12f, 0.165f, 0.92f));
                row.style.flexDirection = FlexDirection.Row;
                row.style.justifyContent = Justify.SpaceBetween;
                var nameLbl = new Label(b.Def.DisplayName + " (" + b.Origin.X + ", " + b.Origin.Y + ")");
                nameLbl.style.fontSize = 14;
                nameLbl.style.color = Color.white;
                nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;

                var repLbl = new Label(report);
                repLbl.style.fontSize = 13;
                repLbl.style.color = report.Contains("중단") || report.Contains("보류") || report.Contains("가득") || report.Contains("부족")
                    ? new Color(1f, 0.62f, 0.44f)
                    : new Color(0.68f, 0.94f, 0.72f);

                row.Add(nameLbl);
                row.Add(repLbl);
                economyBody.Add(row);
            }

            if (shown == 0)
            {
                var empty = new Label("아직 가동 중인 생산·교역 시설이 없습니다. [건물 [F2]]에서 식량 시설이나 교역소를 배치하세요.");
                empty.style.fontSize = 13;
                empty.style.color = new Color(0.76f, 0.82f, 0.88f);
                empty.style.paddingTop = 18;
                empty.style.unityTextAlign = TextAnchor.MiddleCenter;
                economyBody.Add(empty);
            }
        }

        private void BuildMinistersTab()
        {
            CivicVitalityAndMinisterSystem civic = world.Director.Civic;
            var dirBox = EconomyRowBox(new Color(0.08f, 0.14f, 0.18f, 0.95f));
            string dirName = world.Director.Direction == RealmDirection.Manual ? "직접 운영"
                : world.Director.Direction == RealmDirection.Prosperity ? "정착 · 통상 위임"
                : "군비 · 확장 위임";
            var dirLbl = new Label("국정 방침: " + dirName + "   ·   수동 지시된 부대와 직접 관리 분야는 위임이 덮어쓰지 않습니다.");
            dirLbl.style.fontSize = 13;
            dirLbl.style.color = new Color(0.99f, 0.88f, 0.56f);
            dirLbl.style.whiteSpace = WhiteSpace.Normal;
            dirBox.Add(dirLbl);
            economyBody.Add(dirBox);

            // Stage 4: Active Nation War Front status summary
            NationWarFrontSystem wf = world.Director.WarFront;
            if (wf != null)
            {
                var wfBox = EconomyRowBox(wf.Active ? new Color(0.24f, 0.10f, 0.10f, 0.94f) : new Color(0.07f, 0.12f, 0.15f, 0.92f));
                string wfText;
                if (wf.Active && wf.EnemyNationIndex >= 0 && wf.EnemyNationIndex < world.Nations.Count)
                {
                    wfText = "활성 전선: " + world.Nations[wf.EnemyNationIndex].Leader.name
                        + " (" + wf.FrontCell.X + "," + wf.FrontCell.Y + ")   ·   적 전사 " + wf.EnemyCasualties
                        + " / 아군 전사 " + wf.PlayerCasualties
                        + "   ·   누적 전선 보급비 금화 -" + wf.TotalSupplyGoldPaid;
                }
                else
                {
                    wfText = "전선 현황: 평화 상태 (중립·동맹국 오인 공격 차단됨 · 휴전 시 병력 본성 귀환)";
                }
                var wfLbl = new Label(wfText) { name = "economy-warfront-status" };
                wfLbl.style.fontSize = 13;
                wfLbl.style.color = wf.Active ? new Color(1f, 0.68f, 0.56f) : new Color(0.76f, 0.90f, 0.96f);
                wfLbl.style.whiteSpace = WhiteSpace.Normal;
                wfBox.Add(wfLbl);
                economyBody.Add(wfBox);
            }

            // Stage 5: Key foreign leader memories affecting dialogue & trade terms
            if (world.Diplomacy != null)
            {
                var memBox = EconomyRowBox(new Color(0.07f, 0.11f, 0.16f, 0.94f));
                var mTitle = new Label("외교 기억 요약 (약탈·동맹·배신 → 협상 조건 반영)");
                mTitle.style.fontSize = 13;
                mTitle.style.color = new Color(0.99f, 0.88f, 0.56f);
                mTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
                memBox.Add(mTitle);
                var lines = new List<string>();
                for (int n = 0; n < world.Nations.Count && lines.Count < 4; n++)
                {
                    if (n == world.PlayerIndex) continue;
                    lines.Add("• " + world.Nations[n].Leader.name + ": " + world.LeaderMemorySummary(n));
                }
                var mBody = new Label(string.Join("\n", lines.ToArray())) { name = "economy-leader-memories" };
                mBody.style.fontSize = 12;
                mBody.style.color = new Color(0.86f, 0.91f, 0.96f);
                mBody.style.marginTop = 3;
                mBody.style.whiteSpace = WhiteSpace.Normal;
                memBox.Add(mBody);
                economyBody.Add(memBox);
            }

            for (int i = 0; i < 4; i++)
            {
                MinisterDepartment dept = (MinisterDepartment)i;
                MinisterPolicy p = civic.GetPolicy(dept);
                MinisterReport rep = civic.GetLastReport(dept);

                var row = EconomyRowBox(p.Enabled ? new Color(0.09f, 0.16f, 0.14f, 0.94f) : new Color(0.07f, 0.10f, 0.13f, 0.92f));
                var top = new VisualElement();
                top.style.flexDirection = FlexDirection.Row;
                top.style.justifyContent = Justify.SpaceBetween;

                var title = new Label(CivicVitalityAndMinisterSystem.DepartmentLabel(dept) + "   [" + (p.Enabled ? "위임 가동" : "직접 관리") + "]");
                title.style.fontSize = 14;
                title.style.color = p.Enabled ? new Color(0.56f, 0.95f, 0.68f) : new Color(0.88f, 0.92f, 0.96f);
                title.style.unityFontStyleAndWeight = FontStyle.Bold;

                var floor = new Label("보존선: 금 " + p.GoldReserveFloor + " · 식량 " + p.FoodReserveFloor + " · 목재 " + p.WoodReserveFloor + " · 철 " + p.UpgradeIronFloor);
                floor.style.fontSize = 12;
                floor.style.color = new Color(0.84f, 0.88f, 0.92f);

                var controls = new VisualElement();
                controls.style.flexDirection = FlexDirection.Row;
                controls.style.alignItems = Align.Center;
                controls.Add(floor);

                MinisterDepartment capturedDept = dept;
                if (dept == MinisterDepartment.Science)
                {
                    string mandateLabel = civic.Mandate == ResearchMandate.Harvest ? "방침: 수확"
                        : (civic.Mandate == ResearchMandate.Welfare ? "방침: 복지" : "방침: 균형");
                    var mandateBtn = ActionKey(mandateLabel, "economy-minister-mandate", () =>
                    {
                        civic.CycleResearchMandate();
                        RefreshEconomy(true);
                    });
                    mandateBtn.style.marginLeft = 8;
                    controls.Add(mandateBtn);
                }

                var toggleBtn = ActionKey(p.Enabled ? "위임 중지" : "위임 가동", "economy-minister-toggle-" + i, () =>
                {
                    civic.ToggleMinister(capturedDept);
                    RefreshEconomy(true);
                });
                toggleBtn.style.marginLeft = 8;
                controls.Add(toggleBtn);

                top.Add(title);
                top.Add(controls);
                row.Add(top);

                var msg = new Label("최근 보고: " + (string.IsNullOrEmpty(rep.Summary) ? "대기 중" : rep.Summary));
                msg.style.fontSize = 13;
                msg.style.color = rep.Executed ? new Color(0.76f, 0.94f, 0.78f) : new Color(1f, 0.78f, 0.54f);
                msg.style.whiteSpace = WhiteSpace.Normal;
                msg.style.marginTop = 3;
                row.Add(msg);
                economyBody.Add(row);
            }
        }

        private static VisualElement EconomyRowBox(Color bg)
        {
            var box = new VisualElement();
            box.style.backgroundColor = bg;
            box.style.paddingLeft = 10;
            box.style.paddingRight = 10;
            box.style.paddingTop = 7;
            box.style.paddingBottom = 7;
            box.style.marginBottom = 5;
            box.style.borderTopWidth = 1;
            box.style.borderBottomWidth = 1;
            box.style.borderLeftWidth = 1;
            box.style.borderRightWidth = 1;
            var border = new Color(0.76f, 0.62f, 0.36f, 0.35f);
            box.style.borderTopColor = border;
            box.style.borderBottomColor = border;
            box.style.borderLeftColor = border;
            box.style.borderRightColor = border;
            return box;
        }

        private static string FormatSigned(double val)
        {
            int r = Mathf.RoundToInt((float)val);
            return r > 0 ? ("+" + r) : r.ToString();
        }
    }
}
