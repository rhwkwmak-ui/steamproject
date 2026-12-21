using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;

namespace LivingNation.Presentation
{
    internal sealed partial class PrototypeMapView
    {
        private sealed class CombatUnitView
        {
            public GameObject Root;
            public SpriteRenderer Body;
            public SpriteRenderer Ring;
            public SpriteRenderer BarBack;
            public SpriteRenderer HpFill;
            public SpriteRenderer RationFill;
            public SpriteRenderer SpecCrest;
            public SpriteRenderer Projectile;
            public MeshFilter ShadowFilter;
            public MeshRenderer ShadowRenderer;
            public Vector3 World;
        }

        private sealed class LandmarkView
        {
            public GameObject Root;
            public SpriteRenderer Body;
            public SpriteRenderer Ring;
            public SpriteRenderer BarBack;
            public SpriteRenderer BarFill;
            public MeshFilter ShadowFilter;
            public MeshRenderer ShadowRenderer;
        }

        private sealed class ZoneView
        {
            public GameObject Root;
            public SpriteRenderer Banner;
            public SpriteRenderer TerritoryRing;
            public SpriteRenderer BarBack;
            public SpriteRenderer BarFill;
        }

        private DirectorPixelArt directorArt;
        private readonly Dictionary<int, CombatUnitView> combatViews = new Dictionary<int, CombatUnitView>();
        private readonly Dictionary<int, LandmarkView> landmarkViews = new Dictionary<int, LandmarkView>();
        private readonly Dictionary<int, ZoneView> zoneViews = new Dictionary<int, ZoneView>();
        private readonly List<SpriteRenderer> chemistryOverlayPool = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> weatherParticlePool = new List<SpriteRenderer>();
        private readonly List<ActiveChemistryCell> activeChemistryScratch = new List<ActiveChemistryCell>();

        public int SelectedCombatUnitId { get; set; }
        public HashSet<int> SelectedSquadIds { get { return selectedSquadIds; } }
        private readonly HashSet<int> selectedSquadIds = new HashSet<int>();

        private void EnsureDirectorArt()
        {
            if (directorArt == null) directorArt = new DirectorPixelArt();
        }

        public void SyncDirector(IntegratedWorld world, GameSimulation sim, float alpha, SelectionState selection, Vector3 cameraFocusIso, float simTime)
        {
            EnsureDirectorArt();

            // 1) Foreground building occlusion cutout when Hero or selected workers/soldiers stand behind tall structures!
            ApplyForegroundOcclusionCutout(world, sim, selection);

            if (world == null || !world.HasDirector) return;
            DirectorWorldCoordinator dir = world.Director;

            SyncLandmarks(dir, simTime);
            SyncCaptureZones(dir, world.PlayerIndex);
            SyncCombatUnits(dir, world.PlayerIndex, alpha, simTime);
            SyncNeighborRealms(world, alpha, simTime);
            SyncChemistryTiles(dir, simTime);
            SyncWeatherParticles(dir.Chemistry.CurrentWeather, dir.Chemistry.CurrentPhase, cameraFocusIso, simTime);
        }

        private void ApplyForegroundOcclusionCutout(IntegratedWorld world, GameSimulation sim, SelectionState selection)
        {
            Unit hero = sim.LeaderHero;
            IList<Building> buildings = sim.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building b = buildings[i];
                if (!b.Completed) continue;
                BuildingView bv;
                if (!buildingViews.TryGetValue(b.Id, out bv)) continue;

                int hPx;
                if (!heights.TryGetValue(b.Def.Id, out hPx)) hPx = 12 + 6 * b.Def.Size;
                GridCoord bOrigin = new GridCoord(b.Origin.X, b.Origin.Y);

                double minOpacity = 1.0;
                if (hero != null)
                {
                    double op = CameraDirectorController.ComputeBuildingForegroundOpacity(bOrigin, b.Def.Size, hPx, hero.X, hero.Y);
                    if (op < minOpacity) minOpacity = op;
                }

                foreach (int uid in selection.Units)
                {
                    Unit u = sim.FindUnit(uid);
                    if (u == null) continue;
                    double op = CameraDirectorController.ComputeBuildingForegroundOpacity(bOrigin, b.Def.Size, hPx, u.X, u.Y);
                    if (op < minOpacity) minOpacity = op;
                }

                if (world != null && world.HasDirector)
                {
                    foreach (int cid in selectedSquadIds)
                    {
                        CombatUnit cu = world.Director.Tactical.FindUnit(cid);
                        if (cu == null) continue;
                        double op = CameraDirectorController.ComputeBuildingForegroundOpacity(bOrigin, b.Def.Size, hPx, cu.X, cu.Y);
                        if (op < minOpacity) minOpacity = op;
                    }
                }

                Color c = bv.BaseColor;
                c.a = (float)minOpacity;
                bv.Box.color = c;
            }
        }

        private void SyncCombatUnits(DirectorWorldCoordinator dir, int playerFaction, float alpha, float simTime)
        {
            alive.Clear();
            IList<CombatUnit> units = dir.Tactical.Units;
            int animTick = (int)Mathf.Floor(simTime * 7f);

            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit u = units[i];
                alive.Add(u.Id);
                CombatUnitView v;
                if (!combatViews.TryGetValue(u.Id, out v))
                {
                    v = CreateCombatUnitView(u, playerFaction);
                    combatViews.Add(u.Id, v);
                }

                float mx = Mathf.Lerp((float)u.PreviousX, (float)u.X, alpha);
                float my = Mathf.Lerp((float)u.PreviousY, (float)u.Y, alpha);
                Vector3 iso = IsoProjection.MapToWorld(mx, my);
                v.World = iso;
                v.Root.transform.localPosition = IsoProjection.MapToGround(mx, my);

                if (HideCharactersInMapView)
                {
                    v.Root.SetActive(false);
                    continue;
                }
                if (!v.Root.activeSelf) v.Root.SetActive(true);

                bool moving = Mathf.Abs((float)(u.X - u.PreviousX)) > 0.001f || Mathf.Abs((float)(u.Y - u.PreviousY)) > 0.001f;
                Sprite frame = directorArt.Soldier(u.Def.Id, moving ? (animTick + u.Id) : 0);
                if (v.Body.sprite != frame)
                {
                    v.Body.sprite = frame;
                    if (v.ShadowFilter != null) ShowShadow(v.ShadowFilter, v.ShadowRenderer, frame);
                }

                // Scale slightly up by upgrade tier (Tier 1..5) so veterans look imposing!
                float tierScale = 1f + (u.Tier - 1) * 0.08f;
                v.Body.transform.localScale = new Vector3(tierScale, tierScale, 1f);

                int order = IsoProjection.SortOrder(iso.y, 2);
                v.Body.sortingOrder = order;
                v.Ring.sortingOrder = order - 1;

                bool isFriendly = u.FactionIndex == playerFaction;
                bool isSelected = SelectedCombatUnitId == u.Id || selectedSquadIds.Contains(u.Id);
                bool hasSpec = u.Specialization != CombatSpecialization.None;
                v.Ring.enabled = isSelected || !isFriendly || (isFriendly && hasSpec);
                if (isSelected)
                    v.Ring.color = new Color(1f, 0.92f, 0.30f, 0.95f);
                else if (!isFriendly)
                    v.Ring.color = new Color(0.95f, 0.28f, 0.24f, 0.72f);
                else if (u.Specialization == CombatSpecialization.BulwarkArmor)
                    v.Ring.color = new Color(0.32f, 0.72f, 1f, 0.60f);
                else if (u.Specialization == CombatSpecialization.DeadeyeWeapons)
                    v.Ring.color = new Color(1f, 0.42f, 0.28f, 0.60f);
                else
                    v.Ring.color = new Color(0.28f, 0.95f, 0.62f, 0.60f);

                float hpFrac = Mathf.Clamp01((float)u.Hp / Mathf.Max(1, u.EffectiveMaxHp));
                float rationFrac = Mathf.Clamp01((float)u.FieldRation / Mathf.Max(1f, (float)u.EffectiveMaxRation));
                v.HpFill.transform.localScale = new Vector3(16f * hpFrac, 2.2f, 1f);
                v.HpFill.color = isFriendly ? new Color(0.35f, 0.94f, 0.48f) : new Color(0.96f, 0.32f, 0.28f);
                v.RationFill.enabled = isFriendly;
                if (isFriendly)
                    v.RationFill.transform.localScale = new Vector3(16f * rationFrac, 1.4f, 1f);

                // Specialization Crest beside HP bar
                Sprite crest = directorArt.SpecializationCrest(u.Specialization);
                v.SpecCrest.enabled = crest != null;
                if (crest != null) v.SpecCrest.sprite = crest;

                // Ranged Projectile Volley Streak when firing at a target!
                bool showShot = false;
                if (u.EffectiveAttackRangeCells >= 2 && u.LastTargetId != 0 && u.LastShotCooldownMark > 0.1)
                {
                    double elapsed = u.LastShotCooldownMark - u.AttackCooldown;
                    if (elapsed >= 0.0 && elapsed <= 0.26)
                    {
                        CombatUnit targetUnit = dir.Tactical.FindUnit(u.LastTargetId);
                        if (targetUnit != null)
                        {
                            float tProg = Mathf.Clamp01((float)(elapsed / 0.26));
                            Vector3 targetGround = IsoProjection.MapToGround((float)targetUnit.X, (float)targetUnit.Y);
                            Vector3 delta = targetGround - v.Root.transform.localPosition;
                            v.Projectile.transform.position = Vector3.Lerp(
                                v.Root.transform.position + Vector3.up * 0.42f,
                                v.Root.transform.parent != null
                                    ? v.Root.transform.parent.TransformPoint(targetGround + Vector3.up * 0.42f)
                                    : (targetGround + Vector3.up * 0.42f),
                                tProg);
                            v.Projectile.color = u.Def.RaceId == "elf" ? new Color(0.45f, 1f, 0.96f)
                                : u.Def.RaceId == "druid" ? new Color(0.45f, 1f, 0.48f)
                                : u.Def.RaceId == "zerg" ? new Color(0.68f, 1f, 0.28f)
                                : new Color(1f, 0.88f, 0.42f);
                            showShot = delta.sqrMagnitude > 0.01f;
                        }
                    }
                }
                v.Projectile.enabled = showShot;
            }

            RemoveStale(combatViews, delegate(CombatUnitView v) { UnityEngine.Object.Destroy(v.Root); });
        }

        private CombatUnitView CreateCombatUnitView(CombatUnit u, int playerFaction)
        {
            var v = new CombatUnitView();
            v.Root = new GameObject("CombatUnit_" + u.Id);
            v.Root.transform.SetParent(root, false);
            v.Root.transform.localRotation = IsoProjection.Billboard;

            v.Body = Child(v.Root, "Body", directorArt.Soldier(u.Def.Id, 0), Color.white, Vector3.zero, Vector3.one, false);
            Shadow(v.Body, 0.58f);
            v.ShadowFilter = CastShadow(v.Body);
            if (v.ShadowFilter != null) v.ShadowRenderer = v.ShadowFilter.GetComponent<MeshRenderer>();

            v.Ring = Child(v.Root, "Ring", sprites.TileOutline, new Color(1f, 0.92f, 0.3f), Vector3.zero, new Vector3(0.68f, 0.68f, 1f), true);
            v.BarBack = Child(v.Root, "BarBack", sprites.Pixel, new Color(0.06f, 0.06f, 0.08f, 0.80f), new Vector3(-0.25f, 0.82f, 0f), new Vector3(16f, 4f, 1f), true);
            v.BarBack.sortingOrder = BarOrder;
            v.HpFill = Child(v.Root, "HpFill", sprites.Pixel, Color.green, new Vector3(-0.25f, 0.84f, 0f), new Vector3(16f, 2.2f, 1f), true);
            v.HpFill.sortingOrder = BarOrder + 1;
            v.RationFill = Child(v.Root, "RationFill", sprites.Pixel, new Color(0.98f, 0.80f, 0.30f), new Vector3(-0.25f, 0.78f, 0f), new Vector3(16f, 1.4f, 1f), true);
            v.RationFill.sortingOrder = BarOrder + 1;
            v.SpecCrest = Child(v.Root, "SpecCrest", directorArt.SpecializationCrest(CombatSpecialization.BulwarkArmor), Color.white, new Vector3(-0.42f, 0.82f, 0f), new Vector3(0.85f, 0.85f, 1f), true);
            v.SpecCrest.sortingOrder = BarOrder + 2;
            v.SpecCrest.enabled = false;
            v.Projectile = Child(v.Root, "Projectile", directorArt.ProjectileStreak, Color.white, new Vector3(0f, 0.45f, 0f), new Vector3(1.1f, 1.1f, 1f), true);
            v.Projectile.sortingOrder = BarOrder + 3;
            v.Projectile.enabled = false;
            return v;
        }

        private void SyncLandmarks(DirectorWorldCoordinator dir, float simTime)
        {
            IList<FieldLandmarkState> list = dir.Hero.Landmarks;
            for (int i = 0; i < list.Count; i++)
            {
                FieldLandmarkState lm = list[i];
                LandmarkView v;
                if (!landmarkViews.TryGetValue(lm.Id, out v))
                {
                    v = new LandmarkView();
                    v.Root = new GameObject("Landmark_" + lm.Def.Id);
                    v.Root.transform.SetParent(root, false);
                    v.Root.transform.localRotation = IsoProjection.Billboard;
                    Vector3 iso = IsoProjection.MapToWorld(lm.Cell.X + 0.5f, lm.Cell.Y + 0.5f);
                    v.Root.transform.localPosition = IsoProjection.ToGround(iso);

                    v.Body = Child(v.Root, "Art", directorArt.Landmark(lm.Def.Kind, lm.Cleared), Color.white, Vector3.zero, Vector3.one * 1.12f, false);
                    v.Body.sortingOrder = IsoProjection.SortOrder(iso.y, 1);
                    Shadow(v.Body, 1.25f);
                    v.ShadowFilter = CastShadow(v.Body);
                    if (v.ShadowFilter != null) v.ShadowRenderer = v.ShadowFilter.GetComponent<MeshRenderer>();

                    Color ringCol = lm.Def.Kind == LandmarkKind.BossLair
                        ? new Color(1f, 0.36f, 0.22f, 0.82f)
                        : new Color(0.42f, 0.96f, 0.88f, 0.75f);
                    v.Ring = Child(v.Root, "AuraRing", sprites.TileOutline, ringCol, Vector3.zero, new Vector3(1.5f, 1.5f, 1f), true);
                    v.Ring.sortingOrder = OverlayOrder + 6;

                    v.BarBack = Child(v.Root, "BossBarBack", sprites.Pixel, new Color(0f, 0f, 0f, 0.82f), new Vector3(-0.55f, 1.75f, 0f), new Vector3(36f, 5f, 1f), true);
                    v.BarBack.sortingOrder = BarOrder;
                    v.BarFill = Child(v.Root, "BossBarFill", sprites.Pixel, new Color(1f, 0.32f, 0.22f), new Vector3(-0.55f, 1.75f, 0f), new Vector3(36f, 4f, 1f), true);
                    v.BarFill.sortingOrder = BarOrder + 1;
                    landmarkViews.Add(lm.Id, v);
                }

                Sprite desired = directorArt.Landmark(lm.Def.Kind, lm.Cleared);
                if (v.Body.sprite != desired)
                {
                    v.Body.sprite = desired;
                    if (v.ShadowFilter != null) ShowShadow(v.ShadowFilter, v.ShadowRenderer, desired);
                }

                float pulse = 1.42f + 0.12f * Mathf.Sin(simTime * 2.6f + lm.Id);
                v.Ring.enabled = !lm.Cleared;
                v.Ring.transform.localScale = new Vector3(pulse, pulse, 1f);

                bool showBossBar = lm.Def.Kind == LandmarkKind.BossLair && !lm.Cleared;
                v.BarBack.enabled = showBossBar;
                v.BarFill.enabled = showBossBar;
                if (showBossBar)
                {
                    float frac = Mathf.Clamp01((float)lm.BossHp / Mathf.Max(1, lm.Def.GuardianMaxHp));
                    v.BarFill.transform.localScale = new Vector3(36f * frac, 4f, 1f);
                    v.BarFill.color = lm.WeaknessExposed
                        ? new Color(0.38f, 0.92f, 1f) // Cyan flash when Water weakness is exposed!
                        : new Color(1f, 0.34f, 0.22f);
                }
            }
        }

        private void SyncCaptureZones(DirectorWorldCoordinator dir, int playerFaction)
        {
            IList<CaptureZoneState> zones = dir.Tactical.Zones;
            for (int i = 0; i < zones.Count; i++)
            {
                CaptureZoneState z = zones[i];
                ZoneView v;
                if (!zoneViews.TryGetValue(z.Id, out v))
                {
                    v = new ZoneView();
                    v.Root = new GameObject("CaptureZone_" + z.Id);
                    v.Root.transform.SetParent(root, false);
                    v.Root.transform.localRotation = IsoProjection.Billboard;
                    Vector3 iso = IsoProjection.MapToWorld(z.Center.X + 0.5f, z.Center.Y + 0.5f);
                    v.Root.transform.localPosition = IsoProjection.ToGround(iso);

                    v.Banner = Child(v.Root, "Banner", directorArt.Banner(0), Color.white, Vector3.zero, Vector3.one, false);
                    v.Banner.sortingOrder = IsoProjection.SortOrder(iso.y, 1);
                    Shadow(v.Banner, 0.55f);
                    CastShadow(v.Banner);

                    float ringScale = z.Radius * 2 + 0.5f;
                    v.TerritoryRing = Child(v.Root, "ZoneRing", sprites.DashedOutline, Color.white, Vector3.zero, new Vector3(ringScale, ringScale, 1f), true);
                    v.TerritoryRing.sortingOrder = OverlayOrder + 4;

                    v.BarBack = Child(v.Root, "ZoneBarBack", sprites.Pixel, new Color(0f, 0f, 0f, 0.75f), new Vector3(-0.38f, 1.15f, 0f), new Vector3(24f, 4f, 1f), true);
                    v.BarBack.sortingOrder = BarOrder;
                    v.BarFill = Child(v.Root, "ZoneBarFill", sprites.Pixel, Color.cyan, new Vector3(-0.38f, 1.15f, 0f), new Vector3(24f, 3.2f, 1f), true);
                    v.BarFill.sortingOrder = BarOrder + 1;
                    zoneViews.Add(z.Id, v);
                }

                int stateIdx = z.OwnerFaction == playerFaction ? 1 : (z.OwnerFaction >= 0 ? 2 : 0);
                v.Banner.sprite = directorArt.Banner(stateIdx);
                v.TerritoryRing.color = stateIdx == 1
                    ? new Color(0.38f, 0.78f, 1f, 0.72f)
                    : stateIdx == 2
                        ? new Color(1f, 0.36f, 0.30f, 0.72f)
                        : new Color(0.88f, 0.84f, 0.70f, 0.58f);

                bool showProgress = z.OwnerFaction != playerFaction || z.ControlProgress < 99.9;
                v.BarBack.enabled = showProgress;
                v.BarFill.enabled = showProgress;
                if (showProgress)
                {
                    float frac = Mathf.Clamp01((float)(z.ControlProgress / 100.0));
                    v.BarFill.transform.localScale = new Vector3(24f * frac, 3.2f, 1f);
                    v.BarFill.color = (z.OwnerFaction == playerFaction || z.ContestingFaction == playerFaction)
                        ? new Color(0.40f, 0.86f, 1f)
                        : new Color(0.95f, 0.78f, 0.36f);
                }
            }
        }

        private void SyncChemistryTiles(DirectorWorldCoordinator dir, float simTime)
        {
            dir.Chemistry.CollectActiveCells(activeChemistryScratch);
            int frame = (int)Mathf.Floor(simTime * 6f);
            if (frame < 0) frame = 0;

            int count = Mathf.Min(96, activeChemistryScratch.Count);
            for (int i = 0; i < count; i++)
            {
                ActiveChemistryCell cell = activeChemistryScratch[i];
                if (i == chemistryOverlayPool.Count)
                {
                    bool isGroundHalo = false;
                    SpriteRenderer sr = CreateRenderer("ChemFx_" + i, directorArt.ParticleDot, Color.white, OverlayOrder + 18, isGroundHalo);
                    chemistryOverlayPool.Add(sr);
                }

                SpriteRenderer fx = chemistryOverlayPool[i];
                fx.enabled = true;
                bool groundOverlay = (cell.Flags & (CellElementFlags.Burning | CellElementFlags.Shocked | CellElementFlags.Steam)) == 0;
                Dress(fx, groundOverlay);
                fx.sprite = directorArt.ChemistryEffect(cell.Flags, frame + i);
                Vector3 iso = IsoProjection.MapToWorld(cell.Cell.X + 0.5f, cell.Cell.Y + 0.5f);
                fx.transform.localPosition = IsoProjection.ToGround(iso);
                fx.sortingOrder = groundOverlay ? (OverlayOrder + 14) : IsoProjection.SortOrder(iso.y, 6);
            }

            for (int i = count; i < chemistryOverlayPool.Count; i++)
                chemistryOverlayPool[i].enabled = false;
        }

        private void SyncWeatherParticles(WeatherKind weather, TimeOfDayPhase phase, Vector3 focusIso, float time)
        {
            bool rain = weather == WeatherKind.Rain;
            bool fireflies = !rain && (weather == WeatherKind.ManaTide || phase == TimeOfDayPhase.Night || phase == TimeOfDayPhase.Dusk || weather == WeatherKind.DryWind);
            int targetCount = rain ? 26 : (fireflies ? 16 : 0);

            for (int i = 0; i < targetCount; i++)
            {
                if (i == weatherParticlePool.Count)
                {
                    SpriteRenderer p = CreateRenderer("AtmosphereMote_" + i, directorArt.ParticleDot, Color.white, BarOrder + 5, true);
                    weatherParticlePool.Add(p);
                }
                SpriteRenderer sr = weatherParticlePool[i];
                sr.enabled = true;

                if (rain)
                {
                    sr.sprite = directorArt.RainStreak;
                    sr.color = new Color(0.75f, 0.90f, 1f, 0.72f);
                    float cycle = Mathf.Repeat(time * 2.4f + i * 0.137f, 1f);
                    float ox = ((i * 37) % 29 - 14) * 0.34f - cycle * 1.1f;
                    float oy = 3.2f - cycle * 6.4f + ((i * 19) % 11 - 5) * 0.18f;
                    sr.transform.localPosition = IsoProjection.Lift(focusIso, ox, oy);
                    sr.transform.localScale = Vector3.one;
                }
                else
                {
                    sr.sprite = directorArt.ParticleDot;
                    Color moteColor = weather == WeatherKind.ManaTide
                        ? new Color(0.45f, 1f, 0.88f, 0.80f)
                        : new Color(1f, 0.90f, 0.46f, 0.78f);
                    moteColor.a *= 0.55f + 0.45f * Mathf.Sin(time * 3.1f + i * 1.7f);
                    sr.color = moteColor;
                    float ox = ((i * 41) % 25 - 12) * 0.36f + Mathf.Sin(time * 0.8f + i) * 0.45f;
                    float oy = ((i * 23) % 17 - 8) * 0.24f + Mathf.Cos(time * 0.9f + i * 1.3f) * 0.30f;
                    sr.transform.localPosition = IsoProjection.Lift(focusIso, ox, oy);
                    sr.transform.localScale = Vector3.one * 1.2f;
                }
            }

            for (int i = targetCount; i < weatherParticlePool.Count; i++)
                weatherParticlePool[i].enabled = false;
        }

        public int PickCombatUnit(Vector3 isoWorld)
        {
            int bestId = 0;
            float bestDist = 0.62f * 0.62f;
            foreach (KeyValuePair<int, CombatUnitView> pair in combatViews)
            {
                Vector3 pos = pair.Value.World;
                float dx = isoWorld.x - pos.x;
                float dy = (isoWorld.y - 0.25f) - pos.y;
                float d = dx * dx + dy * dy;
                if (d < bestDist)
                {
                    bestDist = d;
                    bestId = pair.Key;
                }
            }
            return bestId;
        }

        public int PickLandmark(IntegratedWorld world, Vector3 isoWorld)
        {
            if (world == null || !world.HasDirector) return 0;
            IList<FieldLandmarkState> list = world.Director.Hero.Landmarks;
            int bestId = 0;
            float bestDist = 1.05f * 1.05f;
            for (int i = 0; i < list.Count; i++)
            {
                FieldLandmarkState lm = list[i];
                Vector3 pos = IsoProjection.MapToWorld(lm.Cell.X + 0.5f, lm.Cell.Y + 0.5f);
                float dx = isoWorld.x - pos.x;
                float dy = (isoWorld.y - 0.35f) - pos.y;
                float d = dx * dx + dy * dy;
                if (d < bestDist)
                {
                    bestDist = d;
                    bestId = lm.Id;
                }
            }
            return bestId;
        }
    }
}
