using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Tests
{
    public sealed class ProjectIntegrationTests
    {
        [Test]
        public void PrototypeSceneHasExactlyOneValidBootstrap()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Prototype.unity");
                int count = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                        Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject), Is.Zero);
                    count += root.GetComponentsInChildren<PrototypeBootstrap>(true).Length;
                }
                Assert.That(count, Is.EqualTo(1), "Scene GUID must resolve to its bootstrap.");
            }
            finally
            {
                // Batch Test Runner can begin with no loaded active scene.
                bool hasActiveScene = false;
                foreach (SceneSetup setup in previous)
                    if (setup.isLoaded && setup.isActive) hasActiveScene = true;
                if (hasActiveScene) EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [Test]
        public void ConfigBuildsPlayableStartState()
        {
            GameSetup setup = GameDataLoader.LoadFromResources();
            GameSimulation sim = setup.CreateSimulation();
            Assert.That(sim.Map.Width, Is.EqualTo(32));
            Assert.That(sim.Map.Height, Is.EqualTo(32));
            Assert.That(sim.Units.Count, Is.EqualTo(3), "Prototype starts with three workers.");
            Assert.That(sim.Buildings.Count, Is.EqualTo(1));
            Assert.That(sim.Buildings[0].Def.Id, Is.EqualTo("town_center"));
            Assert.That(sim.Buildings[0].Completed, Is.True);
            bool wood = false, stone = false;
            foreach (ResourceNode node in sim.Nodes)
            {
                if (node.Def.Id == "wood") wood = true;
                if (node.Def.Id == "stone") stone = true;
            }
            Assert.That(wood && stone, Is.True, "Map needs both wood and stone nodes.");
            Assert.That(sim.PopulationCap, Is.GreaterThanOrEqualTo(sim.PopulationUsed));
        }

        [Test]
        public void RealDataLoopGathersBuildsAndExpands()
        {
            GameSimulation sim = GameDataLoader.LoadFromResources().CreateSimulation();
            var ids = new List<int>();
            foreach (Unit unit in sim.Units) ids.Add(unit.Id);
            int woodStart = sim.Stock.Amount("wood");

            ResourceNode nearest = null;
            int best = int.MaxValue;
            foreach (ResourceNode node in sim.Nodes)
            {
                if (node.Def.Id != "wood") continue;
                int dx = node.Cell.X - 15, dy = node.Cell.Y - 15;
                if (dx * dx + dy * dy < best) { best = dx * dx + dy * dy; nearest = node; }
            }
            Assert.That(nearest, Is.Not.Null);
            Assert.That(sim.Gather(ids, nearest.Id).Success, Is.True, "Gather command rejected.");
            RunSeconds(sim, 90);
            Assert.That(sim.Stock.Amount("wood"), Is.GreaterThan(woodStart), "Workers did not deliver wood.");

            int capBefore = sim.PopulationCap;
            BuildingDef house = sim.Definitions.FindBuilding("house");
            Cell origin = default(Cell);
            bool found = false;
            for (int y = 11; y <= 20 && !found; y++)
                for (int x = 18; x <= 26 && !found; x++)
                    if (sim.ValidatePlacement(house, new Cell(x, y)) == CommandError.None) { origin = new Cell(x, y); found = true; }
            Assert.That(found, Is.True, "No free spot for a house near the town centre.");
            CommandResult placed = sim.PlaceBuilding("house", origin, ids);
            Assert.That(placed.Success, Is.True, "House placement failed: " + placed.Error);
            RunSeconds(sim, 60);
            Assert.That(sim.FindBuilding(placed.Value).Completed, Is.True, "House was not completed.");
            Assert.That(sim.PopulationCap, Is.EqualTo(capBefore + house.PopulationCapacity));
        }

        [Test]
        public void RuntimeThemeIsImportedAsThemeStyleSheet()
        {
            Assert.That(Resources.Load<ThemeStyleSheet>("PrototypeTheme"), Is.Not.Null);
        }

        private static void RunSeconds(GameSimulation sim, double seconds)
        {
            int ticks = (int)System.Math.Round(seconds / sim.TickSeconds);
            for (int i = 0; i < ticks; i++) sim.Tick();
        }
    }
}
