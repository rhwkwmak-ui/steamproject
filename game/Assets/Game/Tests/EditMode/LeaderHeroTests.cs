using System;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.Presentation;
using NUnit.Framework;

namespace LivingNation.Tests
{
    public sealed class LeaderHeroTests
    {
        private static IntegratedWorld World()
        {
            var setup = GameDataLoader.LoadFromResources();
            return new IntegratedWorld(IntegratedPersistence.LoadDefinition(), setup.Definitions, setup.Map, 0);
        }

        [Test] public void HeroIsUniqueAndNeverReplacesAWorkerOrSpendsResources()
        {
            var world = World(); var sim = world.Player.City;
            int count = sim.Units.Count, population = sim.PopulationUsed, gold = sim.Stock.Amount("gold");
            int first = sim.Units[0].Id;
            Unit hero = sim.EnsureLeaderHero();
            Assert.NotNull(hero); Assert.AreSame(hero, sim.EnsureLeaderHero());
            Assert.AreEqual(count + 1, sim.Units.Count); Assert.AreEqual(first, sim.Units[0].Id);
            Assert.AreEqual(population, sim.PopulationUsed); Assert.AreEqual(gold, sim.Stock.Amount("gold"));
            Assert.IsFalse(hero.Def.CanBuild); Assert.IsFalse(hero.Def.CanGather);
            foreach (var worker in sim.Units) if (worker != hero) Assert.AreNotEqual(worker.Cell, hero.Cell);
            Assert.AreEqual(CommandError.ProtectedUnit, sim.RemoveUnit(hero.Id).Error);
        }

        [Test] public void MovingHeroRoundTripsExactlyAndKeepsFollowingItsPath()
        {
            var setup = GameDataLoader.LoadFromResources(); var world = World(); world.AiEnabled = false;
            var sim = world.Player.City; Unit hero = sim.EnsureLeaderHero();
            Cell target = hero.Cell;
            for (int y = 0; y < sim.Map.Height; y++) for (int x = 0; x < sim.Map.Width; x++)
            {
                Cell candidate = new Cell(x, y);
                if (sim.Map.IsPassable(candidate) && sim.Map.RegionOf(candidate) == sim.Map.RegionOf(hero.Cell)) target = candidate;
            }
            Assert.IsTrue(sim.MoveUnits(new[] { hero.Id }, target).Success);
            for (int i = 0; i < 3; i++) world.Tick();
            var clock = new SimClock(10, 10); SimClock restoredClock;
            string saved = IntegratedPersistence.Encode(world, clock);
            var copy = IntegratedPersistence.Decode(saved, setup, world.Definition, out restoredClock);
            Assert.AreEqual(saved, IntegratedPersistence.Encode(copy, restoredClock));
            Assert.AreEqual(hero.Id, copy.Player.City.LeaderHero.Id);
            for (int i = 0; i < 200; i++) { world.Tick(); copy.Tick(); }
            Assert.AreEqual(IntegratedPersistence.Encode(world, clock), IntegratedPersistence.Encode(copy, restoredClock));
        }

        [Test] public void OldCityWithoutHeroAddsOneOnlyWhenRequested()
        {
            var sim = World().Player.City;
            var copy = GameSimulation.Restore(sim.Definitions, sim.Capture());
            Assert.IsNull(copy.LeaderHero);
            int workers = copy.Units.Count;
            Assert.NotNull(copy.EnsureLeaderHero());
            Assert.AreEqual(workers + 1, copy.Units.Count);
        }

        [Test] public void SaveRejectsASecondHeroWithADifferentId()
        {
            var sim = World().Player.City; var hero = sim.EnsureLeaderHero(); var save = sim.Capture();
            var duplicate = new UnitSnapshot { id = save.nextId++, definition = hero.Def.Id, x = hero.X, y = hero.Y,
                previousX = hero.X, previousY = hero.Y, state = (int)UnitState.Idle, path = new CellSnapshot[0] };
            var units = new UnitSnapshot[save.units.Length + 1]; Array.Copy(save.units, units, save.units.Length);
            units[units.Length - 1] = duplicate; save.units = units;
            var error = Assert.Throws<ArgumentException>(() => GameSimulation.Restore(sim.Definitions, save));
            StringAssert.Contains("leader hero", error.Message);
        }
    }
}
