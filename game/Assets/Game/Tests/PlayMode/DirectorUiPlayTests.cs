using System.Collections;
using LivingNation.Presentation;
using LivingNation.ZeldaDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace LivingNation.Tests
{
    public sealed class DirectorUiPlayTests
    {
        private static void SubmitButton(Button button, string label)
        {
            Assert.NotNull(button, "Missing button: " + label);
            button.Focus();
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        private static void SubmitByCaption(VisualElement root, string caption)
        {
            Button found = null;
            foreach (Button b in root.Query<Button>().ToList())
            {
                if (b.text == caption) { found = b; break; }
            }
            SubmitButton(found, caption);
        }

        [UnityTest]
        public IEnumerator HeroSkillsTacticalRecruitUpgradeStanceAndMinisterTabWorkLive()
        {
            var host = new GameObject("DirectorUiPlayTest");
            try
            {
                var game = host.AddComponent<PrototypeBootstrap>();
                yield return null;
                yield return null;
                Assert.IsTrue(game.Ready);
                Assert.IsTrue(game.World.HasDirector);
                game.Clock.SetPaused(true);

                VisualElement root = host.GetComponent<UIDocument>().rootVisualElement;
                Assert.NotNull(root.Q<Label>("director-status-pill"));
                Assert.NotNull(root.Q("director-command-dock"));

                // 1) Cast Hero RallyBanner in HeroFollow view -> lights SanctuaryLit around castle!
                Assert.AreEqual(PlayCameraMode.HeroFollow, game.ViewMode);
                SubmitButton(root.Q<Button>("hero-skill-banner"), "hero-skill-banner");
                yield return null;
                Assert.AreNotEqual(CellElementFlags.None, game.World.Director.Chemistry.FlagsAt(game.World.Director.Hero.Cell) & CellElementFlags.SanctuaryLit);

                // 2) Switch to TopView -> recruit racial soldier, inspect unit card, upgrade, and toggle stance!
                SubmitButton(root.Q<Button>("toggle-play-view"), "toggle-play-view");
                yield return null;
                Assert.AreEqual(PlayCameraMode.TopView, game.ViewMode);

                int unitsBefore = game.World.Director.Tactical.Units.Count;
                int goldBefore = game.World.Player.City.Stock.Amount("gold");
                SubmitButton(root.Q<Button>("tac-recruit"), "tac-recruit");
                yield return null;
                Assert.AreEqual(unitsBefore + 1, game.World.Director.Tactical.Units.Count);
                Assert.Less(game.World.Player.City.Stock.Amount("gold"), goldBefore);

                // Refresh HUD and verify CombatUnit status card (SOURCE-005) is visible!
                yield return new WaitForSecondsRealtime(0.15f);
                Assert.AreEqual(DisplayStyle.Flex, root.Q("director-unit-card").resolvedStyle.display);

                SubmitButton(root.Q<Button>("unit-upgrade-btn"), "unit-upgrade-btn");
                SubmitButton(root.Q<Button>("unit-stance-btn"), "unit-stance-btn");
                yield return null;

                CombatUnit newest = game.World.Director.Tactical.Units[game.World.Director.Tactical.Units.Count - 1];
                Assert.AreEqual(2, newest.Tier);
                Assert.AreEqual(RetreatPolicy.HoldToLast, newest.Policy);

                // Toggle default faction stance button as well!
                SubmitButton(root.Q<Button>("tac-toggle-stance"), "tac-toggle-stance");
                yield return null;
                Assert.AreEqual(RetreatPolicy.HoldToLast, game.World.Director.Tactical.DefaultPlayerPolicy);

                // 3) Open Politics -> Civic & Ministers tab and toggle Economy Minister!
                SubmitByCaption(root, "정치 · 국제경제");
                yield return null;
                SubmitByCaption(root, "내정 · 장관");
                yield return null;
                Assert.AreEqual(DisplayStyle.Flex, root.Q("civic-minister-panel").resolvedStyle.display);
                SubmitButton(root.Q<Button>("minister-toggle-0"), "minister-toggle-0");
                yield return null;
                Assert.IsTrue(game.World.Director.Civic.GetPolicy(MinisterDepartment.Economy).Enabled);
                var defense = game.World.Director.Civic.GetPolicy(MinisterDepartment.Defense);
                int floor = defense.FoodReserveFloor;
                SubmitButton(root.Q<Button>("minister-food-down-1"), "minister-food-down-1");
                yield return null;
                Assert.AreEqual(floor - 20, defense.FoodReserveFloor);
                SubmitButton(root.Q<Button>("minister-food-up-1"), "minister-food-up-1");
                yield return null;
                Assert.AreEqual(floor, defense.FoodReserveFloor);
                SubmitButton(root.Q<Button>("minister-research-mandate"), "minister-research-mandate");
                yield return null;
                Assert.AreEqual(ResearchMandate.Harvest, game.World.Director.Civic.Mandate);
                SubmitByCaption(root, "닫기 (Esc)");
                yield return null;

                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.Destroy(host);
            }
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
