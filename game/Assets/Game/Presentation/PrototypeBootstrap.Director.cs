using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;

namespace LivingNation.Presentation
{
    public sealed partial class PrototypeBootstrap
    {
        private DirectorHudPanel directorHud;
        private GrailTribulationModal grailModal;
        private PendingTacticalTool pendingTacticalTool;
        private readonly List<DirectorEvent> directorEvents = new List<DirectorEvent>();
        private readonly List<int> squadCommandScratch = new List<int>();

        private void InitializeDirectorPresentation()
        {
            var actions = new DirectorHudActions
            {
                CastHeroSkill = CastHeroSkillFromUi,
                InteractOrRetreatBoss = InteractLandmarkOrRetreatFromUi,
                RecruitSoldier = RecruitSoldierFromUi,
                RecruitRanged = RecruitRangedFromUi,
                RecruitSpecialist = RecruitOrUnlockEliteFromUi,
                SelectAllSoldiers = SelectAllFriendlySoldiers,
                BeginTacticalTool = ToggleTacticalTool,
                OrderRestAndSupply = OrderRestAndSupplyFromUi,
                ToggleDefaultStance = ToggleDefaultStanceFromUi,
                ToggleGlobalAutoSpawn = ToggleGlobalAutoSpawnFromUi,
                OpenDefence = () => { if(!IsAnyModalOpen && grailModal!=null) grailModal.Open(); },
                SetSelectedSpawnerRole = SetSelectedSpawnerRoleFromUi,
                UpgradeSelectedSpawner = UpgradeSelectedSpawnerFromUi,
                ToggleSelectedSpawnerAuto = ToggleSelectedSpawnerAutoFromUi,
                UpgradeSelectedCombatUnit = UpgradeSelectedCombatUnitFromUi,
                SpecializeSelectedCombatUnit = SpecializeSelectedCombatUnitFromUi,
                ToggleUnitControl = ToggleSelectedUnitControl,
                ToggleSelectedCombatUnitStance = ToggleSelectedCombatUnitStanceFromUi
            };
            directorHud = new DirectorHudPanel(hud.Root, actions);

            grailModal = new GrailTribulationModal(hud.Root, delegate { return world; }, delegate(string msg, bool warn)
            {
                hud.ShowNotice(msg, warn, Time.unscaledTime);
            });
            var grailBtn = new UnityEngine.UIElements.Button(delegate { if (grailModal != null) grailModal.Toggle(); })
            {
                name = "open-grail-modal",
                text = "성배 · 고난 [F5]",
                tooltip = "은/금/다이아 성배 영웅 소환·조합, 영토 확장, 고난의 시기 웨이브를 확인합니다."
            };
            hud.AttachRealmBarButton(grailBtn, 128);

            input.OnWorldLeftClickExtra = HandleDirectorLeftClick;
            input.OnWorldRightClickExtra = HandleDirectorRightClick;
            input.OnKeyPressExtra = HandleDirectorKeyDown;
            input.OnCancelExtra = CancelDirectorTools;

            // Spawn orders are set on founding only. Restored games keep their saved orders.
            if (sim != null) sim.AutoGatherIdleWorkers = true;
            InitializeProgressionPresentation();
        }

        private void UpdateDirectorPresentation(float now)
        {
            float simTime = (float)(sim.ElapsedSeconds + clock.Alpha * sim.TickSeconds);
            if (rig != null)
            {
                rig.TickShake(Time.unscaledDeltaTime);
                rig.TickZoom(Time.unscaledDeltaTime);
                UpdateBattleCamera(Time.unscaledDeltaTime);
            }

            if (world != null && world.HasDirector)
            {
                directorEvents.Clear();
                world.Director.DrainEvents(directorEvents);
                for (int i = 0; i < directorEvents.Count; i++)
                {
                    DirectorEvent ev = directorEvents[i];
                    bool warn = ev.Kind == DirectorEventKind.FamineStageChanged
                        || ev.Kind == DirectorEventKind.SquadAutoRetreated
                        || ev.Kind == DirectorEventKind.HeroRetreated
                        || ev.Kind == DirectorEventKind.BuildingDamagedByNeglect
                        || ev.Kind == DirectorEventKind.TribulationStarted
                        || ev.Kind == DirectorEventKind.TribulationLost;
                    if (!string.IsNullOrEmpty(ev.Message))
                        hud.ShowNotice(ev.Message, warn, now);

                    // Juicy combat skill & celebration VFX + damped camera hit-shake!
                    if (view != null)
                    {
                        if (ev.Kind == DirectorEventKind.HeroSkillCast)
                        {
                            HeroSkillKind sk = (HeroSkillKind)ev.EntityId;
                            view.SpawnSkillBurst(sk, ev.Cell, simTime);
                            if (rig != null) rig.AddShake(sk == HeroSkillKind.ThunderSeal ? 0.16f : 0.09f, 0.22f);
                        }
                        else if (ev.Kind == DirectorEventKind.BossDefeated || ev.Kind == DirectorEventKind.TribulationCleared)
                        {
                            view.SpawnCelebrationBurst(ev.Cell, new Color(1f, 0.86f, 0.30f, 0.95f), simTime);
                            if (rig != null) rig.AddShake(0.14f, 0.24f);
                        }
                        else if (ev.Kind == DirectorEventKind.MilestoneCompleted || ev.Kind == DirectorEventKind.BoonSelected || ev.Kind == DirectorEventKind.TerritoryExpanded)
                        {
                            view.SpawnCelebrationBurst(ev.Cell, new Color(0.45f, 0.96f, 1f, 0.92f), simTime);
                        }
                        else if (ev.Kind == DirectorEventKind.TribulationStarted)
                        {
                            if (rig != null) rig.AddShake(0.10f, 0.20f);
                        }
                    }
                }
            }

            view.SyncDirector(world, sim, clock.Alpha, input.Selection, rig.FocusIso, simTime);
            view.SyncLife(world, simTime);
            UpdateCombatPopups(now);
            RefreshProgressionHud(now);
            UpdateDioramaAtmosphere(now);

            if (directorHud != null)
            {
                bool standardSelected = input.Selection.Units.Count > 0
                    || input.Selection.Building != 0
                    || input.Selection.Node != 0;
                bool modalOpen = IsAnyModalOpen || IsCharacterFreeMapOnly || (grailModal != null && grailModal.IsOpen);
                directorHud.Refresh(
                    world,
                    ViewMode,
                    pendingTacticalTool,
                    view.SelectedCombatUnitId,
                    view.SelectedSquadIds.Count,
                    standardSelected || (councilOpen && !chapterFolded),
                    modalOpen);
            }
            if (grailModal != null && grailModal.IsOpen) grailModal.Refresh();
            view.SyncNeighborBanners(hud.Root, rig, world, IsAnyModalOpen || (grailModal != null && grailModal.IsOpen) || ViewMode == PlayCameraMode.HeroFollow);
        }

        private bool battleFraming;
        private Vector3 calmFocus;
        private float calmSize;

        // When a raid reaches the village the camera eases to hold the keep and every nearby
        // monster, then drifts back. Any camera input from the player takes over at once.
        private void UpdateBattleCamera(float dt)
        {
            if (world == null || !world.HasDirector || ViewMode != PlayCameraMode.TopView) { battleFraming = false; return; }
            if (IsAnyModalOpen || input.PlacementId != null || IsCharacterFreeMapOnly) return;
            bool playerSteers = Time.unscaledTime - rig.LastManualTime < 5f;
            if (playerSteers) { battleFraming = false; return; }

            DirectorWorldCoordinator dir = world.Director;
            Vector3 keep = IsoProjection.MapToWorld(dir.Hero.CastleCell.X + 0.5f, dir.Hero.CastleCell.Y + 0.5f);
            Vector3 low = keep, high = keep;
            bool threat = false;
            if (dir.Tribulation != null && dir.Tribulation.IsWaveActive)
            {
                IList<TribulationMonster> monsters = dir.Tribulation.Monsters;
                for (int i = 0; i < monsters.Count; i++)
                {
                    if (monsters[i].Hp <= 0) continue;
                    Vector3 iso = IsoProjection.MapToWorld((float)monsters[i].X, (float)monsters[i].Y);
                    if (Mathf.Abs(iso.x - keep.x) > 7.5f || Mathf.Abs(iso.y - keep.y) > 4.5f) continue;
                    low = Vector3.Min(low, iso);
                    high = Vector3.Max(high, iso);
                    threat = true;
                }
            }

            if (threat)
            {
                if (!battleFraming) { battleFraming = true; calmFocus = rig.FocusIso; calmSize = rig.Size; }
                float aspect = Mathf.Max(1f, rig.Camera.aspect);
                float half = Mathf.Max((high.y - low.y) * 0.85f + 2.1f, (high.x - low.x) * 0.5f / aspect + 1.8f);
                rig.EaseTo((low + high) * 0.5f, half, dt);
            }
            else if (battleFraming)
            {
                rig.EaseTo(calmFocus, calmSize, dt);
                if ((rig.FocusIso - calmFocus).sqrMagnitude < 0.003f && Mathf.Abs(rig.Size - calmSize) < 0.02f) battleFraming = false;
            }
        }

        private void UpdateDioramaAtmosphere(float now)
        {
            if (rig == null || rig.Stage == null || world == null || !world.HasDirector) return;
            DirectorWorldCoordinator dir = world.Director;
            Vector3 castleIso = IsoProjection.MapToWorld(dir.Hero.CastleCell.X + 0.5f, dir.Hero.CastleCell.Y + 0.5f);
            Unit hero = sim.LeaderHero;
            Vector3 heroIso = hero != null
                ? IsoProjection.MapToWorld((float)hero.X, (float)hero.Y)
                : castleIso;
            bool sanctuaryLit = (dir.Chemistry.FlagsAt(dir.Hero.Cell) & CellElementFlags.SanctuaryLit) != 0;

            Vector3 bossGround = Vector3.zero;
            bool bossAlive = false;
            IList<FieldLandmarkState> landmarks = dir.Hero.Landmarks;
            for (int i = 0; i < landmarks.Count; i++)
            {
                if (landmarks[i].Def.Kind == LandmarkKind.BossLair && !landmarks[i].Cleared)
                {
                    bossAlive = true;
                    bossGround = IsoProjection.MapToGround(landmarks[i].Cell.X + 0.5f, landmarks[i].Cell.Y + 0.5f);
                    break;
                }
            }

            rig.Stage.SyncAtmosphere(
                dir.Chemistry.CurrentPhase,
                dir.Chemistry.CurrentWeather,
                IsoProjection.ToGround(castleIso),
                IsoProjection.ToGround(heroIso),
                sanctuaryLit,
                bossGround,
                bossAlive,
                now);
        }

        private void DisposeDirectorPresentation()
        {
            if (grailModal != null) grailModal.Dispose();
            if (directorHud != null) directorHud.Dispose();
        }

        // ---- Input & Command Handlers ----------------------------------------------------------

        private bool CancelDirectorTools()
        {
            if (ProgressionModalOpen) { CloseProgressionModals(); return true; }
            if (grailModal != null && grailModal.IsOpen) { grailModal.Close(); return true; }
            if (settingsModal != null && settingsModal.IsOpen) { settingsModal.Close(); return true; }
            if (codexPanel != null && codexPanel.IsOpen) { codexPanel.Close(); return true; }
            if (pendingTacticalTool != PendingTacticalTool.None)
            {
                pendingTacticalTool = PendingTacticalTool.None;
                return true;
            }
            if (view.SelectedSpawnerId != 0)
            {
                view.SelectedSpawnerId = 0;
                return true;
            }
            if (view.SelectedCombatUnitId != 0 || view.SelectedSquadIds.Count > 0)
            {
                view.SelectedCombatUnitId = 0;
                view.SelectedSquadIds.Clear();
                return true;
            }
            return false;
        }

        public void ToggleGlobalAutoSpawnFromUi()
        {
            if (world == null || !world.HasDirector || world.Director.Spawners == null) return;
            world.Director.Spawners.GlobalAutoSpawnEnabled = !world.Director.Spawners.GlobalAutoSpawnEnabled;
            hud.ShowNotice(
                world.Director.Spawners.GlobalAutoSpawnEnabled
                    ? "전투 건물 자동 출격 재개: 주기적으로 병력을 생성해 공격 구역으로 진격합니다."
                    : "전투 건물 자동 출격 일시 정지.",
                false,
                Time.unscaledTime);
        }

        public void SetSelectedSpawnerRoleFromUi(CombatUnitRole role)
        {
            if (world == null || !world.HasDirector || view.SelectedSpawnerId == 0) return;
            string msg;
            bool ok = world.Director.Spawners.SetSpawnRole(view.SelectedSpawnerId, role, world.Director.RaceTechnology >= 2, out msg);
            hud.ShowNotice(msg, !ok, Time.unscaledTime);
        }

        public void UpgradeSelectedSpawnerFromUi()
        {
            if (world == null || !world.HasDirector || view.SelectedSpawnerId == 0) return;
            string msg;
            bool ok = world.Director.Spawners.TryUpgradeSpawner(view.SelectedSpawnerId, world.PlayerDirectorLedger, null, world.Director.TickCount, out msg);
            hud.ShowNotice(msg, !ok, Time.unscaledTime);
        }

        public void ToggleSelectedSpawnerAutoFromUi()
        {
            if (world == null || !world.HasDirector || view.SelectedSpawnerId == 0) return;
            bool enabled;
            if (world.Director.Spawners.ToggleSpawnerAuto(view.SelectedSpawnerId, out enabled))
                hud.ShowNotice("선택한 전투 건물 자동 출격: " + (enabled ? "켜짐" : "정지"), false, Time.unscaledTime);
        }

        private bool HandleDirectorLeftClick(Vector3 isoWorld, bool additive)
        {
            if (world == null || !world.HasDirector) return false;
            DirectorWorldCoordinator dir = world.Director;

            int neighborNation;
            if (pendingTacticalTool == PendingTacticalTool.None && view.TryPickNeighborNation(isoWorld, out neighborNation))
            {
                if (overlay != null) overlay.Audience(neighborNation);
                return true;
            }

            if (pendingTacticalTool != PendingTacticalTool.None)
            {
                Cell c = IsoProjection.WorldToCell(isoWorld);
                GridCoord target = new GridCoord(c.X, c.Y);
                if (!dir.Chemistry.InBounds(target)) return true;

                if (pendingTacticalTool == PendingTacticalTool.SetAttackZone)
                {
                    dir.Spawners.SetGlobalAttackZone(target, 3, world.PlayerIndex, dir.Tactical, null, dir.TickCount);
                    hud.ShowNotice("전투 건물 자동 출격 공격 구역 지정 완료: (" + target.X + ", " + target.Y + ")", false, Time.unscaledTime);
                    pendingTacticalTool = PendingTacticalTool.None;
                    return true;
                }

                if (pendingTacticalTool == PendingTacticalTool.BuildBarracks || pendingTacticalTool == PendingTacticalTool.BuildOutpost)
                {
                    CombatSpawnerKind kind = pendingTacticalTool == PendingTacticalTool.BuildOutpost
                        ? CombatSpawnerKind.RangedOutpost
                        : CombatSpawnerKind.ForwardBarracks;
                    CombatSpawnerBuilding created;
                    string buildMsg;
                    bool ok = dir.Spawners.TryBuildForwardSpawner(world.PlayerIndex, kind, target, world.PlayerDirectorLedger, null, dir.TickCount, out created, out buildMsg);
                    hud.ShowNotice(buildMsg, !ok, Time.unscaledTime);
                    if (ok && created != null) view.SelectedSpawnerId = created.Id;
                    pendingTacticalTool = PendingTacticalTool.None;
                    return true;
                }

                CollectActiveOrAllFriendlySquad(squadCommandScratch);
                if (squadCommandScratch.Count == 0)
                {
                    hud.ShowNotice("명령을 내릴 아군 병사가 없습니다. 먼저 병사를 소집하세요.", true, Time.unscaledTime);
                    pendingTacticalTool = PendingTacticalTool.None;
                    return true;
                }

                bool capture = pendingTacticalTool == PendingTacticalTool.CaptureZone;
                int accepted = capture
                    ? dir.Tactical.IssueCaptureZone(world.PlayerIndex, squadCommandScratch, target, 3, null, dir.TickCount)
                    : dir.Tactical.IssueDefendPost(world.PlayerIndex, squadCommandScratch, target, 3, null, dir.TickCount);
                ReportFieldOrder(capture ? "구역 점령" : "진지 방어", target, accepted);
                pendingTacticalTool = PendingTacticalTool.None;
                return true;
            }

            int pickedCombat = view.PickCombatUnit(isoWorld);
            if (pickedCombat != 0)
            {
                councilOpen = false;
                input.Selection.Clear();
                view.SelectedSpawnerId = 0;
                CombatUnit cu = dir.Tactical.FindUnit(pickedCombat);
                view.SelectedCombatUnitId = pickedCombat;
                if (!additive) view.SelectedSquadIds.Clear();
                if (cu != null && cu.FactionIndex == world.PlayerIndex)
                    view.SelectedSquadIds.Add(pickedCombat);
                return true;
            }

            int pickedSpawner = view.PickCombatSpawner(world, isoWorld);
            if (pickedSpawner != 0)
            {
                CombatSpawnerBuilding sp = dir.Spawners.Find(pickedSpawner);
                view.SelectedSpawnerId = pickedSpawner;
                if (sp != null)
                {
                    string roleName = sp.SpawnRole == CombatUnitRole.Elite ? "종족 정예" : (sp.SpawnRole == CombatUnitRole.Ranged ? "원거리 화력" : "근거리 전열");
                    hud.ShowNotice(sp.DisplayName + " Lv." + sp.UpgradeLevel + " · " + roleName + " 자동 출격 (" + (sp.AutoSpawnEnabled ? "가동중" : "정지") + ") · 누적 " + sp.TotalSpawned + "기", false, Time.unscaledTime);
                }
                return true;
            }

            int pickedLandmark = view.PickLandmark(world, isoWorld);
            if (pickedLandmark != 0)
            {
                FieldLandmarkState lm = dir.Hero.FindLandmark(pickedLandmark);
                if (lm != null)
                {
                    string status = lm.Cleared ? "탐사 완료" : (lm.Def.Kind == LandmarkKind.BossLair ? ("보스 체력 " + lm.BossHp + "/" + lm.Def.GuardianMaxHp) : "주인공 접근 후 [F]로 탐사");
                    hud.ShowNotice(lm.Def.DisplayName + " · " + status, false, Time.unscaledTime);
                    if (ViewMode == PlayCameraMode.HeroFollow && sim.LeaderHero != null)
                    {
                        sim.MoveUnits(new[] { sim.LeaderHero.Id }, new Cell(lm.Cell.X, lm.Cell.Y));
                    }
                    return true;
                }
            }

            if (!additive)
            {
                view.SelectedCombatUnitId = 0;
                view.SelectedSquadIds.Clear();
            }
            return false;
        }

        private bool HandleDirectorRightClick(Vector3 isoWorld)
        {
            if (world == null || !world.HasDirector) return false;
            if (pendingTacticalTool != PendingTacticalTool.None)
            {
                pendingTacticalTool = PendingTacticalTool.None;
                return true;
            }
            if (ViewMode != PlayCameraMode.TopView) return false;
            if (input.Selection.Units.Count > 0) return false; // Let standard worker orders run first.
            if (view.SelectedSquadIds.Count == 0) return false;

            DirectorWorldCoordinator dir = world.Director;
            squadCommandScratch.Clear();
            foreach (int id in view.SelectedSquadIds)
            {
                CombatUnit u = dir.Tactical.FindUnit(id);
                if (u != null && u.FactionIndex == world.PlayerIndex) squadCommandScratch.Add(id);
            }
            if (squadCommandScratch.Count == 0) return false;

            int enemyId = view.PickCombatUnit(isoWorld);
            CombatUnit enemy = enemyId != 0 ? dir.Tactical.FindUnit(enemyId) : null;
            Cell cell = IsoProjection.WorldToCell(isoWorld);
            GridCoord target = new GridCoord(cell.X, cell.Y);

            if (enemy != null && enemy.FactionIndex != world.PlayerIndex)
            {
                int accepted = dir.Tactical.IssueFocusTarget(world.PlayerIndex, squadCommandScratch, enemy.Id, null, dir.TickCount);
                ReportFieldOrder(enemy.Def.DisplayName + " 집중 타격", enemy.Cell, accepted);
                return true;
            }

            if (target.DistanceSquared(dir.Hero.CastleCell) <= 9)
            {
                GridCoord supply = world.FindSpawnNearCastle();
                int accepted = dir.Tactical.IssueRestAndSupply(world.PlayerIndex, squadCommandScratch, supply, null, dir.TickCount);
                ReportFieldOrder("본성 휴식·보급", supply, accepted);
                return true;
            }

            int moving = dir.Tactical.IssueCaptureZone(world.PlayerIndex, squadCommandScratch, target, 3, null, dir.TickCount);
            ReportFieldOrder("구역 점령", target, moving);
            return true;
        }

        private bool HandleDirectorKeyDown(KeyCode key)
        {
            if (world == null || !world.HasDirector) return false;

            if (key == KeyCode.F2) { ToggleCodex("buildings"); return true; }
            if (key == KeyCode.F3) { ToggleCodex("tech"); return true; }
            if (key == KeyCode.F5) { if (grailModal != null) grailModal.Toggle(); return true; }
            if (key == KeyCode.F6) { ToggleChronicle(); return true; }
            if (key == KeyCode.F10) { if (settingsModal != null) settingsModal.Toggle(); return true; }
            if (key == KeyCode.M && ViewMode == PlayCameraMode.TopView) { ToggleCharacterFreeMapOnly(); return true; }

            if (ViewMode == PlayCameraMode.HeroFollow)
            {
                switch (key)
                {
                    case KeyCode.Q: CastHeroSkillFromUi(HeroSkillKind.RallyBanner); return true;
                    case KeyCode.W: CastHeroSkillFromUi(HeroSkillKind.TempestSlash); return true;
                    case KeyCode.E: CastHeroSkillFromUi(HeroSkillKind.RainPrayer); return true;
                    case KeyCode.R: CastHeroSkillFromUi(HeroSkillKind.ThunderSeal); return true;
                    case KeyCode.F: InteractLandmarkOrRetreatFromUi(); return true;
                }
                return false;
            }

            // TopView tactical hotkeys (do not collide with WASD pan, Z/X/C/V build, 1/2/3 speed, T, H, ., Space, F4).
            switch (key)
            {
                case KeyCode.G: RecruitSoldierFromUi(); return true;
                case KeyCode.Y: RecruitRangedFromUi(); return true;
                case KeyCode.U: RecruitOrUnlockEliteFromUi(); return true;
                case KeyCode.F: SelectAllFriendlySoldiers(); return true;
                case KeyCode.Q: ToggleTacticalTool(PendingTacticalTool.CaptureZone); return true;
                case KeyCode.R: ToggleTacticalTool(PendingTacticalTool.DefendPost); return true;
                case KeyCode.N: ToggleTacticalTool(PendingTacticalTool.SetAttackZone); return true;
                case KeyCode.B: OrderRestAndSupplyFromUi(); return true;
            }
            return false;
        }

        public void CastHeroSkillFromUi(HeroSkillKind skill)
        {
            if (world == null || !world.HasDirector) return;
            world.SyncDirectorTopology();
            DirectorWorldCoordinator dir = world.Director;
            GridCoord target = dir.Hero.Cell;
            if (skill != HeroSkillKind.RallyBanner)
            {
                FieldLandmarkState nearBoss = dir.Hero.FindNearestInteractableLandmark(4);
                if (nearBoss != null && nearBoss.Def.Kind == LandmarkKind.BossLair)
                    target = nearBoss.Cell;
            }
            string msg;
            bool ok = dir.Hero.CastSkill(skill, world.PlayerIndex, target, null, dir.TickCount, out msg);
            hud.ShowNotice(msg, !ok, Time.unscaledTime);
        }

        public void InteractLandmarkOrRetreatFromUi()
        {
            if (world == null || !world.HasDirector) return;
            world.SyncDirectorTopology();
            DirectorWorldCoordinator dir = world.Director;

            if (dir.Hero.ActiveBossLandmarkId != 0)
            {
                dir.Hero.RetreatFromBoss(null, dir.TickCount);
                if (sim.LeaderHero != null)
                {
                    GridCoord safe = world.FindSpawnNearCastle();
                    sim.MoveUnits(new[] { sim.LeaderHero.Id }, new Cell(safe.X, safe.Y));
                }
                hud.ShowNotice("보스전에서 전술 후퇴하여 본성으로 귀환합니다.", false, Time.unscaledTime);
                return;
            }

            FieldLandmarkState near = dir.Hero.FindNearestInteractableLandmark(4);
            if (near == null)
            {
                // Guide player toward nearest uncleared landmark!
                IList<FieldLandmarkState> all = dir.Hero.Landmarks;
                for (int i = 0; i < all.Count; i++)
                {
                    if (!all[i].Cleared)
                    {
                        hud.ShowNotice("가장 가까운 탐험지: " + all[i].Def.DisplayName + " " + all[i].Cell + " (우클릭으로 주인공을 이동시키세요)", false, Time.unscaledTime);
                        return;
                    }
                }
                hud.ShowNotice("이 지역의 모든 유적·성소·보스 제단 탐사를 완수했습니다!", false, Time.unscaledTime);
                return;
            }

            string msg;
            bool ok = dir.Hero.InteractLandmark(near.Id, world.PlayerDirectorLedger, null, dir.TickCount, out msg);
            hud.ShowNotice(msg, !ok, Time.unscaledTime);
        }

        public void RecruitSoldierFromUi()
        {
            RecruitRoleFromUi(CombatUnitRole.Melee);
        }

        public void RecruitRangedFromUi()
        {
            RecruitRoleFromUi(CombatUnitRole.Ranged);
        }

        public void RecruitOrUnlockEliteFromUi()
        {
            if (world == null || !world.HasDirector) return;
            if (world.Director.RaceTechnology < 2)
            {
                string unlockMsg;
                bool unlocked = world.TryUnlockEliteDoctrine(out unlockMsg);
                hud.ShowNotice(unlockMsg, !unlocked, Time.unscaledTime);
                return;
            }
            RecruitRoleFromUi(CombatUnitRole.Elite);
        }

        private void RecruitRoleFromUi(CombatUnitRole role)
        {
            if (world == null || !world.HasDirector) return;
            DirectorWorldCoordinator dir = world.Director;
            GridCoord spawn = world.FindSpawnNearCastle();
            CombatUnit unit;
            string msg;
            bool ok = dir.Tactical.RecruitPlayerCombatUnitByRole(
                world.PlayerIndex,
                world.Player.Race.id,
                role,
                spawn,
                spawn,
                world.PlayerDirectorLedger,
                null,
                dir.TickCount,
                out unit,
                out msg);
            if (ok && unit != null)
            {
                input.Selection.Clear();
                view.SelectedCombatUnitId = unit.Id;
                view.SelectedSquadIds.Add(unit.Id);
            }
            hud.ShowNotice(msg, !ok, Time.unscaledTime);
        }

        public void SelectAllFriendlySoldiers()
        {
            if (world == null || !world.HasDirector) return;
            input.Selection.Clear();
            view.SelectedSquadIds.Clear();
            squadCommandScratch.Clear();
            world.Director.Tactical.CollectFactionUnitIds(world.PlayerIndex, squadCommandScratch);
            for (int i = 0; i < squadCommandScratch.Count; i++)
                view.SelectedSquadIds.Add(squadCommandScratch[i]);
            view.SelectedCombatUnitId = squadCommandScratch.Count > 0 ? squadCommandScratch[0] : 0;
            hud.ShowNotice("아군 전투 부대 " + squadCommandScratch.Count + "기 전체 선택", false, Time.unscaledTime);
        }

        private void ToggleTacticalTool(PendingTacticalTool tool)
        {
            input.CancelPlacement();
            pendingTacticalTool = pendingTacticalTool == tool ? PendingTacticalTool.None : tool;
            if (pendingTacticalTool != PendingTacticalTool.None)
            {
                string name = tool == PendingTacticalTool.CaptureZone ? "구역 점령(어택땅)" : "진지 방어";
                hud.ShowNotice(name + ": 지도에서 목표 위치를 좌클릭하세요.", false, Time.unscaledTime);
            }
        }

        public void OrderRestAndSupplyFromUi()
        {
            if (world == null || !world.HasDirector) return;
            CollectActiveOrAllFriendlySquad(squadCommandScratch);
            if (squadCommandScratch.Count == 0)
            {
                hud.ShowNotice("휴식·보급할 아군 병사가 없습니다.", true, Time.unscaledTime);
                return;
            }
            GridCoord supply = world.FindSpawnNearCastle();
            int count = world.Director.Tactical.IssueRestAndSupply(world.PlayerIndex, squadCommandScratch, supply, null, world.Director.TickCount);
            ReportFieldOrder("본성 휴식·보급", supply, count);
        }

        private void ReportFieldOrder(string order, GridCoord target, int accepted)
        {
            int blocked = squadCommandScratch.Count - accepted;
            string message = order + " · 명령 수락 " + accepted + "기";
            if (blocked > 0) message += " · 경로 없음 " + blocked + "기 (기존 명령 유지)";
            hud.ShowNotice(message, accepted == 0, Time.unscaledTime);
            view.FlashCommand(new Cell(target.X, target.Y), accepted > 0, Time.unscaledTime);
        }

        public void ToggleDefaultStanceFromUi()
        {
            if (world == null || !world.HasDirector) return;
            RetreatPolicy next = world.Director.Tactical.ToggleDefaultPlayerStance(world.PlayerIndex, true);
            hud.ShowNotice("전군 교전 태세 전환: " + TacticalCommandSystem.PolicyLabel(next), false, Time.unscaledTime);
        }

        public void UpgradeSelectedCombatUnitFromUi()
        {
            if (world == null || !world.HasDirector || view.SelectedCombatUnitId == 0) return;
            string msg;
            bool ok = world.Director.Tactical.UpgradeUnit(
                view.SelectedCombatUnitId,
                world.PlayerDirectorLedger,
                null,
                world.Director.TickCount,
                out msg);
            hud.ShowNotice(msg, !ok, Time.unscaledTime);
        }

        public void SpecializeSelectedCombatUnitFromUi(CombatSpecialization spec)
        {
            if (world == null || !world.HasDirector || view.SelectedCombatUnitId == 0) return;
            string msg;
            bool ok = world.Director.Tactical.SpecializeUnit(
                view.SelectedCombatUnitId,
                spec,
                world.PlayerDirectorLedger,
                null,
                world.Director.TickCount,
                out msg);
            hud.ShowNotice(msg, !ok, Time.unscaledTime);
        }

        private void ToggleSelectedUnitControl()
        {
            var army = world.Director.Tactical;
            var unit = army.FindUnit(view.SelectedCombatUnitId);
            if (unit == null || !army.SetDirectControl(world.PlayerIndex, unit.Id, !unit.DirectOrder)) return;
            string status = unit.DirectOrder ? "직접 지휘 · 자동 출병 제외" : "자동 편제 복귀 · 다음 출병부터 합류";
            hud.ShowNotice(unit.Def.DisplayName + " #" + unit.Id + " · " + status, false, Time.unscaledTime);
        }

        public void ToggleSelectedCombatUnitStanceFromUi()
        {
            if (world == null || !world.HasDirector || view.SelectedCombatUnitId == 0) return;
            RetreatPolicy next;
            if (world.Director.Tactical.ToggleUnitStance(view.SelectedCombatUnitId, out next))
                hud.ShowNotice("유닛 #" + view.SelectedCombatUnitId + " 교전 태세: " + TacticalCommandSystem.PolicyLabel(next), false, Time.unscaledTime);
        }

        private void CollectActiveOrAllFriendlySquad(List<int> into)
        {
            into.Clear();
            if (world == null || !world.HasDirector) return;
            foreach (int id in view.SelectedSquadIds)
            {
                CombatUnit u = world.Director.Tactical.FindUnit(id);
                if (u != null && u.FactionIndex == world.PlayerIndex) into.Add(id);
            }
            if (into.Count == 0)
                world.Director.Tactical.CollectFactionUnitIds(world.PlayerIndex, into);
        }
    }
}
