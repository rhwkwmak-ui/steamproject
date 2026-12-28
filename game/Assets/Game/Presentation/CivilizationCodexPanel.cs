using System;
using System.Collections.Generic;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    // Civilization-style core gameplay window:
    //  * [건물 (Buildings)] tab — illustrated pixel-art cards of every building your civilization can construct,
    //    showing its visual sprite, role/effects, current count, resource cost, and 1-click [지도에 건설하기].
    //  * [기술 (Technologies)] tab — illustrated pixel-art technology tree cards showing clear permanent bonuses,
    //    costs, research levels, and manual [연구 실행] buttons (replacing opaque automatic policies).
    internal sealed class CivilizationCodexPanel : IDisposable
    {
        private readonly IntegratedWorld world;
        private readonly PrototypeConfig config;
        private readonly Action<string> onStartBuildingPlacement;
        private readonly Action<string, bool> onNotify;

        private readonly SpriteFactory previewSprites = new SpriteFactory();
        private readonly List<Texture2D> ownedIcons = new List<Texture2D>();
        private readonly Dictionary<string, Texture2D> techIcons = new Dictionary<string, Texture2D>();

        private readonly VisualElement backdrop;
        private readonly Button tabBuildingsBtn;
        private readonly Button tabTechBtn;
        private readonly Label subtitleLabel;
        private readonly ScrollView scrollBody;

        private readonly VisualElement filters = new VisualElement();
        private int category;
        private string activeTab = "buildings";
        private string displayedStock;
        private int displayedBuildings, displayedResearch;
        public bool IsOpen { get; private set; }
        public string ActiveTab { get { return activeTab; } }

        public CivilizationCodexPanel(
            VisualElement root,
            IntegratedWorld world,
            PrototypeConfig config,
            Action<string> onStartBuildingPlacement,
            Action<string, bool> onNotify)
        {
            this.world = world;
            this.config = config;
            this.onStartBuildingPlacement = onStartBuildingPlacement;
            this.onNotify = onNotify;

            techIcons["heritage"] = CreateTechPixelIcon(0xf5c84c, 0x56b84c, 1);
            techIcons["economy"] = CreateTechPixelIcon(0xd89c52, 0x9fb4c8, 2);
            techIcons["civic"] = CreateTechPixelIcon(0x62d4ff, 0xf6e28a, 3);
            techIcons["military"] = CreateTechPixelIcon(0xe85242, 0xd4e2f0, 4);
            techIcons["elite"] = CreateTechPixelIcon(0xb266ff, 0xffd858, 5);
            techIcons["racial_apex"] = CreateTechPixelIcon(0x46e6ff, 0xffd452, 5);

            backdrop = new VisualElement { name = "civ-codex-modal", focusable = true };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.right = 0;
            backdrop.style.top = 0;
            backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.03f, 0.06f, 0.08f, 0.78f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.display = DisplayStyle.None;
            backdrop.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    Close();
                    e.StopPropagation();
                }
            });

            var window = new VisualElement { name = "civ-codex-window" };
            window.style.width = 990;
            window.style.height = 600;
            window.style.maxWidth = Length.Percent(94);
            window.style.maxHeight = Length.Percent(88);
            window.style.backgroundColor = new Color(0.08f, 0.13f, 0.16f, 0.98f);
            window.style.borderTopWidth = 2;
            window.style.borderBottomWidth = 2;
            window.style.borderLeftWidth = 2;
            window.style.borderRightWidth = 2;
            Color gold = new Color(0.80f, 0.67f, 0.40f);
            window.style.borderTopColor = gold;
            window.style.borderBottomColor = gold;
            window.style.borderLeftColor = gold;
            window.style.borderRightColor = gold;
            window.style.paddingLeft = 20;
            window.style.paddingRight = 20;
            window.style.paddingTop = 14;
            window.style.paddingBottom = 16;

            var topRow = Row();
            topRow.style.justifyContent = Justify.SpaceBetween;

            var titleGroup = Row();
            var title = new Label(world.Player.Race.name + " 왕국  ·  건설과 연구");
            title.style.fontSize = 20;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.99f, 0.93f, 0.74f);
            title.style.marginRight = 16;
            titleGroup.Add(title);

            tabBuildingsBtn = MakeTabButton("건물 도감 · 건설 [F2]", "codex-tab-buildings", () => SwitchTab("buildings"));
            tabTechBtn = MakeTabButton("문명 기술 연구 [F3]", "codex-tab-tech", () => SwitchTab("tech"));
            titleGroup.Add(tabBuildingsBtn);
            titleGroup.Add(tabTechBtn);

            var closeBtn = MakeActionButton("닫기 (Esc)", "codex-close", Close, false);
            topRow.Add(titleGroup);
            topRow.Add(closeBtn);
            window.Add(topRow);

            subtitleLabel = new Label();
            subtitleLabel.style.fontSize = 15;
            subtitleLabel.style.color = new Color(0.76f, 0.88f, 0.84f);
            subtitleLabel.style.marginTop = 6;
            subtitleLabel.style.marginBottom = 8;
            subtitleLabel.style.whiteSpace = WhiteSpace.Normal;
            window.Add(subtitleLabel);
            filters.style.flexDirection = FlexDirection.Row;
            filters.style.marginBottom = 6;
            string[] labels = { "전체", "기반 시설", "식량", "경제 · 복지 · 학술" };
            for (int i=0;i<labels.Length;i++)
            {
                int index=i;
                filters.Add(MakeTabButton(labels[i],"district-filter-"+i,()=>
                {
                    category=index;
                    RebuildContent();
                    scrollBody.scrollOffset=Vector2.zero;
                }));
            }
            window.Add(filters);

            scrollBody = new ScrollView();
            scrollBody.style.flexGrow = 1;
            window.Add(scrollBody);

            backdrop.Add(window);
            root.Add(backdrop);
        }

        public void Open(string tab)
        {
            IsOpen = true;
            backdrop.style.display = DisplayStyle.Flex;
            SwitchTab(string.IsNullOrEmpty(tab) ? "buildings" : tab);
            backdrop.Focus();
        }

        public void Toggle(string tab)
        {
            if (IsOpen && activeTab == tab) Close();
            else Open(tab);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            backdrop.style.display = DisplayStyle.None;
        }

        public void SwitchTab(string tab)
        {
            activeTab = tab == "tech" ? "tech" : "buildings";
            StyleTab(tabBuildingsBtn, activeTab == "buildings");
            StyleTab(tabTechBtn, activeTab == "tech");
            RebuildContent();
        }

        public void RefreshIfOpen()
        {
            if (IsOpen) RebuildContent(false);
        }

        private void RebuildContent(bool force = true)
        {
            GameSimulation city = world.Player.City;
            Stockpile stock = city.Stock;

            string stockSummary = "보유 자원 — 목재 " + stock.Amount("wood")
                + " · 석재 " + stock.Amount("stone")
                + " · 식량 " + stock.Amount("food")
                + " · 철 " + stock.Amount("iron")
                + " · 금화 " + stock.Amount("gold");

            var director = world.Director;
            int apexTier = (director != null && director.Progression != null) ? director.Progression.RacialApexTier : 0;
            int research = director == null ? 0 : director.Civic.CivicResearchTier + director.Civic.MilitaryResearchTier
                + (director.DrillLevel * 1000) + ((director.DrillLeft + 999) / 1000) * 20 + director.Civic.EconomyResearchTier + (director.HarvestResearched ? 1 : 0) + (director.RaceTechnology >= 2 ? 1 : 0) + apexTier * 100;
            if (!force && stockSummary == displayedStock && city.Buildings.Count == displayedBuildings && displayedResearch == research)
                return;
            displayedStock = stockSummary;
            displayedBuildings = city.Buildings.Count;
            displayedResearch = research;
            filters.style.display = activeTab=="buildings" ? DisplayStyle.Flex : DisplayStyle.None;
            for(int i=0;i<filters.childCount;i++) StyleTab((Button)filters[i],category==i);
            scrollBody.Clear();
            if (activeTab == "buildings")
            {
                subtitleLabel.text = stockSummary;
                BuildBuildingsCatalog(city);
            }
            else
            {
                subtitleLabel.text = stockSummary;
                BuildTechnologyCatalog();
            }
        }

        private void BuildBuildingsCatalog(GameSimulation city)
        {
            RacialDoctrineInfo doctrine = KingdomProgressionSystem.GetRacialDoctrine(world.Player.Race.id);
            int syn = (world.Director != null && world.Director.Progression != null) ? world.Director.Progression.RacialSynergyCount : 0;
            var banner = CardBox();
            banner.style.width = Length.Percent(100);
            banner.style.marginBottom = 8;
            banner.style.backgroundColor = new Color(0.11f, 0.18f, 0.21f, 0.96f);
            var bTitle = new Label("[" + world.Player.Race.name + " 고유 건축 교리] " + doctrine.DoctrineTitle + "  (현재 시너지 " + syn + "/3)");
            bTitle.style.fontSize = 15;
            bTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            bTitle.style.color = new Color(1f, 0.88f, 0.48f);
            var bDesc = new Label(doctrine.BuildingSynergySummary);
            bDesc.style.fontSize = 13;
            bDesc.style.color = new Color(0.84f, 0.94f, 0.90f);
            bDesc.style.whiteSpace = WhiteSpace.Normal;
            bDesc.style.marginTop = 3;
            banner.Add(bTitle);
            banner.Add(bDesc);
            scrollBody.Add(banner);

            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.SpaceBetween;

            // 1) Capital Castle overview card + all race-buildable structures
            BuildingDef castleDef = city.Definitions.FindBuilding(world.Player.Race.castle);
            if (castleDef != null && category<=1)
                grid.Add(CreateBuildingCard(city, castleDef, null, false));

            if (config != null && config.buildings != null)
            {
                for (int i = 0; i < config.buildings.Length; i++)
                {
                    BuildingDto dto = config.buildings[i];
                    if (!dto.playerBuildable || !world.CanBuild(dto.id)) continue;
                    int group = dto.id=="sun_garden" || world.Definition.Recipe(dto.id)!=null ? 2 :
                        dto.id=="public_bath" || dto.id=="study_hall" || dto.id=="guild_market" ? 3 : 1;
                    if(category!=0 && category!=group) continue;
                    BuildingDef def = city.Definitions.FindBuilding(dto.id);
                    if (def == null) continue;
                    grid.Add(CreateBuildingCard(city, def, dto, true));
                }
            }
            scrollBody.Add(grid);
        }

        private VisualElement CreateBuildingCard(GameSimulation city, BuildingDef def, BuildingDto dto, bool buildable)
        {
            var card = CardBox();

            var top = Row();
            top.style.alignItems = Align.FlexStart;

            // Illustrated 68x68 pixel art preview box!
            var artFrame = new VisualElement();
            artFrame.style.width = 72;
            artFrame.style.height = 72;
            artFrame.style.marginRight = 12;
            artFrame.style.backgroundColor = new Color(0.05f, 0.09f, 0.11f, 0.96f);
            artFrame.style.borderTopWidth = 1;
            artFrame.style.borderBottomWidth = 1;
            artFrame.style.borderLeftWidth = 1;
            artFrame.style.borderRightWidth = 1;
            Color frameCol = new Color(0.45f, 0.56f, 0.54f);
            artFrame.style.borderTopColor = frameCol;
            artFrame.style.borderBottomColor = frameCol;
            artFrame.style.borderLeftColor = frameCol;
            artFrame.style.borderRightColor = frameCol;
            artFrame.style.alignItems = Align.Center;
            artFrame.style.justifyContent = Justify.Center;

            int hPx = (dto != null && dto.heightPx > 0) ? dto.heightPx : (12 + 6 * def.Size);
            Sprite artSprite = CrownArt.Building(def.Id,CrownArt.Race(world.Player.Race.id),0) ?? previewSprites.Structure(def.Id, def.Size, hPx);
            var artImg = new VisualElement();
            artImg.style.width = 58;
            artImg.style.height = 58;
            if (artSprite != null) artImg.style.backgroundImage = new StyleBackground(artSprite);
            artFrame.Add(artImg);
            top.Add(artFrame);

            var infoCol = new VisualElement();
            infoCol.style.flexGrow = 1;
            infoCol.style.flexShrink = 1;

            int builtCount = 0;
            for (int i = 0; i < city.Buildings.Count; i++)
                if (city.Buildings[i].Def.Id == def.Id) builtCount++;

            string hk = (dto != null && !string.IsNullOrEmpty(dto.hotkey)) ? (" [" + dto.hotkey.ToUpperInvariant() + "]") : "";
            var nameLbl = new Label(def.DisplayName + hk + (builtCount > 0 ? ("  · 보유 " + builtCount + "채") : ""));
            nameLbl.style.fontSize = 16;
            nameLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            nameLbl.style.color = new Color(0.99f, 0.92f, 0.72f);
            infoCol.Add(nameLbl);

            var effectLbl = new Label(DescribeBuildingEffects(city, def, dto));
            effectLbl.style.fontSize = 15;
            effectLbl.style.color = new Color(0.76f, 0.94f, 0.84f);
            effectLbl.style.whiteSpace = WhiteSpace.Normal;
            effectLbl.style.marginTop = 4;
            infoCol.Add(effectLbl);

            if (buildable)
            {
                string costText = GameText.Cost(city.Definitions, def.Cost) + " · 크기 " + def.Size + "×" + def.Size + "칸 · 공사 " + def.BuildSeconds.ToString("0") + "초";
                string lacking;
                bool canAfford = city.Stock.CanAfford(def.Cost, out lacking);
                var costLbl = new Label("필요 자원: " + costText);
                costLbl.style.fontSize = 14;
                costLbl.style.whiteSpace = WhiteSpace.Normal;
                costLbl.style.color = canAfford ? new Color(0.92f, 0.86f, 0.68f) : new Color(1f, 0.56f, 0.48f);
                costLbl.style.marginTop = 4;
                infoCol.Add(costLbl);
            }
            else
            {
                var capitalBadge = new Label("국가 중심 본성 · 일꾼 생산 [T] 및 모든 자원 반납 거점 (함락 시 패배)");
                capitalBadge.style.fontSize = 12;
                capitalBadge.style.color = new Color(0.94f, 0.80f, 0.46f);
                capitalBadge.style.marginTop = 4;
                capitalBadge.style.whiteSpace = WhiteSpace.Normal;
                infoCol.Add(capitalBadge);
            }

            top.Add(infoCol);
            card.Add(top);

            if (buildable)
            {
                string lacking;
                bool affordable = city.Stock.CanAfford(def.Cost, out lacking);
                string bid = def.Id;
                var actionRow = Row();
                actionRow.style.justifyContent = Justify.FlexEnd;
                actionRow.style.marginTop = 8;
                Button placeBtn = MakeActionButton(
                    affordable ? ("지도에 건설 배치" + hk) : ("자원 부족 (" + GameText.ResourceName(city.Definitions, lacking) + ")"),
                    "codex-build-" + bid,
                    () =>
                    {
                        Close();
                        if (onStartBuildingPlacement != null) onStartBuildingPlacement(bid);
                    },
                    affordable);
                placeBtn.style.opacity = affordable ? 1f : 0.55f;
                placeBtn.SetEnabled(affordable);
                actionRow.Add(placeBtn);
                card.Add(actionRow);
            }

            return card;
        }

        private string DescribeBuildingEffects(GameSimulation city, BuildingDef def, BuildingDto dto)
        {
            var lines = new List<string>(3);
            if (def.PopulationCapacity > 0)
                lines.Add("• 인구 수용 한도 +" + def.PopulationCapacity + "명 증가");
            if (def.StorageCapacity > 0)
                lines.Add("• 모든 자원 최대 저장 한도 +" + def.StorageCapacity + " 확장");
            if (def.IsDropOff)
                lines.Add("• 채집한 목재·광석을 즉시 반납하는 물류 거점");
            if (!string.IsNullOrEmpty(def.TrainsUnitId))
            {
                UnitDef u = city.Definitions.FindUnit(def.TrainsUnitId);
                if (u != null) lines.Add("• " + u.DisplayName + " 양성 가능");
            }
            FoodRecipe recipe = world.Definition.Recipe(def.Id);
            if (recipe != null)
            {
                string workerNote = world.Player.Race.automaticLabor
                    ? "일꾼 배치 없이 마법으로 자동 가동"
                    : ("일꾼 " + recipe.minimumWorkers + "~" + recipe.maximumWorkers + "명 배정 시 가동");
                lines.Add("• 식량 생산: " + recipe.seconds.ToString("0.#") + "초마다 식량 +" + recipe.output + " (" + workerNote + ")");
            }
            if (world.Player.Race.id == "human" && recipe != null)
                lines.Add("• 인간 특성: 서로 다른 식량 시설 보유 시 다양성 보너스 +15%");
            else if (world.Player.Race.id == "elf" && recipe != null)
                lines.Add("• 엘프 특성: 숲 인접 +15% · 호수/물 인접 +10% 수확 보너스");

            if (world.Player.Race.id == "human" && (def.Id == "guild_market" || def.Id == "study_hall"))
                lines.Add("• 인간 교리 시너지: 교역 수익 +8% · 학당 병력 사기 안정화");
            else if (world.Player.Race.id == "elf" && (def.Id == "sun_garden" || def.Id == "elf_pool"))
                lines.Add("• 엘프 교리 시너지: 보유마다 아군 원거리·정예 공격력 +8% (최대 +24%)");
            else if (world.Player.Race.id == "druid" && (def.Id == "druid_tree" || def.Id == "public_bath"))
                lines.Add("• 드루이드 교리 시너지: 보유마다 아군 전투 부대 자연 회복 +1.2 HP/초");
            else if (world.Player.Race.id == "zerg" && def.Id == "zerg_nutrient")
                lines.Add("• 저그 교리 시너지: 보유마다 전투 건물 자동 출격 주기 -8% 가속 (최대 -24%)");

            if (lines.Count == 0 && dto != null && !string.IsNullOrEmpty(dto.description))
                lines.Add("• " + dto.description);
            return string.Join("\n", lines.ToArray());
        }

        private void BuildTechnologyCatalog()
        {
            var grid = new VisualElement();
            grid.style.flexShrink = 0;

            DirectorWorldCoordinator dir = world.Director;
            Stockpile stock = world.Player.City.Stock;
            CombatUnitDef eliteDef = dir != null ? dir.Rules.FindCombatUnit(world.Player.Race.id + "_elite") : null;
            string eliteName = eliteDef != null ? eliteDef.DisplayName : "종족 고유 정예";

            // Tech 1: Racial Heritage Agriculture
            bool heritageDone = dir != null && dir.HarvestResearched;
            grid.Add(CreateTechCard(
                "heritage",
                world.HeritageStudy,
                heritageDone ? "연구 완료" : "미연구",
                "종족 농업  ·  수확량 +" + world.HarvestBonusPercent + "%  (생산 한도 적용)",
                "금화 " + IntegratedWorld.HarvestGoldCost + " · 식량 " + IntegratedWorld.HarvestFoodCost,
                heritageDone,
                !heritageDone && stock.Amount("gold") >= IntegratedWorld.HarvestGoldCost && stock.Amount("food") >= IntegratedWorld.HarvestFoodCost));

            // Tech 2: Civil & Production Engineering (Lv 1..3)
            int ecoLv = dir != null ? dir.Civic.EconomyResearchTier : 0;
            int ecoGold = 70 + ecoLv * 35;
            grid.Add(CreateTechCard(
                "economy",
                "토목 · 생산 공학",
                "Lv." + ecoLv + " / 3",
                "단계마다 생산 효율 +6%  ·  현재 +" + (ecoLv * 6) + "%",
                ecoLv >= 3 ? "최고 단계 달성" : ("금화 " + ecoGold + " · 목재 12"),
                ecoLv >= 3,
                ecoLv < 3 && stock.Amount("gold") >= ecoGold && stock.Amount("wood") >= 12));

            // Tech 3: Royal Administration & Granary Welfare (Lv 1..3)
            int civLv = dir != null ? dir.Civic.CivicResearchTier : 0;
            int civGold = 70 + civLv * 35;
            grid.Add(CreateTechCard(
                "civic",
                "왕립 학술 · 시민 복지",
                "Lv." + civLv + " / 3",
                "시민 행복도 +10  ·  최대 100",
                civLv >= 3 ? "최고 단계 달성" : ("금화 " + civGold + " · 석재 8"),
                civLv >= 3,
                civLv < 3 && stock.Amount("gold") >= civGold && stock.Amount("stone") >= 8));

            if (dir != null)
            {
                bool trained = dir.DrillLevel > 0, busy = dir.DrillLeft > 0;
                grid.Add(CreateTechCard("drill","훈련 교범",trained ? "완료" : busy ? "연구 중" : "18초",
                    "모든 병영의 다음 출격부터 병력 등급 +1",
                    busy ? Mathf.CeilToInt(dir.DrillLeft/180f)+"% 남음" : "금화 80",
                    trained, !trained && !busy && stock.Amount("gold")>=80));
            }
            // Tech 4: Military Metallurgy & Field Arsenal (Lv 1..3)
            int milLv = dir != null ? dir.Civic.MilitaryResearchTier : 0;
            int milGold = 75 + milLv * 35;
            grid.Add(CreateTechCard(
                "military",
                "군수 제련 · 병기학",
                "Lv." + milLv + " / 3",
                "출격 등급 +1  ·  아군 사기 +15  ·  체력 25 회복",
                milLv >= 3 ? "최고 단계 달성" : ("금화 " + milGold + " · 철 12"),
                milLv >= 3,
                milLv < 3 && stock.Amount("gold") >= milGold && stock.Amount("iron") >= 12));

            // Tech 5: Royal Elite Military Doctrine
            bool eliteDone = dir != null && dir.RaceTechnology >= 2;
            grid.Add(CreateTechCard(
                "elite",
                eliteName + " 소집",
                eliteDone ? "해금 완료" : "미해금",
                eliteDef == null ? "정예 병종 소집 해금" : eliteDef.TraitTitle + "  ·  " + eliteDef.TraitDescription,
                "금화 " + IntegratedWorld.EliteUnlockGoldCost + " · 철 " + IntegratedWorld.EliteUnlockIronCost,
                eliteDone,
                !eliteDone && stock.Amount("gold") >= IntegratedWorld.EliteUnlockGoldCost && stock.Amount("iron") >= IntegratedWorld.EliteUnlockIronCost));

            // Tech 6: Race-Exclusive Apex Doctrine (Lv 0..2)
            if (dir != null && dir.Progression != null)
            {
                RacialDoctrineInfo doctrine = KingdomProgressionSystem.GetRacialDoctrine(world.Player.Race.id);
                int apexLv = dir.Progression.RacialApexTier;
                bool prereq = dir.RaceTechnology > 0
                    || dir.Civic.EconomyResearchTier > 0
                    || dir.Civic.MilitaryResearchTier > 0
                    || dir.Civic.CivicResearchTier > 0;
                int aGold, aIron, aSecAmt;
                string aSecRes;
                dir.Progression.GetNextRacialApexCost(out aGold, out aIron, out aSecAmt, out aSecRes);
                string secLabel = aSecRes == "stone" ? "석재" : "목재";
                string apexCost = apexLv >= KingdomProgressionSystem.MaxRacialApexTier
                    ? "최고 단계 달성"
                    : (!prereq ? "선행 조건: 기초 기술 1종 연구 필요" : ("금화 " + aGold + " · 철 " + aIron + " · " + secLabel + " " + aSecAmt));
                bool apexAfford = apexLv < KingdomProgressionSystem.MaxRacialApexTier
                    && prereq
                    && stock.Amount("gold") >= aGold
                    && stock.Amount("iron") >= aIron
                    && stock.Amount(aSecRes) >= aSecAmt;
                grid.Add(CreateTechCard(
                    "racial_apex",
                    "[" + world.Player.Race.name + " 고유 정점] " + doctrine.ApexTechName,
                    "Lv." + apexLv + " / " + KingdomProgressionSystem.MaxRacialApexTier,
                    doctrine.ApexTechEffectSummary + " (" + doctrine.MilitaryIdentitySummary + ")",
                    apexCost,
                    apexLv >= KingdomProgressionSystem.MaxRacialApexTier,
                    apexAfford));
            }

            scrollBody.Add(grid);
        }

        private VisualElement CreateTechCard(string techId, string title, string badge, string effect, string costText, bool maxed, bool affordable)
        {
            var card = CardBox();
            card.style.width = Length.Percent(100);
            card.style.marginBottom = 7;
            card.style.flexShrink = 0;
            var top = Row();
            top.style.alignItems = Align.Center;

            var iconBox = new VisualElement();
            iconBox.style.width = 56;
            iconBox.style.height = 56;
            iconBox.style.flexShrink = 0;
            iconBox.style.marginRight = 12;
            iconBox.style.backgroundColor = new Color(0.05f, 0.09f, 0.12f, 0.96f);
            iconBox.style.alignItems = Align.Center;
            iconBox.style.justifyContent = Justify.Center;
            iconBox.style.borderTopWidth = 1;
            iconBox.style.borderBottomWidth = 1;
            iconBox.style.borderLeftWidth = 1;
            iconBox.style.borderRightWidth = 1;
            Color bCol = maxed ? new Color(0.95f, 0.80f, 0.36f) : new Color(0.42f, 0.58f, 0.62f);
            iconBox.style.borderTopColor = bCol;
            iconBox.style.borderBottomColor = bCol;
            iconBox.style.borderLeftColor = bCol;
            iconBox.style.borderRightColor = bCol;

            Texture2D tex;
            if (techIcons.TryGetValue(techId, out tex) && tex != null)
            {
                var img = new VisualElement();
                img.style.width = 44;
                img.style.height = 44;
                img.style.backgroundImage = new StyleBackground(tex);
                iconBox.Add(img);
            }
            if (techId=="drill") iconBox.Add(new Image { sprite = CrownArt.Command(14), style = { width=44,height=44 } });
            top.Add(iconBox);

            var info = new VisualElement();
            info.style.flexGrow = 1;
            info.style.flexShrink = 1;

            var header = Row();
            header.style.flexWrap = Wrap.Wrap;
            var titleLbl = new Label(title);
            titleLbl.style.fontSize = 17;
            titleLbl.style.flexShrink = 1;
            titleLbl.style.whiteSpace = WhiteSpace.Normal;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLbl.style.color = new Color(0.99f, 0.93f, 0.75f);
            var badgeLbl = new Label(badge);
            badgeLbl.style.marginLeft = 12;
            badgeLbl.style.fontSize = 14;
            badgeLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            badgeLbl.style.color = maxed ? new Color(0.98f, 0.84f, 0.40f) : new Color(0.68f, 0.88f, 0.94f);
            header.Add(titleLbl);
            header.Add(badgeLbl);
            info.Add(header);

            var effLbl = new Label(effect);
            effLbl.style.fontSize = 15;
            effLbl.style.color = new Color(0.78f, 0.93f, 0.86f);
            effLbl.style.whiteSpace = WhiteSpace.Normal;
            effLbl.style.marginTop = 4;
            info.Add(effLbl);

            var costLbl = new Label(maxed ? "" : costText);
            costLbl.style.fontSize = 15;
            costLbl.style.width = 175;
            costLbl.style.unityTextAlign = TextAnchor.MiddleRight;
            costLbl.style.marginRight = 16;
            costLbl.style.whiteSpace = WhiteSpace.Normal;
            costLbl.style.color = maxed ? new Color(0.76f, 0.84f, 0.76f)
                : affordable ? new Color(0.95f, 0.87f, 0.65f) : new Color(1f, 0.56f, 0.48f);
            top.Add(info);
            top.Add(costLbl);
            card.Add(top);
            string tid = techId;
            Button btn = MakeActionButton(
                maxed ? "연구 완료" : badge == "연구 중" ? "진행 중" : affordable ? "연구 시작" : "자원 부족",
                "codex-research-" + tid,
                () =>
                {
                    if (maxed) return;
                    string msg;
                    bool ok = world.TryResearchTechnology(tid, out msg);
                    if (onNotify != null) onNotify(msg, !ok);
                    RebuildContent();
                },
                !maxed && affordable);
            btn.style.opacity = maxed ? 0.65f : (affordable ? 1f : 0.55f);
            btn.SetEnabled(!maxed && affordable);
            btn.style.width = 110;
            btn.style.flexShrink = 0;
            top.Add(btn);

            return card;
        }

        private Texture2D CreateTechPixelIcon(int primaryRgb, int accentRgb, int motif)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[16 * 16];
            Color32 c1 = Rgb(primaryRgb);
            Color32 c2 = Rgb(accentRgb);
            Color32 dark = Rgb(0x162228);

            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    px[y * 16 + x] = (x == 0 || y == 0 || x == 15 || y == 15) ? dark : new Color32(0, 0, 0, 0);

            if (motif == 1) // Wheat & scroll
            {
                Fill(px, 4, 3, 2, 10, c2);
                Fill(px, 3, 8, 5, 2, c1);
                Fill(px, 3, 11, 5, 2, c1);
                Fill(px, 9, 4, 4, 8, c1);
            }
            else if (motif == 2) // Engineering gear & hammer
            {
                Fill(px, 4, 4, 8, 8, c2);
                Fill(px, 6, 6, 4, 4, dark);
                Fill(px, 7, 2, 2, 12, c1);
                Fill(px, 2, 7, 12, 2, c1);
            }
            else if (motif == 3) // Civic scales & scroll
            {
                Fill(px, 7, 3, 2, 10, c2);
                Fill(px, 3, 10, 10, 2, c2);
                Fill(px, 2, 6, 4, 3, c1);
                Fill(px, 10, 6, 4, 3, c1);
            }
            else if (motif == 4) // Military anvil & sword
            {
                Fill(px, 3, 3, 10, 4, c2);
                Fill(px, 5, 7, 6, 2, c2);
                Fill(px, 7, 8, 2, 6, c1);
            }
            else // Elite royal crest star
            {
                Fill(px, 7, 2, 2, 12, c2);
                Fill(px, 2, 7, 12, 2, c2);
                Fill(px, 5, 5, 6, 6, c1);
            }

            tex.SetPixels32(px);
            tex.Apply();
            ownedIcons.Add(tex);
            return tex;
        }

        private static Color32 Rgb(int hex)
        {
            return new Color32((byte)((hex >> 16) & 0xff), (byte)((hex >> 8) & 0xff), (byte)(hex & 0xff), 255);
        }

        private static void Fill(Color32[] px, int x, int y, int w, int h, Color32 col)
        {
            for (int j = y; j < y + h && j < 16; j++)
                for (int i = x; i < x + w && i < 16; i++)
                    if (i >= 0 && j >= 0) px[j * 16 + i] = col;
        }

        private static VisualElement CardBox()
        {
            var c = new VisualElement();
            c.style.width = Length.Percent(49);
            c.style.marginBottom = 10;
            c.style.paddingLeft = 12;
            c.style.paddingRight = 12;
            c.style.paddingTop = 10;
            c.style.paddingBottom = 10;
            c.style.backgroundColor = new Color(0.11f, 0.18f, 0.21f, 0.96f);
            c.style.borderTopWidth = 1;
            c.style.borderBottomWidth = 2;
            c.style.borderLeftWidth = 1;
            c.style.borderRightWidth = 1;
            Color edge = new Color(0.35f, 0.48f, 0.50f);
            c.style.borderTopColor = edge;
            c.style.borderBottomColor = new Color(0.68f, 0.58f, 0.36f);
            c.style.borderLeftColor = edge;
            c.style.borderRightColor = edge;
            return c;
        }

        private static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            return r;
        }

        private static Button MakeTabButton(string text, string name, Action onClick)
        {
            var b = new Button(onClick) { text = text, name = name };
            b.style.minHeight = 32;
            b.style.marginRight = 6;
            b.style.paddingLeft = 12;
            b.style.paddingRight = 12;
            b.style.fontSize = 14;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            StyleTab(b, false);
            return b;
        }

        private static void StyleTab(Button b, bool active)
        {
            b.style.backgroundColor = active ? new Color(0.93f, 0.79f, 0.44f) : new Color(0.15f, 0.24f, 0.27f);
            b.style.color = active ? new Color(0.14f, 0.10f, 0.06f) : new Color(0.95f, 0.93f, 0.86f);
            b.style.borderBottomWidth = 2;
            b.style.borderBottomColor = active ? new Color(1f, 0.93f, 0.70f) : new Color(0.35f, 0.46f, 0.48f);
        }

        private static Button MakeActionButton(string text, string name, Action onClick, bool highlight)
        {
            var b = new Button(onClick) { text = text, name = name };
            b.style.minHeight = 34;
            b.style.paddingLeft = 12;
            b.style.paddingRight = 12;
            b.style.fontSize = 15;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.backgroundColor = highlight ? new Color(0.88f, 0.74f, 0.40f) : new Color(0.18f, 0.28f, 0.31f);
            b.style.color = highlight ? new Color(0.13f, 0.09f, 0.05f) : new Color(0.95f, 0.93f, 0.86f);
            return b;
        }

        public void Dispose()
        {
            previewSprites.Dispose();
            for (int i = 0; i < ownedIcons.Count; i++)
                if (ownedIcons[i] != null) UnityEngine.Object.Destroy(ownedIcons[i]);
            ownedIcons.Clear();
        }
    }
}
