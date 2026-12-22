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
        public IEnumerator CivilizationCodexSettingsCalendarFreeMapAndNeighborsWorkLive()
        {
            var host = new GameObject("CivUxAndNeighborsTest");
            PrototypeBootstrap replacement = null;
            try
            {
                var game = host.AddComponent<PrototypeBootstrap>();
                yield return null;
                yield return null;
                Assert.IsTrue(game.Ready);
                var root = host.GetComponent<UIDocument>().rootVisualElement;
                var city = game.Simulation;

                // 1) Auto-policy panel is hidden by default & manual governance is active; top bar shows Civilization AD Year!
                Assert.AreEqual(RealmDirection.Manual, game.World.Director.Direction);
                VisualElement council = root.Q("frontier-chapter");
                Assert.AreEqual(DisplayStyle.None, council.style.display.value);
                SubmitButton(root.Q<Button>("open-realm-direction"), "국정 위임");
                Assert.AreEqual(DisplayStyle.Flex, council.style.display.value);
                SubmitButton(root.Q<Button>("policy-prosperity"), "정착 위임");
                SubmitButton(root.Q<Button>("duty-research"), "연구 직접");
                SubmitButton(root.Q<Button>("duty-field"), "탐험 직접");
                Assert.IsTrue(game.World.IsReserved(ReservedDuty.Research));
                Assert.IsTrue(game.World.IsReserved(ReservedDuty.Hero));
                Assert.IsFalse(game.World.IsReserved(ReservedDuty.Army));
                Assert.AreEqual(RealmDirection.Prosperity, game.World.Director.Direction);
                SubmitButton(root.Q<Button>("open-realm-direction"), "닫기");
                Assert.That(PrototypeBootstrap.FormatCivilizationYear(city), Does.StartWith("서기 "));
                Assert.That(PrototypeBootstrap.FormatCivilizationYear(city), Does.EndWith("년"));

                // 2) Expanded 104x104 Neighboring Kingdoms layer attaches 7 neighbor nation banners!
                VisualElement bannerLayer = root.Q("neighbor-banners-layer");
                Assert.NotNull(bannerLayer, "Neighbor banners layer must exist");
                Assert.AreEqual(7, bannerLayer.childCount, "All 7 neighboring kingdoms must have world banners");

                // 3) R10 starts directly in TopView (village focus); open [건물] tab -> click [지도에 건설 배치]!
                Assert.AreEqual(PlayCameraMode.TopView, game.ViewMode);
                SubmitButton(root.Q<Button>("open-buildings-tab"), "open-buildings-tab");
                yield return null;
                Assert.AreEqual(DisplayStyle.Flex, root.Q("civ-codex-modal").resolvedStyle.display);
                SubmitButton(root.Q<Button>("codex-build-human_field"), "codex-build-human_field");
                yield return null;
                Assert.AreEqual(DisplayStyle.None, root.Q("civ-codex-modal").resolvedStyle.display);
                Assert.AreEqual(PlayCameraMode.TopView, game.ViewMode);

                // 4) Toggle Character-Free Map-Only exploration mode ([M]) on and off!
                SubmitButton(root.Q<Button>("toggle-map-only-clean"), "toggle-map-only-on");
                yield return null;
                Assert.IsTrue(game.IsCharacterFreeMapOnly);
                SubmitButton(root.Q<Button>("toggle-map-only-clean"), "toggle-map-only-off");
                yield return null;
                Assert.IsFalse(game.IsCharacterFreeMapOnly);

                // 5) Open Civilization [기술] tab -> research racial heritage tech manually!
                SubmitButton(root.Q<Button>("open-tech-tab"), "open-tech-tab");
                yield return null;
                Assert.AreEqual(DisplayStyle.Flex, root.Q("civ-codex-modal").resolvedStyle.display);
                SubmitButton(root.Q<Button>("codex-research-heritage"), "codex-research-heritage");
                yield return null;
                Assert.AreEqual(1, game.World.Director.RaceTechnology);
                SubmitButton(root.Q<Button>("codex-close"), "codex-close");
                yield return null;

                Assert.AreEqual(RealmDirection.Prosperity, game.World.Director.Direction);
                SubmitButton(root.Q<Button>("open-realm-direction"), "국정 위임");
                SubmitButton(root.Q<Button>("policy-stop"), "직접 운영");
                Assert.AreEqual(RealmDirection.Manual, game.World.Director.Direction);
                SubmitButton(root.Q<Button>("open-realm-direction"), "닫기");
                // 6) Open PC Display & Resolution Settings modal -> test UI scale & close!
                SubmitButton(root.Q<Button>("settings-button"), "settings-button");
                yield return null;
                Assert.AreEqual(DisplayStyle.Flex, root.Q("settings-modal").resolvedStyle.display);
                SubmitButton(root.Q<Button>("ui-scale-115"), "ui-scale-115");
                SubmitButton(root.Q<Button>("ui-scale-100"), "ui-scale-100");
                SubmitButton(root.Q<Button>("settings-close"), "settings-close");
                yield return null;
                Assert.AreEqual(DisplayStyle.None, root.Q("settings-modal").resolvedStyle.display);

                // 7) Complete farm + expedition landmark, verify JSON save roundtrip, and test New Game restart from menu!
                bool placed = false;
                for (int y = 0; y < city.Map.Height && !placed; y++)
                for (int x = 0; x < city.Map.Width && !placed; x++)
                    placed = city.PlaceBuildingAuto("human_field", new LivingNation.Core.Cell(x, y)).Success;
                Assert.IsTrue(placed);
                var ruin = game.World.Director.Hero.Landmarks[0];
                var hero = city.LeaderHero;
                Assert.IsTrue(city.MoveUnits(new[] { hero.Id }, new LivingNation.Core.Cell(ruin.Cell.X, ruin.Cell.Y)).Success);
                for (int t = 0; t < 2400 && (!game.World.HasFrontierFarm() ||
                    game.World.Director.Hero.Cell.DistanceSquared(ruin.Cell) > 16); t++) game.World.Tick();
                string landmarkMsg;
                Assert.IsTrue(game.World.Director.Hero.InteractLandmark(ruin.Id, game.World.PlayerDirectorLedger, null, game.World.Director.TickCount, out landmarkMsg), landmarkMsg);
                game.World.Tick();
                Assert.AreEqual(FrontierEnding.Expedition, game.World.Director.Ending);

                game.World.SetRealmDirection(RealmDirection.Expansion);
                var setup = GameDataLoader.LoadFromResources();
                LivingNation.Core.Sim.SimClock restoredClock;
                var restored = IntegratedPersistence.Decode(IntegratedPersistence.Encode(game.World, game.Clock), setup, game.World.Definition, out restoredClock);
                Assert.AreEqual(FrontierEnding.Expedition, restored.Director.Ending);
                Assert.AreEqual(1, restored.Director.RaceTechnology);
                Assert.AreEqual(RealmDirection.Expansion, restored.Director.Direction);
                Assert.IsTrue(restored.IsReserved(ReservedDuty.Hero));

                SubmitButton(root.Q<Button>("menu-button"), "menu-button");
                SubmitByCaption(root, "새 게임");
                SubmitByCaption(root, "확인 · 실행");
                yield return null;
                yield return null;
                replacement = GameObject.Find("PrototypeSession")?.GetComponent<PrototypeBootstrap>();
                Assert.IsNotNull(replacement);
                Assert.IsTrue(replacement.Ready);
                Assert.AreEqual(RealmDirection.Manual, replacement.World.Director.Direction);
                Assert.AreEqual(ReservedDuty.None, replacement.World.Director.ReservedDuties);
                Assert.AreEqual(FrontierEnding.None, replacement.World.Director.Ending);
            }
            finally
            {
                if (host) Object.Destroy(host);
                if (replacement) Object.Destroy(replacement.gameObject);
            }
            yield return null;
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

                // 1) Switch to optional HeroFollow view & cast Hero RallyBanner -> lights SanctuaryLit around castle!
                game.SetPlayView(PlayCameraMode.HeroFollow);
                yield return null;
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
                SubmitButton(root.Q<Button>("unit-control"), "직접 지휘");
                Assert.IsTrue(newest.DirectOrder);
                SubmitButton(root.Q<Button>("unit-control"), "자동 편제 복귀");
                Assert.IsFalse(newest.DirectOrder);
                Assert.AreEqual(RetreatPolicy.HoldToLast, newest.Policy);

                // 2b) Recruit Ranged unit, apply DeadeyeWeapons specialization (+1 range), unlock & recruit Elite unit!
                game.World.Player.City.Stock.Deposit("wood", 120);
                game.World.Player.City.Stock.Deposit("iron", 120);
                game.World.Player.City.Stock.Deposit("gold", 500);
                SubmitButton(root.Q<Button>("tac-recruit-ranged"), "tac-recruit-ranged");
                yield return null;
                CombatUnit ranged = game.World.Director.Tactical.Units[game.World.Director.Tactical.Units.Count - 1];
                Assert.AreEqual(CombatUnitRole.Ranged, ranged.Def.Role);
                int baseRange = ranged.EffectiveAttackRangeCells;
                SubmitButton(root.Q<Button>("unit-spec-deadeye"), "unit-spec-deadeye");
                yield return null;
                Assert.AreEqual(CombatSpecialization.DeadeyeWeapons, ranged.Specialization);
                Assert.AreEqual(baseRange + 1, ranged.EffectiveAttackRangeCells);

                // First click unlocks Elite doctrine (RaceTechnology = 2), second click recruits Elite unit!
                SubmitButton(root.Q<Button>("tac-recruit-specialist"), "unlock-elite");
                yield return null;
                Assert.AreEqual(2, game.World.Director.RaceTechnology);
                SubmitButton(root.Q<Button>("tac-recruit-specialist"), "recruit-elite");
                yield return null;
                CombatUnit elite = game.World.Director.Tactical.Units[game.World.Director.Tactical.Units.Count - 1];
                Assert.AreEqual(CombatUnitRole.Elite, elite.Def.Role);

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
