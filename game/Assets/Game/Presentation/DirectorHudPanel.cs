using System;
using System.Collections.Generic;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    internal enum PendingTacticalTool
    {
        None = 0,
        CaptureZone = 1,
        DefendPost = 2,
        SetAttackZone = 3,
        BuildBarracks = 4,
        BuildOutpost = 5
    }

    internal sealed class DirectorHudActions
    {
        public Action<HeroSkillKind> CastHeroSkill;
        public Action InteractOrRetreatBoss;
        public Action RecruitSoldier;
        public Action RecruitRanged;
        public Action RecruitSpecialist;
        public Action SelectAllSoldiers;
        public Action<PendingTacticalTool> BeginTacticalTool;
        public Action OrderRestAndSupply;
        public Action ToggleDefaultStance;
        public Action ToggleGlobalAutoSpawn, OpenDefence;
        public Action<CombatUnitRole> SetSelectedSpawnerRole;
        public Action UpgradeSelectedSpawner;
        public Action ToggleSelectedSpawnerAuto;
        public Action UpgradeSelectedCombatUnit;
        public Action<CombatSpecialization> SpecializeSelectedCombatUnit;
        public Action ToggleSelectedCombatUnitStance;
        public Action ToggleUnitControl;
    }

    // Clean, non-overlapping warm wood & parchment pixel HUD extension for R06.
    internal sealed class DirectorHudPanel : IDisposable
    {
        private static readonly Color InkText = new Color(0.17f, 0.11f, 0.07f);
        private static readonly Color SubtleInk = new Color(0.36f, 0.25f, 0.16f);

        private readonly List<Texture2D> ownedTextures = new List<Texture2D>();
        private readonly Texture2D texPanel;
        private readonly Texture2D texDarkPill;
        private readonly Texture2D texBtn;
        private readonly Texture2D texBtnActive;
        private readonly Texture2D texPillWarn;

        private readonly Label statusPill;
        private readonly Button defence;
        private int shownStage=-1,shownTime=-1,shownHp=-1;
        private bool shownActive;
        private readonly VisualElement dockPanel;
        internal bool ExpandOrders;
        private readonly Label dockHeader;
        private readonly Image seal;
        private readonly VisualElement heroButtonRow;
        private readonly VisualElement tacticalButtonRow;

        private readonly Button btnSkillBanner;
        private readonly Button btnSkillSlash;
        private readonly Button btnSkillRain;
        private readonly Button btnSkillThunder;
        private readonly Button btnHeroInteract;

        private readonly Button btnRecruit;
        private readonly Button btnRecruitRanged;
        private readonly Button btnSpecialist;
        private readonly Button btnSelectAll;
        private readonly Button btnOrderCapture;
        private readonly Button btnOrderDefend;
        private readonly Button btnOrderRest;
        private readonly Button btnDefaultStance;
        private readonly Button btnSetAttackZone;
        private readonly Button btnBuildBarracks;
        private readonly Button btnBuildOutpost;
        private readonly Button btnGlobalAutoSpawn;
        private readonly VisualElement bloodSpawnerRow;

        private readonly VisualElement unitCardPanel;
        private readonly Label unitCardTitle;
        private readonly Label unitCardBadge;
        private readonly Label unitCardTrait;
        private readonly Label unitCardDetail;
        private readonly Button btnUnitUpgrade;
        private readonly Button btnUnitStance;
        private readonly Button btnUnitControl;
        private readonly VisualElement specRow;
        private readonly Button btnSpecBulwark;
        private readonly Button btnSpecDeadeye;
        private readonly Button btnSpecSwift;

        public DirectorHudPanel(VisualElement root, DirectorHudActions actions)
        {
            texPanel = OwnTex(CreateNineSlice(16, 0x0b0c12, 0xc8a252, 0x6e5226, 0xefe3c6));
            texDarkPill = OwnTex(CreateNineSlice(16, 0x0a0b12, 0xc8a252, 0x5c4620, 0x141724));
            texBtn = OwnTex(CreateNineSlice(12, 0x0b0c12, 0xc8a252, 0x4a381d, 0x1c2030));
            texBtnActive = OwnTex(CreateNineSlice(12, 0x2c1b0a, 0xfff2b8, 0x8f6620, 0xdcb052));
            texPillWarn = OwnTex(CreateNineSlice(12, 0x220a0a, 0xe87b60, 0x7c241c, 0x3b1314));

            // 1. Climate & Civic Vitality Pill inside realm-actions-bar
            statusPill = new Label { name = "director-status-pill" };
            statusPill.style.marginLeft = 8;
            statusPill.style.height = 38;
            statusPill.style.paddingLeft = 12;
            statusPill.style.paddingRight = 12;
            statusPill.style.unityTextAlign = TextAnchor.MiddleCenter;
            statusPill.style.unityFontStyleAndWeight = FontStyle.Bold;
            statusPill.style.fontSize = 13;
            statusPill.style.color = new Color(0.95f, 0.90f, 0.78f);
            statusPill.style.flexShrink = 0;
            statusPill.style.whiteSpace = WhiteSpace.NoWrap;
            ApplyNineSlice(statusPill, texDarkPill, 5);
            VisualElement realmBar = root.Q("realm-actions-bar");
            if (realmBar != null) realmBar.Add(statusPill);
            else root.Add(statusPill);
            defence = new Button(()=>actions.OpenDefence?.Invoke())
            {
                name="keep-watch",tooltip="영웅 배치와 본성 수리 [F5]"
            };
            defence.style.marginLeft=8;
            defence.style.marginTop=defence.style.marginBottom=0;
            defence.style.height=38;
            defence.style.fontSize=14;
            defence.style.unityFontStyleAndWeight=FontStyle.Bold;
            defence.style.paddingLeft=defence.style.paddingRight=12;
            defence.style.flexShrink=0;
            (realmBar ?? root).Add(defence);

            // 2. Contextual Bottom-Center Dock (fits cleanly between selection-panel [344px] and build-panel [236px])
            dockPanel = new VisualElement { name = "director-command-dock" };
            dockPanel.style.position = Position.Absolute;
            dockPanel.style.left = 354;
            dockPanel.style.right = 12;
            dockPanel.style.bottom = 106;
            dockPanel.style.paddingLeft = 10;
            dockPanel.style.paddingRight = 10;
            dockPanel.style.paddingTop = 6;
            dockPanel.style.paddingBottom = 7;
            dockPanel.style.backgroundColor = new Color(.058f, .064f, .098f, .96f);
            dockPanel.style.borderTopWidth = 2;
            dockPanel.style.borderBottomWidth = 2;
            dockPanel.style.borderLeftWidth = 2;
            dockPanel.style.borderRightWidth = 2;
            var brassGold = new Color(.78f, .63f, .32f, .94f);
            dockPanel.style.borderTopColor = brassGold;
            dockPanel.style.borderBottomColor = new Color(.48f, .36f, .20f, .90f);
            dockPanel.style.borderLeftColor = brassGold;
            dockPanel.style.borderRightColor = brassGold;
            dockPanel.style.borderTopLeftRadius = 4;
            dockPanel.style.borderTopRightRadius = 4;
            dockPanel.style.borderBottomLeftRadius = 4;
            dockPanel.style.borderBottomRightRadius = 4;

            dockHeader = new Label { name = "director-dock-header" };
            dockHeader.style.fontSize = 15;
            dockHeader.style.color = new Color(.97f,.91f,.74f);
            dockHeader.style.unityFontStyleAndWeight = FontStyle.Bold;
            dockHeader.style.marginBottom = 4;
            dockHeader.style.unityTextAlign = TextAnchor.MiddleCenter;
            PrototypeHud.ApplyNineSlice(dockPanel, Resources.Load<Texture2D>("CrownFrame"), 21);
            dockPanel.style.paddingTop = 10;
            dockPanel.style.paddingBottom = 11;
            var titleStrip = Row();
            titleStrip.style.justifyContent = Justify.Center;
            seal = new Image { pickingMode = PickingMode.Ignore };
            seal.style.width = 24;
            seal.style.height = 24;
            seal.style.marginRight = 6;
            seal.style.marginBottom = 4;
            titleStrip.Add(seal);
            titleStrip.Add(dockHeader);
            dockPanel.Add(titleStrip);

            heroButtonRow = Row();
            heroButtonRow.style.justifyContent = Justify.Center;
            btnSkillBanner = MakeButton("왕의 깃발 [Q]", "hero-skill-banner", delegate { actions.CastHeroSkill(HeroSkillKind.RallyBanner); });
            btnSkillSlash = MakeButton("돌풍 베기 [W]", "hero-skill-slash", delegate { actions.CastHeroSkill(HeroSkillKind.TempestSlash); });
            btnSkillRain = MakeButton("청우의 기도 [E]", "hero-skill-rain", delegate { actions.CastHeroSkill(HeroSkillKind.RainPrayer); });
            btnSkillThunder = MakeButton("뇌광 각인 [R]", "hero-skill-thunder", delegate { actions.CastHeroSkill(HeroSkillKind.ThunderSeal); });
            btnHeroInteract = MakeButton("탐험·토벌 [F]", "hero-interact", actions.InteractOrRetreatBoss);
            heroButtonRow.Add(btnSkillBanner);
            heroButtonRow.Add(btnSkillSlash);
            heroButtonRow.Add(btnSkillRain);
            heroButtonRow.Add(btnSkillThunder);
            heroButtonRow.Add(btnHeroInteract);
            dockPanel.Add(heroButtonRow);

            tacticalButtonRow = Row();
            tacticalButtonRow.style.flexWrap = Wrap.Wrap;
            tacticalButtonRow.style.justifyContent = Justify.Center;
            btnRecruit = MakeButton("근접 소집 [G]", "tac-recruit", actions.RecruitSoldier);
            btnRecruitRanged = MakeButton("원거리 소집 [Y]", "tac-recruit-ranged", actions.RecruitRanged);
            btnSpecialist = MakeButton("정예 해금 [U]", "tac-recruit-specialist", actions.RecruitSpecialist);
            btnSelectAll = MakeButton("전군 [F]", "tac-select-all", actions.SelectAllSoldiers);
            btnOrderCapture = MakeButton("점령·어택땅 [Q]", "tac-order-capture", delegate { actions.BeginTacticalTool(PendingTacticalTool.CaptureZone); });
            btnOrderDefend = MakeButton("진지 방어 [R]", "tac-order-defend", delegate { actions.BeginTacticalTool(PendingTacticalTool.DefendPost); });
            btnOrderRest = MakeButton("휴식·보급 [B]", "tac-order-rest", actions.OrderRestAndSupply);
            btnDefaultStance = MakeButton("태세: 신중 후퇴", "tac-toggle-stance", actions.ToggleDefaultStance);
            tacticalButtonRow.Add(btnRecruit);
            tacticalButtonRow.Add(btnRecruitRanged);
            tacticalButtonRow.Add(btnSpecialist);
            tacticalButtonRow.Add(btnSelectAll);
            tacticalButtonRow.Add(btnOrderCapture);
            tacticalButtonRow.Add(btnOrderDefend);

            dockPanel.Add(tacticalButtonRow);

            bloodSpawnerRow = Row();
            bloodSpawnerRow.style.flexWrap = Wrap.Wrap;
            bloodSpawnerRow.style.justifyContent = Justify.Center;
            bloodSpawnerRow.style.marginTop = 4;
            bloodSpawnerRow.style.paddingTop = 4;
            bloodSpawnerRow.style.borderTopWidth = 1;
            bloodSpawnerRow.style.borderTopColor = new Color(.84f, .68f, .40f, .42f);
            btnSetAttackZone = MakeButton("공격 구역 지정 [N]", "blood-set-zone", delegate { actions.BeginTacticalTool(PendingTacticalTool.SetAttackZone); });
            btnBuildBarracks = MakeButton("전선 병영 건설", "blood-build-barracks", delegate { actions.BeginTacticalTool(PendingTacticalTool.BuildBarracks); });
            btnBuildOutpost = MakeButton("궁병 막사 건설", "blood-build-outpost", delegate { actions.BeginTacticalTool(PendingTacticalTool.BuildOutpost); });
            btnGlobalAutoSpawn = MakeButton("자동 출격: 켜짐", "blood-toggle-auto", delegate { if (actions.ToggleGlobalAutoSpawn != null) actions.ToggleGlobalAutoSpawn(); });
            btnSetAttackZone.tooltip = "전투 건물에서 주기적으로 생성된 병력이 집결해 공격할 구역을 지도에 클릭하여 지정합니다 (블러드 방식).";
            btnBuildBarracks.tooltip = "목재 60·석재 30·금 80: 10초마다 근거리 전열 병사를 자동 생성해 공격 구역으로 출격시킵니다.";
            btnBuildOutpost.tooltip = "목재 70·석재 25·금 95: 11초마다 원거리 병사를 자동 생성해 공격 구역으로 출격시킵니다.";
            bloodSpawnerRow.Add(btnOrderRest);
            bloodSpawnerRow.Add(btnDefaultStance);
            bloodSpawnerRow.Add(btnSetAttackZone);
            bloodSpawnerRow.Add(btnBuildBarracks);
            bloodSpawnerRow.Add(btnBuildOutpost);
            bloodSpawnerRow.Add(btnGlobalAutoSpawn);
            dockPanel.Add(bloodSpawnerRow);
            root.Add(dockPanel);

            // 3. Left-Bottom Combat Unit Status, Multi-Resource Upgrade & Specialization Card
            unitCardPanel = new VisualElement { name = "director-unit-card" };
            unitCardPanel.style.position = Position.Absolute;
            unitCardPanel.style.left = 8;
            unitCardPanel.style.bottom = 8;
            unitCardPanel.style.width = 340;
            unitCardPanel.style.paddingLeft = 10;
            unitCardPanel.style.paddingRight = 10;
            unitCardPanel.style.paddingTop = 8;
            unitCardPanel.style.paddingBottom = 8;
            unitCardPanel.style.display = DisplayStyle.None;
            ApplyNineSlice(unitCardPanel, texPanel, 5);

            var cardHeader = Row();
            cardHeader.style.justifyContent = Justify.SpaceBetween;
            unitCardTitle = new Label();
            unitCardTitle.style.fontSize = 15;
            unitCardTitle.style.color = InkText;
            unitCardTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            unitCardBadge = new Label();
            unitCardBadge.style.fontSize = 12;
            unitCardBadge.style.color = InkText;
            unitCardBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            unitCardBadge.style.backgroundColor = new Color(0.95f, 0.78f, 0.34f);
            unitCardBadge.style.paddingLeft = 6;
            unitCardBadge.style.paddingRight = 6;
            unitCardBadge.style.paddingTop = 2;
            unitCardBadge.style.paddingBottom = 2;
            cardHeader.Add(unitCardTitle);
            cardHeader.Add(unitCardBadge);
            unitCardPanel.Add(cardHeader);

            unitCardTrait = new Label { name = "unit-card-trait" };
            unitCardTrait.style.fontSize = 14;
            unitCardTrait.style.color = new Color(0.14f, 0.34f, 0.24f);
            unitCardTrait.style.unityFontStyleAndWeight = FontStyle.Bold;
            unitCardTrait.style.whiteSpace = WhiteSpace.Normal;
            unitCardTrait.style.marginTop = 3;
            unitCardPanel.Add(unitCardTrait);

            unitCardDetail = new Label();
            unitCardDetail.style.fontSize = 14;
            unitCardDetail.style.color = SubtleInk;
            unitCardDetail.style.whiteSpace = WhiteSpace.Normal;
            unitCardDetail.style.marginTop = 3;
            unitCardPanel.Add(unitCardDetail);

            var cardActions = Row();
            cardActions.style.marginTop = 6;
            cardActions.style.flexWrap = Wrap.Wrap;
            btnUnitUpgrade = MakeCompactCardButton("장비 강화", "unit-upgrade-btn", actions.UpgradeSelectedCombatUnit);
            btnUnitStance = MakeCompactCardButton("태세 전환", "unit-stance-btn", actions.ToggleSelectedCombatUnitStance);
            cardActions.Add(btnUnitUpgrade);
            cardActions.Add(btnUnitStance);
            btnUnitControl = MakeCompactCardButton("직접 지휘", "unit-control", actions.ToggleUnitControl);
            btnUnitControl.tooltip = "직접 지휘하는 부대는 자동 출병에서 제외됩니다. 편제 복귀 후 다음 출병부터 다시 합류합니다.";
            cardActions.Add(btnUnitControl);
            unitCardPanel.Add(cardActions);

            specRow = Row();
            specRow.style.marginTop = 4;
            specRow.style.flexWrap = Wrap.Wrap;
            btnSpecBulwark = MakeCompactCardButton("방벽 개조", "unit-spec-bulwark", delegate { if (actions.SpecializeSelectedCombatUnit != null) actions.SpecializeSelectedCombatUnit(CombatSpecialization.BulwarkArmor); });
            btnSpecDeadeye = MakeCompactCardButton("화력 개조", "unit-spec-deadeye", delegate { if (actions.SpecializeSelectedCombatUnit != null) actions.SpecializeSelectedCombatUnit(CombatSpecialization.DeadeyeWeapons); });
            btnSpecSwift = MakeCompactCardButton("기동 개조", "unit-spec-swift", delegate { if (actions.SpecializeSelectedCombatUnit != null) actions.SpecializeSelectedCombatUnit(CombatSpecialization.SwiftVanguard); });
            btnSpecBulwark.tooltip = "중장갑 방벽 개조 (철 18·석재 10·금 35): 최대 체력 +45, 방어 +4, 원거리 피격 -25%";
            btnSpecDeadeye.tooltip = "화력·관통 개조 (철 16·목재 14·금 40): 공격 +7, 원거리 사거리 +1칸 / 근접 방어관통 35%, 공속 상승";
            btnSpecSwift.tooltip = "기동·군량 개조 (식량 22·목재 12·금 30): 이동 +0.65, 휴대 식량 +18, 식량 소모 -35%, 점령 가속";
            specRow.Add(btnSpecBulwark);
            specRow.Add(btnSpecDeadeye);
            specRow.Add(btnSpecSwift);
            unitCardPanel.Add(specRow);
            root.Add(unitCardPanel);
        }

        public void Refresh(
            IntegratedWorld world,
            PlayCameraMode cameraMode,
            PendingTacticalTool activeTool,
            int selectedCombatUnitId,
            int selectedSquadCount,
            bool standardSelectionActive,
            bool modalOpen)
        {
            if (world == null || !world.HasDirector)
            {
                dockPanel.style.display = DisplayStyle.None;
                unitCardPanel.style.display = DisplayStyle.None;
                statusPill.style.display = DisplayStyle.None;
                defence.style.display=DisplayStyle.None;
                return;
            }

            DirectorWorldCoordinator dir = world.Director;
            statusPill.style.display = DisplayStyle.Flex;
            bool famineWarning = dir.Civic.CurrentFamineStage >= FamineStage.Rationing;
            ApplyNineSlice(statusPill, famineWarning ? texPillWarn : texDarkPill, 5);
            statusPill.style.color = famineWarning ? new Color(1f, 0.84f, 0.76f) : new Color(0.95f, 0.90f, 0.78f);
            string pillText = WorldChemistrySystem.PhaseShortLabel(dir.Chemistry.CurrentPhase)
                + " · " + WorldChemistrySystem.WeatherShortLabel(dir.Chemistry.CurrentWeather)
                + " · 민심 " + Mathf.RoundToInt((float)dir.Civic.Happiness)
                + " · " + CivicVitalityAndMinisterSystem.FamineShortLabel(dir.Civic.CurrentFamineStage);
            var wave=dir.Tribulation;
            var keep=dir.Keep;
            defence.style.display=keep==null?DisplayStyle.None:DisplayStyle.Flex;
            int phase=wave.IsWaveActive ? wave.LivingCount : Mathf.CeilToInt((float)wave.CountdownSeconds);
            if(keep!=null && (shownStage!=wave.Stage || shownTime!=phase || shownHp!=keep.Durability || shownActive!=wave.IsWaveActive))
            {
                shownStage=wave.Stage; shownTime=phase; shownHp=keep.Durability; shownActive=wave.IsWaveActive;
                bool urgent=shownActive || phase<=15 || shownHp*3<=keep.MaxDurability;
                ApplyNineSlice(defence,urgent?texPillWarn:texDarkPill,5);
                defence.style.color=urgent?new Color(1f,.80f,.66f):new Color(.96f,.84f,.52f);
                string hint=shownActive?"적 "+phase+"기":(phase<60?phase+"초":(phase/60)+"분 "+(phase%60).ToString("00")+"초");
                defence.text=shownStage+"차 "+(wave.BossWave?"보스":"습격")+"  "+hint+"  ·  본성 "+shownHp+"  [F5]";
            }
            SetText(statusPill, pillText);

            if (modalOpen)
            {
                dockPanel.style.display = DisplayStyle.None;
                unitCardPanel.style.display = DisplayStyle.None;
                return;
            }

            dockPanel.style.display = ExpandOrders ? DisplayStyle.Flex : DisplayStyle.None;
            dockPanel.style.left = selectedCombatUnitId != 0 || standardSelectionActive ? 354 : 12;
            if (seal.sprite == null) seal.sprite = CrownArt.Icon(8 + CrownArt.Race(world.Player.Race.id));
            bool isHeroView = cameraMode == PlayCameraMode.HeroFollow;
            heroButtonRow.style.display = isHeroView ? DisplayStyle.Flex : DisplayStyle.None;
            tacticalButtonRow.style.display = isHeroView ? DisplayStyle.None : DisplayStyle.Flex;
            bloodSpawnerRow.style.display = isHeroView ? DisplayStyle.None : DisplayStyle.Flex;

            if (isHeroView)
            {
                HeroExpeditionSystem h = dir.Hero;
                string relicName = h.EquippedRelic != null ? h.EquippedRelic.DisplayName : "없음";
                string status = h.IsRecovering
                    ? ("주인공 본성 회복 중 (" + Mathf.CeilToInt((float)h.RecoverySeconds) + "초)")
                    : ("주인공 Lv." + h.Level + " · 체력 " + h.Hp + "/" + h.EffectiveMaxHp
                        + " · 마나 " + Mathf.FloorToInt((float)h.Mana) + "/" + Mathf.FloorToInt((float)h.MaxMana)
                        + " · 활력 " + Mathf.FloorToInt((float)h.Stamina)
                        + " · 무구: " + relicName);
                SetText(dockHeader, status);

                UpdateSkillButton(btnSkillBanner, "왕의 깃발 [Q]", h.SkillCooldownRemaining(HeroSkillKind.RallyBanner), !h.IsRecovering && h.Mana >= 20);
                UpdateSkillButton(btnSkillSlash, "돌풍 베기 [W]", h.SkillCooldownRemaining(HeroSkillKind.TempestSlash), !h.IsRecovering && h.Mana >= 15 && h.Stamina >= 25);
                UpdateSkillButton(btnSkillRain, "청우의 기도 [E]", h.SkillCooldownRemaining(HeroSkillKind.RainPrayer), !h.IsRecovering && h.Mana >= 30);
                UpdateSkillButton(btnSkillThunder, "뇌광 각인 [R]", h.SkillCooldownRemaining(HeroSkillKind.ThunderSeal), !h.IsRecovering && h.Mana >= 35);

                if (h.ActiveBossLandmarkId != 0)
                {
                    FieldLandmarkState boss = h.FindLandmark(h.ActiveBossLandmarkId);
                    string bLabel = boss != null ? ("보스 후퇴 (" + boss.BossHp + "HP)") : "보스전 후퇴";
                    SetText(btnHeroInteract, bLabel);
                    StyleButton(btnHeroInteract, true);
                    btnHeroInteract.style.opacity = 1f;
                }
                else
                {
                    FieldLandmarkState near = h.FindNearestInteractableLandmark(4);
                    if (near != null)
                    {
                        SetText(btnHeroInteract, near.Def.DisplayName + " [F]");
                        StyleButton(btnHeroInteract, true);
                        btnHeroInteract.style.opacity = 1f;
                    }
                    else
                    {
                        SetText(btnHeroInteract, "유적·보스 탐색 [F]");
                        StyleButton(btnHeroInteract, false);
                        btnHeroInteract.style.opacity = 0.72f;
                    }
                }
            }
            else
            {
                int ownedCount = 0;
                int hostiles = 0;
                IList<CombatUnit> all = dir.Tactical.Units;
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].FactionIndex == world.PlayerIndex) ownedCount++;
                    else hostiles++;
                }
                int ownedZones = 0;
                IList<CaptureZoneState> zones = dir.Tactical.Zones;
                for (int i = 0; i < zones.Count; i++)
                    if (zones[i].OwnerFaction == world.PlayerIndex) ownedZones++;

                string toolHint = activeTool == PendingTacticalTool.CaptureZone ? " · [좌클릭: 점령 목표 지정]"
                    : activeTool == PendingTacticalTool.DefendPost ? " · [좌클릭: 방어 진지 지정]"
                    : activeTool == PendingTacticalTool.SetAttackZone ? " · [좌클릭: 자동 출격 공격 구역 지정]"
                    : activeTool == PendingTacticalTool.BuildBarracks ? " · [좌클릭: 전선 병영 배치]"
                    : activeTool == PendingTacticalTool.BuildOutpost ? " · [좌클릭: 궁병 막사 배치]" : "";
                int spawnerCount = dir.Spawners != null ? dir.Spawners.Spawners.Count : 0;
                double nextWave = 99.0;
                if (dir.Spawners != null)
                {
                    for (int i = 0; i < dir.Spawners.Spawners.Count; i++)
                        if (dir.Spawners.Spawners[i].AutoSpawnEnabled && dir.Spawners.Spawners[i].CooldownRemaining < nextWave)
                            nextWave = dir.Spawners.Spawners[i].CooldownRemaining;
                }
                string waveHint = (dir.Spawners != null && dir.Spawners.GlobalAutoSpawnEnabled && spawnerCount > 0)
                    ? (" · 출격 Lv." + dir.SpawnTier + " · 병영 " + spawnerCount + "채 (다음 출격 " + Mathf.Max(0, Mathf.CeilToInt((float)nextWave)) + "초)")
                    : " · 병영 자동출격 정지";
                SetText(dockHeader, "병력 " + ownedCount + "기 (선택 " + selectedSquadCount + ") · 거점 " + ownedZones + "/" + zones.Count + " · 적 " + hostiles + waveHint + toolHint);
                if (dir.Spawners != null)
                {
                    SetText(btnGlobalAutoSpawn, dir.Spawners.GlobalAutoSpawnEnabled ? "자동 출격: 켜짐" : "자동 출격: 정지");
                    StyleButton(btnGlobalAutoSpawn, dir.Spawners.GlobalAutoSpawnEnabled);
                    StyleButton(btnSetAttackZone, activeTool == PendingTacticalTool.SetAttackZone);
                    StyleButton(btnBuildBarracks, activeTool == PendingTacticalTool.BuildBarracks);
                    StyleButton(btnBuildOutpost, activeTool == PendingTacticalTool.BuildOutpost);
                }

                string raceId = world.Player.Race.id;
                CombatUnitDef meleeUnit = dir.Rules.FindCombatUnitByRole(raceId, CombatUnitRole.Melee);
                CombatUnitDef rangedUnit = dir.Rules.FindCombatUnitByRole(raceId, CombatUnitRole.Ranged);
                CombatUnitDef eliteUnit = dir.Rules.FindCombatUnit(raceId + "_elite");
                Stockpile stock = world.Player.City.Stock;

                SetText(btnRecruit, meleeUnit.DisplayName + " [G]");
                btnRecruit.tooltip = "[근거리 전열] 식량 " + meleeUnit.RecruitFoodCost + "·철 " + meleeUnit.RecruitIronCost + "·금 " + meleeUnit.RecruitGoldCost + " | " + meleeUnit.TraitTitle + ": " + meleeUnit.TraitDescription;
                btnRecruit.style.opacity = CanAffordDef(stock, meleeUnit) ? 1f : 0.55f;

                SetText(btnRecruitRanged, rangedUnit.DisplayName + " [Y]");
                btnRecruitRanged.tooltip = "[원거리 화력·사거리 " + rangedUnit.AttackRangeCells + "] 식량 " + rangedUnit.RecruitFoodCost + "·철 " + rangedUnit.RecruitIronCost + (rangedUnit.RecruitWoodCost > 0 ? ("·목재 " + rangedUnit.RecruitWoodCost) : "") + "·금 " + rangedUnit.RecruitGoldCost + " | " + rangedUnit.TraitTitle + ": " + rangedUnit.TraitDescription;
                btnRecruitRanged.style.opacity = CanAffordDef(stock, rangedUnit) ? 1f : 0.55f;

                btnSpecialist.style.display = DisplayStyle.Flex;
                if (dir.RaceTechnology >= 2 && eliteUnit != null)
                {
                    SetText(btnSpecialist, eliteUnit.DisplayName + " [U]");
                    btnSpecialist.tooltip = "[종족 정예] " + eliteUnit.TraitTitle + ": " + eliteUnit.TraitDescription;
                    btnSpecialist.style.opacity = CanAffordDef(stock, eliteUnit) ? 1f : 0.55f;
                    StyleButton(btnSpecialist, false);
                }
                else
                {
                    string eName = eliteUnit != null ? eliteUnit.DisplayName : "종족 정예";
                    SetText(btnSpecialist, "정예 해금: " + eName + " [U]");
                    btnSpecialist.tooltip = "금 " + IntegratedWorld.EliteUnlockGoldCost + " · 철 " + IntegratedWorld.EliteUnlockIronCost + " 투입 시 종족 고유 정예 병종 즉시 해금";
                    bool canUnlock = stock.Amount("gold") >= IntegratedWorld.EliteUnlockGoldCost
                        && stock.Amount("iron") >= IntegratedWorld.EliteUnlockIronCost;
                    btnSpecialist.style.opacity = canUnlock ? 1f : 0.55f;
                    StyleButton(btnSpecialist, false);
                }

                StyleButton(btnOrderCapture, activeTool == PendingTacticalTool.CaptureZone);
                StyleButton(btnOrderDefend, activeTool == PendingTacticalTool.DefendPost);

                string stanceLabel = "태세: " + TacticalCommandSystem.PolicyLabel(dir.Tactical.DefaultPlayerPolicy);
                SetText(btnDefaultStance, stanceLabel);
                StyleButton(btnDefaultStance, dir.Tactical.DefaultPlayerPolicy == RetreatPolicy.HoldToLast);
            }

            // 4. Combat Unit Status, Multi-Resource Upgrade & Specialization Card
            CombatUnitStatusCard card;
            if (!standardSelectionActive && selectedCombatUnitId != 0 && dir.Tactical.TryInspectUnit(selectedCombatUnitId, out card))
            {
                unitCardPanel.style.display = DisplayStyle.Flex;
                bool isFriendly = card.FactionIndex == world.PlayerIndex;
                SetText(unitCardTitle, card.DisplayName + " #" + card.UnitId + (isFriendly ? "" : " (적성)"));
                string specShort = TacticalCommandSystem.SpecializationShortLabel(card.Specialization);
                string badgeText = "★" + card.Tier + (string.IsNullOrEmpty(specShort) ? "" : ("·" + specShort)) + " · " + TacticalCommandSystem.PolicyLabel(card.Policy);
                SetText(unitCardBadge, badgeText);

                string roleAndTrait = "[" + TacticalCommandSystem.RoleLabel(card.Role) + " · 사거리 " + card.AttackRangeCells + "칸 · 이동 " + card.MoveSpeed.ToString("0.0") + "]\n"
                    + "★ " + card.TraitTitle + ": " + card.TraitDescription;
                SetText(unitCardTrait, roleAndTrait);

                string activeExtra = string.IsNullOrEmpty(card.ActiveEffectsSummary) ? "" : (" · " + card.ActiveEffectsSummary);
                string statusKind = card.Tier >= 2 ? "정예·진화 병력" : "신규 병력";
                string evoPreview = card.CanUpgrade
                    ? ("\n다음 진화 ★" + (card.Tier + 1) + " 미리보기: 체력 +" + (card.Tier >= 3 ? 35 : 25)
                        + " · 공격 +" + (card.Tier >= 3 ? 6 : 4) + " · 방어 +" + (card.Tier >= 3 ? 2 : 1))
                    : "\n최고 등급 도달 (★5 전설)";
                SetText(unitCardDetail,
                    statusKind + " · 개조: " + TacticalCommandSystem.SpecializationLabel(card.Specialization) + activeExtra
                    + "\n체력 " + card.Hp + "/" + card.MaxHp + " · 공격 " + card.Attack + " · 방어 " + card.Defense + " · 사기 " + card.Morale
                    + "\n군량 " + card.FieldRation.ToString("0.0") + "/" + card.MaxRation.ToString("0.0")
                    + " (소모 " + card.FoodUpkeepPerMinute.ToString("0.#") + "/분) · 명령: " + TacticalCommandSystem.OrderLabel(card.Order)
                    + evoPreview);

                btnUnitUpgrade.style.display = isFriendly ? DisplayStyle.Flex : DisplayStyle.None;
                btnUnitStance.style.display = isFriendly ? DisplayStyle.Flex : DisplayStyle.None;
                btnUnitControl.style.display = isFriendly ? DisplayStyle.Flex : DisplayStyle.None;
                SetText(btnUnitControl, card.DirectOrder ? "자동 편제 복귀" : "직접 지휘");
                StyleButton(btnUnitControl, card.DirectOrder);
                specRow.style.display = isFriendly ? DisplayStyle.Flex : DisplayStyle.None;
                if (isFriendly)
                {
                    Stockpile stock = world.Player.City.Stock;
                    if (card.CanUpgrade)
                    {
                        string prefix = card.Tier >= 3 ? "한계돌파 ★" : "강화 ★";
                        SetText(btnUnitUpgrade, prefix + (card.Tier + 1) + " (" + card.NextUpgradeCostSummary + ")");
                        bool affordable = stock.Amount("iron") >= card.NextUpgradeIronCost
                            && stock.Amount("wood") >= card.NextUpgradeWoodCost
                            && stock.Amount("stone") >= card.NextUpgradeStoneCost
                            && stock.Amount("food") >= card.NextUpgradeFoodCost
                            && stock.Amount("gold") >= card.NextUpgradeGoldCost;
                        btnUnitUpgrade.style.opacity = affordable ? 1f : 0.55f;
                    }
                    else
                    {
                        SetText(btnUnitUpgrade, "전설 등급 완료 (★" + card.Tier + ")");
                        btnUnitUpgrade.style.opacity = 0.55f;
                    }

                    SetText(btnUnitStance, "태세: " + TacticalCommandSystem.PolicyLabel(card.Policy));
                    StyleButton(btnUnitStance, card.Policy == RetreatPolicy.HoldToLast);

                    RefreshSpecButton(btnSpecBulwark, "방벽(철18·석10·금35)", card.Specialization == CombatSpecialization.BulwarkArmor,
                        stock.Amount("iron") >= 18 && stock.Amount("stone") >= 10 && stock.Amount("gold") >= 35);
                    RefreshSpecButton(btnSpecDeadeye, "화력(철16·목14·금40)", card.Specialization == CombatSpecialization.DeadeyeWeapons,
                        stock.Amount("iron") >= 16 && stock.Amount("wood") >= 14 && stock.Amount("gold") >= 40);
                    RefreshSpecButton(btnSpecSwift, "기동(식22·목12·금30)", card.Specialization == CombatSpecialization.SwiftVanguard,
                        stock.Amount("food") >= 22 && stock.Amount("wood") >= 12 && stock.Amount("gold") >= 30);
                }
            }
            else
            {
                unitCardPanel.style.display = DisplayStyle.None;
            }
        }

        private static bool CanAffordDef(Stockpile stock, CombatUnitDef def)
        {
            if (stock == null || def == null) return false;
            return stock.Amount("food") >= def.RecruitFoodCost
                && stock.Amount("iron") >= def.RecruitIronCost
                && stock.Amount("wood") >= def.RecruitWoodCost
                && stock.Amount("gold") >= def.RecruitGoldCost;
        }

        private void RefreshSpecButton(Button btn, string label, bool isCurrent, bool canAfford)
        {
            SetText(btn, isCurrent ? ("✓ " + label) : label);
            StyleButton(btn, isCurrent);
            btn.style.opacity = isCurrent ? 1f : (canAfford ? 1f : 0.55f);
        }

        private Button MakeCompactCardButton(string caption, string elementName, Action onClick)
        {
            Button b = MakeButton(caption, elementName, onClick);
            b.style.minHeight = 29;
            b.style.fontSize = 13;
            b.style.paddingLeft = 6;
            b.style.paddingRight = 6;
            b.style.marginTop = 2;
            return b;
        }

        private void UpdateSkillButton(Button btn, string baseLabel, double cooldown, bool ready)
        {
            if (cooldown > 0.05)
            {
                SetText(btn, baseLabel + " (" + Mathf.CeilToInt((float)cooldown) + "s)");
                btn.style.opacity = 0.55f;
                StyleButton(btn, false);
            }
            else
            {
                SetText(btn, baseLabel);
                btn.style.opacity = ready ? 1f : 0.60f;
                StyleButton(btn, false);
            }
        }

        private Button MakeButton(string caption, string elementName, Action onClick)
        {
            var b = new Button(onClick) { text = caption, name = elementName };
            b.focusable = false;
            b.style.minHeight = 32;
            b.style.height = 34;
            b.style.marginLeft = 3;
            b.style.marginRight = 3;
            b.style.paddingLeft = 8;
            b.style.paddingRight = 8;
            b.style.fontSize = 14;
            b.style.color = InkText;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.whiteSpace = WhiteSpace.NoWrap;
            StyleButton(b, false);
            return b;
        }

        private void StyleButton(Button b, bool active)
        {
            b.style.backgroundColor = active ? new Color(.88f, .72f, .38f) : new Color(.11f, .13f, .19f);
            b.style.color = active ? InkText : new Color(.94f, .90f, .80f);
            b.style.borderTopWidth = 1;
            b.style.borderTopColor = active ? new Color(.99f, .91f, .68f) : new Color(.65f, .52f, .28f);
            b.style.borderBottomWidth = 2;
            b.style.borderBottomColor = active ? new Color(.70f, .52f, .22f) : new Color(.36f, .29f, .16f);
        }

        private static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            return r;
        }

        private static void SetText(TextElement el, string value)
        {
            if (el.text != value) el.text = value;
        }

        private static void ApplyNineSlice(VisualElement el, Texture2D tex, int slice)
        {
            el.style.backgroundColor = Color.clear;
            el.style.backgroundImage = new StyleBackground(tex);
            el.style.unitySliceLeft = slice;
            el.style.unitySliceTop = slice;
            el.style.unitySliceRight = slice;
            el.style.unitySliceBottom = slice;
            el.style.borderTopWidth = 0;
            el.style.borderBottomWidth = 0;
            el.style.borderLeftWidth = 0;
            el.style.borderRightWidth = 0;
        }

        private Texture2D OwnTex(Texture2D t)
        {
            ownedTextures.Add(t);
            return t;
        }

        private static Texture2D CreateNineSlice(int s, int outline, int rimLight, int rimDark, int fill)
        {
            var pixels = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int ty = s - 1 - y;
                    if ((x == 0 || x == s - 1) && (ty == 0 || ty == s - 1))
                    {
                        pixels[y * s + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    int rgb = (x == 0 || x == s - 1 || ty == 0 || ty == s - 1) ? outline
                        : (x == 1 || ty == 1) ? rimLight
                        : (x == s - 2 || ty == s - 2) ? rimDark : fill;
                    pixels[y * s + x] = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                }
            }
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        public void Dispose()
        {
            for (int i = 0; i < ownedTextures.Count; i++)
                if (ownedTextures[i] != null) UnityEngine.Object.Destroy(ownedTextures[i]);
            ownedTextures.Clear();
        }
    }
}
