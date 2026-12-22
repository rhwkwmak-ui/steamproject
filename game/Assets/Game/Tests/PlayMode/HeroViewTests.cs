using System.Collections;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace LivingNation.Tests
{
    public sealed class HeroViewTests
    {
        [UnityTest] public IEnumerator WorldRightClickMovesOnlyHeroAndCameraFollows()
        {
            var host = new GameObject("Hero pointer test");
            try
            {
                var game = host.AddComponent<PrototypeBootstrap>(); yield return null; yield return null;
                Assert.IsTrue(game.Ready); game.Clock.TogglePause();
                game.SetPlayView(PlayCameraMode.HeroFollow); yield return null;
                var sim = game.Simulation; Unit hero = sim.LeaderHero;
                Cell target = hero.Cell;
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++)
                {
                    var cell = new Cell(hero.Cell.X + dx, hero.Cell.Y + dy);
                    if ((dx != 0 || dy != 0) && sim.Map.IsPassable(cell) && sim.Map.RegionOf(cell) == sim.Map.RegionOf(hero.Cell)) target = cell;
                }
                Assert.AreNotEqual(hero.Cell, target);
                var root = host.GetComponent<UIDocument>().rootVisualElement;
                var camera = host.GetComponentInChildren<Camera>(); Vector3 before = camera.transform.position;
                Vector3 viewport = camera.WorldToViewportPoint(new Vector3((target.X + .5f) / Mathf.Sqrt(2f), 0, (target.Y + .5f) / Mathf.Sqrt(2f)));
                Rect area = root.worldBound;
                var position = new Vector2(area.xMin + viewport.x * area.width, area.yMin + (1 - viewport.y) * area.height);
                Assert.That(viewport.x, Is.InRange(0f, 1f)); Assert.That(viewport.y, Is.InRange(0f, 1f));
                var surface = root.Q("world-input");
                using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, button = 1, mousePosition = position }))
                { down.target = surface; surface.SendEvent(down); }
                Assert.AreEqual(UnitState.Moving, hero.State);
                // R10 auto-gather: workers autonomously harvest resources and must NOT follow the hero right-click move.
                foreach (var worker in sim.Units)
                    if (!worker.Def.IsLeaderHero)
                        Assert.AreNotEqual(UnitState.Moving, worker.State);
                for (int i = 0; i < 80; i++) game.World.Tick();
                yield return null; yield return null;
                Assert.AreEqual(target, hero.Cell);
                Assert.Greater(Vector3.Distance(before, camera.transform.position), .05f);
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.Destroy(host); }
            yield return null;
        }

        private static void Press(Button button)
        {
            Assert.NotNull(button); button.Focus();
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = button; button.SendEvent(submit); }
        }

        [UnityTest] public IEnumerator CameraModesKeepHeroStateAndAtlasRestoresTheirRotation()
        {
            var host = new GameObject("Hero camera test");
            try
            {
                var game = host.AddComponent<PrototypeBootstrap>(); yield return null; yield return null;
                Assert.IsTrue(game.Ready); Assert.NotNull(game.Simulation.LeaderHero);
                game.Clock.TogglePause();
                var hero = game.Simulation.LeaderHero;
                var root = host.GetComponent<UIDocument>().rootVisualElement;
                var camera = host.GetComponentInChildren<Camera>();
                int id = hero.Id; double x = hero.X, y = hero.Y;
                long ticks = game.World.TickCount;
                // R10 defaults to clean village TopView; switch to optional HeroFollow to verify rotation restore.
                Assert.AreEqual(PlayCameraMode.TopView, game.ViewMode);
                Press(root.Q<Button>("toggle-play-view")); yield return null;
                Assert.AreEqual(PlayCameraMode.HeroFollow, game.ViewMode);
                Assert.AreEqual("realm-actions-bar", root.Q<Button>("toggle-play-view").parent.name);
                Assert.Greater(root.Q<Button>("toggle-play-view").worldBound.width, 140f);
                Assert.Greater(root.Q<Button>("open-atlas").worldBound.width, 100f);
                Quaternion near = camera.transform.rotation;
                Press(root.Q<Button>("toggle-play-view")); yield return null;
                Assert.AreEqual(PlayCameraMode.TopView, game.ViewMode);
                Assert.Greater(Quaternion.Angle(near, camera.transform.rotation), 15f);
                Quaternion top = camera.transform.rotation; Vector3 position = camera.transform.position;
                Press(root.Q<Button>("open-atlas")); yield return null;
                foreach (var button in root.Q("realm-atlas").Query<Button>().ToList())
                    if (button.text == "닫기 (Esc)") { Press(button); break; }
                yield return null;
                Assert.Less(Quaternion.Angle(top, camera.transform.rotation), .01f);
                Assert.Less(Vector3.Distance(position, camera.transform.position), .01f);
                Press(root.Q<Button>("toggle-play-view")); yield return null;
                Assert.AreEqual(PlayCameraMode.HeroFollow, game.ViewMode);
                Assert.AreEqual(id, hero.Id); Assert.AreEqual(x, hero.X); Assert.AreEqual(y, hero.Y);
                Assert.AreEqual(ticks, game.World.TickCount); Assert.IsTrue(game.Clock.Paused);
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.Destroy(host); }
            yield return null;
        }
    }
}
