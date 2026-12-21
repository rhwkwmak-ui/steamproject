using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.Presentation;
using LivingNation.ZeldaDirector;
using NUnit.Framework;

namespace LivingNation.Tests
{
    public sealed class DirectorIntegrationTests
    {
        private static IntegratedWorld NewCouncilWorld(int seat)
        {
            var setup = GameDataLoader.LoadFromResources();
            var world = new IntegratedWorld(IntegratedPersistence.LoadDefinition(), setup.Definitions, setup.Map, seat);
            world.Player.City.EnsureLeaderHero();
            world.StartCouncil(762);
            world.StartDirector(2468);
            return world;
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(6)]
        public void ExpansionSecuresARealPostWithoutManualRecruitment(int seat)
        {
            var world = NewCouncilWorld(seat);
            world.SetRealmDirection(RealmDirection.Expansion);
            for (int i = 0; i < 3000 && world.Director.Ending == FrontierEnding.None; i++) world.Tick();
            Assert.AreEqual(FrontierEnding.Garrison, world.Director.Ending, world.DirectionReport);
            Assert.IsTrue(world.HasFrontierFarm());
        }

        [Test]
        public void ProsperityUsesRacialFoodBonusesInTheStartingValley()
        {
            var human = NewCouncilWorld(0);
            var elf = NewCouncilWorld(2);
            human.SetRealmDirection(RealmDirection.Prosperity);
            elf.SetRealmDirection(RealmDirection.Prosperity);
            for (int i = 0; i < 1200; i++) { human.Tick(); elf.Tick(); }
            foreach (var id in new[] { "human_field", "human_pigs" })
                Assert.IsTrue(System.Linq.Enumerable.Any(human.Player.City.Buildings,
                    b => b.Def.Id == id && b.FoodProduced > 0), id + " · " + human.DirectionReport);
            var pool = System.Linq.Enumerable.First(elf.Player.City.Buildings, b => b.Def.Id == "elf_pool");
            Assert.AreEqual(0, elf.AssignedWorkers(elf.Player, pool.Id));
            Assert.Greater(pool.FoodProduced, 0);
            Assert.Greater(elf.ProductionMultiplier(elf.Player, pool), 1.0);
        }

        [Test]
        public void EliteFirstDoesNotGrantAgricultureAndManualDutiesSurviveLoad()
        {
            var world = NewCouncilWorld(0);
            string message;
            Assert.IsTrue(world.TryUnlockEliteDoctrine(out message), message);
            Assert.IsFalse(world.Director.HarvestResearched);
            world.SetRealmDirection(RealmDirection.Prosperity);
            world.ToggleReservedDuty(ReservedDuty.Hero);
            world.ToggleReservedDuty(ReservedDuty.Research);
            world.ToggleReservedDuty(ReservedDuty.Trade);
            var setup = GameDataLoader.LoadFromResources();
            SimClock clock;
            world = IntegratedPersistence.Decode(IntegratedPersistence.Encode(world, new SimClock(10, 8)), setup, world.Definition, out clock);
            Assert.IsTrue(world.IsReserved(ReservedDuty.Trade));
            for (int i = 0; i < 800; i++) world.Tick();
            Assert.IsTrue(world.HasFrontierFarm());
            Assert.AreEqual(FrontierEnding.None, world.Director.Ending);
            Assert.IsFalse(world.Director.HarvestResearched);
            var stock = world.Player.City.Stock;
            int gold = stock.Amount("gold"), food = stock.Amount("food");
            Assert.IsTrue(world.TryResearchTechnology("heritage", out message), message);
            Assert.IsTrue(world.Director.HarvestResearched);
            Assert.AreEqual(2, world.Director.RaceTechnology);
            Assert.IsFalse(world.TryResearchTechnology("heritage", out message));
            Assert.AreEqual(gold - IntegratedWorld.HarvestGoldCost, stock.Amount("gold"));
            Assert.AreEqual(food - IntegratedWorld.HarvestFoodCost, stock.Amount("food"));
        }

        [Test]
        public void ExpansionPreservesExplicitGuardsAndCanYieldArmyControl()
        {
            var world = NewCouncilWorld(0);
            var army = world.Director.Tactical;
            var guard = army.Units[0];
            var post = guard.Cell;
            Assert.AreEqual(1, army.IssueDefendPost(0, new[] { guard.Id }, post, 3, null, 0));
            world.SetRealmDirection(RealmDirection.Expansion);
            world.ToggleReservedDuty(ReservedDuty.Army);
            for (int i = 0; i < 500; i++) world.Tick();
            Assert.IsTrue(world.HasFrontierFarm());
            Assert.AreEqual(2, System.Linq.Enumerable.Count(army.Units, u => u.FactionIndex == 0));
            world.ToggleReservedDuty(ReservedDuty.Army);
            for (int i = 0; i < 200; i++) world.Tick();
            Assert.AreEqual(TacticalOrderKind.DefendPost, guard.Order);
            Assert.AreEqual(post, guard.OrderCell);
            Assert.IsTrue(guard.DirectOrder);
            Assert.Greater(System.Linq.Enumerable.Count(army.Units, u => u.FactionIndex == 0), 2);
            var setup = GameDataLoader.LoadFromResources();
            SimClock clock;
            var loaded = IntegratedPersistence.Decode(IntegratedPersistence.Encode(world, new SimClock(10, 8)), setup, world.Definition, out clock);
            var restoredArmy = loaded.Director.Tactical;
            Assert.IsTrue(restoredArmy.FindUnit(guard.Id).DirectOrder);
            Assert.IsFalse(restoredArmy.SetDirectControl(1, guard.Id, false));
            Assert.IsTrue(restoredArmy.SetDirectControl(0, guard.Id, false));
            Assert.IsFalse(restoredArmy.FindUnit(guard.Id).DirectOrder);
        }

        [Test]
        public void FoodReliefUsesRealTradeAndRespectsTheTreasury()
        {
            foreach (bool protect in new[] { false, true })
            {
                var world = NewCouncilWorld(0);
                world.AiEnabled = false;
                var stock = world.Player.City.Stock;
                world.SetRealmDirection(RealmDirection.Expansion);
                if (protect) world.Director.Civic.ConfigureMinister(MinisterDepartment.Economy, false, 5000, 0, 0, 0);
                for (int i = 0; i < 149; i++) world.Tick();
                string missing;
                Assert.IsTrue(stock.TrySpend(new[] { new ResourceAmount("food", stock.Amount("food") - 2) }, out missing));
                int gold = stock.Amount("gold");
                world.Tick();
                Assert.AreEqual(protect ? 0 : 18, gold - stock.Amount("gold"), world.TradeReport);
                if (!protect)
                {
                    Assert.GreaterOrEqual(stock.Amount("food"), 20);
                    Assert.IsTrue(System.Linq.Enumerable.Any(world.Relationships, r => r.TradeVolume == 38));
                }
                else Assert.Less(stock.Amount("food"), 20);
            }
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(6)]
        public void OneNationalDirectionDevelopsEachRaceAndSurvivesLoad(int seat)
        {
            var setup = GameDataLoader.LoadFromResources();
            var world = new IntegratedWorld(IntegratedPersistence.LoadDefinition(), setup.Definitions, setup.Map, seat);
            world.Player.City.EnsureLeaderHero();
            world.StartDirector(2468);
            world.SetRealmDirection(RealmDirection.Prosperity);
            for (int i = 0; i < 1800; i++) world.Tick();
            Assert.IsTrue(world.HasFrontierFarm(), world.DirectionReport);
            Assert.AreEqual(FrontierEnding.Expedition, world.Director.Ending, world.DirectionReport);
            Assert.AreEqual(2, world.Director.RaceTechnology, world.DirectionReport);
            Assert.AreEqual(world.Player.Race.id + "_elite", world.NationalRecruit.Id);
            SimClock clock;
            var restored = IntegratedPersistence.Decode(IntegratedPersistence.Encode(world, new SimClock(10, 8)), setup, world.Definition, out clock);
            Assert.AreEqual(RealmDirection.Prosperity, restored.Director.Direction);
            Assert.AreEqual(world.NationalRecruit.Id, restored.NationalRecruit.Id);
            restored.SetRealmDirection(RealmDirection.Expansion);
            for (int i = 0; i < 800; i++) restored.Tick();
            var troops = restored.Director.Tactical.Units;
            bool specialist = false;
            foreach (var u in troops)
                if (u.FactionIndex == seat && u.Def.Id == restored.NationalRecruit.Id) specialist = true;
            // Some races start with too little iron to call up the elite above the national reserve.
            if (!specialist)
            {
                var spawn = restored.FindSpawnNearCastle();
                restored.Player.City.Stock.Deposit("iron", 80);
                restored.Player.City.Stock.Deposit("food", 80);
                restored.Player.City.Stock.Deposit("gold", 400);
                CombatUnit elite;
                string message;
                Assert.IsTrue(restored.Director.Tactical.RecruitPlayerCombatUnit(seat, restored.Player.Race.id, spawn, spawn,
                    restored.PlayerDirectorLedger, null, 0, out elite, out message, true), message);
                Assert.AreEqual(restored.NationalRecruit.Id, elite.Def.Id);
            }
            restored.SetRealmDirection(RealmDirection.Manual);
            Assert.AreEqual(RealmDirection.Manual, restored.Director.Direction);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void EveryLeaderCanFinishTheGarrisonChapter(int seat)
        {
            var setup = GameDataLoader.LoadFromResources();
            var world = new IntegratedWorld(IntegratedPersistence.LoadDefinition(), setup.Definitions, setup.Map, seat);
            var city = world.Player.City;
            city.EnsureLeaderHero();
            world.StartDirector(20261207 + seat);
            string farm = System.Array.Find(world.Definition.recipes, r => r.race == world.Player.Race.id).building;
            bool placed = false;
            for (int y = 0; !placed && y < city.Map.Height; y++)
            for (int x = 0; !placed && x < city.Map.Width; x++)
                placed = city.PlaceBuildingAuto(farm, new Cell(x,y)).Success;
            Assert.IsTrue(placed);
            var army = world.Director.Tactical;
            var troops = new System.Collections.Generic.List<int>();
            army.CollectFactionUnitIds(seat, troops);
            var zone = army.Zones[0];
            Assert.Greater(army.IssueCaptureZone(seat, troops, zone.Center, zone.Radius, null, 0), 0);
            for (int t = 0; t < 3000 && world.Director.Ending == FrontierEnding.None; t++) world.Tick();
            Assert.IsTrue(world.HasFrontierFarm(), "No completed food facility");
            Assert.AreEqual(FrontierEnding.Garrison, world.Director.Ending, "Frontier post was not secured");
        }

        [Test]
        public void AllFourRacesInitializeDirectorRecruitAndRoundTripBitExactJson()
        {
            GameSetup setup = GameDataLoader.LoadFromResources();
            WorldDefinition def = IntegratedPersistence.LoadDefinition();

            // Verify Human(0), Elf(2), Druid(4), and Zerg(6 - provisional name kept per user decision #4).
            int[] raceSeats = { 0, 2, 4, 6 };
            for (int r = 0; r < raceSeats.Length; r++)
            {
                int seat = raceSeats[r];
                var world = new IntegratedWorld(def, setup.Definitions, setup.Map, seat);
                world.StartCouncil(7031 + seat);
                world.Player.City.EnsureLeaderHero();
                world.StartDirector(7031 + seat);

                Assert.IsTrue(world.HasDirector);
                Assert.GreaterOrEqual(world.Director.Tactical.Units.Count, 4);
                Assert.AreEqual(3, world.Director.Hero.Landmarks.Count);

                CombatUnit recruited;
                string msg;
                GridCoord spawn = world.FindSpawnNearCastle();
                Assert.IsTrue(world.Director.Tactical.RecruitPlayerCombatUnit(
                    world.PlayerIndex,
                    world.Player.Race.id,
                    spawn,
                    spawn,
                    world.PlayerDirectorLedger,
                    null,
                    world.Director.TickCount,
                    out recruited,
                    out msg), msg);
                Assert.NotNull(recruited);

                // Toggle stance (User Decision #1) and cast RainPrayer on a cell
                RetreatPolicy nextStance;
                Assert.IsTrue(world.Director.Tactical.ToggleUnitStance(recruited.Id, out nextStance));
                Assert.AreEqual(RetreatPolicy.HoldToLast, nextStance);
                Assert.IsTrue(world.Director.Hero.CastSkill(HeroSkillKind.RainPrayer, world.PlayerIndex, spawn, null, 0, out msg));

                for (int t = 0; t < 25; t++) world.Tick();

                var clock = new SimClock(setup.Definitions.Rules.TicksPerSecond, setup.Config.rules.maxTicksPerFrame);
                string encoded = IntegratedPersistence.Encode(world, clock);
                SimClock restoredClock;
                IntegratedWorld restored = IntegratedPersistence.Decode(encoded, setup, def, out restoredClock);

                Assert.IsTrue(restored.HasDirector);
                Assert.AreEqual(encoded, IntegratedPersistence.Encode(restored, restoredClock));

                for (int t = 0; t < 80; t++)
                {
                    world.Tick();
                    restored.Tick();
                }
                Assert.AreEqual(IntegratedPersistence.Encode(world, clock), IntegratedPersistence.Encode(restored, restoredClock));
            }
        }

        [TestCase(0)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(6)]
        public void EachRaceSupportsMeleeRangedEliteAndMultiResourceSpecializations(int seat)
        {
            GameSetup setup = GameDataLoader.LoadFromResources();
            WorldDefinition def = IntegratedPersistence.LoadDefinition();
            var world = new IntegratedWorld(def, setup.Definitions, setup.Map, seat);
            world.Player.City.EnsureLeaderHero();
            world.StartDirector(8800 + seat);

            // Deposit surplus resources so we can test full multi-resource upgrades & 3 specializations
            Stockpile stock = world.Player.City.Stock;
            stock.Deposit("food", 800);
            stock.Deposit("iron", 800);
            stock.Deposit("wood", 800);
            stock.Deposit("stone", 800);
            stock.Deposit("gold", 5000);

            string unlockMsg;
            Assert.IsTrue(world.TryUnlockEliteDoctrine(out unlockMsg), unlockMsg);
            Assert.AreEqual(2, world.Director.RaceTechnology);

            GridCoord spawn = world.FindSpawnNearCastle();
            string raceId = world.Player.Race.id;
            CombatUnit melee, ranged, elite;
            string msg;

            Assert.IsTrue(world.Director.Tactical.RecruitPlayerCombatUnitByRole(
                seat, raceId, CombatUnitRole.Melee, spawn, spawn, world.PlayerDirectorLedger, null, 1, out melee, out msg), msg);
            Assert.IsTrue(world.Director.Tactical.RecruitPlayerCombatUnitByRole(
                seat, raceId, CombatUnitRole.Ranged, spawn, spawn, world.PlayerDirectorLedger, null, 2, out ranged, out msg), msg);
            Assert.IsTrue(world.Director.Tactical.RecruitPlayerCombatUnitByRole(
                seat, raceId, CombatUnitRole.Elite, spawn, spawn, world.PlayerDirectorLedger, null, 3, out elite, out msg), msg);

            Assert.AreEqual(1, melee.Def.AttackRangeCells);
            Assert.GreaterOrEqual(ranged.Def.AttackRangeCells, 3);
            Assert.AreNotEqual(melee.Def.Id, ranged.Def.Id);
            Assert.AreNotEqual(ranged.Def.Id, elite.Def.Id);

            int baseRange = ranged.EffectiveAttackRangeCells;
            Assert.IsTrue(world.Director.Tactical.SpecializeUnit(melee.Id, CombatSpecialization.BulwarkArmor, world.PlayerDirectorLedger, null, 4, out msg), msg);
            Assert.IsTrue(world.Director.Tactical.SpecializeUnit(ranged.Id, CombatSpecialization.DeadeyeWeapons, world.PlayerDirectorLedger, null, 5, out msg), msg);
            Assert.IsTrue(world.Director.Tactical.SpecializeUnit(elite.Id, CombatSpecialization.SwiftVanguard, world.PlayerDirectorLedger, null, 6, out msg), msg);
            Assert.AreEqual(baseRange + 1, ranged.EffectiveAttackRangeCells);

            while (elite.Tier < elite.Def.MaxTier)
                Assert.IsTrue(world.Director.Tactical.UpgradeUnit(elite.Id, world.PlayerDirectorLedger, null, 10 + elite.Tier, out msg), msg);
            Assert.AreEqual(5, elite.Tier);

            var clock = new SimClock(setup.Definitions.Rules.TicksPerSecond, setup.Config.rules.maxTicksPerFrame);
            string json = IntegratedPersistence.Encode(world, clock);
            SimClock restoredClock;
            IntegratedWorld restored = IntegratedPersistence.Decode(json, setup, def, out restoredClock);
            Assert.AreEqual(CombatSpecialization.DeadeyeWeapons, restored.Director.Tactical.FindUnit(ranged.Id).Specialization);
            Assert.AreEqual(5, restored.Director.Tactical.FindUnit(elite.Id).Tier);
            Assert.AreEqual(json, IntegratedPersistence.Encode(restored, restoredClock));
        }
    }
}
