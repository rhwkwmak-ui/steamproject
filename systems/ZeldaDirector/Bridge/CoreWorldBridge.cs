using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;

namespace LivingNation.ZeldaDirector.Bridge
{
    // Zero-intrusion adapter wrapping LivingNation.Core.Sim.Stockpile into IResourceLedger.
    // Guarantees a single source of truth for resources (wood, stone, food, iron, gold) without modifying Stockpile.cs.
    public sealed class StockpileLedgerAdapter : IResourceLedger
    {
        private readonly Stockpile stockpile;

        public StockpileLedgerAdapter(Stockpile stockpile)
        {
            if (stockpile == null) throw new ArgumentNullException("stockpile");
            this.stockpile = stockpile;
        }

        public int Amount(string resourceId)
        {
            return stockpile.Amount(resourceId);
        }

        public int Capacity(string resourceId)
        {
            return stockpile.Capacity(resourceId);
        }

        public bool CanAfford(IList<LedgerCost> costs, out string missingResourceId)
        {
            missingResourceId = null;
            if (costs == null || costs.Count == 0) return true;
            var converted = new ResourceAmount[costs.Count];
            for (int i = 0; i < costs.Count; i++)
                converted[i] = new ResourceAmount(costs[i].ResourceId, costs[i].Amount);
            return stockpile.CanAfford(converted, out missingResourceId);
        }

        public bool TrySpend(IList<LedgerCost> costs, out string missingResourceId)
        {
            missingResourceId = null;
            if (costs == null || costs.Count == 0) return true;
            var converted = new ResourceAmount[costs.Count];
            for (int i = 0; i < costs.Count; i++)
                converted[i] = new ResourceAmount(costs[i].ResourceId, costs[i].Amount);
            return stockpile.TrySpend(converted, out missingResourceId);
        }

        public int Deposit(string resourceId, int amount)
        {
            return stockpile.Deposit(resourceId, amount);
        }
    }

    // Bridges IntegratedWorld / GameSimulation (unchanged existing Core) with DirectorWorldCoordinator.
    public sealed class CoreWorldBridge
    {
        public readonly IntegratedWorld World;
        public readonly DirectorWorldCoordinator Director;
        public readonly StockpileLedgerAdapter PlayerLedger;

        public CoreWorldBridge(IntegratedWorld world, DirectorRules directorRules)
        {
            if (world == null) throw new ArgumentNullException("world");
            if (directorRules == null) throw new ArgumentNullException("directorRules");

            World = world;
            GameSimulation playerCity = world.Player.City;
            PlayerLedger = new StockpileLedgerAdapter(playerCity.Stock);

            GridCoord castleCoord = FindPlayerCastleCoord(world);
            Director = new DirectorWorldCoordinator(
                directorRules,
                playerCity.Map.Width,
                playerCity.Map.Height,
                castleCoord,
                world.PlayerIndex,
                (uint)Math.Max(1, world.Definition.seed));

            SyncCityTopology();
        }

        public static GridCoord ToGridCoord(Cell cell)
        {
            return new GridCoord(cell.X, cell.Y);
        }

        public static Cell ToCoreCell(GridCoord coord)
        {
            return new Cell(coord.X, coord.Y);
        }

        private static GridCoord FindPlayerCastleCoord(IntegratedWorld world)
        {
            GameSimulation city = world.Player.City;
            string castleId = world.Player.Race.castle;
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                Building b = city.Buildings[i];
                if (b.Def.Id == castleId)
                    return ToGridCoord(b.Origin);
            }
            if (city.Buildings.Count > 0)
                return ToGridCoord(city.Buildings[0].Origin);
            return new GridCoord(city.Map.Width / 2, city.Map.Height / 2);
        }

        // Syncs wood nodes, completed buildings, and LeaderHero position from GameSimulation without mutating Core rules.
        public void SyncCityTopology()
        {
            GameSimulation city = World.Player.City;
            string castleDefId = World.Player.Race.castle;

            for (int i = 0; i < city.Nodes.Count; i++)
            {
                ResourceNode node = city.Nodes[i];
                if (node.Def.Id == "wood" && node.Remaining > 0)
                    Director.Chemistry.SetFlammable(ToGridCoord(node.Cell), true);
            }

            for (int i = 0; i < city.Buildings.Count; i++)
            {
                Building b = city.Buildings[i];
                if (!b.Completed) continue;
                bool isCastle = b.Def.Id == castleDefId || b.Def.Id == "town_center";
                int maxDurability = isCastle ? 500 : 120;
                int goldUpkeep = isCastle ? 0 : 1;
                Director.Civic.RegisterOrGetStructure(b.Id, b.Def.DisplayName, isCastle, maxDurability, goldUpkeep);

                for (int y = 0; y < b.Def.Size; y++)
                    for (int x = 0; x < b.Def.Size; x++)
                        Director.Chemistry.SetFlammable(new GridCoord(b.Origin.X + x, b.Origin.Y + y), !isCastle);
            }

            Unit coreHero = city.LeaderHero;
            if (coreHero != null)
            {
                Director.Hero.SetPosition(coreHero.X, coreHero.Y);
            }
        }

        // Advances both the existing IntegratedWorld and the DirectorWorldCoordinator on the exact same simulation clock step.
        public void TickSynchronized(int warFatigue = 0)
        {
            World.Tick();
            SyncCityTopology();

            GameSimulation city = World.Player.City;
            double hourOfDay = city.MinuteOfDay / 60.0;
            Director.Tick(
                city.TickSeconds,
                hourOfDay,
                city.PopulationUsed,
                city.PopulationCap,
                warFatigue,
                PlayerLedger);
        }

        // Multiplicative yield combining existing race/adjacency multiplier + Zelda chemistry weather/moisture + citizen vitality!
        public double EvaluateCombinedBuildingYieldMultiplier(Building building)
        {
            if (building == null) return 1.0;
            double coreMult = World.ProductionMultiplier(World.Player, building);
            double chemMult = Director.Chemistry.GetCropYieldMultiplier(ToGridCoord(building.Origin), building.Def.Size);
            double civicMult = Director.Civic.ProductivityFactor;
            return coreMult * chemMult * civicMult;
        }
    }
}
