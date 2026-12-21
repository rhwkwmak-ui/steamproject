using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    public sealed partial class PrototypeBootstrap
    {
        private VisualElement chapter;
        private Label chapterText;
        private Button chapterTitle, chapterAction, chapterExplore;
        private string firstFarm;
        private bool chapterFolded, councilOpen;
        private Button councilButton;
        private FrontierEnding displayedEnding;
        private Label policyReport, policyResearch, policyTrade, policyHarvest;
        private Button dutyResearch, dutyTrade, dutyField;
        private VisualElement dutyRow;
        private Button civilPolicy, fieldPolicy, manualPolicy;
        private VisualElement policyBox;

        private void InitializeFrontierChapter()
        {
            if (!world.HasDirector) return;
            foreach (FoodRecipe recipe in world.Definition.recipes)
                if (recipe.race == world.Player.Race.id) { firstFarm = recipe.building; break; }
            chapter = new VisualElement { name = "frontier-chapter" };
            chapter.style.position = Position.Absolute;
            chapter.style.left = 10;
            chapter.style.top = 112;
            chapter.style.width = 344;
            chapter.style.paddingLeft = chapter.style.paddingRight = 8;
            chapter.style.paddingBottom = 6;
            chapter.style.maxHeight = Length.Percent(68);
            var content = new ScrollView(ScrollViewMode.Vertical);
            content.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            chapter.Add(content);
            chapterTitle = new Button(() => { chapterFolded = !chapterFolded; RefreshFrontierChapter(); }) { name = "chapter-title" };
            chapterText = new Label { name = "chapter-description" };
            chapterText.style.color = new Color(1f, .94f, .81f);
            chapterText.style.whiteSpace = WhiteSpace.Normal;
            chapterText.style.paddingTop = chapterText.style.paddingBottom = 5;
            chapterAction = new Button(ChapterAction) { name = "chapter-action" };
            chapterExplore = new Button(ExploreFrontier) { name = "chapter-explore" };
            chapterTitle.style.color = new Color(1f, .90f, .66f);
            chapterTitle.style.backgroundColor = new Color(.28f, .19f, .12f);
            chapterTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            foreach (Button action in new[] { chapterAction, chapterExplore })
            {
                action.style.color = new Color(.17f, .11f, .07f);
                action.style.backgroundColor = new Color(.92f, .83f, .65f);
            }
            content.Add(chapterTitle);
            var sheet = Resources.Load<StyleSheet>("RoyalCouncil");
            if (sheet != null) hud.Root.styleSheets.Add(sheet);
            chapter.AddToClassList("royal-council");
            chapter.style.backgroundColor = new Color(.065f,.12f,.14f,.97f);
            chapter.style.paddingLeft = chapter.style.paddingRight = 14;
            chapter.style.paddingBottom = 12;
            chapterTitle.style.fontSize = 19;
            chapterTitle.style.backgroundColor = Color.clear;
            chapterTitle.style.unityTextAlign = TextAnchor.MiddleLeft;
            chapterTitle.style.color = new Color(1f,.92f,.74f);
            policyBox = new VisualElement();
            var policyRow = new VisualElement();
            policyRow.AddToClassList("policy-row");
            civilPolicy = new Button(() => ChooseDirection(RealmDirection.Prosperity)) { text = "정착 · 통상", name = "policy-prosperity" };
            fieldPolicy = new Button(() => ChooseDirection(RealmDirection.Expansion)) { text = "군비 · 확장", name = "policy-expansion" };
            civilPolicy.tooltip = "식량 시설과 노동을 맡기고 유적 탐사·협정·교역을 진행합니다.";
            fieldPolicy.tooltip = "식량 시설과 노동을 맡기고 병력을 소집해 요충지를 확보합니다.";
            policyRow.Add(civilPolicy); policyRow.Add(fieldPolicy);
            policyBox.Add(policyRow);
            dutyRow = new VisualElement();
            dutyRow.AddToClassList("policy-row");
            dutyRow.AddToClassList("duty-row");
            dutyResearch = new Button(() => ToggleDuty(ReservedDuty.Research)) { name = "duty-research" };
            dutyTrade = new Button(() => ToggleDuty(ReservedDuty.Trade)) { name = "duty-trade" };
            dutyField = new Button(() => ToggleDuty(FieldDuty)) { name = "duty-field" };
            dutyRow.Add(dutyResearch);
            dutyRow.Add(dutyTrade);
            dutyRow.Add(dutyField);
            policyBox.Add(dutyRow);
            policyReport = new Label { name = "policy-report" };
            policyResearch = new Label { name = "policy-research" };
            policyTrade = new Label { name = "policy-trade" };
            policyHarvest = new Label { name = "policy-harvest" };
            policyBox.Add(policyHarvest);
            policyBox.Add(policyResearch);
            policyBox.Add(policyTrade);
            policyBox.Add(policyReport);
            manualPolicy = new Button(() => ChooseDirection(RealmDirection.Manual)) { text = "국정 자동 집행 중지", name = "policy-stop" };
            policyBox.Add(manualPolicy);
            content.Add(policyBox);
            chapterText.style.fontSize = 15;
            content.Add(chapterText);
            content.Add(chapterAction);
            content.Add(chapterExplore);
            councilButton = new Button(() =>
            {
                councilOpen = !councilOpen;
                chapterFolded = false;
                RefreshFrontierChapter();
            }) { name = "open-realm-direction", tooltip = "국정 방침과 변경 목표를 확인합니다." };
            hud.AttachRealmBarButton(councilButton, 104, 4);
            chapter.style.display = DisplayStyle.None;
            hud.Root.Insert(hud.Root.IndexOf(hud.Root.Q("game-menu-popup")), chapter);
        }

        private ReservedDuty FieldDuty
        {
            get { return world.Director.Direction == RealmDirection.Expansion ? ReservedDuty.Army : ReservedDuty.Hero; }
        }

        private void ChooseDirection(RealmDirection direction)
        {
            world.SetRealmDirection(direction);
            RefreshFrontierChapter();
        }

        private void ToggleDuty(ReservedDuty duty)
        {
            world.ToggleReservedDuty(duty);
            RefreshFrontierChapter();
        }

        private void ShowDuty(Button button, ReservedDuty duty, string label)
        {
            bool automatic = !world.IsReserved(duty);
            button.text = label + (automatic ? " 자동" : " 직접");
            button.EnableInClassList("chosen", automatic);
            button.tooltip = automatic ? "누르면 이 업무를 직접 맡습니다." : "누르면 국정 방침에 따라 자동으로 진행합니다.";
        }

        private void ChapterAction()
        {
            if (world.Director.Ending != FrontierEnding.None) { hud.SetMenuOpen(true); return; }
            if (!world.HasFrontierFarm() && firstFarm != null)
            {
                councilOpen = false;
                BeginPlacementFromCodex(firstFarm);
                return;
            }
            SetPlayView(PlayCameraMode.TopView);
            SelectAllFriendlySoldiers();
            if (squadCommandScratch.Count == 0)
            {
                hud.ShowNotice("탑뷰 하단의 병사 소집으로 병력을 준비하세요.", true, Time.unscaledTime);
                return;
            }
            if (world.Director.Tactical.Zones.Count == 0)
            {
                hud.ShowNotice("이 지도에는 점령지가 없습니다. 탐험지를 완료하세요.", true, Time.unscaledTime);
                return;
            }
            var zone = world.Director.Tactical.Zones[0];
            int sent = world.Director.Tactical.IssueCaptureZone(world.PlayerIndex, squadCommandScratch, zone.Center, zone.Radius, null, world.TickCount);
            ReportFieldOrder(zone.Name + " 점령", zone.Center, sent);
        }

        private FieldLandmarkState FrontierRuin()
        {
            foreach (var site in world.Director.Hero.Landmarks)
                if (site.Def.Kind == LandmarkKind.AncientRuin) return site;
            return null;
        }

        private void ExploreFrontier()
        {
            if (world.Director.Ending != FrontierEnding.None)
            {
                chapterFolded = true;
                RefreshFrontierChapter();
                return;
            }
            var site = FrontierRuin();
            if (site == null || site.Cleared || sim.LeaderHero == null) return;
            SetPlayView(PlayCameraMode.HeroFollow);
            if (world.Director.Hero.Cell.DistanceSquared(site.Cell) <= 16)
            {
                string message;
                bool ok = world.Director.Hero.InteractLandmark(site.Id, world.PlayerDirectorLedger, null, world.Director.TickCount, out message);
                hud.ShowNotice(message, !ok, Time.unscaledTime);
            }
            else
            {
                var result = sim.MoveUnits(new[] { sim.LeaderHero.Id }, new Cell(site.Cell.X, site.Cell.Y));
                hud.ShowNotice(result.Success ? "유적으로 이동합니다. 가까이 도착하면 발굴하세요." : GameText.Error(sim.Definitions, result), !result.Success, Time.unscaledTime);
            }
        }

        private void RefreshFrontierChapter()
        {
            if (chapter == null) return;
            RealmDirection active = world.Director.Direction;
            councilButton.text = active == RealmDirection.Manual ? "국정 위임" :
                (active == RealmDirection.Prosperity ? "위임 · 통상" : "위임 · 확장");
            bool visible = councilOpen && !IsAnyModalOpen;
            chapter.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible) return;
            var ending = world.Director.Ending;
            if (ending != displayedEnding) { chapterFolded = false; displayedEnding = ending; }
            bool done = ending != FrontierEnding.None;
            chapterTitle.text = world.Player.Race.name + (done ? "  ·  변경 개척 완주" : "  ·  왕국 집무실") + (chapterFolded ? "  ▸" : "  ▾");
            policyBox.style.display = chapterFolded ? DisplayStyle.None : DisplayStyle.Flex;
            RealmDirection direction = world.Director.Direction;
            civilPolicy.EnableInClassList("chosen", direction == RealmDirection.Prosperity);
            fieldPolicy.EnableInClassList("chosen", direction == RealmDirection.Expansion);
            manualPolicy.style.display = direction == RealmDirection.Manual ? DisplayStyle.None : DisplayStyle.Flex;
            bool delegated = direction != RealmDirection.Manual;
            dutyRow.style.display = delegated ? DisplayStyle.Flex : DisplayStyle.None;
            ShowDuty(dutyResearch, ReservedDuty.Research, "연구");
            ShowDuty(dutyTrade, ReservedDuty.Trade, "교역");
            ShowDuty(dutyField, FieldDuty, FieldDuty == ReservedDuty.Hero ? "탐험" : "출병");
            policyReport.text = delegated ? "최근 보고   " + (world.DirectionReport ?? "다음 회의에서 집행합니다.") :
                "방침을 고르면 식량 시설과 일손을 맡깁니다. 연구와 교역은 따로 끌 수 있습니다.";
            policyTrade.style.display = delegated && !world.IsReserved(ReservedDuty.Trade) ? DisplayStyle.Flex : DisplayStyle.None;
            policyTrade.text = world.TradeReport ?? (direction == RealmDirection.Expansion ? "식량 부족 시 긴급 수입" : "무역 상대 탐색 중");
            policyHarvest.text = world.HarvestForecast();
            int tier = world.Director.RaceTechnology;
            string specialist = world.Director.Rules.FindCombatUnit(world.Player.Race.id + "_elite").DisplayName;
            policyResearch.text = !world.Director.HarvestResearched ? "농업   " + world.HeritageStudy + " · 수확 +" + world.HarvestBonusPercent + "%" :
                tier == 1 ? "군사   " + specialist + " 해금 가능" : "연구 완료   " + world.HeritageStudy + " · " + specialist;
            chapterText.style.display = chapterAction.style.display = chapterExplore.style.display = chapterFolded ? DisplayStyle.None : DisplayStyle.Flex;
            if (chapterFolded) return;
            if (done)
            {
                chapterText.text = ending == FrontierEnding.Expedition
                    ? "첫 수확을 기다리는 성에 탐험대가 돌아왔습니다. 변경의 첫 장을 마쳤습니다."
                    : "식량을 댈 마을과 변경을 지킬 주둔지가 생겼습니다. 변경의 첫 장을 마쳤습니다.";
                chapterAction.text = "다른 지도자로 새 게임";
                chapterExplore.text = "이 나라 계속 운영";
                chapterExplore.SetEnabled(true);
                return;
            }
            bool farm = world.HasFrontierFarm();
            bool frontier = false;
            foreach (var site in world.Director.Hero.Landmarks) frontier |= site.Cleared;
            foreach (var zone in world.Director.Tactical.Zones) frontier |= zone.OwnerFaction == world.PlayerIndex;
            chapterText.text = (farm ? "✓" : "□") + " 식량 시설 한 곳 완공\n" +
                (frontier ? "✓" : "□") + " 탐험지 한 곳 완료 또는 요충지 점령";
            chapterAction.text = farm ? "전군을 서북 광맥으로 보내기" : "식량 시설 배치";
            var ruin = FrontierRuin();
            chapterExplore.SetEnabled(ruin != null && !ruin.Cleared);
            chapterExplore.text = ruin != null && ruin.Cleared ? "유적 발굴 완료" :
                ruin != null && world.Director.Hero.Cell.DistanceSquared(ruin.Cell) <= 16 ? "유적 발굴" : "주인공을 유적으로 보내기";
        }
    }
}
