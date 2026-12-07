using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.Presentation;
using NUnit.Framework;

namespace LivingNation.Tests
{
    // R02 acceptance on the real game data: with no unit selected, a building type + position is
    // enough; the site waits for a free builder, gets one, completes, and can be cancelled.
    // Elf (self-construction) sites never take workers.
    public sealed class AutoConstructionTests
    {
        private static IntegratedWorld Create(string race)
        {
            var setup = GameDataLoader.LoadFromResources();
            var definition = IntegratedPersistence.LoadDefinition();
            for (int i = 0; i < definition.leaders.Length; i++)
                if (definition.leaders[i].race == race) return new IntegratedWorld(definition, setup.Definitions, setup.Map, i);
            Assert.Fail("No leader of race " + race);
            return null;
        }

        private static List<Cell> FreeSites(GameSimulation city, BuildingDef def, int count)
        {
            var cells = new List<Cell>();
            var taken = new HashSet<Cell>();
            for (int y = 4; y < city.Map.Height - 4 && cells.Count < count; y++)
                for (int x = 4; x < city.Map.Width - 4 && cells.Count < count; x++)
                {
                    var origin = new Cell(x, y);
                    bool overlaps = false;
                    for (int dy = -1; dy <= def.Size && !overlaps; dy++)
                        for (int dx = -1; dx <= def.Size && !overlaps; dx++)
                            if (taken.Contains(new Cell(x + dx, y + dy))) overlaps = true;
                    if (overlaps || city.ValidateAutoPlacement(def, origin) != CommandError.None) continue;
                    cells.Add(origin);
                    for (int dy = 0; dy < def.Size; dy++)
                        for (int dx = 0; dx < def.Size; dx++) taken.Add(new Cell(x + dx, y + dy));
                }
            Assert.That(cells.Count, Is.EqualTo(count), "Not enough free sites on the real map");
            return cells;
        }

        [Test]
        public void HumanSitesWaitThenStartAndCompleteWithoutSelection()
        {
            var world = Create("human");
            var city = world.Player.City;
            var def = city.Definitions.FindBuilding("human_field");
            int builders = 0;
            foreach (var unit in city.Units) if (unit.Def.CanBuild && unit.State == UnitState.Idle) builders++;
            Assert.That(builders, Is.GreaterThan(0));
            city.Stock.Deposit("wood", 20 * (builders + 1));
            int woodBefore = city.Stock.Amount("wood");
            Assert.That(woodBefore, Is.GreaterThanOrEqualTo(20 * (builders + 1)), "Storage too small for the test");
            var sites = new List<int>();
            foreach (var cell in FreeSites(city, def, builders + 1))
            {
                var placed = city.PlaceBuildingAuto(def.Id, cell);
                Assert.That(placed.Success, Is.True, placed.Error.ToString());
                sites.Add(placed.Value);
            }
            Assert.That(city.Stock.Amount("wood"), Is.EqualTo(woodBefore - 20 * sites.Count), "Each site must be paid exactly once");
            int last = sites[sites.Count - 1];
            Assert.That(city.SiteStatus(last), Is.EqualTo(ConstructionStatus.Waiting), "One more site than idle builders must wait");
            Assert.That(city.SiteStatus(sites[0]), Is.EqualTo(ConstructionStatus.CrewMoving));

            bool started = false;
            for (int t = 0; t < 6000 && !city.FindBuilding(last).Completed; t++)
            {
                world.Tick();
                if (city.SiteStatus(last) == ConstructionStatus.Constructing) started = true;
            }
            Assert.That(started, Is.True, "Waiting site never reached construction");
            foreach (int id in sites) Assert.That(city.FindBuilding(id).Completed, Is.True, "Site " + id + " unfinished");
        }

        [Test]
        public void HumanWaitingSiteCancelsWithRefundAndNoSideEffects()
        {
            var world = Create("human");
            var city = world.Player.City;
            var def = city.Definitions.FindBuilding("human_field");
            int wood = city.Stock.Amount("wood");
            var placed = city.PlaceBuildingAuto(def.Id, FreeSites(city, def, 1)[0]);
            Assert.That(placed.Success, Is.True, placed.Error.ToString());
            world.Tick();
            var cancel = city.CancelConstruction(placed.Value);
            Assert.That(cancel.Success, Is.True);
            Assert.That(city.FindBuilding(placed.Value), Is.Null);
            Assert.That(city.Stock.Amount("wood"), Is.EqualTo(wood), "Cancel must refund the full cost");
            for (int t = 0; t < 20; t++) world.Tick();
            foreach (var unit in city.Units) Assert.That(unit.ConstructionId, Is.Not.EqualTo(placed.Value));
            Assert.That(city.CancelConstruction(placed.Value).Error, Is.EqualTo(CommandError.BuildingMissing));
        }

        [Test]
        public void ElfSitesBuildByMagicAndRefuseWorkers()
        {
            var world = Create("elf");
            var city = world.Player.City;
            var def = city.Definitions.FindBuilding("elf_pool");
            var placed = city.PlaceBuildingAuto(def.Id, FreeSites(city, def, 1)[0]);
            Assert.That(placed.Success, Is.True, placed.Error.ToString());
            Assert.That(city.SiteStatus(placed.Value), Is.EqualTo(ConstructionStatus.SelfBuilding));
            var ids = new List<int>();
            foreach (var unit in city.Units) ids.Add(unit.Id);
            Assert.That(city.AssignBuilders(ids, placed.Value).Error, Is.EqualTo(CommandError.SelfConstruction));
            for (int t = 0; t < 2000 && !city.FindBuilding(placed.Value).Completed; t++)
            {
                world.Tick();
                foreach (var unit in city.Units) Assert.That(unit.ConstructionId, Is.EqualTo(0), "A worker was sent to a magic site");
            }
            Assert.That(city.FindBuilding(placed.Value).Completed, Is.True, "Magic construction never finished");
        }
    }
}
