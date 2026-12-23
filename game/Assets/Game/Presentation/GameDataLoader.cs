using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using UnityEngine;

namespace LivingNation.Presentation
{
    // JSON shape of Resources/PrototypeConfig.json (JsonUtility needs public fields).
    [Serializable] public sealed class CostDto { public string resource; public int amount; }
    [Serializable] public sealed class RulesDto
    { public int ticksPerSecond; public int maxTicksPerFrame; public float secondsPerDay; public float startHour; public int searchRadius; public int maxTrainQueue; }
    [Serializable] public sealed class CameraDto { public float panSpeed; public float initialZoom; public float minZoom; public float maxZoom; }
    [Serializable] public sealed class TerrainDto
    { public string id; public string name; public string symbol; public bool passable; public string color; public int heightPx; }
    [Serializable] public sealed class ResourceDto
    { public string id; public string name; public string symbol; public int nodeAmount; public string color; public string shape; }
    [Serializable] public sealed class UnitDto
    {
        public string id; public string name; public float moveSpeed; public float gatherPerSecond; public int carryCapacity;
        public float buildPerSecond; public int populationCost; public float trainSeconds; public CostDto[] cost; public string color;
    }
    [Serializable] public sealed class BuildingDto
    {
        public string id; public string name; public string description; public int size; public CostDto[] cost; public float buildSeconds;
        public int populationCapacity; public int storageCapacity; public bool dropOff; public bool playerBuildable;
        public string trainsUnit; public string hotkey; public string color; public int heightPx;
    }
    [Serializable] public sealed class PlacementDto { public string id; public int x; public int y; }
    [Serializable] public sealed class MapDto
    {
        public int width; public int height; public string[] rows;
        public PlacementDto[] buildings; public PlacementDto[] units; public CostDto[] startResources;
    }
    [Serializable] public sealed class PrototypeConfig
    {
        public RulesDto rules; public CameraDto camera; public TerrainDto[] terrains; public ResourceDto[] resources;
        public UnitDto[] units; public BuildingDto[] buildings; public MapDto map;
    }

    public sealed class GameSetup
    {
        public readonly PrototypeConfig Config;
        public readonly GameDefinitions Definitions;
        public readonly MapDef Map;
        public GameSetup(PrototypeConfig config, GameDefinitions definitions, MapDef map)
        { Config = config; Definitions = definitions; Map = map; }
        public GameSimulation CreateSimulation() { return new GameSimulation(Definitions, Map); }
    }

    // Converts the JSON data into validated, engine-independent Core definitions.
    public static class GameDataLoader
    {
        public const string ResourcePath = "PrototypeConfig";

        public static GameSetup LoadFromResources()
        {
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null) throw new InvalidOperationException("Resources/" + ResourcePath + ".json is missing.");
            var field=Resources.Load<TextAsset>("HighlandMap");
            if(field==null)throw new InvalidOperationException("HighlandMap.json missing.");
            var map=JsonUtility.FromJson<HighlandMap>(field.text);
            var config=JsonUtility.FromJson<PrototypeConfig>(asset.text);
            var sites = new List<BuildingDto>(config.buildings);
            sites.AddRange(LoadDistricts());
            config.buildings = sites.ToArray();
            var terrains=new List<TerrainDto>(config.terrains);terrains.AddRange(map.terrains);
            config.terrains=terrains.ToArray();config.map.rows=map.rows;
            return ParseConfig(config);
        }

        internal static BuildingDto[] LoadDistricts()
        {
            return JsonUtility.FromJson<PrototypeConfig>(Resources.Load<TextAsset>("Districts").text).buildings;
        }

        public static GameSetup Parse(string json)
        {
            return ParseConfig(JsonUtility.FromJson<PrototypeConfig>(json));
        }

        [Serializable] private sealed class HighlandMap { public TerrainDto[] terrains=null; public string[] rows=null; }
        private static GameSetup ParseConfig(PrototypeConfig config)
        {
            if (config == null) throw new InvalidOperationException("Prototype config is empty.");
            Require(config.rules != null, "rules section missing");
            Require(config.camera != null, "camera section missing");
            Require(config.map != null, "map section missing");
            Require(config.terrains != null && config.resources != null && config.units != null && config.buildings != null,
                "terrains/resources/units/buildings sections are required");
            CameraDto camera = config.camera;
            Require(camera.panSpeed > 0 && camera.minZoom > 0 && camera.minZoom <= camera.initialZoom && camera.initialZoom <= camera.maxZoom,
                "camera values are invalid");
            Require(config.rules.maxTicksPerFrame > 0, "rules.maxTicksPerFrame must be positive");

            try
            {
                var rules = new GameRules(config.rules.ticksPerSecond, config.rules.secondsPerDay, config.rules.startHour,
                    config.rules.searchRadius, config.rules.maxTrainQueue);
                var terrains = new List<TerrainDef>();
                foreach (TerrainDto t in config.terrains)
                    terrains.Add(new TerrainDef(t.id, t.name, Symbol(t.symbol, t.id), t.passable));
                var resources = new List<ResourceDef>();
                foreach (ResourceDto r in config.resources)
                    resources.Add(new ResourceDef(r.id, r.name, Symbol(r.symbol, r.id), r.nodeAmount));
                var units = new List<UnitDef>();
                foreach (UnitDto u in config.units)
                    units.Add(new UnitDef(u.id, u.name, u.moveSpeed, u.gatherPerSecond, u.carryCapacity, u.buildPerSecond,
                        u.populationCost, u.trainSeconds, Costs(u.cost)));
                units.Add(GameSimulation.CreateLeaderHeroDefinition());
                var buildings = new List<BuildingDef>();
                foreach (BuildingDto b in config.buildings)
                    buildings.Add(new BuildingDef(b.id, b.name, b.size, Costs(b.cost), b.buildSeconds, b.populationCapacity,
                        b.storageCapacity, b.dropOff, b.playerBuildable, b.trainsUnit));
                var definitions = new GameDefinitions(rules, terrains, resources, units, buildings);

                MapDto map = config.map;
                var map2 = new MapDef(map.width, map.height, map.rows, Placements(map.buildings), Placements(map.units), Costs(map.startResources));
                var setup = new GameSetup(config, definitions, map2);
                setup.CreateSimulation(); // fail fast on map/start placement errors
                return setup;
            }
            catch (ArgumentException error)
            {
                throw new InvalidOperationException("Prototype config is invalid: " + error.Message, error);
            }
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("Prototype config: " + message + "."); }

        private static char Symbol(string text, string owner)
        {
            if (string.IsNullOrEmpty(text) || text.Length != 1) throw new ArgumentException("Symbol of " + owner + " must be one character.");
            return text[0];
        }

        private static List<ResourceAmount> Costs(CostDto[] costs)
        {
            var list = new List<ResourceAmount>();
            if (costs == null) return list;
            foreach (CostDto cost in costs)
            {
                if (cost == null) throw new ArgumentException("Null cost entry.");
                list.Add(new ResourceAmount(cost.resource, cost.amount));
            }
            return list;
        }

        private static List<Placement> Placements(PlacementDto[] placements)
        {
            var list = new List<Placement>();
            if (placements == null) return list;
            foreach (PlacementDto placement in placements)
            {
                if (placement == null) throw new ArgumentException("Null placement entry.");
                list.Add(new Placement(placement.id, new Cell(placement.x, placement.y)));
            }
            return list;
        }
    }
}
