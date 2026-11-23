using System.Collections.Generic;
using LivingNation.Core;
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
        public void ResourceDefinitionsConvertToValidCoreDefinitions()
        {
            TextAsset asset = Resources.Load<TextAsset>("PrototypeConfig");
            Assert.That(asset, Is.Not.Null);
            var config = JsonUtility.FromJson<PrototypeConfig>(asset.text);
            Assert.That(config.width, Is.GreaterThan(0));
            Assert.That(config.height, Is.GreaterThan(0));
            Assert.That(config.buildings, Is.Not.Null.And.Not.Empty);
            var ids = new HashSet<string>();
            foreach (BuildingData data in config.buildings)
            {
                var footprint = new List<Cell>();
                foreach (CellData cell in data.footprint) footprint.Add(new Cell(cell.x, cell.y));
                var definition = new BuildingDefinition(data.id, data.name, footprint);
                Assert.That(ids.Add(definition.Id), Is.True, "Duplicate resource definition ID.");
                var world = new PlacementWorld(config.width, config.height);
                Assert.That(world.Validate(definition, new Cell(0, 0)), Is.EqualTo(PlacementFailure.None));
            }
        }

        [Test]
        public void RuntimeThemeIsImportedAsThemeStyleSheet()
        {
            Assert.That(Resources.Load<ThemeStyleSheet>("PrototypeTheme"), Is.Not.Null);
        }
    }
}
