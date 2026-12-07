using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.Core.Sim
{
    // Immutable definitions. Presentation converts JSON/ScriptableObject data into these types;
    // the simulation never reads engine assets directly.

    public struct ResourceAmount
    {
        public readonly string ResourceId;
        public readonly int Amount;

        public ResourceAmount(string resourceId, int amount)
        {
            if (string.IsNullOrEmpty(resourceId)) throw new ArgumentException("Resource id is required.");
            if (amount < 0) throw new ArgumentException("Amount must not be negative: " + resourceId);
            ResourceId = resourceId;
            Amount = amount;
        }
    }

    public sealed class TerrainDef
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly char Symbol;
        public readonly bool Passable;

        public TerrainDef(string id, string displayName, char symbol, bool passable)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Terrain id is required.");
            Id = id;
            DisplayName = string.IsNullOrEmpty(displayName) ? id : displayName;
            Symbol = symbol;
            Passable = passable;
        }
    }

    public sealed class ResourceDef
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly char MapSymbol;
        public readonly int NodeAmount;

        public ResourceDef(string id, string displayName, char mapSymbol, int nodeAmount)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Resource id is required.");
            if (nodeAmount <= 0) throw new ArgumentException("Resource node amount must be positive: " + id);
            Id = id;
            DisplayName = string.IsNullOrEmpty(displayName) ? id : displayName;
            MapSymbol = mapSymbol;
            NodeAmount = nodeAmount;
        }
    }

    public sealed class UnitDef
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly double MoveSpeed;        // cells per game second
        public readonly double GatherPerSecond;  // resource units per game second
        public readonly int CarryCapacity;
        public readonly double BuildPerSecond;   // build-seconds of work per game second
        public readonly int PopulationCost;
        public readonly double TrainSeconds;
        public readonly ReadOnlyCollection<ResourceAmount> Cost;

        public UnitDef(string id, string displayName, double moveSpeed, double gatherPerSecond, int carryCapacity,
            double buildPerSecond, int populationCost, double trainSeconds, IEnumerable<ResourceAmount> cost)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Unit id is required.");
            if (!(moveSpeed > 0) || double.IsInfinity(moveSpeed)) throw new ArgumentException("Move speed must be positive: " + id);
            if (gatherPerSecond < 0 || buildPerSecond < 0 || carryCapacity < 0 || populationCost < 0)
                throw new ArgumentException("Unit values must not be negative: " + id);
            if (!(trainSeconds > 0)) throw new ArgumentException("Train time must be positive: " + id);
            Id = id;
            DisplayName = string.IsNullOrEmpty(displayName) ? id : displayName;
            MoveSpeed = moveSpeed;
            GatherPerSecond = gatherPerSecond;
            CarryCapacity = carryCapacity;
            BuildPerSecond = buildPerSecond;
            PopulationCost = populationCost;
            TrainSeconds = trainSeconds;
            Cost = new List<ResourceAmount>(cost ?? new ResourceAmount[0]).AsReadOnly();
        }

        public bool IsLeaderHero { get { return Id == GameSimulation.LeaderHeroDefinitionId; } }
        public bool CanGather { get { return !IsLeaderHero && GatherPerSecond > 0 && CarryCapacity > 0; } }
        public bool CanBuild { get { return !IsLeaderHero && BuildPerSecond > 0; } }
    }

    public sealed class BuildingDef
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly int Size;                // square footprint, Size x Size cells
        public readonly ReadOnlyCollection<ResourceAmount> Cost;
        public readonly double BuildSeconds;
        public readonly int PopulationCapacity;
        public readonly int StorageCapacity;     // added to every resource's storage limit
        public readonly bool IsDropOff;
        public readonly bool PlayerBuildable;
        public readonly string TrainsUnitId;     // null when the building cannot train

        public BuildingDef(string id, string displayName, int size, IEnumerable<ResourceAmount> cost, double buildSeconds,
            int populationCapacity, int storageCapacity, bool isDropOff, bool playerBuildable, string trainsUnitId)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Building id is required.");
            if (size <= 0 || size > 8) throw new ArgumentException("Building size must be 1..8: " + id);
            if (!(buildSeconds > 0)) throw new ArgumentException("Build time must be positive: " + id);
            if (populationCapacity < 0 || storageCapacity < 0) throw new ArgumentException("Capacities must not be negative: " + id);
            Id = id;
            DisplayName = string.IsNullOrEmpty(displayName) ? id : displayName;
            Size = size;
            Cost = new List<ResourceAmount>(cost ?? new ResourceAmount[0]).AsReadOnly();
            BuildSeconds = buildSeconds;
            PopulationCapacity = populationCapacity;
            StorageCapacity = storageCapacity;
            IsDropOff = isDropOff;
            PlayerBuildable = playerBuildable;
            TrainsUnitId = string.IsNullOrEmpty(trainsUnitId) ? null : trainsUnitId;
        }
    }

    public sealed class GameRules
    {
        public readonly int TicksPerSecond;
        public readonly double SecondsPerDay;
        public readonly double StartHour;
        public readonly int SearchRadius;
        public readonly int MaxTrainQueue;

        public GameRules(int ticksPerSecond, double secondsPerDay, double startHour, int searchRadius, int maxTrainQueue)
        {
            if (ticksPerSecond < 1 || ticksPerSecond > 120) throw new ArgumentException("Ticks per second must be 1..120.");
            if (!(secondsPerDay > 0)) throw new ArgumentException("Seconds per day must be positive.");
            if (startHour < 0 || startHour >= 24) throw new ArgumentException("Start hour must be 0..24.");
            if (searchRadius < 1) throw new ArgumentException("Search radius must be positive.");
            if (maxTrainQueue < 1) throw new ArgumentException("Train queue must be positive.");
            TicksPerSecond = ticksPerSecond;
            SecondsPerDay = secondsPerDay;
            StartHour = startHour;
            SearchRadius = searchRadius;
            MaxTrainQueue = maxTrainQueue;
        }
    }

    public struct Placement
    {
        public readonly string DefinitionId;
        public readonly Cell Cell;
        public Placement(string definitionId, Cell cell) { DefinitionId = definitionId; Cell = cell; }
    }

    // Map layout. Rows[y][x] holds a terrain or resource symbol; row 0 is y = 0.
    public sealed class MapDef
    {
        public readonly int Width;
        public readonly int Height;
        public readonly ReadOnlyCollection<string> Rows;
        public readonly ReadOnlyCollection<Placement> StartBuildings;
        public readonly ReadOnlyCollection<Placement> StartUnits;
        public readonly ReadOnlyCollection<ResourceAmount> StartResources;

        public MapDef(int width, int height, IEnumerable<string> rows, IEnumerable<Placement> startBuildings,
            IEnumerable<Placement> startUnits, IEnumerable<ResourceAmount> startResources)
        {
            if (width <= 0 || height <= 0 || width > 512 || height > 512) throw new ArgumentException("Map size must be 1..512.");
            if (rows == null) throw new ArgumentNullException("rows");
            var list = new List<string>(rows);
            if (list.Count != height) throw new ArgumentException("Map row count " + list.Count + " does not match height " + height + ".");
            for (int y = 0; y < list.Count; y++)
                if (list[y] == null || list[y].Length != width)
                    throw new ArgumentException("Map row " + y + " must have exactly " + width + " symbols.");
            Width = width;
            Height = height;
            Rows = list.AsReadOnly();
            StartBuildings = new List<Placement>(startBuildings ?? new Placement[0]).AsReadOnly();
            StartUnits = new List<Placement>(startUnits ?? new Placement[0]).AsReadOnly();
            StartResources = new List<ResourceAmount>(startResources ?? new ResourceAmount[0]).AsReadOnly();
        }
    }

    public sealed class GameDefinitions
    {
        private readonly Dictionary<string, ResourceDef> resourceById = new Dictionary<string, ResourceDef>();
        private readonly Dictionary<string, UnitDef> unitById = new Dictionary<string, UnitDef>();
        private readonly Dictionary<string, BuildingDef> buildingById = new Dictionary<string, BuildingDef>();
        private readonly Dictionary<char, TerrainDef> terrainBySymbol = new Dictionary<char, TerrainDef>();
        private readonly Dictionary<char, ResourceDef> resourceBySymbol = new Dictionary<char, ResourceDef>();

        public readonly GameRules Rules;
        public readonly ReadOnlyCollection<TerrainDef> Terrains;
        public readonly ReadOnlyCollection<ResourceDef> Resources;
        public readonly ReadOnlyCollection<UnitDef> Units;
        public readonly ReadOnlyCollection<BuildingDef> Buildings;
        public readonly TerrainDef GroundTerrain; // terrain placed under resource nodes

        public GameDefinitions(GameRules rules, IEnumerable<TerrainDef> terrains, IEnumerable<ResourceDef> resources,
            IEnumerable<UnitDef> units, IEnumerable<BuildingDef> buildings)
        {
            if (rules == null) throw new ArgumentNullException("rules");
            Rules = rules;
            Terrains = Copy(terrains, "terrains");
            Resources = Copy(resources, "resources");
            Units = Copy(units, "units");
            Buildings = Copy(buildings, "buildings");

            var terrainIds = new HashSet<string>();
            foreach (TerrainDef terrain in Terrains)
            {
                if (!terrainIds.Add(terrain.Id)) throw new ArgumentException("Duplicate terrain id: " + terrain.Id);
                if (terrainBySymbol.ContainsKey(terrain.Symbol)) throw new ArgumentException("Duplicate map symbol: " + terrain.Symbol);
                terrainBySymbol.Add(terrain.Symbol, terrain);
                if (GroundTerrain == null && terrain.Passable) GroundTerrain = terrain;
            }
            if (GroundTerrain == null) throw new ArgumentException("At least one passable terrain is required.");
            foreach (ResourceDef resource in Resources)
            {
                if (resourceById.ContainsKey(resource.Id)) throw new ArgumentException("Duplicate resource id: " + resource.Id);
                if (terrainBySymbol.ContainsKey(resource.MapSymbol) || resourceBySymbol.ContainsKey(resource.MapSymbol))
                    throw new ArgumentException("Duplicate map symbol: " + resource.MapSymbol);
                resourceById.Add(resource.Id, resource);
                resourceBySymbol.Add(resource.MapSymbol, resource);
            }
            foreach (UnitDef unit in Units)
            {
                if (unitById.ContainsKey(unit.Id)) throw new ArgumentException("Duplicate unit id: " + unit.Id);
                ValidateCost(unit.Cost, unit.Id);
                unitById.Add(unit.Id, unit);
            }
            foreach (BuildingDef building in Buildings)
            {
                if (buildingById.ContainsKey(building.Id)) throw new ArgumentException("Duplicate building id: " + building.Id);
                ValidateCost(building.Cost, building.Id);
                if (building.TrainsUnitId != null && !unitById.ContainsKey(building.TrainsUnitId))
                    throw new ArgumentException("Building " + building.Id + " trains unknown unit " + building.TrainsUnitId);
                buildingById.Add(building.Id, building);
            }
        }

        private static ReadOnlyCollection<T> Copy<T>(IEnumerable<T> items, string name) where T : class
        {
            if (items == null) throw new ArgumentNullException(name);
            var list = new List<T>();
            foreach (T item in items)
            {
                if (item == null) throw new ArgumentException("Null entry in " + name + ".");
                list.Add(item);
            }
            return list.AsReadOnly();
        }

        private void ValidateCost(IList<ResourceAmount> cost, string owner)
        {
            var seen = new HashSet<string>();
            foreach (ResourceAmount amount in cost)
            {
                if (!resourceById.ContainsKey(amount.ResourceId))
                    throw new ArgumentException(owner + " cost uses unknown resource " + amount.ResourceId);
                if (!seen.Add(amount.ResourceId))
                    throw new ArgumentException(owner + " cost lists " + amount.ResourceId + " twice.");
            }
        }

        public ResourceDef FindResource(string id)
        { ResourceDef value; return id != null && resourceById.TryGetValue(id, out value) ? value : null; }

        public UnitDef FindUnit(string id)
        { UnitDef value; return id != null && unitById.TryGetValue(id, out value) ? value : null; }

        public BuildingDef FindBuilding(string id)
        { BuildingDef value; return id != null && buildingById.TryGetValue(id, out value) ? value : null; }

        public TerrainDef TerrainBySymbol(char symbol)
        { TerrainDef value; return terrainBySymbol.TryGetValue(symbol, out value) ? value : null; }

        public ResourceDef ResourceBySymbol(char symbol)
        { ResourceDef value; return resourceBySymbol.TryGetValue(symbol, out value) ? value : null; }
    }
}
