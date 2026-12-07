using System;
using System.Collections.Generic;
using System.Diagnostics;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using LivingNation.ZeldaDirector.Bridge;

internal static class ZeldaDirectorTests
{
    private static int passed;

    private static int Main()
    {
        try
        {
            TestChemistryFireWaterSteamAndWindSpread();
            TestChemistryWetLightningChainConduction();
            TestChemistryCropVisionAndMovementMultipliers();
            TestTacticalCaptureDefendLeashAndStatusUpgrade();
            TestTacticalCautiousRetreatAndSupplyRecovery();
            TestHeroSkillsLandmarksAndDragonWeakness();
            TestCivicFamineRecoveryCastleProtectionAndMinisters();
            TestCameraSpringDofAndBuildingOcclusion();
            TestSnapshotRoundTripAndDeterminism();
            TestTamperedSnapshotRejected();
            TestLiveBridgeWithExistingIntegratedWorld();
            RunPerformanceBenchmark();

            Console.WriteLine("ALL_PASSED=" + passed);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("TEST_FAILED: " + ex);
            return 1;
        }
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("Assertion failed: " + label);
        passed++;
    }

    // 1. Fire + Water -> Steam extinguish; DryWind + Fire -> flammable spread.
    private static void TestChemistryFireWaterSteamAndWindSpread()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(16, 16, rules);
        var events = new List<DirectorEvent>();
        GridCoord a = new GridCoord(5, 5);
        GridCoord east = new GridCoord(6, 5);
        chem.SetFlammable(a, true);
        chem.SetFlammable(east, true);

        chem.ApplyStimulus(a, 0, ElementStimulus.Fire, events, 1);
        Check((chem.FlagsAt(a) & CellElementFlags.Burning) != 0, "Cell ignites on Fire stimulus");

        // Wind fans fire onto flammable east neighbour.
        chem.ApplyStimulus(a, 0, ElementStimulus.Wind, events, 2);
        Check((chem.FlagsAt(east) & CellElementFlags.Burning) != 0, "Wind spreads fire to flammable east cell");

        // Water extinguishes Burning and creates Steam + Wet!
        chem.ApplyStimulus(a, 0, ElementStimulus.Water, events, 3);
        CellElementFlags afterWater = chem.FlagsAt(a);
        Check((afterWater & CellElementFlags.Burning) == 0, "Water extinguishes Burning immediately");
        Check((afterWater & CellElementFlags.Steam) != 0 && (afterWater & CellElementFlags.Wet) != 0, "Extinguishing fire creates Steam and Wet");
    }

    // 2. Wet path conducts Lightning across 4-connected Wet tiles up to MaxShockChainCells.
    private static void TestChemistryWetLightningChainConduction()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(16, 16, rules);
        var events = new List<DirectorEvent>();

        for (int x = 2; x <= 7; x++)
            chem.ApplyStimulus(new GridCoord(x, 4), 0, ElementStimulus.Water, null, 1);

        int shocked = chem.ApplyStimulus(new GridCoord(2, 4), 0, ElementStimulus.Lightning, events, 2);
        Check(shocked == 6, "Lightning conducts across all 6 connected Wet cells");
        Check((chem.FlagsAt(new GridCoord(7, 4)) & CellElementFlags.Shocked) != 0, "End of wet chain receives Shocked state");
        Check((chem.FlagsAt(new GridCoord(9, 4)) & CellElementFlags.Shocked) == 0, "Dry disconnected cell is not shocked");
    }

    // 3. Night/Mist vision reduction restored by SanctuaryLight; Rain/Wet boosts crop yield.
    private static void TestChemistryCropVisionAndMovementMultipliers()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(16, 16, rules);
        var rng = new DeterministicRng(42u);
        GridCoord farm = new GridCoord(4, 4);

        double baseYield = chem.GetCropYieldMultiplier(farm, 2);
        chem.ApplyStimulus(farm, 1, ElementStimulus.Water, null, 1);
        double wetYield = chem.GetCropYieldMultiplier(farm, 2);
        Check(wetYield > baseYield + 0.15, "Wet soil increases crop yield multiplier");

        chem.ForceWeather(WeatherKind.Mist, 30.0, null, 2);
        chem.Update(0.1, 22.0, rng, null, 3); // 22:00 = Night + Mist
        double darkVision = chem.GetVisionMultiplier(farm);
        Check(darkVision < 0.60, "Night + Mist reduces vision multiplier");

        chem.ApplyStimulus(farm, 1, ElementStimulus.SanctuaryLight, null, 4);
        double litVision = chem.GetVisionMultiplier(farm);
        Check(litVision > 1.0, "SanctuaryLight restores full vision in Night + Mist");
    }

    // 4. SOURCE-005 indirect squad orders (CaptureZone, DefendPost leash, status card & atomic upgrade).
    private static void TestTacticalCaptureDefendLeashAndStatusUpgrade()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(24, 24, rules);
        var tac = new TacticalCommandSystem(rules, chem);
        var events = new List<DirectorEvent>();
        var ledger = CreateTestLedger(200, 100, 500, 80, 100);

        CaptureZoneState zone = tac.AddCaptureZone("동부 고지", new GridCoord(10, 10), 2, -1);
        CombatUnit footman = tac.SpawnCombatUnit(0, "human_footman", new GridCoord(6, 10), new GridCoord(3, 3));
        CombatUnit raider = tac.SpawnCombatUnit(1, "raider_hostile", new GridCoord(10, 10), new GridCoord(20, 20));
        raider.Policy = RetreatPolicy.HoldToLast;
        raider.Hp = 25;

        CombatUnitStatusCard beforeCard;
        Check(tac.TryInspectUnit(footman.Id, out beforeCard) && beforeCard.Tier == 1 && beforeCard.CanUpgrade, "Status card reads Tier 1 unit");

        string upMsg;
        int ironBefore = ledger.Amount("iron");
        int goldBefore = ledger.Amount("gold");
        Check(tac.UpgradeUnit(footman.Id, ledger, events, 1, out upMsg), "Unit upgrade succeeds with sufficient iron/gold");
        Check(ledger.Amount("iron") == ironBefore - beforeCard.NextUpgradeIronCost, "Upgrade deducts exact iron cost");
        Check(ledger.Amount("gold") == goldBefore - beforeCard.NextUpgradeGoldCost, "Upgrade deducts exact gold cost");

        CombatUnitStatusCard afterCard;
        tac.TryInspectUnit(footman.Id, out afterCard);
        Check(afterCard.Tier == 2 && afterCard.MaxHp > beforeCard.MaxHp && afterCard.Attack > beforeCard.Attack, "Upgraded unit gains MaxHp and Attack");

        // Issue CaptureZone (attack-move): footman walks to (10,10), defeats weak raider, and captures the zone!
        tac.IssueCaptureZone(0, new int[] { footman.Id }, new GridCoord(10, 10), 2, events, 2);
        for (int t = 0; t < 140; t++)
            tac.Update(0.1, 0, ledger, events, 3 + t);

        Check(tac.FindUnit(raider.Id) == null, "Hostile raider in capture zone is autonomously defeated");
        Check(zone.OwnerFaction == 0 && zone.ControlProgress >= 100.0, "CaptureZone autonomously secures objective after clearing enemies");

        // DefendPost leash check: distant enemy outside leashRadius must NOT pull defender away from post!
        GridCoord post = new GridCoord(10, 10);
        tac.IssueDefendPost(0, new int[] { footman.Id }, post, 2, events, 200);
        CombatUnit distantEnemy = tac.SpawnCombatUnit(1, "raider_hostile", new GridCoord(21, 21), new GridCoord(22, 22));
        for (int t = 0; t < 40; t++)
            tac.Update(0.1, 0, ledger, events, 201 + t);
        Check(footman.Cell.Equals(post) && distantEnemy.Hp == distantEnemy.EffectiveMaxHp, "DefendPost respects leash radius and holds defensive post");
    }

    // 5. Autonomous cautious retreat & RestAndSupply ration refill from real ledger.
    private static void TestTacticalCautiousRetreatAndSupplyRecovery()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(20, 20, rules);
        var tac = new TacticalCommandSystem(rules, chem);
        var events = new List<DirectorEvent>();
        var ledger = CreateTestLedger(100, 50, 300, 50, 50);

        GridCoord home = new GridCoord(2, 2);
        CombatUnit ranger = tac.SpawnCombatUnit(0, "elf_ranger", new GridCoord(8, 2), home);
        ranger.Hp = 18; // <= 25% of 90 MaxHp -> triggers CautiousRetreat!
        ranger.FieldRation = 2.0;
        tac.IssueCaptureZone(0, new int[] { ranger.Id }, new GridCoord(15, 2), 2, events, 1);

        int foodStart = ledger.Amount("food");
        for (int t = 0; t < 60; t++)
            tac.Update(0.1, 0, ledger, events, 2 + t);

        Check(ranger.Cell.Equals(home), "Critically wounded unit autonomously retreats to HomeBase");
        Check(ranger.Order == TacticalOrderKind.RestAndSupply, "Retreated unit transitions into RestAndSupply at HomeBase");
        Check(ranger.FieldRation > 20.0 && ledger.Amount("food") < foodStart, "RestAndSupply refills field ration by spending real ledger food");
        Check(ranger.Hp > 18, "RestAndSupply regenerates unit HP");
    }

    // 6. Hero skills + RainPrayer weakening Flame Dragon Boss + Relic drop & equip.
    private static void TestHeroSkillsLandmarksAndDragonWeakness()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(24, 24, rules);
        var tac = new TacticalCommandSystem(rules, chem);
        var hero = new HeroExpeditionSystem(rules, chem, tac, new GridCoord(4, 4));
        var ledger = CreateTestLedger(100, 50, 100, 20, 50);
        var events = new List<DirectorEvent>();

        FieldLandmarkState ruin = hero.AddLandmark("ruin_ancient_forge", new GridCoord(6, 4));
        FieldLandmarkState shrine = hero.AddLandmark("shrine_wind_crest", new GridCoord(8, 4));
        FieldLandmarkState dragon = hero.AddLandmark("boss_ember_dragon", new GridCoord(12, 4));

        // Explore Ancient Ruin -> real gold & iron deposited!
        hero.SetPosition(6.5, 4.5);
        string msg;
        int goldBefore = ledger.Amount("gold");
        Check(hero.InteractLandmark(ruin.Id, ledger, events, 1, out msg), "Hero excavates Ancient Ruin");
        Check(ruin.Cleared && ledger.Amount("gold") > goldBefore, "Ruin grants real gold to nation ledger");

        // Complete Spirit Shrine -> permanent MaxMana/MaxStamina upgrade + stormharp relic!
        hero.SetPosition(8.5, 4.5);
        double maxManaBefore = hero.MaxMana;
        Check(hero.InteractLandmark(shrine.Id, ledger, events, 2, out msg), "Hero clears Spirit Shrine");
        Check(hero.MaxMana > maxManaBefore && hero.OwnedRelics.Contains("relic_stormharp"), "Shrine increases MaxMana and awards relic");
        Check(hero.EquipRelic("relic_stormharp"), "Hero equips earned relic");

        // Engage Flame Dragon with escort squad + RainPrayer elemental weakness!
        CombatUnit guard1 = tac.SpawnCombatUnit(0, "druid_guardian", new GridCoord(12, 5), new GridCoord(4, 4));
        CombatUnit guard2 = tac.SpawnCombatUnit(0, "human_footman", new GridCoord(11, 4), new GridCoord(4, 4));
        Check(guard1 != null && guard2 != null, "Escort squad spawned");

        hero.SetPosition(12.2, 4.2);
        Check(hero.CastSkill(HeroSkillKind.RainPrayer, 0, dragon.Cell, events, 3, out msg), "Hero casts RainPrayer on Flame Dragon");
        Check(dragon.WeaknessExposed, "Flame Dragon weakness exposed by Water chemistry");

        Check(hero.InteractLandmark(dragon.Id, ledger, events, 4, out msg), "Hero initiates Boss encounter");
        for (int t = 0; t < 120 && !dragon.Cleared; t++)
            hero.Update(0.1, 0, ledger, events, 5 + t);

        Check(dragon.Cleared && hero.OwnedRelics.Contains("relic_sunblade"), "Weakened Flame Dragon defeated and drops Legendary Sunblade");
        Check(hero.Level >= 2, "Hero levels up from Ruin + Shrine + Boss XP");
    }

    // 7. Famine crisis -> immediate recovery path; D-012 capital protection; 4-Minister reserve floors.
    private static void TestCivicFamineRecoveryCastleProtectionAndMinisters()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var chem = new WorldChemistrySystem(16, 16, rules);
        var tac = new TacticalCommandSystem(rules, chem);
        var civic = new CivicVitalityAndMinisterSystem(rules, tac);
        var events = new List<DirectorEvent>();
        var ledger = CreateTestLedger(0, 0, 0, 10, 5); // 0 food, 0 gold, 5 wood (below wood floor 20)

        ManagedStructure castle = civic.RegisterOrGetStructure(1, "본성", true, 500, 5);
        ManagedStructure barn = civic.RegisterOrGetStructure(2, "외곽 창고", false, 30, 5);
        castle.Durability = 8;
        barn.Durability = 10;

        // Starve for 22 seconds and fail upkeep twice: famine triggers, barn can hit 0, but Capital Castle NEVER drops below 1!
        for (int i = 0; i < 22; i++)
            civic.Update(1.0, 0, 8, 12, 10, false, ledger, events, i + 1);

        Check(civic.CurrentFamineStage == FamineStage.Famine, "Zero food for >20s enters Famine stage");
        Check(castle.Durability == 1, "D-012 invariant: Capital castle durability never drops below 1 from upkeep neglect");
        Check(barn.IsDestroyed, "Non-capital structure can reach 0 durability when neglected");
        Check(!civic.GetLastReport(MinisterDepartment.Economy).Executed, "Economy minister holds repair when wood is below ReserveFloor");

        // Recovery path: player imports/harvests food + gold + wood above floors!
        ledger.Deposit("food", 150);
        ledger.Deposit("gold", 600);
        ledger.Deposit("wood", 80);

        for (int i = 0; i < 12; i++)
            civic.Update(1.0, 0, 8, 12, 0, true, ledger, events, 30 + i);

        Check(civic.CurrentFamineStage == FamineStage.Abundant, "Food replenishment restores Abundant stage along recovery path");
        Check(castle.Durability > 1, "Economy minister repairs damaged structure once wood exceeds ReserveFloor");
        Check(civic.EconomyResearchTier + civic.MilitaryResearchTier + civic.CivicResearchTier >= 1, "Science minister invests surplus gold above ReserveFloor");
    }

    // 8. D-019 smooth camera transition, adaptive TopView crisp DOF, and building-behind-unit occlusion cutout.
    private static void TestCameraSpringDofAndBuildingOcclusion()
    {
        var cam = new CameraDirectorController(16.0, 16.0);
        DofLensSettings heroDof = cam.EvaluateAdaptiveDof();

        string err;
        Check(!cam.SwitchMode(DirectorViewMode.HeroCloseOblique, false, out err) && err != null, "Refuses HeroCloseOblique when hero is absent");
        Check(cam.SwitchMode(DirectorViewMode.StrategicTopView, true, out err), "Switches to StrategicTopView and signals ghost cancel");

        bool noOvershoot = true;
        for (int i = 0; i < 75; i++)
        {
            cam.Step(0.02, 16.0, 16.0);
            if (cam.CurrentPitchDeg > CameraDirectorController.TopDefaultPitchDeg + 1e-6)
                noOvershoot = false;
        }

        DofLensSettings topDof = cam.EvaluateAdaptiveDof();
        Check(noOvershoot && Math.Abs(cam.CurrentPitchDeg - CameraDirectorController.TopDefaultPitchDeg) < 0.05,
            "Spring converges smoothly to TopView pitch without overshoot");
        Check(topDof.ApertureFStop > heroDof.ApertureFStop + 3.0, "TopView widens f-stop to eliminate blurry edge resource nodes");

        // Unit standing directly behind a 3x3 castle (Origin 14,14, heightPx 38) at (16.5, 16.5) -> occluded (< 0.6 opacity)!
        double occludedAlpha = CameraDirectorController.ComputeBuildingForegroundOpacity(new GridCoord(14, 14), 3, 38, 17.2, 17.2);
        // Unit standing in front of the castle at (13.0, 13.0) -> fully opaque (1.0)!
        double frontAlpha = CameraDirectorController.ComputeBuildingForegroundOpacity(new GridCoord(14, 14), 3, 38, 13.0, 13.0);
        Check(occludedAlpha < 0.55 && occludedAlpha >= 0.28, "Unit behind tall castle triggers foreground cutout transparency");
        Check(Math.Abs(frontAlpha - 1.0) < 1e-6, "Unit in front of castle leaves building 100% opaque");
    }

    // 9. Exact deterministic replay after mid-action Snapshot Capture & Restore!
    private static void TestSnapshotRoundTripAndDeterminism()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var worldA = new DirectorWorldCoordinator(rules, 24, 24, new GridCoord(5, 5), 0, 7777u);
        var ledgerA = CreateTestLedger(120, 80, 600, 90, 90);
        var ledgerB = CreateTestLedger(120, 80, 600, 90, 90);

        worldA.Hero.AddLandmark("ruin_ancient_forge", new GridCoord(9, 5));
        worldA.Tactical.AddCaptureZone("중앙 교차로", new GridCoord(12, 12), 2, -1);
        CombatUnit u1 = worldA.Tactical.SpawnCombatUnit(0, "human_footman", new GridCoord(6, 6), new GridCoord(5, 5));
        worldA.Tactical.IssueCaptureZone(0, new int[] { u1.Id }, new GridCoord(12, 12), 2, null, 0);
        worldA.Chemistry.ApplyStimulus(new GridCoord(8, 8), 2, ElementStimulus.Water, null, 0);

        for (int i = 0; i < 45; i++)
        {
            worldA.Tick(0.1, 9.0 + i * 0.01, 6, 12, 4, ledgerA);
            ledgerB = CloneLedger(ledgerA);
        }

        // Capture mid-flight snapshot and restore into an independent instance worldB!
        DirectorWorldSnapshot snapshot = worldA.Capture();
        DirectorWorldCoordinator worldB = DirectorWorldCoordinator.Restore(rules, snapshot);

        // Advance both worlds 60 more ticks identically and verify exact bit/state parity!
        for (int i = 0; i < 60; i++)
        {
            double hour = 10.0 + i * 0.02;
            worldA.Tick(0.1, hour, 6, 12, 4, ledgerA);
            worldB.Tick(0.1, hour, 6, 12, 4, ledgerB);
        }

        Check(worldA.TickCount == worldB.TickCount && worldA.Rng.State == worldB.Rng.State, "Restored world preserves exact TickCount and RNG state");
        Check(worldA.Chemistry.CurrentWeather == worldB.Chemistry.CurrentWeather, "Restored world preserves exact weather progression");
        Check(Math.Abs(worldA.Civic.Happiness - worldB.Civic.Happiness) < 1e-12, "Restored world preserves exact Civic Happiness");
        Check(Math.Abs(worldA.Tactical.Units[0].X - worldB.Tactical.Units[0].X) < 1e-12 &&
              worldA.Tactical.Zones[0].OwnerFaction == worldB.Tactical.Zones[0].OwnerFaction,
              "Restored world preserves exact unit trajectory and capture zone state");
    }

    // 10. Corrupted / out-of-range snapshot is rejected without side effects.
    private static void TestTamperedSnapshotRejected()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var world = new DirectorWorldCoordinator(rules, 16, 16, new GridCoord(4, 4), 0, 123u);
        DirectorWorldSnapshot bad = world.Capture();
        bad.SchemaVersion = 999;

        bool rejected = false;
        try { DirectorWorldCoordinator.Restore(rules, bad); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "Unsupported schema snapshot is strictly rejected");

        DirectorWorldSnapshot badRng = world.Capture();
        badRng.RngState = 0u;
        rejected = false;
        try { DirectorWorldCoordinator.Restore(rules, badRng); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "Zero RNG seed corruption is strictly rejected");
    }

    // 11. Zero-intrusion integration with REAL LivingNation.Core.Sim.IntegratedWorld, Stockpile, and LeaderHero!
    private static void TestLiveBridgeWithExistingIntegratedWorld()
    {
        IntegratedWorld coreWorld = BuildRealCoreIntegratedWorld();
        GameSimulation playerCity = coreWorld.Player.City;
        Unit coreHero = playerCity.EnsureLeaderHero();
        Check(coreHero != null, "Existing Core EnsureLeaderHero spawns hero unit");

        DirectorRules directorRules = DirectorRules.CreateDefaultExperimental();
        var bridge = new CoreWorldBridge(coreWorld, directorRules);

        FieldLandmarkState ruin = bridge.Director.Hero.AddLandmark("ruin_ancient_forge",
            new GridCoord(coreHero.Cell.X, coreHero.Cell.Y));

        int stockGoldBefore = playerCity.Stock.Amount("gold");
        int stockIronBefore = playerCity.Stock.Amount("iron");
        string msg;
        Check(bridge.Director.Hero.InteractLandmark(ruin.Id, bridge.PlayerLedger, null, 0, out msg),
            "Bridge Hero excavates ruin directly into Core Stockpile");
        Check(playerCity.Stock.Amount("gold") == stockGoldBefore + ruin.Def.GoldReward &&
              playerCity.Stock.Amount("iron") == stockIronBefore + ruin.Def.IronReward,
              "Core Stockpile reflects exact ruin rewards with single-owner ledger integrity");

        // Place an automatic farm in Core city and verify combined yield multiplier boosts when Hero casts RainPrayer!
        CommandResult placed = playerCity.PlaceBuildingAuto("human_field", new Cell(8, 8));
        Check(placed.Success, "Core PlaceBuildingAuto places human_field");
        Building field = playerCity.FindBuilding(placed.Value);

        double dryMult = bridge.EvaluateCombinedBuildingYieldMultiplier(field);
        Check(bridge.Director.Hero.CastSkill(HeroSkillKind.RainPrayer, coreWorld.PlayerIndex, new GridCoord(8, 8), null, 1, out msg),
            "Hero casts RainPrayer on Core human_field");
        double wetMult = bridge.EvaluateCombinedBuildingYieldMultiplier(field);
        Check(wetMult > dryMult, "RainPrayer chemistry boosts Core human_field combined yield multiplier");

        // Synchronized 50-tick advance across all 8 Core nations + ZeldaDirector systems!
        for (int i = 0; i < 50; i++)
            bridge.TickSynchronized(0);

        Check(coreWorld.TickCount == 50 && bridge.Director.TickCount == 50,
            "Synchronized bridge advances IntegratedWorld and DirectorWorldCoordinator in lockstep");
    }

    // 12. Performance benchmark: 18,000 ticks (30 game minutes at 10Hz) with active weather, squads, landmarks, and 4 ministers.
    private static void RunPerformanceBenchmark()
    {
        DirectorRules rules = DirectorRules.CreateDefaultExperimental();
        var world = new DirectorWorldCoordinator(rules, 32, 32, new GridCoord(14, 14), 0, 20261125u);
        var ledger = CreateTestLedger(800, 400, 5000, 400, 400);

        for (int y = 4; y < 28; y += 3)
            for (int x = 4; x < 28; x += 3)
                world.Chemistry.SetFlammable(new GridCoord(x, y), true);

        world.Civic.RegisterOrGetStructure(1, "시작 성", true, 500, 0);
        world.Civic.RegisterOrGetStructure(2, "창고", false, 120, 1);
        world.Civic.RegisterOrGetStructure(3, "논밭", false, 100, 1);
        world.Hero.AddLandmark("ruin_ancient_forge", new GridCoord(6, 6));
        world.Hero.AddLandmark("shrine_wind_crest", new GridCoord(24, 8));
        world.Hero.AddLandmark("boss_ember_dragon", new GridCoord(25, 25));
        world.Tactical.AddCaptureZone("북부 요충지", new GridCoord(16, 24), 3, -1);

        var squad = new List<int>();
        for (int i = 0; i < 12; i++)
        {
            CombatUnit u = world.Tactical.SpawnCombatUnit(0, i % 2 == 0 ? "human_footman" : "elf_ranger",
                new GridCoord(10 + (i % 6), 12 + (i / 6)), new GridCoord(14, 14));
            squad.Add(u.Id);
        }
        world.Tactical.IssueDefendPost(0, squad, new GridCoord(16, 20), 4, null, 0);

        var drain = new List<DirectorEvent>(64);
        var sw = Stopwatch.StartNew();
        const int totalTicks = 18000;
        double maxTickMs = 0.0;

        for (int t = 0; t < totalTicks; t++)
        {
            long t0 = Stopwatch.GetTimestamp();
            if (t % 600 == 0) ledger.Deposit("food", 80);
            if (t % 900 == 0) ledger.Deposit("gold", 120);
            world.Tick(0.1, 6.0 + (t * 0.1 / 240.0) * 24.0, 15, 24, 2, ledger);
            world.DrainEvents(drain);
            drain.Clear();
            long t1 = Stopwatch.GetTimestamp();
            double ms = (t1 - t0) * 1000.0 / Stopwatch.Frequency;
            if (ms > maxTickMs) maxTickMs = ms;
        }
        sw.Stop();

        double totalMs = sw.Elapsed.TotalMilliseconds;
        double avgMs = totalMs / totalTicks;
        Check(avgMs < 0.5, "Average tick stays well below 0.5ms budget");
        Console.WriteLine("BENCHMARK_TICKS=" + totalTicks +
            " TOTAL_MS=" + totalMs.ToString("0.00") +
            " AVG_TICK_MS=" + avgMs.ToString("0.0000") +
            " MAX_TICK_MS=" + maxTickMs.ToString("0.000"));
    }

    private static InMemoryResourceLedger CreateTestLedger(int food, int stone, int gold, int iron, int wood)
    {
        var ledger = new InMemoryResourceLedger();
        ledger.ConfigureResource("food", food, 10000);
        ledger.ConfigureResource("stone", stone, 10000);
        ledger.ConfigureResource("gold", gold, 100000);
        ledger.ConfigureResource("iron", iron, 10000);
        ledger.ConfigureResource("wood", wood, 10000);
        return ledger;
    }

    private static InMemoryResourceLedger CloneLedger(InMemoryResourceLedger src)
    {
        return CreateTestLedger(
            src.Amount("food"),
            src.Amount("stone"),
            src.Amount("gold"),
            src.Amount("iron"),
            src.Amount("wood"));
    }

    private static IntegratedWorld BuildRealCoreIntegratedWorld()
    {
        var rules = new GameRules(10, 240.0, 6.0, 12, 5);
        var terrains = new TerrainDef[]
        {
            new TerrainDef("grass", "평지", '.', true),
            new TerrainDef("water", "물", '~', false),
            new TerrainDef("rock", "바위", '#', false)
        };
        var resources = new ResourceDef[]
        {
            new ResourceDef("wood", "나무", 'T', 40),
            new ResourceDef("stone", "돌", 'S', 100),
            new ResourceDef("food", "식량", 'F', 100),
            new ResourceDef("iron", "철", 'I', 100),
            new ResourceDef("gold", "금화", 'G', 100)
        };
        var units = new UnitDef[]
        {
            new UnitDef("human_worker", "일꾼", 2.5, 1.0, 10, 1.0, 1, 10.0, new[] { new ResourceAmount("wood", 25) }),
            new UnitDef("elf_worker", "정령", 2.5, 1.0, 10, 1.0, 1, 15.0, new[] { new ResourceAmount("wood", 25) }),
            new UnitDef("druid_worker", "동물", 2.5, 1.0, 10, 1.0, 1, 10.0, new[] { new ResourceAmount("wood", 25) }),
            new UnitDef("zerg_worker", "일꾼", 2.5, 1.0, 10, 1.0, 1, 5.0, new[] { new ResourceAmount("wood", 25) }),
            GameSimulation.CreateLeaderHeroDefinition()
        };
        var buildings = new BuildingDef[]
        {
            new BuildingDef("human_castle", "인간 성", 3, null, 20.0, 12, 10000, true, false, "human_worker"),
            new BuildingDef("elf_castle", "엘프 성", 3, null, 20.0, 8, 10000, true, false, "elf_worker"),
            new BuildingDef("druid_castle", "세계수", 3, null, 20.0, 14, 10000, true, false, "druid_worker"),
            new BuildingDef("zerg_castle", "군체 둥지", 3, null, 20.0, 16, 10000, true, false, "zerg_worker"),
            new BuildingDef("human_field", "논밭", 2, new[] { new ResourceAmount("wood", 20) }, 6.0, 0, 0, false, true, null),
            new BuildingDef("elf_pool", "정령 호수", 2, new[] { new ResourceAmount("wood", 20) }, 6.0, 0, 0, false, true, null),
            new BuildingDef("druid_tree", "열매나무", 2, new[] { new ResourceAmount("wood", 20) }, 6.0, 4, 0, false, true, null),
            new BuildingDef("zerg_nutrient", "배양지", 2, new[] { new ResourceAmount("wood", 20) }, 6.0, 0, 0, false, true, null)
        };
        var defs = new GameDefinitions(rules, terrains, resources, units, buildings);

        var rows = new List<string>();
        for (int y = 0; y < 24; y++)
            rows.Add(y == 2 ? "..TTT..................." : "........................");

        var map = new MapDef(
            24,
            24,
            rows,
            new[] { new Placement("human_castle", new Cell(12, 12)) },
            new[] { new Placement("human_worker", new Cell(11, 15)), new Placement("human_worker", new Cell(13, 15)) },
            new[] { new ResourceAmount("wood", 80), new ResourceAmount("stone", 40) });

        var worldDef = new WorldDefinition
        {
            seed = 7031,
            marketIntervalTicks = 50,
            aiIntervalTicks = 30,
            treatyCooldownTicks = 100,
            feeBasisPoints = 100,
            maxOrder = 100,
            liquidityPerInterval = 20,
            exchangeGold = 500000,
            foodPerCitizenSecond = 0.05,
            treatyRiskMultiplier = 0.85,
            races = new[]
            {
                new RaceRule { id = "human", name = "인간", castle = "human_castle", worker = "human_worker", buildable = new[] { "human_field" }, foodBonus = 1.0, maxBonus = 2.0, gatherBonus = 1.0, buildBonus = 1.0 },
                new RaceRule { id = "elf", name = "엘프", castle = "elf_castle", worker = "elf_worker", buildable = new[] { "elf_pool" }, foodBonus = 1.0, maxBonus = 2.0, gatherBonus = 1.0, buildBonus = 1.0, automaticLabor = true, selfConstruction = true },
                new RaceRule { id = "druid", name = "드루이드", castle = "druid_castle", worker = "druid_worker", buildable = new[] { "druid_tree" }, foodBonus = 1.0, maxBonus = 2.0, gatherBonus = 1.3, buildBonus = 1.0 },
                new RaceRule { id = "zerg", name = "저그", castle = "zerg_castle", worker = "zerg_worker", buildable = new[] { "zerg_nutrient" }, foodBonus = 1.0, maxBonus = 2.0, gatherBonus = 1.0, buildBonus = 2.0, consumeBuilder = true, selfConstruction = true }
            },
            recipes = new[]
            {
                new FoodRecipe { building = "human_field", race = "human", minimumWorkers = 1, maximumWorkers = 3, output = 20, seconds = 8.0 },
                new FoodRecipe { building = "elf_pool", race = "elf", minimumWorkers = 0, maximumWorkers = 2, output = 18, seconds = 8.0 },
                new FoodRecipe { building = "druid_tree", race = "druid", minimumWorkers = 1, maximumWorkers = 2, output = 24, seconds = 8.0 },
                new FoodRecipe { building = "zerg_nutrient", race = "zerg", minimumWorkers = 1, maximumWorkers = 3, output = 24, seconds = 6.0 }
            },
            leaders = new[]
            {
                new LeaderDefinition { id = "human.m", name = "인간 남", race = "human", gender = "m", personality = "pragmatic", startFood = 120, startIron = 120, startGold = 1000 },
                new LeaderDefinition { id = "human.f", name = "인간 여", race = "human", gender = "f", personality = "merchant", startFood = 120, startIron = 120, startGold = 1000 },
                new LeaderDefinition { id = "elf.m", name = "엘프 남", race = "elf", gender = "m", personality = "peaceful", startFood = 120, startIron = 120, startGold = 1000 },
                new LeaderDefinition { id = "elf.f", name = "엘프 여", race = "elf", gender = "f", personality = "military", startFood = 120, startIron = 120, startGold = 1000 },
                new LeaderDefinition { id = "druid.m", name = "드루이드 남", race = "druid", gender = "m", personality = "pragmatic", startFood = 120, startIron = 120, startGold = 1000 },
                new LeaderDefinition { id = "druid.f", name = "드루이드 여", race = "druid", gender = "f", personality = "merchant", startFood = 120, startIron = 120, startGold = 1000 },
                new LeaderDefinition { id = "zerg.m", name = "저그 남", race = "zerg", gender = "m", personality = "peaceful", startFood = 120, startIron = 120, startGold = 1000 },
                new LeaderDefinition { id = "zerg.f", name = "저그 여", race = "zerg", gender = "f", personality = "military", startFood = 120, startIron = 120, startGold = 1000 }
            },
            companies = new[]
            {
                new CompanyDefinition { id = "human.m.c", name = "인간 상회", nation = "human.m", industry = "food", initialPrice = 25, shares = 1000, floatShares = 500, productionSensitivity = 0.3, tradeSensitivity = 0.1, riskSensitivity = 10.0 }
            },
            diplomacy = BuildMinimalDiplomacyRules()
        };

        var world = new IntegratedWorld(worldDef, defs, map, 0);
        world.StartCouncil(7031);
        return world;
    }

    private static DiplomacyRules BuildMinimalDiplomacyRules()
    {
        return new DiplomacyRules
        {
            intervalTicks = 50, maxAlliances = 2, maxActiveWars = 3,
            startCredibility = 60, credibilityBaseline = 60, credibilityRecoveryIntervals = 6,
            startOpinion = 40, treatyOpinion = 60, startTrust = 60, opinionDriftIntervals = 4,
            warnBelow = 45, tariffBelow = 35, embargoBelow = 20, sanctionLiftMargin = 5, coalitionSize = 3,
            warningPremium = 0.05, tariffPremium = 0.3, credibilityPremiumPerPoint = 0.005,
            punitiveWarBelow = 15, warTensionMin = 40, borderTension = 2, tensionDecay = 1, powerRatioPercent = 130, warChancePercent = 25,
            warScoreThreshold = 1.6, joinThreshold = 1.4, supportThreshold = 1.0,
            warGoldCost = 6, warFoodCost = 2, wearinessPerInterval = 2, wearinessUnpaid = 3, wearinessRecovery = 2, peaceWeariness = 60, leaveWeariness = 70,
            truceTicks = 3000, nonAggressionTicks = 6000, allianceCallTicks = 300, mediationTicks = 300,
            penaltyUnprovokedWar = 20, penaltyBreakNonAggression = 15, penaltyAttackAlly = 25, penaltyCancelTrade = 2, penaltyCancelNonAggression = 8, penaltyLeaveAlliance = 6, penaltyRefuseCall = 15, penaltyRefuseMediation = 8,
            rewardHonorCall = 4, rewardAidVictim = 2, rewardMediation = 2,
            tradeMinTrust = 20, tradeTreatyTrust = 35, tradeTreatyTension = 65, nonAggressionOpinion = 30, nonAggressionCredibility = 30, allianceOpinion = 60, allianceTrust = 55, allianceCredibility = 50, treatyProposalPercent = 25,
            aidFood = 30, aidGold = 60, aidCooldownTicks = 300, giftValuePerOpinion = 5, giftOpinionCap = 10,
            foodShortage = 40, aiFoodAmount = 20, aiFoodGold = 15,
            powerPerUnit = 10, powerPerIron = 0.4, powerPerGold = 0.05,
            warRisk = 0.6, sanctionRisk = 0.5, credibilityRisk = 0.8,
            personalities = new[]
            {
                new PersonalityWeights { id = "merchant", aggression = 0.2, loyalty = 0.8, generosity = 0.9, sanctionZeal = 0.7, mediation = 0.9, tradeAppetite = 1.4, tradeThreshold = 1.05 },
                new PersonalityWeights { id = "military", aggression = 1.5, loyalty = 1.2, generosity = 0.4, sanctionZeal = 1.0, mediation = 0.3, tradeAppetite = 0.5, tradeThreshold = 1.0 },
                new PersonalityWeights { id = "peaceful", aggression = 0.0, loyalty = 1.0, generosity = 1.3, sanctionZeal = 0.9, mediation = 1.4, tradeAppetite = 1.0, tradeThreshold = 0.9 },
                new PersonalityWeights { id = "pragmatic", aggression = 0.7, loyalty = 0.7, generosity = 0.6, sanctionZeal = 0.8, mediation = 0.7, tradeAppetite = 1.0, tradeThreshold = 1.0 }
            }
        };
    }
}
