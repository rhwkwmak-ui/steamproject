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
            public int PreviousHealth;
            public float FeedbackEnds;
            public float PreviousCastFlash;
            public bool LastHitWasDamage;
            public SpriteRenderer SpecCrest;
            public SpriteRenderer Projectile;
            public MeshFilter ShadowFilter;
            public MeshRenderer ShadowRenderer;
            public Vector3 World;
            public double PreviousCooldown = -1;
            public float AttackStarted = -10f;
            public int LastStep;
            public bool FacingBack;
        }

        private sealed class LandmarkView
        {
            public GameObject Root;
            public SpriteRenderer Body;
            public MeshRenderer Prop3D;
            public SpriteRenderer RuneRing;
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
            public MeshRenderer Shrine3D;
            public SpriteRenderer GraceRune;
            public SpriteRenderer TerritoryRing;
            public SpriteRenderer BarBack;
            public SpriteRenderer BarFill;
        }

        private sealed class SpawnerView
        {
            public GameObject Root;
            public SpriteRenderer Body;
            public MeshRenderer Mesh3D;
            public SpriteRenderer GlowHalo;
            public SpriteRenderer Ring;
            public SpriteRenderer BarBack;
            public SpriteRenderer BarFill;
            public MeshFilter ShadowFilter;
            public MeshRenderer ShadowRenderer;
            public Vector3 World;
        }

        private DirectorPixelArt directorArt;
        private readonly Dictionary<int, CombatUnitView> combatViews = new Dictionary<int, CombatUnitView>();
        private readonly Dictionary<int, LandmarkView> landmarkViews = new Dictionary<int, LandmarkView>();
        private readonly Dictionary<int, ZoneView> zoneViews = new Dictionary<int, ZoneView>();
        private readonly Dictionary<int, SpawnerView> spawnerViews = new Dictionary<int, SpawnerView>();
        private readonly Dictionary<int, CombatUnitView> grailHeroViews = new Dictionary<int, CombatUnitView>();
        private readonly Dictionary<int, CombatUnitView> monsterViews = new Dictionary<int, CombatUnitView>();
        private readonly List<SpriteRenderer> chemistryOverlayPool = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> weatherParticlePool = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> rallyPathDotPool = new List<SpriteRenderer>();
        private readonly List<ActiveChemistryCell> activeChemistryScratch = new List<ActiveChemistryCell>();
        private SpriteRenderer attackBeaconSprite;
        private SpriteRenderer attackBeaconRing;

        public int SelectedCombatUnitId { get; set; }
        public int SelectedSpawnerId { get; set; }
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
            SyncBloodSpawners(dir, world.PlayerIndex, simTime);
            SyncGrailHeroes(dir, alpha, simTime);
            SyncTribulationMonsters(dir, alpha, simTime);
            SyncRaidRoad(dir, simTime);
            SyncCombatUnits(dir, world.PlayerIndex, alpha, simTime);
            SyncNeighborRealms(world, alpha, simTime);
            SyncChemistryTiles(dir, simTime);
            SyncWeatherParticles(dir.Chemistry.CurrentWeather, dir.Chemistry.CurrentPhase, cameraFocusIso, simTime);
            UpdateCombatBursts(simTime);
            UpdateMystic(simTime);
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
                if (bv.Mesh3D != null) diorama.SetStyle(bv.Mesh3D, Color.white, (float)minOpacity);
            }
        }

        private void SyncCombatUnits(DirectorWorldCoordinator dir, int playerFaction, float alpha, float simTime)
        {
            alive.Clear();
            IList<CombatUnit> units = dir.Tactical.Units;
            int animTick = (int)Mathf.Floor(simTime * 7f);
            int walkTick = (int)Mathf.Floor(simTime * WalkFramesPerSecond);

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
                int role = u.Def.Role == CombatUnitRole.Elite ? 3 : u.Def.Role == CombatUnitRole.Ranged ? 2 : 1;
                int row = CrownArt.Race(u.Def.RaceId) * 6 + role;
                // Every new reload is one attack, whether it hit a rival squad, a raid monster or a hero.
                bool ranged = u.EffectiveAttackRangeCells >= 2;
                if (v.PreviousCooldown >= 0 && u.AttackCooldown > v.PreviousCooldown + 0.15)
                {
                    v.AttackStarted = simTime;
                    double tx, ty;
                    if (TryAttackTarget(dir, u, playerFaction, out tx, out ty))
                    {
                        v.Body.flipX = tx - u.X < ty - u.Y;
                        if (ranged) LaunchShot(mx, my, (float)tx, (float)ty, ArrowKind(u.Def.RaceId), ArrowColor(u.Def.RaceId), simTime + 0.26f);
                    }
                }
                v.PreviousCooldown = u.AttackCooldown;
                int attack = AttackFrame(v.AttackStarted, simTime);
                if (moving)
                {
                    double dx = u.X - u.PreviousX, dy = u.Y - u.PreviousY;
                    if (attack < 0) v.Body.flipX = dx < dy;
                    if (System.Math.Abs(dx + dy) > 0.0005) v.FacingBack = (dx + dy) > 0.0;
                    StepDust(ref v.LastStep, walkTick + u.Id, mx, my, simTime);
                }
                Sprite frame = u.Def.RaceId == "neutral"
                    ? CrownArt.Actor(role == 2 ? 27 : 26, (moving ? walkTick : animTick) + u.Id, moving, attack, v.FacingBack)
                    : CrownArt.Actor(row, (moving ? walkTick : animTick) + u.Id, moving, attack, v.FacingBack);
                if (v.Body.sprite != frame)
                {
                    v.Body.sprite = frame;
                    if (v.ShadowFilter != null) ShowShadow(v.ShadowFilter, v.ShadowRenderer, frame);
                }

                // Scale slightly up by upgrade tier (Tier 1..5) + juicy hit-recoil squash-and-stretch!
                if (v.PreviousHealth > 0 && u.Hp != v.PreviousHealth)
                {
                    int delta = u.Hp - v.PreviousHealth;
                    bool damaged = delta < 0;
                    v.LastHitWasDamage = damaged;
                    v.FeedbackEnds = simTime + .18f;
                    v.Body.color = damaged ? new Color(1f, .42f, .36f) : new Color(.48f, 1f, .68f);
                    if (damaged)
                        SpawnImpactBurst(mx, my, new Color(1f, 0.62f, 0.30f, 0.85f), 0.95f, 0.22f, false, simTime);
                    if (OnCombatFeedback != null && Mathf.Abs(delta) >= 2)
                        OnCombatFeedback(iso, Mathf.Abs(delta), Mathf.Abs(delta) >= 35, !damaged);
                }
                float hitPunchX = 1f;
                float hitPunchY = 1f;
                float hitHop = 0f;
                if (v.FeedbackEnds > 0)
                {
                    if (simTime >= v.FeedbackEnds)
                    {
                        v.Body.color = Color.white;
                        v.FeedbackEnds = 0;
                    }
                    else if (v.LastHitWasDamage)
                    {
                        float p = Mathf.Clamp01((v.FeedbackEnds - simTime) / 0.18f);
                        hitPunchX = 1f + 0.18f * p;
                        hitPunchY = 1f - 0.14f * p;
                        hitHop = 0.08f * p;
                    }
                }
                v.PreviousHealth = u.Hp;
                float tierScale = 1f + (u.Tier - 1) * 0.08f;
                v.Body.transform.localScale = new Vector3(tierScale * hitPunchX, tierScale * hitPunchY, 1f);
                v.Body.transform.localPosition = new Vector3(0f, hitHop, 0f);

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

                v.Projectile.enabled = false;   // flying shots live in PrototypeMapView.Mystic
            }

            RemoveStale(combatViews, delegate(CombatUnitView v) { UnityEngine.Object.Destroy(v.Root); });
        }

        private CombatUnitView CreateCombatUnitView(CombatUnit u, int playerFaction)
        {
            var v = new CombatUnitView();
            v.Root = new GameObject("CombatUnit_" + u.Id);
            v.Root.transform.SetParent(root, false);
            v.Root.transform.localRotation = IsoProjection.Billboard;

            v.Body = Child(v.Root, "Body", CrownArt.Actor(CrownArt.Race(u.Def.RaceId)*6+1,0), Color.white, Vector3.zero, Vector3.one, false);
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
                    if (diorama.Available)
                    {
                        Vector3 groundPos = IsoProjection.ToGround(iso);
                        if (lm.Def.Kind == LandmarkKind.BossLair)
                        {
                            // Elden Ring rocky volcanic boss arena behind the 2D Flame Dragon sprite!
                            v.Prop3D = diorama.Spawn(root, "Lair3D_" + lm.Id, "lair", groundPos, 1.05f, 0f, true);
                        }
                        else
                        {
                            string lmModel = lm.Def.Kind == LandmarkKind.AncientRuin ? "ruin_arch" : "grace_shrine";
                            v.Prop3D = diorama.Spawn(root, "Landmark3D_" + lm.Id, lmModel, groundPos, 0.92f, 0f, true);
                            if (v.Prop3D != null) v.Body.enabled = false;
                        }
                    }
                    if (v.Body.enabled)
                    {
                        Shadow(v.Body, 1.25f);
                        v.ShadowFilter = CastShadow(v.Body);
                        if (v.ShadowFilter != null) v.ShadowRenderer = v.ShadowFilter.GetComponent<MeshRenderer>();
                    }
                    if (lm.Def.Kind != LandmarkKind.BossLair)
                    {
                        v.RuneRing = Child(v.Root, "LandmarkRune", CrownArt.Mystic(8), new Color(1f, 0.88f, 0.45f, 0.65f), new Vector3(0f, 0.06f, 0f), Vector3.one * 1.35f, true);
                        v.RuneRing.sortingOrder = OverlayOrder + 7;
                    }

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

                Sprite desired = lm.Def.Kind == LandmarkKind.BossLair && !lm.Cleared
                    ? CrownArt.Ember((int)(simTime*4)) : directorArt.Landmark(lm.Def.Kind, lm.Cleared);
                if (v.Body.enabled && v.Body.sprite != desired)
                {
                    v.Body.sprite = desired;
                    if (v.ShadowFilter != null) ShowShadow(v.ShadowFilter, v.ShadowRenderer, desired);
                }
                if (lm.Def.Kind == LandmarkKind.BossLair && lm.Cleared) v.Body.enabled = false;
                if (v.RuneRing != null)
                {
                    v.RuneRing.enabled = !lm.Cleared;
                    if (!lm.Cleared)
                    {
                        float rPulse = 1.28f + 0.14f * Mathf.Sin(simTime * 2.8f + lm.Id);
                        v.RuneRing.transform.localScale = Vector3.one * rPulse;
                    }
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
                    if (diorama.Available)
                    {
                        // Elden Ring Site of Grace golden capture shrine!
                        v.Shrine3D = diorama.Spawn(root, "GraceShrine3D_" + z.Id, "grace_shrine", IsoProjection.ToGround(iso), 0.90f, 0f, true);
                        if (v.Shrine3D != null) v.Banner.enabled = false;
                    }
                    if (v.Banner.enabled)
                    {
                        Shadow(v.Banner, 0.55f);
                        CastShadow(v.Banner);
                    }
                    v.GraceRune = Child(v.Root, "GraceRune", CrownArt.Mystic(8), new Color(1f, 0.88f, 0.42f, 0.72f), new Vector3(0f, 0.05f, 0f), Vector3.one * 1.45f, true);
                    v.GraceRune.sortingOrder = OverlayOrder + 6;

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
                if (v.GraceRune != null)
                {
                    v.GraceRune.color = stateIdx == 1
                        ? new Color(1f, 0.88f, 0.42f, 0.82f)
                        : stateIdx == 2
                            ? new Color(1f, 0.36f, 0.28f, 0.78f)
                            : new Color(0.86f, 0.82f, 0.62f, 0.58f);
                }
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
                // Ground overlays ignore depth, so a mana tide must stay faint over trees and the keep.
                fx.color = cell.Flags == CellElementFlags.ManaCharged ? new Color(1f, 1f, 1f, .28f) : Color.white;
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
            int targetCount = rain ? 26 : (fireflies ? 18 : 14);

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
                else if (!fireflies)
                {
                    // Blossom petals drift through the daylight.
                    float drift = Mathf.Repeat(time * 0.055f + i * 0.0714f, 1f);
                    sr.sprite = CrownArt.Mystic(4 + ((int)(time * 3f + i) & 3));
                    sr.color = new Color(1f, 0.92f, 0.97f, 0.62f * Mathf.Sin(drift * Mathf.PI));
                    float px = ((i * 31) % 27 - 13) * 0.42f + drift * 2.6f + Mathf.Sin(time * 0.9f + i) * 0.3f;
                    float py = ((i * 17) % 15 - 7) * 0.38f + 1.4f - drift * 2.8f;
                    sr.transform.localPosition = IsoProjection.Lift(focusIso, px, py);
                    sr.transform.localScale = Vector3.one * (0.10f + 0.02f * (i % 3));
                }
                else
                {
                    sr.sprite = CrownArt.Mystic(10);
                    Color moteColor = weather == WeatherKind.ManaTide
                        ? new Color(0.45f, 1f, 0.88f, 0.80f)
                        : (i & 1) == 0 ? new Color(1f, 0.90f, 0.56f, 0.80f) : new Color(0.80f, 0.74f, 1f, 0.72f);
                    moteColor.a *= 0.55f + 0.45f * Mathf.Sin(time * 3.1f + i * 1.7f);
                    sr.color = moteColor;
                    float ox = ((i * 41) % 25 - 12) * 0.36f + Mathf.Sin(time * 0.8f + i) * 0.45f;
                    float oy = ((i * 23) % 17 - 8) * 0.24f + Mathf.Cos(time * 0.9f + i * 1.3f) * 0.30f;
                    sr.transform.localPosition = IsoProjection.Lift(focusIso, ox, oy);
                    sr.transform.localScale = Vector3.one * (0.22f + 0.05f * (i % 3));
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

        public int PickCombatSpawner(IntegratedWorld world, Vector3 isoWorld)
        {
            if (world == null || !world.HasDirector) return 0;
            IList<CombatSpawnerBuilding> list = world.Director.Spawners.Spawners;
            int bestId = 0;
            float bestDist = 1.15f * 1.15f;
            for (int i = 0; i < list.Count; i++)
            {
                CombatSpawnerBuilding s = list[i];
                if (s.FactionIndex != world.PlayerIndex) continue;
                Vector3 pos = IsoProjection.MapToWorld(s.Cell.X + 0.5f, s.Cell.Y + 0.5f);
                float dx = isoWorld.x - pos.x;
                float dy = (isoWorld.y - 0.35f) - pos.y;
                float d = dx * dx + dy * dy;
                if (d < bestDist)
                {
                    bestDist = d;
                    bestId = s.Id;
                }
            }
            return bestId;
        }

        private void SyncBloodSpawners(DirectorWorldCoordinator dir, int playerFaction, float simTime)
        {
            if (dir.Spawners == null) return;
            alive.Clear();
            IList<CombatSpawnerBuilding> list = dir.Spawners.Spawners;
            int dotIndex = 0;

            for (int i = 0; i < list.Count; i++)
            {
                CombatSpawnerBuilding s = list[i];
                alive.Add(s.Id);
                SpawnerView v;
                if (!spawnerViews.TryGetValue(s.Id, out v))
                {
                    v = CreateSpawnerView(s);
                    spawnerViews.Add(s.Id, v);
                }

                bool isKeep = s.Kind == CombatSpawnerKind.CastleKeep;
                Vector3 iso = IsoProjection.MapToWorld(s.Cell.X + 0.5f, s.Cell.Y + 0.5f);
                v.World = iso;
                v.Root.transform.localPosition = IsoProjection.MapToGround(s.Cell.X + 0.5f, s.Cell.Y + 0.5f);

                // Keep uses the existing rendered castle mesh; only show floating spawn progress bar + selection ring.
                bool show3D = !isKeep && v.Mesh3D != null;
                v.Body.enabled = !isKeep && !show3D;
                if (v.Mesh3D != null)
                {
                    v.Mesh3D.enabled = !isKeep;
                    if (!isKeep)
                    {
                        v.Mesh3D.transform.localPosition = IsoProjection.MapToGround(s.Cell.X + 0.5f, s.Cell.Y + 0.5f);
                        float flash3D = (float)s.LastSpawnFlash;
                        diorama.SetStyle(v.Mesh3D, flash3D > 0.01f ? Color.Lerp(Color.white, new Color(1.25f, 1.12f, 0.75f), flash3D * 0.65f) : Color.white, 1f);
                    }
                }
                if (v.GlowHalo != null)
                {
                    v.GlowHalo.enabled = !isKeep;
                    if (!isKeep)
                    {
                        float pulse = 0.85f + 0.15f * Mathf.Sin(simTime * 5.8f + s.Id);
                        v.GlowHalo.color = new Color(1f, 0.72f, 0.32f, 0.42f * pulse);
                        v.GlowHalo.transform.localScale = Vector3.one * (1.85f * pulse);
                    }
                }
                if (v.ShadowRenderer != null) v.ShadowRenderer.enabled = !isKeep;

                int order = IsoProjection.SortOrder(iso.y, 1);
                if (!isKeep)
                {
                    Sprite sp = s.Kind == CombatSpawnerKind.RangedOutpost
                        ? directorArt.RangedOutpostSprite
                        : directorArt.ForwardBarracksSprite;
                    if (v.Body.sprite != sp)
                    {
                        v.Body.sprite = sp;
                        if (v.ShadowFilter != null) ShowShadow(v.ShadowFilter, v.ShadowRenderer, sp);
                    }
                    v.Body.sortingOrder = order;
                    float flash = (float)s.LastSpawnFlash;
                    v.Body.color = flash > 0.01f
                        ? Color.Lerp(Color.white, new Color(1f, 0.92f, 0.60f), flash * 0.65f)
                        : Color.white;
                }

                bool selected = SelectedSpawnerId == s.Id;
                v.Ring.enabled = !isKeep || selected;
                v.Ring.sortingOrder = OverlayOrder + 12;
                v.Ring.color = selected
                    ? new Color(1f, 0.92f, 0.28f, 0.95f)
                    : (s.AutoSpawnEnabled ? new Color(0.95f, 0.56f, 0.26f, 0.65f) : new Color(0.56f, 0.58f, 0.64f, 0.50f));

                float prog = (float)s.Progress01;
                float barY = isKeep ? 1.73f : 1.50f;
                float barW = isKeep ? 32f : 26f;
                v.BarBack.transform.localPosition = new Vector3(-barW * 0.0156f, barY, 0f);
                v.BarFill.transform.localPosition = new Vector3(-barW * 0.0156f, barY, 0f);
                v.BarBack.transform.localScale = new Vector3(barW, 4.2f, 1f);
                v.BarFill.transform.localScale = new Vector3(barW * prog, 2.8f, 1f);
                v.BarFill.color = !s.AutoSpawnEnabled || !dir.Spawners.GlobalAutoSpawnEnabled
                    ? new Color(0.55f, 0.58f, 0.65f)
                    : (s.SpawnRole == CombatUnitRole.Elite ? new Color(0.98f, 0.80f, 0.25f)
                        : s.SpawnRole == CombatUnitRole.Ranged ? new Color(0.32f, 0.82f, 1f)
                        : new Color(0.86f, 0.90f, 0.97f));   // training progress: never red, which reads as lost health

                // Animated dashed march path from spawner to target Attack Zone (when visible & friendly)
                if (s.FactionIndex == playerFaction && s.AutoSpawnEnabled && dir.Spawners.GlobalAutoSpawnEnabled)
                {
                    GridCoord target = s.UseGlobalAttackZone ? dir.Spawners.GlobalAttackZoneCell : s.AttackZoneCell;
                    Vector3 startG = IsoProjection.MapToGround(s.Cell.X + 0.5f, s.Cell.Y + 0.5f);
                    Vector3 endG = IsoProjection.MapToGround(target.X + 0.5f, target.Y + 0.5f);
                    float dist = Vector3.Distance(startG, endG);
                    int dots = Mathf.Clamp(Mathf.FloorToInt(dist * 1.15f), 2, 10);
                    float marchPhase = Mathf.Repeat(simTime * 0.9f, 1f);
                    for (int d = 0; d < dots; d++)
                    {
                        float t = Mathf.Repeat((d + marchPhase) / dots, 1f);
                        SpriteRenderer dr = GetOrCreateRallyDot(dotIndex++);
                        dr.enabled = true;
                        dr.transform.localPosition = Vector3.Lerp(startG, endG, t) + Vector3.up * 0.14f;
                        dr.color = s.SpawnRole == CombatUnitRole.Ranged
                            ? new Color(0.42f, 0.88f, 1f, 0.68f)
                            : new Color(1f, 0.78f, 0.28f, 0.72f);
                        dr.transform.localScale = Vector3.one * (0.65f + 0.30f * Mathf.Sin(t * Mathf.PI));
                    }
                }
            }

            RemoveStale(spawnerViews, delegate(SpawnerView v)
            {
                UnityEngine.Object.Destroy(v.Root);
                if (v.Mesh3D != null) UnityEngine.Object.Destroy(v.Mesh3D.gameObject);
            });

            for (int i = dotIndex; i < rallyPathDotPool.Count; i++)
                rallyPathDotPool[i].enabled = false;

            // Global Attack Zone pulsing Target Beacon & territory ring
            if (attackBeaconSprite == null)
            {
                attackBeaconSprite = CreateRenderer("BloodAttackBeacon", directorArt.AttackZoneBeacon, Color.white, BarOrder - 2, true);
                attackBeaconRing = CreateRenderer("BloodAttackRing", sprites.DashedOutline, new Color(1f, 0.42f, 0.26f, 0.85f), OverlayOrder + 18, true);
            }
            GridCoord zone = dir.Spawners.GlobalAttackZoneCell;
            Vector3 zoneG = IsoProjection.MapToGround(zone.X + 0.5f, zone.Y + 0.5f);
            float bPulse = 1f + 0.12f * Mathf.Sin(simTime * 4.2f);
            attackBeaconSprite.enabled = true;
            attackBeaconSprite.transform.localPosition = zoneG + Vector3.up * (0.38f + 0.08f * Mathf.Sin(simTime * 3.2f));
            attackBeaconSprite.transform.localScale = Vector3.one * (1.15f * bPulse);

            attackBeaconRing.enabled = true;
            attackBeaconRing.transform.localPosition = zoneG;
            float rScale = Mathf.Max(2.2f, dir.Spawners.GlobalAttackZoneRadius * 1.45f) * (0.96f + 0.05f * Mathf.Sin(simTime * 3.2f));
            attackBeaconRing.transform.localScale = new Vector3(rScale, rScale, 1f);
        }

        private SpawnerView CreateSpawnerView(CombatSpawnerBuilding s)
        {
            var v = new SpawnerView();
            v.Root = new GameObject("CombatSpawner_" + s.Id);
            v.Root.transform.SetParent(root, false);
            v.Root.transform.localRotation = IsoProjection.Billboard;

            Sprite sp = s.Kind == CombatSpawnerKind.RangedOutpost
                ? directorArt.RangedOutpostSprite
                : directorArt.ForwardBarracksSprite;
            v.Body = Child(v.Root, "Body", sp, Color.white, Vector3.zero, Vector3.one, false);
            if (diorama.Available && s.Kind != CombatSpawnerKind.CastleKeep)
            {
                string spModel = s.Kind == CombatSpawnerKind.RangedOutpost ? "outpost" : "barracks";
                v.Mesh3D = diorama.Spawn(root, "Spawner3D_" + s.Id, spModel, IsoProjection.MapToGround(s.Cell.X + 0.5f, s.Cell.Y + 0.5f), s.Kind == CombatSpawnerKind.RangedOutpost ? 0.85f : 0.90f, 0f, true);
                if (v.Mesh3D != null) v.Body.enabled = false;
            }
            if (v.Mesh3D == null)
            {
                Shadow(v.Body, 1.05f);
                v.ShadowFilter = CastShadow(v.Body);
                if (v.ShadowFilter != null) v.ShadowRenderer = v.ShadowFilter.GetComponent<MeshRenderer>();
            }

            v.GlowHalo = Child(v.Root, "BrazierGlow", directorArt.WarmGlowHalo, new Color(1f, 0.72f, 0.32f, 0.4f), new Vector3(0f, 0.48f, 0f), Vector3.one * 1.8f, true);
            v.GlowHalo.sortingOrder = BarOrder - 4;

            v.Ring = Child(v.Root, "Ring", sprites.TileOutline, new Color(1f, 0.62f, 0.28f), Vector3.zero, new Vector3(1.65f, 1.65f, 1f), true);
            v.BarBack = Child(v.Root, "SpawnBarBack", sprites.Pixel, new Color(0.05f, 0.05f, 0.08f, 0.88f), new Vector3(-0.4f, 1.5f, 0f), new Vector3(26f, 4.2f, 1f), true);
            v.BarBack.sortingOrder = BarOrder + 2;
            v.BarFill = Child(v.Root, "SpawnBarFill", sprites.Pixel, new Color(1f, 0.48f, 0.28f), new Vector3(-0.4f, 1.5f, 0f), new Vector3(26f, 2.8f, 1f), true);
            v.BarFill.sortingOrder = BarOrder + 3;
            return v;
        }

        private SpriteRenderer GetOrCreateRallyDot(int index)
        {
            while (rallyPathDotPool.Count <= index)
            {
                SpriteRenderer sr = CreateRenderer("RallyPathDot_" + rallyPathDotPool.Count, directorArt.PathDashDot, Color.white, OverlayOrder + 22, true);
                rallyPathDotPool.Add(sr);
            }
            return rallyPathDotPool[index];
        }

        private void SyncGrailHeroes(DirectorWorldCoordinator dir, float alpha, float simTime)
        {
            if (dir.GrailHeroes == null) return;
            alive.Clear();
            IList<GrailHeroUnit> list = dir.GrailHeroes.Heroes;
            int animTick = (int)Mathf.Floor(simTime * 7f);
            int walkTick = (int)Mathf.Floor(simTime * WalkFramesPerSecond);

            for (int i = 0; i < list.Count; i++)
            {
                GrailHeroUnit h = list[i];
                alive.Add(h.Id);
                CombatUnitView v;
                if (!grailHeroViews.TryGetValue(h.Id, out v))
                {
                    v = new CombatUnitView();
                    v.Root = new GameObject("GrailHero_" + h.Id);
                    v.Root.transform.SetParent(root, false);
                    v.Root.transform.localRotation = IsoProjection.Billboard;
                    v.Body = Child(v.Root, "Body", CrownArt.Actor(4,0), Color.white, Vector3.zero, Vector3.one, false);
                    Shadow(v.Body, 0.70f);
                    v.Ring = Child(v.Root, "Ring", sprites.TileOutline, Color.white, Vector3.zero, new Vector3(0.95f, 0.95f, 1f), true);
                    v.BarBack = Child(v.Root, "BarBack", sprites.Pixel, new Color(0.06f, 0.06f, 0.08f, 0.85f), new Vector3(-0.30f, 1.05f, 0f), new Vector3(20f, 3.8f, 1f), true);
                    v.BarBack.sortingOrder = BarOrder;
                    v.HpFill = Child(v.Root, "HpFill", sprites.Pixel, new Color(0.35f, 0.94f, 0.55f), new Vector3(-0.30f, 1.05f, 0f), new Vector3(20f, 2.4f, 1f), true);
                    v.HpFill.sortingOrder = BarOrder + 1;
                    v.Projectile=Child(v.Root,"Element",sprites.Pixel,Color.white,Vector3.zero,Vector3.one,true);
                    v.Projectile.sortingOrder=BarOrder-1;
                    grailHeroViews.Add(h.Id, v);
                }

                float mx = Mathf.Lerp((float)h.PreviousX, (float)h.X, alpha);
                float my = Mathf.Lerp((float)h.PreviousY, (float)h.Y, alpha);
                Vector3 iso = IsoProjection.MapToWorld(mx, my);
                v.World = iso;
                v.Root.transform.localPosition = IsoProjection.MapToGround(mx, my);
                v.Root.SetActive(!HideCharactersInMapView);
                if (HideCharactersInMapView) continue;

                v.Body.color=h.Recovery>0?new Color(.55f,.6f,.75f,.55f):Color.white;
                v.Projectile.enabled = false;
                // Each fresh cast: turn to the target, play the strike and send its own magic.
                if (h.Recovery <= 0 && h.Flash > v.PreviousCastFlash + 0.05f)
                {
                    v.AttackStarted = simTime;
                    float cx = (float)h.CastX, cy = (float)h.CastY;
                    if (Mathf.Abs((cx - mx) - (cy - my)) > 0.05f) v.Body.flipX = cx - mx < cy - my;
                    CastHeroMagic(h.ArchetypeId, h.Healing, mx, my, cx, cy, simTime);
                }
                v.PreviousCastFlash = (float)h.Flash;
                bool heroMoving = h.X != h.PreviousX || h.Y != h.PreviousY;
                int heroAttack = AttackFrame(v.AttackStarted, simTime);
                if (heroMoving)
                {
                    double dx = h.X - h.PreviousX, dy = h.Y - h.PreviousY;
                    if (heroAttack < 0) v.Body.flipX = dx < dy;
                    if (System.Math.Abs(dx + dy) > 0.0005) v.FacingBack = (dx + dy) > 0.0;
                    StepDust(ref v.LastStep, walkTick + h.Id, mx, my, simTime);
                }
                v.Body.sprite = CrownArt.Hero(h.ArchetypeId, (heroMoving ? walkTick : animTick) + h.Id, heroMoving, heroAttack, v.FacingBack);
                float scale = 0.95f + h.StarGrade * 0.12f;
                v.Body.transform.localScale = Vector3.one * scale;
                v.Body.sortingOrder = IsoProjection.SortOrder(iso.y, 3);
                v.Ring.sortingOrder = v.Body.sortingOrder - 1;
                v.Ring.color = h.StarGrade >= 5 ? new Color(0.42f, 0.96f, 1f, 0.95f)
                    : h.StarGrade >= 4 ? new Color(1f, 0.84f, 0.28f, 0.90f)
                    : h.StarGrade >= 2 ? new Color(0.75f, 0.84f, 0.96f, 0.82f)
                    : new Color(0.72f, 0.56f, 0.36f, 0.75f);
                float hpFrac = Mathf.Clamp01((float)h.Hp / Mathf.Max(1, h.MaxHp));
                v.HpFill.transform.localScale = new Vector3(20f * hpFrac, 2.4f, 1f);
            }
            RemoveStale(grailHeroViews, delegate(CombatUnitView v) { UnityEngine.Object.Destroy(v.Root); });
        }

        private readonly List<SpriteRenderer> raidRoad = new List<SpriteRenderer>();

        // Red tiles from the raiders' camp to the keep, so the player can choose where to stand.
        private void SyncRaidRoad(DirectorWorldCoordinator dir, float simTime)
        {
            IList<GridCoord> road = dir.Tribulation.ApproachRoute(dir.Hero.CastleCell);
            while (raidRoad.Count < road.Count)
                raidRoad.Add(CreateRenderer("RaidRoad_" + raidRoad.Count, sprites.TileOutline, Color.white, OverlayOrder + 5, true));
            for (int i = 0; i < raidRoad.Count; i++)
            {
                bool shown = i < road.Count;
                raidRoad[i].enabled = shown;
                if (!shown) continue;
                raidRoad[i].transform.localPosition = IsoProjection.MapToGround(road[i].X + 0.5f, road[i].Y + 0.5f);
                // A slow pulse runs toward the keep and shows the marching direction.
                float pulse = 0.5f + 0.5f * Mathf.Sin(simTime * 3f - i * 0.8f);
                raidRoad[i].color = new Color(1f, 0.26f, 0.18f, 0.45f + 0.45f * pulse);
            }
        }

        private void SyncTribulationMonsters(DirectorWorldCoordinator dir, float alpha, float simTime)
        {
            if (dir.Tribulation == null) return;
            alive.Clear();
            IList<TribulationMonster> list = dir.Tribulation.Monsters;
            int animTick = (int)Mathf.Floor(simTime * 7f);
            int walkTick = (int)Mathf.Floor(simTime * WalkFramesPerSecond);

            for (int i = 0; i < list.Count; i++)
            {
                TribulationMonster m = list[i];
                alive.Add(m.Id);
                CombatUnitView v;
                if (!monsterViews.TryGetValue(m.Id, out v))
                {
                    v = new CombatUnitView();
                    v.Root = new GameObject("TribMonster_" + m.Id);
                    v.Root.transform.SetParent(root, false);
                    v.Root.transform.localRotation = IsoProjection.Billboard;
                    v.Body = Child(v.Root, "Body", CrownArt.Actor(24,0), Color.white, Vector3.zero, Vector3.one, false);
                    Shadow(v.Body, m.IsBoss ? 0.95f : 0.62f);
                    v.Ring = Child(v.Root, "Ring", sprites.TileOutline, new Color(0.96f, 0.22f, 0.22f, 0.85f), Vector3.zero, new Vector3(m.IsBoss ? 1.25f : 0.78f, m.IsBoss ? 1.25f : 0.78f, 1f), true);
                    v.BarBack = Child(v.Root, "BarBack", sprites.Pixel, new Color(0.06f, 0.04f, 0.06f, 0.85f), new Vector3(-0.28f, m.IsBoss ? 1.35f : 0.90f, 0f), new Vector3(m.IsBoss ? 24f : 16f, 3.6f, 1f), true);
                    v.BarBack.sortingOrder = BarOrder;
                    v.HpFill = Child(v.Root, "HpFill", sprites.Pixel, new Color(0.98f, 0.26f, 0.22f), new Vector3(-0.28f, m.IsBoss ? 1.35f : 0.90f, 0f), new Vector3(m.IsBoss ? 24f : 16f, 2.2f, 1f), true);
                    v.HpFill.sortingOrder = BarOrder + 1;
                    monsterViews.Add(m.Id, v);
                }

                float mx = Mathf.Lerp((float)m.PreviousX, (float)m.X, alpha);
                float my = Mathf.Lerp((float)m.PreviousY, (float)m.Y, alpha);
                Vector3 iso = IsoProjection.MapToWorld(mx, my);
                v.World = iso;
                v.Root.transform.localPosition = IsoProjection.MapToGround(mx, my);
                v.Root.SetActive(!HideCharactersInMapView);
                if (HideCharactersInMapView) continue;

                bool crawling = m.X != m.PreviousX || m.Y != m.PreviousY;
                if (v.PreviousCooldown >= 0 && m.AttackCooldown > v.PreviousCooldown + 0.15) v.AttackStarted = simTime;
                v.PreviousCooldown = m.AttackCooldown;
                if (crawling)
                {
                    double dx = m.X - m.PreviousX, dy = m.Y - m.PreviousY;
                    v.Body.flipX = dx < dy;
                    if (System.Math.Abs(dx + dy) > 0.0005) v.FacingBack = (dx + dy) > 0.0;
                    StepDust(ref v.LastStep, walkTick + m.Id, mx, my, simTime);
                }
                v.Body.sprite = CrownArt.Actor(m.IsBoss ? 25 : 24, (crawling ? walkTick : animTick) + m.Id, crawling, AttackFrame(v.AttackStarted, simTime), v.FacingBack);
                if (v.PreviousHealth > 0 && m.Hp != v.PreviousHealth)
                {
                    int delta = m.Hp - v.PreviousHealth;
                    bool damaged = delta < 0;
                    v.LastHitWasDamage = damaged;
                    v.FeedbackEnds = simTime + 0.16f;
                    if (damaged)
                        SpawnImpactBurst(mx, my, m.IsBoss ? new Color(1f, 0.42f, 0.20f, 0.92f) : new Color(1f, 0.78f, 0.32f, 0.85f), m.IsBoss ? 1.55f : 1.0f, 0.24f, false, simTime);
                    if (OnCombatFeedback != null && Mathf.Abs(delta) >= 2)
                        OnCombatFeedback(iso, Mathf.Abs(delta), Mathf.Abs(delta) >= 40 || m.IsBoss, !damaged);
                }
                v.PreviousHealth = m.Hp;
                float baseScale = m.IsBoss ? 1.45f : 1.0f;
                if (v.FeedbackEnds > 0 && simTime < v.FeedbackEnds)
                {
                    float p = Mathf.Clamp01((v.FeedbackEnds - simTime) / 0.16f);
                    v.Body.color = v.LastHitWasDamage ? Color.Lerp(Color.white, new Color(1f, 0.28f, 0.22f), p) : new Color(0.55f, 1f, 0.65f);
                    v.Body.transform.localScale = new Vector3(baseScale * (1f + 0.18f * p), baseScale * (1f - 0.12f * p), 1f);
                    v.Body.transform.localPosition = new Vector3(0f, 0.08f * p, 0f);
                }
                else
                {
                    v.FeedbackEnds = 0f;
                    v.Body.color = m.IsBoss ? new Color(1f, 0.55f, 0.48f) : Color.white;
                    v.Body.transform.localScale = Vector3.one * baseScale;
                    v.Body.transform.localPosition = Vector3.zero;
                }
                v.Body.sortingOrder = IsoProjection.SortOrder(iso.y, 2);
                v.Ring.sortingOrder = v.Body.sortingOrder - 1;
                float hpFrac = Mathf.Clamp01((float)m.Hp / Mathf.Max(1, m.MaxHp));
                v.HpFill.transform.localScale = new Vector3((m.IsBoss ? 24f : 16f) * hpFrac, 2.2f, 1f);
            }
            RemoveStale(monsterViews, delegate(CombatUnitView v) { UnityEngine.Object.Destroy(v.Root); });
        }
    }
}
