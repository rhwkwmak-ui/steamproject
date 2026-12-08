using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.Presentation;
using LivingNation.ZeldaDirector;
using NUnit.Framework;

namespace LivingNation.Tests
{
    public sealed class DirectorIntegrationTests
    {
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
    }
}
