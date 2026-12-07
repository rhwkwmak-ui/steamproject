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
                SelectAllSoldiers = SelectAllFriendlySoldiers,
                BeginTacticalTool = ToggleTacticalTool,
                OrderRestAndSupply = OrderRestAndSupplyFromUi,
                ToggleDefaultStance = ToggleDefaultStanceFromUi,
                UpgradeSelectedCombatUnit = UpgradeSelectedCombatUnitFromUi,
                ToggleSelectedCombatUnitStance = ToggleSelectedCombatUnitStanceFromUi
            };
            directorHud = new DirectorHudPanel(hud.Root, actions);

            input.OnWorldLeftClickExtra = HandleDirectorLeftClick;
            input.OnWorldRightClickExtra = HandleDirectorRightClick;
            input.OnKeyPressExtra = HandleDirectorKeyDown;
            input.OnCancelExtra = CancelDirectorTools;
        }

        private void UpdateDirectorPresentation(float now)
        {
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
                        || ev.Kind == DirectorEventKind.BuildingDamagedByNeglect;
                    if (!string.IsNullOrEmpty(ev.Message))
                        hud.ShowNotice(ev.Message, warn, now);
                }
            }

            float simTime = (float)(sim.ElapsedSeconds + clock.Alpha * sim.TickSeconds);
            view.SyncDirector(world, sim, clock.Alpha, input.Selection, rig.FocusIso, simTime);
            UpdateDioramaAtmosphere(now);

            if (directorHud != null)
            {
                bool standardSelected = input.Selection.Units.Count > 0
                    || input.Selection.Building != 0
                    || input.Selection.Node != 0;
                bool modalOpen = (overlay != null && overlay.IsOpen) || (atlas != null && atlas.IsOpen);
                directorHud.Refresh(
                    world,
                    ViewMode,
                    pendingTacticalTool,
                    view.SelectedCombatUnitId,
                    view.SelectedSquadIds.Count,
                    standardSelected,
                    modalOpen);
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
            if (directorHud != null) directorHud.Dispose();
        }

        // ---- Input & Command Handlers ----------------------------------------------------------

        private bool CancelDirectorTools()
        {
            if (pendingTacticalTool != PendingTacticalTool.None)
            {
                pendingTacticalTool = PendingTacticalTool.None;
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

        private bool HandleDirectorLeftClick(Vector3 isoWorld, bool additive)
        {
            if (world == null || !world.HasDirector) return false;
            DirectorWorldCoordinator dir = world.Director;

            if (pendingTacticalTool != PendingTacticalTool.None)
            {
                Cell c = IsoProjection.WorldToCell(isoWorld);
                GridCoord target = new GridCoord(c.X, c.Y);
                if (!dir.Chemistry.InBounds(target)) return true;

                CollectActiveOrAllFriendlySquad(squadCommandScratch);
                if (squadCommandScratch.Count == 0)
                {
                    hud.ShowNotice("명령을 내릴 아군 병사가 없습니다. 먼저 병사를 소집하세요.", true, Time.unscaledTime);
                    pendingTacticalTool = PendingTacticalTool.None;
                    return true;
                }

                if (pendingTacticalTool == PendingTacticalTool.CaptureZone)
                    dir.Tactical.IssueCaptureZone(world.PlayerIndex, squadCommandScratch, target, 3, null, dir.TickCount);
                else
                    dir.Tactical.IssueDefendPost(world.PlayerIndex, squadCommandScratch, target, 3, null, dir.TickCount);

                string label = pendingTacticalTool == PendingTacticalTool.CaptureZone ? "구역 점령(어택땅)" : "진지 방어";
                hud.ShowNotice(label + " 지시 · " + squadCommandScratch.Count + "기 출동 " + target, false, Time.unscaledTime);
                view.FlashCommand(c, true, Time.unscaledTime);
                pendingTacticalTool = PendingTacticalTool.None;
                return true;
            }

            int pickedCombat = view.PickCombatUnit(isoWorld);
            if (pickedCombat != 0)
            {
                input.Selection.Clear();
                CombatUnit cu = dir.Tactical.FindUnit(pickedCombat);
                view.SelectedCombatUnitId = pickedCombat;
                if (!additive) view.SelectedSquadIds.Clear();
                if (cu != null && cu.FactionIndex == world.PlayerIndex)
                    view.SelectedSquadIds.Add(pickedCombat);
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
                dir.Tactical.IssueFocusTarget(world.PlayerIndex, squadCommandScratch, enemy.Id, null, dir.TickCount);
                hud.ShowNotice(enemy.Def.DisplayName + " 집중 타격 지시 · " + squadCommandScratch.Count + "기", false, Time.unscaledTime);
                view.FlashCommand(new Cell(enemy.Cell.X, enemy.Cell.Y), true, Time.unscaledTime);
                return true;
            }

            if (target.DistanceSquared(dir.Hero.CastleCell) <= 9)
            {
                GridCoord supply = world.FindSpawnNearCastle();
                dir.Tactical.IssueRestAndSupply(world.PlayerIndex, squadCommandScratch, supply, null, dir.TickCount);
                hud.ShowNotice("본성 휴식 및 휴대 식량 재보급 지시 · " + squadCommandScratch.Count + "기", false, Time.unscaledTime);
                view.FlashCommand(new Cell(supply.X, supply.Y), true, Time.unscaledTime);
                return true;
            }

            dir.Tactical.IssueCaptureZone(world.PlayerIndex, squadCommandScratch, target, 3, null, dir.TickCount);
            hud.ShowNotice("구역 점령(어택땅) 출동 · " + squadCommandScratch.Count + "기", false, Time.unscaledTime);
            view.FlashCommand(cell, true, Time.unscaledTime);
            return true;
        }

        private bool HandleDirectorKeyDown(KeyCode key)
        {
            if (world == null || !world.HasDirector) return false;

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
                case KeyCode.F: SelectAllFriendlySoldiers(); return true;
                case KeyCode.Q: ToggleTacticalTool(PendingTacticalTool.CaptureZone); return true;
                case KeyCode.R: ToggleTacticalTool(PendingTacticalTool.DefendPost); return true;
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
            if (world == null || !world.HasDirector) return;
            DirectorWorldCoordinator dir = world.Director;
            GridCoord spawn = world.FindSpawnNearCastle();
            CombatUnit unit;
            string msg;
            bool ok = dir.Tactical.RecruitPlayerCombatUnit(
                world.PlayerIndex,
                world.Player.Race.id,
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
            hud.ShowNotice("아군 " + count + "기 본성 휴식 및 휴대 식량 재보급 귀환", false, Time.unscaledTime);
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
