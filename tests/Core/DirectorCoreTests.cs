using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;

internal static class DirectorCoreTests
{
    private static int total;
    private static int passed;

    private static int Main()
    {
        Run("chemistry_fire_water_steam_and_wind_spread", TestChemistryReactions);
        Run("chemistry_wet_lightning_chain_conduction", TestLightningConduction);
        Run("tactical_capture_tribute_defend_leash_and_upgrade", TestTacticalOrdersAndUpgrade);
        Run("squad_waits_for_reopened_pass_and_preserves_order", TestSquadRoute);
        Run("tactical_stance_toggle_and_field_ration_supply", TestStanceToggleAndRationSupply);
        Run("hero_skills_landmarks_and_dragon_water_weakness", TestHeroAndDragonBoss);
        Run("civic_famine_recovery_castle_d012_and_ministers", TestCivicAndMinisters);
        Run("minister_supply_uses_live_budget_after_restore_and_allows_manual_override", TestMinisterSupplyBudget);
        Run("camera_occlusion_and_spring_convergence", TestCameraAndOcclusion);
        Run("integrated_world_director_snapshot_determinism", TestIntegratedWorldDirectorSaveRestore);
        Run("racial_12_roster_traits_and_counters", TestRacialRosterTraitsAndCounters);
        Run("multi_resource_tier5_and_specialization_branches", TestMultiResourceTier5AndSpecializations);
        Run("manual_civilization_technology_research", TestManualCivilizationResearch);
        Run("blood_spawner_periodic_wave_and_attack_zone", TestBloodSpawnerSystem);
        Run("grail_summon_fusion_tribulation_territory_and_autogather", TestR10GrailTribulationTerritoryAndAutoGather);
        Run("stage3_terrain_detour_separation_and_midcombat_restore", TestStage3TerrainDetourAndSeparation);
        Run("stage4_war_front_neutral_ally_safety_and_truce_recall", TestStage4WarFrontAndTruceRecall);
        Run("stage5_three_victories_leader_memory_and_keep_only_defeat", TestStage5VictoriesAndMemory);
        Run("campaign_victory_requires_exact_thresholds", TestExactVictoryThresholds);
        Run("review_events_passable_warfront_casualties_and_hero_return_detour", TestReviewAuditImprovements);
        Run("fun_update_milestones_racial_apex_incidents_mutators_boons_and_oaths", TestFunUpdateFivePillars);

        Console.WriteLine(passed + "/" + total + " director core tests passed.");
        return passed == total ? 0 : 1;
    }

    private static void Run(string name, Action body)
    {
        total++;
        try
        {
            body();
            passed++;
            Console.WriteLine("PASS " + name);
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL " + name + ": " + ex.Message);
        }
    }

    private static void Expect(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static InMemoryResourceLedger Ledger(int food, int iron, int gold, int wood)
    {
        var l = new InMemoryResourceLedger();
        l.ConfigureResource("food", food, 10000);
        l.ConfigureResource("iron", iron, 10000);
        l.ConfigureResource("gold", gold, 100000);
        l.ConfigureResource("wood", wood, 10000);
        l.ConfigureResource("stone", 100, 10000);
        return l;
    }

    private static void TestChemistryReactions()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(16, 16, rules);
        GridCoord a = new GridCoord(4, 4);
        GridCoord b = new GridCoord(5, 4);
        chem.SetFlammable(a, true);
        chem.SetFlammable(b, true);

        chem.ApplyStimulus(a, 0, ElementStimulus.Fire, null, 1);
        Expect((chem.FlagsAt(a) & CellElementFlags.Burning) != 0, "Fire should ignite cell");
        chem.ApplyStimulus(a, 0, ElementStimulus.Wind, null, 2);
        Expect((chem.FlagsAt(b) & CellElementFlags.Burning) != 0, "Wind should spread fire to east flammable cell");
        chem.ApplyStimulus(a, 0, ElementStimulus.Water, null, 3);
        Expect((chem.FlagsAt(a) & CellElementFlags.Burning) == 0 && (chem.FlagsAt(a) & CellElementFlags.Steam) != 0,
            "Water should extinguish fire into Steam");
    }

    private static void TestLightningConduction()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(16, 16, rules);
        for (int x = 2; x <= 6; x++)
            chem.ApplyStimulus(new GridCoord(x, 3), 0, ElementStimulus.Water, null, 1);
        int shocked = chem.ApplyStimulus(new GridCoord(2, 3), 0, ElementStimulus.Lightning, null, 2);
        Expect(shocked == 5 && (chem.FlagsAt(new GridCoord(6, 3)) & CellElementFlags.Shocked) != 0,
            "Lightning must conduct across 4-connected Wet tiles");
    }

    private static void TestSquadRoute()
    {
        var ground = new TerrainDef("grass", "Grass", '.', true);
        var rock = new TerrainDef("rock", "Rock", '#', false);
        var tiles = new TerrainDef[7 * 7];
        for (int y = 0; y < 7; y++)
        for (int x = 0; x < 7; x++)
            tiles[y * 7 + x] = x == 3 && y != 5 ? rock : ground;
        var map = new GridMap(7, 7, tiles);
        var rules = DirectorRules.CreateDefaultExperimental();
        var tac = new TacticalCommandSystem(rules, new WorldChemistrySystem(7, 7, rules));
        tac.UseCityNavigation(map, new Pathfinder(map));
        var start = new GridCoord(1, 1);
        var goal = new GridCoord(5, 1);
        var unit = tac.SpawnCombatUnit(0, "raider_hostile", start, start);
        int[] ids = { unit.Id };
        Expect(tac.IssueDefendPost(0, ids, goal, 2, null, 0) == 1, "Open pass should accept order");
        var ledger = Ledger(100, 100, 100, 100);
        tac.Update(0.1, 0, ledger, null, 1);
        map.SetBuilding(new Cell(3, 5), 1);
        Expect(tac.IssueCaptureZone(0, ids, goal, 2, null, 2) == 0, "Closed pass should reject new order");
        double waitingX = unit.X, waitingY = unit.Y;
        tac.Update(0.1, 0, ledger, null, 2);
        Expect(unit.Order == TacticalOrderKind.DefendPost && unit.X == waitingX && unit.Y == waitingY, "Blocked route must wait on prior order");
        map.SetBuilding(new Cell(3, 5), 0);
        bool usedPass = false;
        for (int tick = 3; tick < 200 && !unit.Cell.Equals(goal); tick++)
        {
            tac.Update(0.1, 0, ledger, null, tick);
            usedPass |= unit.Cell.Equals(new GridCoord(3, 5));
            Expect(map.IsPassable(new Cell(unit.Cell.X, unit.Cell.Y)), "Unit crossed solid terrain");
        }
        Expect(usedPass && unit.Cell.Equals(goal), "Squad must detour through the reopened pass");
    }

    private static void TestTacticalOrdersAndUpgrade()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(20, 20, rules);
        var tac = new TacticalCommandSystem(rules, chem);
        var ledger = Ledger(200, 100, 400, 80);

        CaptureZoneState zone = tac.AddCaptureZone("광맥 거점", new GridCoord(8, 8), 2, -1);
        CombatUnit soldier;
        string msg;
        Expect(tac.RecruitPlayerCombatUnit(0, "human", new GridCoord(4, 8), new GridCoord(2, 2), ledger, null, 1, out soldier, out msg),
            "Recruit should succeed");
        Expect( tac.UpgradeUnit(soldier.Id, ledger, null, 2, out msg) && soldier.Tier == 2, "Upgrade to tier 2 failed");

        CombatUnit raider = tac.SpawnCombatUnit(1, "raider_hostile", new GridCoord(8, 8), new GridCoord(18, 18));
        raider.Policy = RetreatPolicy.HoldToLast;
        raider.Hp = 20;

        tac.IssueCaptureZone(0, new int[] { soldier.Id }, new GridCoord(8, 8), 2, null, 3);
        int ironBeforeCapture = ledger.Amount("iron");
        for (int t = 0; t < 220; t++)
            tac.Update(0.1, 0, ledger, null, 4 + t);

        Expect(tac.FindUnit(raider.Id) == null && zone.OwnerFaction == 0, "Soldier should defeat raider and capture zone");
        Expect(ledger.Amount("iron") > ironBeforeCapture, "Captured zone should yield periodic iron tribute");
    }

    private static void TestStanceToggleAndRationSupply()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(16, 16, rules);
        var tac = new TacticalCommandSystem(rules, chem);
        var ledger = Ledger(150, 50, 200, 50);

        GridCoord home = new GridCoord(2, 2);
        CombatUnit u = tac.SpawnCombatUnit(0, "elf_ranger", new GridCoord(7, 2), home);
        Expect(u.Policy == RetreatPolicy.CautiousRetreat, "Default stance should be CautiousRetreat");

        // User Decision #1: Toggle stance to HoldToLast -> wounded unit does NOT auto-retreat!
        RetreatPolicy toggled;
        Expect(tac.ToggleUnitStance(u.Id, out toggled) && toggled == RetreatPolicy.HoldToLast, "Unit stance toggle to HoldToLast failed");
        u.Hp = 15;
        tac.IssueDefendPost(0, new int[] { u.Id }, new GridCoord(7, 2), 2, null, 1);
        tac.Update(0.1, 0, ledger, null, 2);
        Expect(u.Order == TacticalOrderKind.DefendPost, "HoldToLast unit must hold post even at low HP");

        // Toggle back to CautiousRetreat -> immediately retreats to home base and enters RestAndSupply (User Decision #2)!
        tac.ToggleUnitStance(u.Id, out toggled);
        u.FieldRation = 1.0;
        int foodStart = ledger.Amount("food");
        for (int t = 0; t < 60; t++)
            tac.Update(0.1, 0, ledger, null, 3 + t);

        Expect(u.Cell.Equals(home) && u.Order == TacticalOrderKind.RestAndSupply, "CautiousRetreat unit should retreat and rest at home");
        Expect(u.FieldRation > 20.0 && ledger.Amount("food") < foodStart, "RestAndSupply must refill FieldRation from national food ledger");
    }

    private static void TestHeroAndDragonBoss()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(20, 20, rules);
        var tac = new TacticalCommandSystem(rules, chem);
        var hero = new HeroExpeditionSystem(rules, chem, tac, new GridCoord(3, 3));
        var ledger = Ledger(100, 40, 200, 50);

        FieldLandmarkState dragon = hero.AddLandmark("boss_ember_dragon", new GridCoord(10, 10));
        tac.SpawnCombatUnit(0, "druid_guardian", new GridCoord(10, 11), new GridCoord(3, 3));
        tac.SpawnCombatUnit(0, "human_footman", new GridCoord(9, 10), new GridCoord(3, 3));

        hero.SetPosition(10.2, 10.2);
        string msg;
        Expect(hero.CastSkill(HeroSkillKind.RainPrayer, 0, dragon.Cell, null, 1, out msg) && dragon.WeaknessExposed,
            "RainPrayer should expose Flame Dragon water weakness");
        Expect(hero.InteractLandmark(dragon.Id, ledger, null, 2, out msg), "Boss engagement failed");

        for (int t = 0; t < 130 && !dragon.Cleared; t++)
            hero.Update(0.1, 0, ledger, null, 3 + t);

        Expect(dragon.Cleared && hero.EquippedRelicId == "relic_sunblade", "Defeated Flame Dragon should award and equip Sunblade");
    }

    private static void TestMinisterSupplyBudget()
    {
        var rules = DirectorRules.CreateDefaultExperimental();
        var chemistry = new WorldChemistrySystem(8, 8, rules);
        var tactical = new TacticalCommandSystem(rules, chemistry);
        var civic = new CivicVitalityAndMinisterSystem(rules, tactical);
        var home = new GridCoord(3, 3);
        var soldier = tactical.SpawnCombatUnit(0, "raider_hostile", home, home);
        soldier.FieldRation = 0;
        var ledger = Ledger(54, 0, 0, 0);
        civic.ToggleMinister(MinisterDepartment.Defense);
        civic.Update(rules.MinisterIntervalSeconds, 0, 1, 10, 0, false, ledger, null, 1);
        Expect(soldier.MinisterSupply && soldier.Order == TacticalOrderKind.RestAndSupply, "Minister should dispatch low-ration soldier");
        int id = soldier.Id;
        tactical.Restore(tactical.Capture());
        soldier = tactical.FindUnit(id);
        var policy = civic.GetPolicy(MinisterDepartment.Defense);
        civic.AdjustReserveFloor(MinisterDepartment.Defense, 0, 3);
        tactical.Update(0.1, 0, ledger, null, 2, policy);
        Expect(ledger.Amount("food") == 53 && soldier.FieldRation == 5, "Draw only unreserved food after loading");
        ledger.Deposit("food", 4);
        civic.ToggleMinister(MinisterDepartment.Defense);
        tactical.Update(0.1, 0, ledger, null, 3, policy);
        Expect(ledger.Amount("food") == 57, "Suspended minister must stop automatic spending");
        tactical.IssueRestAndSupply(0, new[] { id }, home, null, 4);
        tactical.Update(0.1, 0, ledger, null, 4, policy);
        Expect(soldier.FieldRation == soldier.EffectiveMaxRation, "Direct order must still resupply");

        var terrain = new TerrainDef[64];
        var grass = new TerrainDef("grass", "Grass", '.', true);
        for (int i = 0; i < terrain.Length; i++) terrain[i] = grass;
        var map = new GridMap(8, 8, terrain);
        tactical.UseCityNavigation(map, new Pathfinder(map));
        var field = new GridCoord(5, 3);
        tactical.IssueDefendPost(0, new[] { id }, field, 2, null, 5);
        soldier.X = field.X + 0.5;
        soldier.Y = field.Y + 0.5;
        map.SetBuilding(new Cell(home.X, home.Y), 1);
        soldier.FieldRation = 0;
        ledger.Deposit("food", 100);
        civic.ToggleMinister(MinisterDepartment.Defense);
        civic.Update(rules.MinisterIntervalSeconds, 0, 1, 10, 0, false, ledger, null, 6);
        MinisterReport report = civic.GetLastReport(MinisterDepartment.Defense);
        Expect(!report.Executed && report.Summary.Contains("경로") && soldier.Order == TacticalOrderKind.DefendPost,
            "Minister must report an unreachable return route and preserve the field order");
    }

    private static void TestCivicAndMinisters()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(16, 16, rules);
        var tac = new TacticalCommandSystem(rules, chem);
        var civic = new CivicVitalityAndMinisterSystem(rules, tac);
        var ledger = Ledger(0, 10, 0, 5);

        ManagedStructure castle = civic.RegisterOrGetStructure(1, "본성", true, 500, 5);
        castle.Durability = 6;
        for (int i = 0; i < 22; i++)
            civic.Update(1.0, 0, 6, 12, 5, false, ledger, null, i + 1);

        Expect(civic.CurrentFamineStage == FamineStage.Famine, "Famine should trigger after sustained 0 food");
        Expect(castle.Durability == 1, "D-012: Capital castle durability must never fall below 1 from upkeep neglect");

        Expect(!civic.GetPolicy(MinisterDepartment.Science).Enabled, "New campaigns must await delegation");
        civic.ToggleMinister(MinisterDepartment.Economy);
        civic.ToggleMinister(MinisterDepartment.Science);
        civic.CycleResearchMandate();
        civic.CycleResearchMandate();
        ledger.Deposit("food", 200);
        ledger.Deposit("gold", 600);
        ledger.Deposit("wood", 80);
        for (int i = 0; i < 12; i++)
            civic.Update(1.0, 0, 6, 12, 0, true, ledger, null, 30 + i);

        Expect(civic.CurrentFamineStage == FamineStage.Abundant && castle.Durability > 1, "Famine recovery and Economy Minister repair failed");
        Expect(civic.CivicResearchTier > 0 && civic.EconomyResearchTier == 0, "Welfare mandate must prioritize civic research");
        var restored = new CivicVitalityAndMinisterSystem(rules, tac);
        restored.Restore(civic.Capture());
        Expect(restored.Mandate == ResearchMandate.Welfare && restored.GetPolicy(MinisterDepartment.Science).Enabled, "Delegation must survive restore");
    }

    private static void TestCameraAndOcclusion()
    {
        double occluded = CameraDirectorController.ComputeBuildingForegroundOpacity(new GridCoord(10, 10), 3, 38, 13.1, 13.1);
        double front = CameraDirectorController.ComputeBuildingForegroundOpacity(new GridCoord(10, 10), 3, 38, 9.2, 9.2);
        Expect(occluded < 0.60 && Math.Abs(front - 1.0) < 1e-6, "Building occlusion cutout failed");
    }

    private static void TestIntegratedWorldDirectorSaveRestore()
    {
        GameDefinitions defs = DiplomacyFixture.Definitions();
        WorldDefinition worldDef = DiplomacyFixture.World();
        MapDef map = DiplomacyFixture.Map();

        var worldA = new IntegratedWorld(worldDef, defs, map, 0);
        worldA.StartCouncil(7031);
        worldA.StartDirector(7031);

        string msg;
        worldA.Director.Hero.CastSkill(HeroSkillKind.RallyBanner, 0, worldA.Director.Hero.CastleCell, null, 0, out msg);
        for (int i = 0; i < 35; i++) worldA.Tick();

        WorldSnapshot snap = worldA.Capture();
        Expect(snap.hasDirector && snap.director != null, "WorldSnapshot must capture Director state");

        IntegratedWorld worldB = IntegratedWorld.Restore(worldDef, defs, map, snap);
        Expect(worldB.HasDirector, "Restored world must restore Director state");

        for (int i = 0; i < 50; i++)
        {
            worldA.Tick();
            worldB.Tick();
        }

        Expect(worldA.Director.TickCount == worldB.Director.TickCount &&
               worldA.Director.Rng.State == worldB.Director.Rng.State &&
               Math.Abs(worldA.Director.Civic.Happiness - worldB.Director.Civic.Happiness) < 1e-12 &&
               worldA.Player.City.Stock.Amount("gold") == worldB.Player.City.Stock.Amount("gold"),
               "Restored IntegratedWorld + Director diverged after 50 ticks");
    }

    private static void TestRacialRosterTraitsAndCounters()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        string[] races = { "human", "elf", "druid", "zerg" };
        var roster = new List<CombatUnitDef>();
        for (int r = 0; r < races.Length; r++)
        {
            rules.GetCombatUnitsForRace(races[r], roster);
            Expect(roster.Count == 3, "Each race must have 3 combat units (Melee, Ranged, Elite): " + races[r]);
            CombatUnitDef melee = rules.FindCombatUnitByRole(races[r], CombatUnitRole.Melee);
            CombatUnitDef ranged = rules.FindCombatUnitByRole(races[r], CombatUnitRole.Ranged);
            CombatUnitDef elite = rules.FindCombatUnit(races[r] + "_elite");
            Expect(melee != null && melee.AttackRangeCells == 1, "Melee unit must be range 1: " + races[r]);
            Expect(ranged != null && ranged.AttackRangeCells >= 3, "Ranged unit must be range >= 3: " + races[r]);
            Expect(elite != null && elite.Role == CombatUnitRole.Elite && elite.Trait != CombatUnitTrait.None,
                "Elite unit must have Elite role and racial trait: " + races[r]);
        }

        var chem = new WorldChemistrySystem(20, 20, rules);
        var tac = new TacticalCommandSystem(rules, chem);
        var ledger = Ledger(500, 500, 2000, 500);

        // 1) Human ShieldWall: nearby ally raises EffectiveDefense by +3
        CombatUnit f1 = tac.SpawnCombatUnit(0, "human_footman", new GridCoord(5, 5), new GridCoord(2, 2));
        int soloDef = f1.EffectiveDefense;
        tac.SpawnCombatUnit(0, "human_crossbow", new GridCoord(6, 5), new GridCoord(2, 2));
        tac.Update(0.1, 0, ledger, null, 1);
        Expect(f1.EffectiveDefense == soloDef + 3, "Human ShieldWall must grant +3 Defense with nearby ally");

        // 2) Druid Thornweaver slows target + Zerg Stalker corrodes target defense + Zerg Ravager leeches HP
        CombatUnit thorn = tac.SpawnCombatUnit(0, "druid_thornweaver", new GridCoord(10, 13), new GridCoord(2, 2));
        CombatUnit stalker = tac.SpawnCombatUnit(0, "zerg_stalker", new GridCoord(10, 12), new GridCoord(2, 2));
        CombatUnit ravager = tac.SpawnCombatUnit(0, "zerg_ravager", new GridCoord(10, 11), new GridCoord(2, 2));
        ravager.Hp = 60;

        CombatUnit victim = tac.SpawnCombatUnit(1, "druid_guardian", new GridCoord(10, 10), new GridCoord(18, 18));
        victim.Policy = RetreatPolicy.HoldToLast;
        tac.IssueRestAndSupply(1, new int[] { victim.Id }, new GridCoord(10, 10), null, 1); // passive target dummy
        double baseVictimSpeed = victim.EffectiveMoveSpeed;
        int baseVictimDef = victim.EffectiveDefense;

        tac.IssueFocusTarget(0, new int[] { thorn.Id, stalker.Id, ravager.Id }, victim.Id, null, 2);
        tac.Update(0.1, 0, ledger, null, 3);

        Expect(victim.EffectiveMoveSpeed < baseVictimSpeed * 0.75, "EntanglingThorns must slow target move speed by 30%");
        Expect(victim.EffectiveDefense == baseVictimDef - 3, "CorrosiveSpines must shred target defense by 3");
        Expect(ravager.Hp > 60, "FrenzyLeech must restore HP on melee hit");
    }

    private static void TestMultiResourceTier5AndSpecializations()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(20, 20, rules);
        var tac = new TacticalCommandSystem(rules, chem);
        var ledger = Ledger(600, 600, 4000, 600);

        CombatUnit archer;
        string msg;
        Expect(tac.RecruitPlayerCombatUnitByRole(0, "human", CombatUnitRole.Ranged, new GridCoord(4, 4), new GridCoord(2, 2),
            ledger, null, 1, out archer, out msg) && archer.Def.Id == "human_crossbow", "Ranged recruitment failed");

        int baseRange = archer.EffectiveAttackRangeCells;
        int woodBeforeSpec = ledger.Amount("wood");
        Expect(tac.SpecializeUnit(archer.Id, CombatSpecialization.DeadeyeWeapons, ledger, null, 2, out msg), msg);
        Expect(archer.Specialization == CombatSpecialization.DeadeyeWeapons, "Deadeye specialization not applied");
        Expect(archer.EffectiveAttackRangeCells == baseRange + 1, "DeadeyeWeapons must add +1 range to ranged units");
        Expect(ledger.Amount("wood") < woodBeforeSpec, "DeadeyeWeapons must spend wood + iron + gold");

        // Pour extra resources all the way from Tier 1 -> Tier 5 (including stone/wood overcharge tiers)!
        while (archer.Tier < archer.Def.MaxTier)
        {
            Expect(tac.UpgradeUnit(archer.Id, ledger, null, 10 + archer.Tier, out msg), "Upgrade failed: " + msg);
        }
        Expect(archer.Tier == 5, "Unit should reach MaxTier 5");

        // Snapshot roundtrip must preserve Specialization and Tier 5 stats!
        TacticalSnapshot snap = tac.Capture();
        var restoredTac = new TacticalCommandSystem(rules, chem);
        restoredTac.Restore(snap);
        CombatUnit restoredArcher = restoredTac.FindUnit(archer.Id);
        Expect(restoredArcher != null &&
               restoredArcher.Tier == 5 &&
               restoredArcher.Specialization == CombatSpecialization.DeadeyeWeapons &&
               restoredArcher.EffectiveAttackRangeCells == baseRange + 1 &&
               restoredArcher.EffectiveAttack == archer.EffectiveAttack,
               "Restored specialized Tier 5 unit stats mismatch");
    }

    private static void TestManualCivilizationResearch()
    {
        GameDefinitions defs = DiplomacyFixture.Definitions();
        WorldDefinition worldDef = DiplomacyFixture.World();
        MapDef map = DiplomacyFixture.Map();
        var world = new IntegratedWorld(worldDef, defs, map, 0);
        world.StartDirector(9001);
        Stockpile stock = world.Player.City.Stock;
        stock.Deposit("gold", 2000);
        stock.Deposit("wood", 200);
        stock.Deposit("stone", 200);
        stock.Deposit("iron", 200);
        stock.Deposit("food", 200);

        string msg;
        Expect(world.TryResearchTechnology("heritage", out msg) && world.Director.RaceTechnology == 1, "Heritage research failed: " + msg);
        Expect(world.TryResearchTechnology("economy", out msg) && world.Director.Civic.EconomyResearchTier == 1, "Economy research failed: " + msg);
        Expect(world.TryResearchTechnology("civic", out msg) && world.Director.Civic.CivicResearchTier == 1, "Civic research failed: " + msg);
        Expect(world.TryResearchTechnology("military", out msg) && world.Director.Civic.MilitaryResearchTier == 1, "Military research failed: " + msg);
        Expect(world.TryResearchTechnology("elite", out msg) && world.Director.RaceTechnology == 2, "Elite research failed: " + msg);
    }

    private static void TestBloodSpawnerSystem()
    {
        GameDefinitions defs = DiplomacyFixture.Definitions();
        WorldDefinition worldDef = DiplomacyFixture.World();
        MapDef map = DiplomacyFixture.Map();
        var world = new IntegratedWorld(worldDef, defs, map, 0);
        world.StartDirector(777);
        Stockpile stock = world.Player.City.Stock;
        stock.Deposit("gold", 500);
        stock.Deposit("wood", 300);
        stock.Deposit("stone", 200);
        stock.Deposit("iron", 100);

        Expect(world.Director.Spawners.Spawners.Count == 1, "Castle Keep spawner must be seeded at start");
        int initialUnits = world.Director.Tactical.Units.Count;

        // Build a forward Blood Barracks away from the castle
        CombatSpawnerBuilding barracks;
        string msg;
        var spot = new GridCoord(1, 1);
        Expect(world.Director.Spawners.TryBuildForwardSpawner(world.PlayerIndex, CombatSpawnerKind.ForwardBarracks, spot, world.PlayerDirectorLedger, null, 1, out barracks, out msg), "Forward barracks should build: " + msg);
        Expect(world.Director.Spawners.Spawners.Count == 2, "Should have 2 spawners");

        // Set a custom global attack zone and enable live Blood auto-spawning
        var zone = new GridCoord(Math.Max(0, map.Width - 2), Math.Max(0, map.Height - 2));
        world.Director.Spawners.GlobalAutoSpawnEnabled = true;
        world.Director.Spawners.SetGlobalAttackZone(zone, 3, world.PlayerIndex, world.Director.Tactical, null, 2);

        // Upgrade barracks to Lv.2 (faster spawn)
        Expect(world.Director.Spawners.TryUpgradeSpawner(barracks.Id, world.PlayerDirectorLedger, null, 3, out msg), "Barracks upgrade Lv2 failed: " + msg);
        Expect(barracks.UpgradeLevel == 2, "Barracks level should be 2");

        // Advance time enough to trigger periodic spawn wave
        for (int i = 0; i < 60; i++)
            world.Director.Tick(0.25, 12.0, 3, 12, 0, world.PlayerDirectorLedger, world.Player.Race.id);

        Expect(world.Director.Tactical.Units.Count > initialUnits, "Periodic Blood spawner should spawn new units");
        Expect(barracks.TotalSpawned >= 1, "Forward barracks should record spawned units");

        // Snapshot roundtrip preserves spawners and attack zone
        DirectorWorldSnapshot snap = world.Director.Capture();
        DirectorWorldCoordinator restored = DirectorWorldCoordinator.Restore(DirectorRules.CreateDefaultExperimental(), snap);
        Expect(restored.Spawners.Spawners.Count == 2, "Restored spawner count mismatch");
        Expect(restored.Spawners.GlobalAttackZoneCell.Equals(zone), "Restored attack zone mismatch");
    }

    private static void TestR10GrailTribulationTerritoryAndAutoGather()
    {
        GameDefinitions defs = DiplomacyFixture.Definitions();
        WorldDefinition worldDef = DiplomacyFixture.World();
        MapDef map = DiplomacyFixture.Map();
        var world = new IntegratedWorld(worldDef, defs, map, 0);
        world.StartDirector(20261222);

        // 1. Workers auto-gather flag toggles cleanly on live village mode
        world.Player.City.AutoGatherIdleWorkers = true;
        Expect(world.Player.City.AutoGatherIdleWorkers, "AutoGatherIdleWorkers should be enabled");

        Stockpile stock = world.Player.City.Stock;
        stock.Deposit("gold", 3000);
        stock.Deposit("wood", 1000);
        stock.Deposit("stone", 500);
        stock.Deposit("iron", 500);
        stock.Deposit("food", 500);

        // 2. Grail summoning tiers: Silver (1~3★), Gold (2~4★), Diamond (5★ guaranteed)
        GrailHeroUnit hSilver, hGold, hDiamond;
        string msg;
        var spawn = new GridCoord(3, 3);
        Expect(world.Director.GrailHeroes.TrySummon(GrailTier.Silver, spawn, world.PlayerDirectorLedger, world.Director.Rng, null, 1, out hSilver, out msg), "Silver Grail summon failed: " + msg);
        Expect(hSilver.StarGrade >= 1 && hSilver.StarGrade <= 3, "Silver Grail must yield 1~3★");

        Expect(world.Director.GrailHeroes.TrySummon(GrailTier.Gold, spawn, world.PlayerDirectorLedger, world.Director.Rng, null, 2, out hGold, out msg), "Gold Grail summon failed: " + msg);
        Expect(hGold.StarGrade >= 2 && hGold.StarGrade <= 4, "Gold Grail must yield 2~4★");

        Expect(world.Director.GrailHeroes.TrySummon(GrailTier.Diamond, spawn, world.PlayerDirectorLedger, world.Director.Rng, null, 3, out hDiamond, out msg), "Diamond Grail summon failed: " + msg);
        Expect(hDiamond.StarGrade == 5, "Diamond Grail MUST guarantee 5★");

        // 3. Hero Fusion (combine 2 heroes -> +1★ on success OR -1★ on failure)
        GrailHeroUnit fodder;
        Expect(world.Director.GrailHeroes.TrySummon(GrailTier.Silver, spawn, world.PlayerDirectorLedger, world.Director.Rng, null, 4, out fodder, out msg), "Fodder summon failed");
        int beforeStar = hSilver.StarGrade;
        bool fusedOk;
        Expect(world.Director.GrailHeroes.TryFuse(hSilver.Id, fodder.Id, world.Director.Rng, null, 5, out fusedOk, out msg), "Hero fusion should execute: " + msg);
        int expectedStar = fusedOk ? Math.Min(5, beforeStar + 1) : Math.Max(1, beforeStar - 1);
        Expect(hSilver.StarGrade == expectedStar, "Fusion star outcome mismatch");
        Expect(world.Director.GrailHeroes.Find(fodder.Id) == null, "Sacrificed hero must be consumed");

        // 4. Tribulation periodic monster wave & stage reward
        world.Director.Tribulation.TriggerWaveNow(world.Director.Hero.CastleCell, map.Width, map.Height, world.Director.Rng, null, 6);
        Expect(world.Director.Tribulation.IsWaveActive && world.Director.Tribulation.Monsters.Count >= 5, "Tribulation Stage 1 should spawn monsters");
        int goldBeforeClear = stock.Amount("gold");
        // Defeat all wave monsters and tick to claim Stage reward
        for (int i = 0; i < world.Director.Tribulation.Monsters.Count; i++)
            world.Director.Tribulation.Monsters[i].Hp = 0;
        world.Director.Tribulation.Update(0.5, world.Director.Hero.CastleCell, map.Width, map.Height, world.PlayerDirectorLedger, world.Director.Rng, world.Director.GrailHeroes, null, 7);
        Expect(!world.Director.Tribulation.IsWaveActive && world.Director.Tribulation.Stage == 2, "Wave clear must advance to Stage 2");
        Expect(stock.Amount("gold") > goldBeforeClear, "Wave clear must grant gold reward");

        // 5. Territory expansion (Marine Raising style restricted homeland -> expand)
        Expect(world.Director.Territory.CurrentTier == 1, "Territory should start at Tier 1");
        Expect(world.Director.Territory.TryExpand(world.PlayerDirectorLedger, world.Director.Hero.CastleCell, null, 8, out msg), "Territory expand to Tier 2 failed: " + msg);
        Expect(world.Director.Territory.CurrentTier == 2 && world.Director.Territory.UnlockedRadius == 16, "Territory Tier 2 radius mismatch");

        // 6. Snapshot determinism
        DirectorWorldSnapshot snap = world.Director.Capture();
        DirectorWorldCoordinator restored = DirectorWorldCoordinator.Restore(DirectorRules.CreateDefaultExperimental(), snap);
        Expect(restored.GrailHeroes.Heroes.Count == world.Director.GrailHeroes.Heroes.Count, "Restored Grail hero count mismatch");
        Expect(restored.Tribulation.Stage == 2, "Restored Tribulation stage mismatch");
        Expect(restored.Territory.CurrentTier == 2, "Restored Territory tier mismatch");
    }

    private static void TestStage3TerrainDetourAndSeparation()
    {
        var ground = new TerrainDef("grass", "Grass", '.', true);
        var rock = new TerrainDef("rock", "Rock", '#', false);
        var tiles = new TerrainDef[9 * 9];
        for (int y = 0; y < 9; y++)
            for (int x = 0; x < 9; x++)
                tiles[y * 9 + x] = (x == 4 && y != 7) ? rock : ground; // Bridge only at (4, 7)

        var map = new GridMap(9, 9, tiles);
        var paths = new Pathfinder(map);
        var trib = new TribulationWaveSystem();
        trib.UseCityNavigation(map, paths);
        var grail = new GrailHeroSystem();
        grail.UseCityNavigation(map, paths);

        // Close bridge -> monster must hold instead of walking through solid rock
        map.SetBuilding(new Cell(4, 7), 99);
        var center = new GridCoord(7, 2);
        trib.TriggerWaveNow(center, 9, 9, new DeterministicRng(42), null, 1);
        var m = trib.Monsters[0];
        m.X = 1.5; m.Y = 2.5;
        double startX = m.X;
        for (int i = 0; i < 15; i++)
            trib.Update(0.2, center, 9, 9, null, new DeterministicRng(42), grail, null, i + 2);
        Expect(Math.Abs(m.X - startX) < 1.5 || m.X < 4.0, "Monster must NOT walk straight through closed rock wall");

        // Reopen bridge -> monster detours cleanly toward (4, 7) and stays on passable tiles
        map.SetBuilding(new Cell(4, 7), 0);
        for (int i = 0; i < 40; i++)
            trib.Update(0.2, center, 9, 9, null, new DeterministicRng(42), grail, null, i + 20);
        Expect(map.IsPassable(new Cell((int)Math.Floor(m.X), (int)Math.Floor(m.Y))), "Monster must stay on passable terrain while detouring");

        // Separation check: 2 stacked monsters separate cleanly
        if (trib.Monsters.Count >= 2)
        {
            trib.Monsters[0].X = 2.5; trib.Monsters[0].Y = 2.5;
            trib.Monsters[1].X = 2.5; trib.Monsters[1].Y = 2.5;
            trib.Update(0.2, center, 9, 9, null, new DeterministicRng(42), grail, null, 100);
            double dx = trib.Monsters[0].X - trib.Monsters[1].X;
            double dy = trib.Monsters[0].Y - trib.Monsters[1].Y;
            Expect(Math.Sqrt(dx * dx + dy * dy) > 0.05, "Overlapping monsters must separate");
        }

        // Mid-combat snapshot restore preserves active monster count and coordinates
        TribulationSnapshot snap = trib.Capture();
        var restored = new TribulationWaveSystem();
        restored.Restore(snap);
        restored.UseCityNavigation(map, paths);
        Expect(restored.IsWaveActive && restored.Monsters.Count == trib.Monsters.Count, "Mid-combat Tribulation snapshot mismatch");
    }

    private static void TestStage4WarFrontAndTruceRecall()
    {
        GameDefinitions defs = DiplomacyFixture.Definitions();
        WorldDefinition worldDef = DiplomacyFixture.World();
        MapDef map = DiplomacyFixture.Map();
        var world = new IntegratedWorld(worldDef, defs, map, 0);
        world.StartDirector(4040);
        Stockpile stock = world.Player.City.Stock;
        stock.Deposit("gold", 200);

        int player = world.PlayerIndex;
        int enemy = (player + 1) % world.Nations.Count;
        int neutral = (player + 2) % world.Nations.Count;
        var races = new string[world.Nations.Count];
        for (int i = 0; i < world.Nations.Count; i++) races[i] = world.Nations[i].Race.id;

        // 1) Peace / Neutral / Ally safety: no front opens and CanNationAttack is false!
        Expect(!NationWarFrontSystem.CanNationAttack(world.Diplomacy, player, neutral), "Must NOT attack neutral nation");
        Expect(!world.Director.WarFront.Active, "War front must stay inactive during peace");

        // 2) Declare war on ONE nation -> front opens, enemy squad spawns, supply drains periodically
        string reason;
        world.DeclareWar(world.Nations[enemy].Leader.id, out reason);
        Expect(NationWarFrontSystem.CanNationAttack(world.Diplomacy, player, enemy), "Should allow attacking war target");
        Expect(!NationWarFrontSystem.CanNationAttack(world.Diplomacy, player, neutral), "Neutral must remain safe even during war");

        int goldBefore = stock.Amount("gold");
        int unitsBefore = world.Director.Tactical.Units.Count;
        world.Director.WarFront.Update(1.0, player, world.Director.Hero.CastleCell, world.Diplomacy, races, world.Director.Tactical, world.PlayerDirectorLedger, null, 10);
        Expect(world.Director.WarFront.Active && world.Director.WarFront.EnemyNationIndex == enemy, "War front must open for declared enemy");
        Expect(world.Director.Tactical.Units.Count == unitsBefore + NationWarFrontSystem.InitialFrontEnemyCount, "Enemy expedition must spawn once");

        // Repeated update must NOT double-spawn enemy units
        world.Director.WarFront.Update(15.5, player, world.Director.Hero.CastleCell, world.Diplomacy, races, world.Director.Tactical, world.PlayerDirectorLedger, null, 20);
        Expect(world.Director.Tactical.Units.Count == unitsBefore + NationWarFrontSystem.InitialFrontEnemyCount, "Must NOT double-spawn war-front units");
        Expect(world.Director.WarFront.TotalSupplyGoldPaid == NationWarFrontSystem.SupplyGoldCostPerInterval && stock.Amount("gold") < goldBefore, "War front supply gold should drain");

        // 3) Snapshot determinism while war front active
        DirectorWorldSnapshot snap = world.Director.Capture();
        DirectorWorldCoordinator restored = DirectorWorldCoordinator.Restore(DirectorRules.CreateDefaultExperimental(), snap);
        Expect(restored.WarFront.Active && restored.WarFront.EnemyNationIndex == enemy, "Restored war front state mismatch");

        // 4) Peace / Truce closes front & cleans up surviving war-front enemies cleanly!
        var activeWar = world.Diplomacy.WarBetween(player, enemy);
        Expect(activeWar != null, "War must exist before peace");
        DiplomacyEngine.EndWar(world, activeWar, "Test truce");
        world.Director.WarFront.Update(1.0, player, world.Director.Hero.CastleCell, world.Diplomacy, races, world.Director.Tactical, world.PlayerDirectorLedger, null, 30);
        Expect(!world.Director.WarFront.Active, "War front must close on truce");
        Expect(world.Director.Tactical.Units.Count == unitsBefore, "Surviving war-front enemies must be removed on truce");
    }

    private static void TestStage5VictoriesAndMemory()
    {
        GameDefinitions defs = DiplomacyFixture.Definitions();
        WorldDefinition worldDef = DiplomacyFixture.World();
        MapDef map = DiplomacyFixture.Map();
        var world = new IntegratedWorld(worldDef, defs, map, 0);
        world.StartDirector(5050);

        int player = world.PlayerIndex;
        int other = (player + 1) % world.Nations.Count;

        // 1) Leader memory reflects betrayal & active war
        Expect(world.LeaderMemorySummary(other).Contains("중립"), "Initial memory should be neutral");
        string reason;
        world.DeclareWar(world.Nations[other].Leader.id, out reason);
        Expect(world.LeaderMemorySummary(other).Contains("전쟁"), "War memory must reflect active war");

        // 2) Defeat invariant: losing an ordinary non-castle structure does NOT trigger defeat!
        var normalStruct = world.Director.Civic.RegisterOrGetStructure(999, "전선 창고", false, 50, 0);
        normalStruct.Durability = 0;
        Expect(!world.Director.Tribulation.Fallen, "Losing ordinary building must NOT cause defeat");

        // 3) Economic victory progress & snapshot determinism
        Stockpile stock = world.Player.City.Stock;
        stock.Deposit("gold", 6000);
        var vp = world.Director.Victory.Evaluate(player, world.Director, world.PlayerDirectorLedger, world.Diplomacy, false, null, 10);
        Expect(vp.EconomicPercent >= 40 && vp.EconomicPercent < 100, "Economic progress should reflect gold partially before research/treaties");

        world.Director.Victory.VictoryAcknowledged = true;
        DirectorWorldSnapshot snap = world.Director.Capture();
        DirectorWorldCoordinator restored = DirectorWorldCoordinator.Restore(DirectorRules.CreateDefaultExperimental(), snap);
        Expect(restored.Victory.VictoryAcknowledged, "Victory snapshot acknowledgement must roundtrip");
    }

    private static void TestExactVictoryThresholds()
    {
        var world = new IntegratedWorld(DiplomacyFixture.World(), DiplomacyFixture.Definitions(), DiplomacyFixture.Map(), 0);
        world.StartDirector(5051);
        int player = world.PlayerIndex;
        var director = world.Director;
        var ledger = Ledger(100, 100, 4950, 100);
        var civic = director.Civic.Capture();
        civic.EconomyResearchTier = VictoryProgressSystem.PrototypeEconomicResearchGoal;
        director.Civic.Restore(civic);
        world.Diplomacy.Pair(player, 1).Treaties |= TreatyFlags.Trade;
        world.Diplomacy.Pair(player, 2).Treaties |= TreatyFlags.Trade;
        var events = new List<DirectorEvent>();
        var economic = new VictoryProgressSystem();
        var report = economic.Evaluate(player, director, ledger, world.Diplomacy, true, events, 1);
        Expect(report.Achieved == CampaignVictoryKind.None && report.EconomicPercent < 100 && events.Count == 0,
            "4,950 gold must not award or display completed economic victory");
        ledger.Deposit("gold", 49);
        Expect(economic.Evaluate(player, director, ledger, world.Diplomacy, true, events, 2).Achieved == CampaignVictoryKind.None,
            "4,999 gold must not award economic victory");
        ledger.Deposit("gold", 1);
        Expect(economic.Evaluate(player, director, ledger, world.Diplomacy, false, events, 3).Achieved == CampaignVictoryKind.None
            && events.Count == 0, "Reading progress must not award victory");
        Expect(economic.Evaluate(player, director, ledger, world.Diplomacy, true, events, 4).Achieved == CampaignVictoryKind.Economic
            && events.Count == 1, "5,000 gold with research and treaties must award economic victory once");
        economic.Evaluate(player, director, ledger, world.Diplomacy, true, events, 5);
        Expect(events.Count == 1, "Campaign victory must not be emitted twice");

        civic.CivicResearchTier = VictoryProgressSystem.PrototypeCultureResearchGoal;
        civic.Happiness = VictoryProgressSystem.PrototypeCultureHappinessGoal - 0.1;
        director.Civic.Restore(civic);
        foreach (var landmark in director.Hero.Landmarks) landmark.Cleared = true;
        var culture = new VictoryProgressSystem();
        report = culture.Evaluate(player, director, null, null, true, null, 6);
        Expect(report.Achieved == CampaignVictoryKind.None && report.CulturePercent < 100,
            "Rounded happiness must not award or display completed culture victory");
        civic.Happiness = VictoryProgressSystem.PrototypeCultureHappinessGoal;
        director.Civic.Restore(civic);
        Expect(culture.Evaluate(player, director, null, null, true, null, 7).Achieved == CampaignVictoryKind.Culture,
            "Exact happiness with research and cleared landmarks must award culture victory");

        civic.Happiness = 72;
        director.Civic.Restore(civic);
        var territory = director.Territory.Capture();
        territory.CurrentTier = TerritoryExpansionSystem.MaxTier;
        director.Territory.Restore(territory);
        foreach (var zone in director.Tactical.Zones) zone.OwnerFaction = player;
        for (int i = 0; i < 100; i++)
            director.Tactical.AddCaptureZone("Test zone", new GridCoord(1, 1), 1, player);
        var lastZone = director.Tactical.Zones[director.Tactical.Zones.Count - 1];
        lastZone.OwnerFaction = -1;
        var conquest = new VictoryProgressSystem();
        report = conquest.Evaluate(player, director, null, null, true, null, 8);
        Expect(report.Achieved == CampaignVictoryKind.None && report.ConquestPercent < 100,
            "A missing zone must not round up to conquest victory");
        lastZone.OwnerFaction = player;
        Expect(conquest.Evaluate(player, director, null, null, true, null, 9).Achieved == CampaignVictoryKind.Conquest,
            "All zones and maximum territory must award conquest victory");
    }

    private static void TestReviewAuditImprovements()
    {
        GameDefinitions defs = DiplomacyFixture.Definitions();
        WorldDefinition worldDef = DiplomacyFixture.World();
        MapDef map = DiplomacyFixture.Map();
        var world = new IntegratedWorld(worldDef, defs, map, 0);
        world.StartDirector(6060);

        int player = world.PlayerIndex;
        int enemy = (player + 1) % world.Nations.Count;

        // 1) Declare war and tick IntegratedWorld -> WarFrontOpened event MUST be delivered via DrainEvents!
        string reason;
        world.DeclareWar(world.Nations[enemy].Leader.id, out reason);
        world.Tick();
        var drained = new List<DirectorEvent>();
        world.Director.DrainEvents(drained);
        bool sawFrontOpened = false;
        for (int i = 0; i < drained.Count; i++)
            if (drained[i].Kind == DirectorEventKind.WarFrontOpened) sawFrontOpened = true;
        Expect(sawFrontOpened, "WarFrontOpened event must be emitted into Director events buffer");

        // 2) Spawned war-front enemies must stand on passable city terrain
        Expect(world.Player.City.Map.IsPassable(new Cell(world.Director.WarFront.FrontCell.X, world.Director.WarFront.FrontCell.Y)),
            "War front cell must be passable");

        // 3) Player casualty during active war increments PlayerCasualties once and survives save/restore
        CombatUnit playerSoldier = null;
        for (int i = 0; i < world.Director.Tactical.Units.Count; i++)
        {
            if (world.Director.Tactical.Units[i].FactionIndex == player)
            {
                playerSoldier = world.Director.Tactical.Units[i];
                break;
            }
        }
        Expect(playerSoldier != null, "Player should have an initial guard unit");
        int deadId = playerSoldier.Id;
        playerSoldier.Hp = 0;
        world.Tick();
        Expect(world.Director.WarFront.PlayerCasualties == 1, "Fallen player soldier during war must increment PlayerCasualties");

        DirectorWorldSnapshot snap = world.Director.Capture();
        DirectorWorldCoordinator restored = DirectorWorldCoordinator.Restore(DirectorRules.CreateDefaultExperimental(), snap);
        restored.WarFront.RecordPlayerCasualtyOnce(deadId);
        Expect(restored.WarFront.PlayerCasualties == 1, "Restored war front must not double-count dead unit ID");

        // 4) GrailHero calm return patrol detours around impassable rock wall instead of walking through it
        var ground = new TerrainDef("grass", "Grass", '.', true);
        var rock = new TerrainDef("rock", "Rock", '#', false);
        var tiles = new TerrainDef[9 * 9];
        for (int y = 0; y < 9; y++)
            for (int x = 0; x < 9; x++)
                tiles[y * 9 + x] = (x == 4 && y != 7) ? rock : ground;
        var navMap = new GridMap(9, 9, tiles);
        var navPaths = new Pathfinder(navMap);
        var grail = new GrailHeroSystem();
        grail.UseCityNavigation(navMap, navPaths);
        var ledger = Ledger(500, 500, 1000, 500);
        GrailHeroUnit hero;
        string msg;
        Expect(grail.TrySummon(GrailTier.Diamond, new GridCoord(1, 2), ledger, new DeterministicRng(99), null, 1, out hero, out msg), msg);
        hero.X = 1.5;
        hero.Y = 2.5;
        for (int step = 0; step < 50; step++)
        {
            grail.Update(0.2, new GridCoord(7, 2), null, null, step + 2);
            Cell hc = new Cell((int)Math.Floor(hero.X), (int)Math.Floor(hero.Y));
            Expect(navMap.IsPassable(hc), "Returning Grail hero must never walk onto impassable rock cell " + hc);
        }
        Expect(hero.X > 4.5, "Returning Grail hero must detour through (4,7) bridge without snagging on wall corner");

        // 5) 3x3 castle footprint siege check: monster detours through (4,7) around rock wall and damages 3x3 keep
        for (int ky = 1; ky <= 3; ky++)
            for (int kx = 6; kx <= 8; kx++)
                navMap.SetBuilding(new Cell(kx, ky), 77);
        var siegeRules = DirectorRules.CreateDefaultExperimental();
        var siegeCivic = new CivicVitalityAndMinisterSystem(siegeRules, world.Director.Tactical);
        siegeCivic.RegisterOrGetStructure(77, "본성", true, 500, 0);
        var siegeTrib = new TribulationWaveSystem();
        siegeTrib.UseCityNavigation(navMap, navPaths);
        siegeTrib.Restore(new TribulationSnapshot
        {
            Stage = 1,
            IsWaveActive = true,
            Monsters = new[] { new TribulationMonsterSnapshot { Id = 1, Name = "공성수", Hp = 200, MaxHp = 200, Attack = 24, MoveSpeed = 2.0, X = 1.5, Y = 2.5 } }
        });
        for (int step = 0; step < 60; step++)
            siegeTrib.Update(0.2, new GridCoord(7, 2), 9, 9, null, new DeterministicRng(7), null, null, step + 1, null, 0, siegeCivic);
        Expect(siegeTrib.KeepDamage > 0, "Monster navigating around corner must reach and damage 3x3 keep perimeter");
    }

    private static void TestFunUpdateFivePillars()
    {
        GameDefinitions defs = DiplomacyFixture.Definitions();
        WorldDefinition worldDef = DiplomacyFixture.World();
        MapDef map = DiplomacyFixture.Map();
        var world = new IntegratedWorld(worldDef, defs, map, 0);
        world.StartDirector(9090);

        Stockpile stock = world.Player.City.Stock;
        stock.Deposit("gold", 800);
        stock.Deposit("wood", 300);
        stock.Deposit("stone", 300);
        stock.Deposit("iron", 300);
        stock.Deposit("food", 300);

        // 1) Pillar 1: Early-game milestone progression earns resources & emits MilestoneCompleted
        var prog = world.Director.Progression;
        Expect(prog.MilestoneStep == 0 && !prog.AllMilestonesCompleted, "Milestone should start at step 0");
        int goldBefore = stock.Amount("gold");
        var evs = new List<DirectorEvent>();
        Expect(prog.EvaluateMilestones(true, 0, false, 0, false, world.Director.Hero.CastleCell, world.PlayerDirectorLedger, evs, 10), "Step 1 milestone should complete");
        Expect(prog.MilestoneStep == 1 && stock.Amount("gold") > goldBefore, "Milestone 1 should advance and reward gold");
        Expect(evs.Count == 1 && evs[0].Kind == DirectorEventKind.MilestoneCompleted, "MilestoneCompleted event expected");

        // 2) Pillar 2: All 4 races have distinct doctrines & Racial Apex Tech boosts player combat units
        var hDoc = KingdomProgressionSystem.GetRacialDoctrine("human");
        var eDoc = KingdomProgressionSystem.GetRacialDoctrine("elf");
        var dDoc = KingdomProgressionSystem.GetRacialDoctrine("druid");
        var zDoc = KingdomProgressionSystem.GetRacialDoctrine("zerg");
        Expect(hDoc.ApexTechName != eDoc.ApexTechName && dDoc.ApexTechName != zDoc.ApexTechName, "All 4 races must have distinct apex technologies");

        string msg;
        Expect(!world.TryResearchRacialApex(out msg), "Racial apex should require a prerequisite basic tech");
        Expect(world.TryResearchTechnology("military", out msg), "Military tech research should succeed: " + msg);
        int baseDef = world.Director.Tactical.Units[0].EffectiveDefense;
        Expect(world.TryResearchTechnology("racial_apex", out msg), "Racial apex Lv.1 should succeed: " + msg);
        Expect(prog.RacialApexTier == 1, "RacialApexTier should be 1");
        world.Tick();
        Expect(world.Director.Tactical.Units[0].EffectiveDefense >= baseDef + 3, "Human racial apex must raise unit defense by +3");

        // 3) Pillar 4: Diplomatic incident personality encounter & resolution mutates real diplomacy state
        int foreignIdx = (world.PlayerIndex + 1) % world.Nations.Count;
        int opBefore = world.Diplomacy.Opinion(foreignIdx, world.PlayerIndex);
        prog.TriggerIncident(foreignIdx, world.Nations[foreignIdx].Leader.name, "merchant", false, false, false, world.Director.Rng, world.Director.Hero.CastleCell, evs, 25);
        Expect(prog.HasPendingIncident && prog.ActiveIncident.Kind == (int)DiplomaticIncidentKind.MerchantCaravan, "Merchant leader should trigger MerchantCaravan incident");
        Expect(world.TryResolveDiplomaticIncident(0, out msg), "Resolving incident choice 0 should succeed: " + msg);
        Expect(!prog.HasPendingIncident && prog.TotalIncidentsResolved == 1, "Incident should clear and increment resolved count");
        Expect(world.Diplomacy.Opinion(foreignIdx, world.PlayerIndex) > opBefore, "Friendly caravan choice must raise opinion");

        // 4) Pillar 5: Stage 4+ wave mutators, 3-choice Relic Boons, Campaign Oaths & snapshot determinism
        var tribSnap = world.Director.Tribulation.Capture();
        tribSnap.Stage = 6;
        tribSnap.IsWaveActive = false;
        world.Director.Tribulation.Restore(tribSnap);
        world.Director.Tribulation.TriggerWaveNow(world.Director.Hero.CastleCell, 16, 16, world.Director.Rng, evs, 40);
        Expect(world.Director.Tribulation.ActiveMutator == TribulationMutatorKind.ApexOverlord, "Stage 6 should roll ApexOverlord mutator");

        prog.OfferThreeBoons(world.Director.Rng, world.Director.Hero.CastleCell, evs, 50);
        Expect(prog.HasPendingBoonOffer && prog.GetOfferedBoon(0) != KingdomBoonKind.None, "Should offer 3 relic boons");
        Expect(world.TryPickKingdomBoon(0, out msg), "Picking relic boon slot 0 should succeed: " + msg);
        Expect(!prog.HasPendingBoonOffer && prog.UnlockedBoonCount == 1, "Picked boon must persist");

        world.SetCampaignOath(CampaignOathKind.IronTrial);
        Expect(prog.WaveRewardMultiplier() >= 1.50 && prog.WaveEnemyStatMultiplier() >= 1.20, "IronTrial oath must scale enemy & reward multipliers");

        DirectorWorldSnapshot snap = world.Director.Capture();
        DirectorWorldCoordinator restored = DirectorWorldCoordinator.Restore(DirectorRules.CreateDefaultExperimental(), snap);
        Expect(restored.Progression.MilestoneStep == 1
            && restored.Progression.RacialApexTier == 1
            && restored.Progression.UnlockedBoonCount == 1
            && restored.Progression.Oath == CampaignOathKind.IronTrial
            && restored.Progression.TotalIncidentsResolved == 1
            && restored.Tribulation.ActiveMutator == TribulationMutatorKind.ApexOverlord,
            "Full progression/mutator/oath/boon snapshot must round-trip identically");
    }
}
