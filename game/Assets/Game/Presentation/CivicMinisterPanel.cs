using System;
using System.Text;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    // Interactive 4-Department Minister Delegation & Civic Vitality tab inside IntegratedOverlay.
    internal sealed class CivicMinisterPanel
    {
        private readonly IntegratedWorld world;
        private readonly Action<string> notify;
        private readonly Label overviewLabel;
        private readonly Label[] ministerTitles = new Label[4];
        private readonly Label[] ministerReports = new Label[4];
        private readonly Button[] toggleButtons = new Button[4];
        private Button researchMandate;

        public VisualElement Root { get; private set; }

        public CivicMinisterPanel(IntegratedWorld world, Action<string> notify)
        {
            this.world = world;
            this.notify = notify;

            Root = new VisualElement { name = "civic-minister-panel" };
            Root.style.display = DisplayStyle.None;

            overviewLabel = MakeLabel("", 14);
            overviewLabel.style.backgroundColor = new Color(0.14f, 0.22f, 0.24f, 0.95f);
            overviewLabel.style.paddingLeft = 12;
            overviewLabel.style.paddingRight = 12;
            overviewLabel.style.paddingTop = 10;
            overviewLabel.style.paddingBottom = 10;
            overviewLabel.style.marginBottom = 8;
            Root.Add(overviewLabel);

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                MinisterDepartment dept = (MinisterDepartment)idx;
                var card = new VisualElement();
                card.style.backgroundColor = new Color(0.13f, 0.19f, 0.22f, 0.96f);
                card.style.paddingLeft = 12;
                card.style.paddingRight = 12;
                card.style.paddingTop = 8;
                card.style.paddingBottom = 8;
                card.style.marginBottom = 6;

                var topRow = new VisualElement();
                topRow.style.flexDirection = FlexDirection.Row;
                topRow.style.alignItems = Align.Center;
                topRow.style.flexWrap = Wrap.Wrap;

                Label title = MakeLabel("", 15);
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                title.style.flexGrow = 1;
                ministerTitles[idx] = title;
                topRow.Add(title);

                Button toggle = MakeButton("위임 전환", "minister-toggle-" + idx, delegate
                {
                    if (!this.world.HasDirector) return;
                    bool on = this.world.Director.Civic.ToggleMinister(dept);
                    this.notify(CivicVitalityAndMinisterSystem.DepartmentLabel(dept) + (on ? " 위임 활성화" : " 위임 일시중지"));
                    Refresh();
                });
                toggleButtons[idx] = toggle;
                topRow.Add(toggle);

                if (dept != MinisterDepartment.Economy)
                    AddReserveButtons(topRow, dept, "gold", "금화", 50, n => world.Director.Civic.AdjustReserveFloor(dept, n, 0));
                if (dept == MinisterDepartment.Defense || dept == MinisterDepartment.Civic)
                    AddReserveButtons(topRow, dept, "food", "식량", 20, n => world.Director.Civic.AdjustReserveFloor(dept, 0, n));
                if (dept == MinisterDepartment.Economy)
                    AddReserveButtons(topRow, dept, "wood", "목재", 10, n => world.Director.Civic.AdjustReserveFloor(dept, 0, 0, n));
                if (dept == MinisterDepartment.Defense)
                    AddReserveButtons(topRow, dept, "iron", "철", 10, n => world.Director.Civic.AdjustReserveFloor(dept, 0, 0, 0, n));

                if (dept == MinisterDepartment.Science)
                {
                    researchMandate = MakeButton("", "minister-research-mandate", delegate
                    {
                        this.world.Director.Civic.CycleResearchMandate();
                        Refresh();
                    });
                    researchMandate.tooltip = "눌러서 방침을 변경합니다. 우선 분야 연구가 끝나면 나머지 분야를 고르게 연구합니다.";
                    topRow.Add(researchMandate);
                }
                card.Add(topRow);
                Label report = MakeLabel("", 13);
                report.style.color = new Color(0.84f, 0.93f, 0.90f);
                ministerReports[idx] = report;
                card.Add(report);
                Root.Add(card);
            }
        }

        public void Refresh()
        {
            if (!world.HasDirector)
            {
                overviewLabel.text = "현재 세션에 내정·장관 모듈이 비활성 상태입니다.";
                return;
            }

            DirectorWorldCoordinator dir = world.Director;
            CivicVitalityAndMinisterSystem civic = dir.Civic;

            var sb = new StringBuilder();
            sb.Append("시민 행복도: ").Append( civic.Happiness.ToString("0.0") ).Append(" / 100")
              .Append("   ·   식량 단계: ").Append(CivicVitalityAndMinisterSystem.FamineLabel(civic.CurrentFamineStage))
              .Append("\n국가 생산성 배율: ×").Append(civic.ProductivityFactor.ToString("0.00"))
              .Append("   ·   현재 기후: ").Append(WorldChemistrySystem.WeatherLabel(dir.Chemistry.CurrentWeather))
              .Append("\n국가 기술 연구: 윤작·수리 Lv.").Append(civic.EconomyResearchTier)
              .Append(" · 군수 제련 Lv.").Append(civic.MilitaryResearchTier)
              .Append(" · 왕립 학술·복지 Lv.").Append(civic.CivicResearchTier);

            if (civic.Structures.Count > 0)
            {
                int damaged = 0;
                for (int i = 0; i < civic.Structures.Count; i++)
                    if (civic.Structures[i].Durability < civic.Structures[i].MaxDurability) damaged++;
                sb.Append("   ·   관리 시설 ").Append(civic.Structures.Count).Append("동 (보수 필요 ").Append(damaged).Append("동)");
            }
            overviewLabel.text = sb.ToString();
            researchMandate.text = civic.Mandate == ResearchMandate.Harvest ? "연구 방침 · 수확 우선" :
                civic.Mandate == ResearchMandate.Welfare ? "연구 방침 · 복지 우선" : "연구 방침 · 균형 발전";

            for (int i = 0; i < 4; i++)
            {
                MinisterDepartment dept = (MinisterDepartment)i;
                MinisterPolicy p = civic.GetPolicy(dept);
                MinisterReport r = civic.GetLastReport(dept);

                string reserves = dept == MinisterDepartment.Economy ? "목재 " + p.WoodReserveFloor : "금화 " + p.GoldReserveFloor;
                if (dept == MinisterDepartment.Defense || dept == MinisterDepartment.Civic) reserves += " · 식량 " + p.FoodReserveFloor;
                if (dept == MinisterDepartment.Defense) reserves += " · 철 " + p.UpgradeIronFloor;
                ministerTitles[i].text = CivicVitalityAndMinisterSystem.DepartmentLabel(dept) + "   [보존선 · " + reserves + "]";
                toggleButtons[i].text = p.Enabled ? "위임 중 · 중지" : "직접 관리 · 위임하기";
                toggleButtons[i].style.backgroundColor = p.Enabled
                    ? new Color(0.72f, 0.94f, 0.78f)
                    : new Color(0.75f, 0.78f, 0.80f);
                ministerReports[i].text = "최근 보고: " + r.Summary;
            }
        }

        private void AddReserveButtons(VisualElement row, MinisterDepartment department, string key, string label, int step, Action<int> adjust)
        {
            row.Add(MakeButton(label + " -" + step, "minister-" + key + "-down-" + (int)department, () => { adjust(-step); Refresh(); }));
            row.Add(MakeButton(label + " +" + step, "minister-" + key + "-up-" + (int)department, () => { adjust(step); Refresh(); }));
        }

        private static Label MakeLabel(string text, int fontSize)
        {
            var l = new Label(text);
            l.style.fontSize = fontSize;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.color = new Color(0.94f, 0.97f, 0.96f);
            return l;
        }

        private static Button MakeButton(string text, string name, Action clicked)
        {
            var b = new Button(clicked) { text = text, name = name };
            b.style.minHeight = 26;
            b.style.marginLeft = 4;
            b.style.fontSize = 12;
            b.style.color = new Color(0.06f, 0.10f, 0.12f);
            b.style.backgroundColor = new Color(0.85f, 0.91f, 0.86f);
            return b;
        }
    }
}
