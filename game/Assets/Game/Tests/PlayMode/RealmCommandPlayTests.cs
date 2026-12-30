using System.Collections;
using LivingNation.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace LivingNation.Tests
{
    public sealed class RealmCommandPlayTests
    {
        private static void Press(VisualElement root,string id)
        {
            var b=root.Q<Button>(id);
            Assert.NotNull(b,id);
            Assert.IsTrue(b.enabledInHierarchy,id);
            using(var e=NavigationSubmitEvent.GetPooled()){e.target=b;b.SendEvent(e);}
        }

        [UnityTest]
        public IEnumerator FormationAndDefeatScreenRespond()
        {
            var host=new GameObject("Joint defence");
            try
            {
                var game=host.AddComponent<PrototypeBootstrap>();
                yield return null;
                yield return null;
                var root=host.GetComponent<UIDocument>().rootVisualElement;
                var d=game.World.Director;
                Assert.True(d.Spawners.GlobalAutoSpawnEnabled);
                Assert.IsTrue(root.Q<Button>("keep-watch").text.Contains("습격"));
                Press(root,"keep-watch");
                Press(root,"joint-formation");
                Assert.True(d.GrailHeroes.GuardHome);
                Press(root,"tribulation-trigger-btn");
                Assert.True(d.Tribulation.IsWaveActive);
                Press(root,"grail-close");
                var snapshot=d.Tribulation.Capture();
                snapshot.Fallen=true;
                d.Tribulation.Restore(snapshot);
                yield return null;
                yield return null;
                Assert.NotNull(root.Q<Button>("joint-restart"));
                Assert.NotNull(root.Q<Button>("joint-load"));
            }
            finally {Object.Destroy(host);}
        }

        [UnityTest]
        public IEnumerator RestoredGameKeepsPausedRecruitment()
        {
            var host=new GameObject("Restored recruitment");
            try
            {
                var first=host.AddComponent<PrototypeBootstrap>();
                yield return null;
                yield return null;
                first.ToggleGlobalAutoSpawnFromUi();
                Assert.False(first.World.Director.Spawners.GlobalAutoSpawnEnabled);
                var restored=new GameObject("Saved session");
                try
                {
                    restored.SetActive(false);
                    var next=restored.AddComponent<PrototypeBootstrap>();
                    typeof(PrototypeBootstrap).GetField("world",System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                        .SetValue(next,first.World);
                    host.SetActive(false);
                    restored.SetActive(true);
                    yield return null;
                    yield return null;
                    Assert.True(next.Ready);
                    Assert.False(next.World.Director.Spawners.GlobalAutoSpawnEnabled);
                }
                finally { Object.Destroy(restored); }
            }
            finally { Object.Destroy(host); }
        }

        [UnityTest]
        public IEnumerator HireConfirmSaleAndReplace()
        {
            var host=new GameObject("Realm commands");
            try
            {
                var game=host.AddComponent<PrototypeBootstrap>();
                yield return null;
                yield return null;
                var root=host.GetComponent<UIDocument>().rootVisualElement;
                Press(root,"realm-patron");
                for(int i=0;i<3;i++)Press(root,"patron-"+i);
                Assert.AreEqual(3,game.World.PatronCount);
                Assert.False(root.Q<Button>("patron-3").enabledInHierarchy);
                Press(root,"patron-0");
                Assert.AreEqual(3,game.World.PatronCount);
                Press(root,"patron-0");
                Assert.AreEqual(2,game.World.PatronCount);
                Press(root,"patron-3");
                Assert.AreEqual(3,game.World.PatronCount);
                Press(root,"command-close");
                yield return null;
                Press(root,"realm-build");
                Press(root,"district-filter-3");
                Assert.IsTrue(root.Query<Label>().ToList().Exists(l=>l.text!=null && l.text.Contains("상단 시장")));
            }
            finally { Object.Destroy(host); }
        }

        [UnityTest]
        public IEnumerator EconomyTabsMinisterToggleTradeMemoryAndVictoryModalRespond()
        {
            var host = new GameObject("Review UI verification");
            try
            {
                var game = host.AddComponent<PrototypeBootstrap>();
                yield return null;
                yield return null;
                var root = host.GetComponent<UIDocument>().rootVisualElement;

                // 1) Trade post shows foreign leader memory summary
                Press(root, "realm-trade");
                var mem = root.Q<Label>("trade-leader-memory");
                Assert.NotNull(mem);
                Assert.IsTrue(mem.text.Contains("기억 · 태도:"));

                // 2) Clicking top-bar stock-food smoothly switches from Trade to 3-tab Economy Ledger
                var foodSlot = root.Q("stock-food");
                Assert.NotNull(foodSlot);
                using (var click = ClickEvent.GetPooled())
                {
                    click.target = foodSlot;
                    foodSlot.SendEvent(click);
                }
                yield return null;
                Assert.NotNull(root.Q("economy-body"));
                Assert.NotNull(root.Q<Label>("economy-food-forecast"));
                Assert.NotNull(root.Q<Label>("economy-victory-header"));

                // 3) Switch to Facilities & Ministers tabs and toggle Economy minister + Science mandate
                Press(root, "economy-tab-facilities");
                yield return null;
                Press(root, "economy-tab-ministers");
                yield return null;
                Assert.NotNull(root.Q<Label>("economy-warfront-status"));
                Assert.NotNull(root.Q<Label>("economy-leader-memories"));

                var civic = game.World.Director.Civic;
                var stableButton = root.Q<Button>("economy-minister-toggle-0");
                stableButton.Focus();
                for(int i=0;i<20;i++) game.World.Tick();
                yield return null;
                Assert.AreSame(stableButton,root.Q<Button>("economy-minister-toggle-0"));
                Assert.AreSame(stableButton,root.panel.focusController.focusedElement);
                bool beforeEcon = civic.GetPolicy(LivingNation.ZeldaDirector.MinisterDepartment.Economy).Enabled;
                Press(root, "economy-minister-toggle-0");
                Assert.AreSame(stableButton,root.Q<Button>("economy-minister-toggle-0"));
                Assert.AreNotEqual(beforeEcon, civic.GetPolicy(LivingNation.ZeldaDirector.MinisterDepartment.Economy).Enabled);

                var beforeMandate = civic.Mandate;
                Press(root, "economy-minister-mandate");
                Assert.AreNotEqual(beforeMandate, civic.Mandate);
                Press(root, "economy-close");

                // 4) Achieving a campaign victory displays the celebratory ending modal & allows continuing rule
                game.World.Director.Victory.Restore(new LivingNation.ZeldaDirector.VictorySnapshot
                {
                    AchievedVictory = (int)LivingNation.ZeldaDirector.CampaignVictoryKind.Economic,
                    VictoryAcknowledged = false
                });
                yield return null;
                yield return null;
                Assert.NotNull(root.Q("campaign-victory-modal"));
                Press(root, "victory-continue");
                yield return null;
                Assert.IsTrue(game.World.Director.Victory.VictoryAcknowledged);
                Assert.IsFalse(game.Clock.Paused);
            }
            finally { Object.Destroy(host); }
        }

        [UnityTest]
        public IEnumerator GrowthGuideShowsFirstRaidCountdownAndCombat()
        {
            var host = new GameObject("First raid guide verification");
            try
            {
                var game = host.AddComponent<PrototypeBootstrap>();
                yield return null;
                yield return null;
                var root = host.GetComponent<UIDocument>().rootVisualElement;
                var director = game.World.Director;
                director.Progression.EvaluateMilestones(true, 0, false, 0, false, director.Hero.CastleCell,
                    game.World.PlayerDirectorLedger, null, director.TickCount);
                yield return null;
                Assert.That(root.Q<Label>("growth-guide-hint").text, Does.Contain("게임초"));
                Assert.That(root.Q<Label>("growth-guide-hint").text, Does.Contain("진지 방어"));
                Assert.True(System.Linq.Enumerable.Any(Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None), r => r.name.StartsWith("RaidRoad_") && r.enabled));

                var map = game.World.Player.City.Map;
                director.Tribulation.TriggerWaveNow(director.Hero.CastleCell, map.Width, map.Height, director.Rng, null, director.TickCount);
                yield return null;
                Assert.That(root.Q<Label>("growth-guide-hint").text, Does.Contain("진행 중"));
                Press(root, "growth-guide-action");
                yield return null;
                Assert.AreEqual(DisplayStyle.Flex, root.Q("grail-modal").style.display.value);
            }
            finally { Object.Destroy(host); }
        }

        [UnityTest]
        public IEnumerator GrowthGuideEnvoyModalRelicBoonAndRacialApexWorkLive()
        {
            var host = new GameObject("Fun update UI verification");
            try
            {
                var game = host.AddComponent<PrototypeBootstrap>();
                yield return null;
                yield return null;
                var root = host.GetComponent<UIDocument>().rootVisualElement;
                var d = game.World.Director;
                var prog = d.Progression;

                // 1) Early-game growth guide card is live and toggles collapse/expand cleanly
                Assert.NotNull(root.Q("growth-guide-card"));
                Press(root, "growth-guide-toggle");
                yield return null;
                Assert.AreEqual("펼치기", root.Q<Button>("growth-guide-toggle").text);
                Press(root, "growth-guide-toggle");
                yield return null;

                // 2) Diplomatic Envoy incident pill appears, opens modal, and resolves choice 0 cleanly
                int other = (game.World.PlayerIndex + 1) % game.World.Nations.Count;
                prog.TriggerIncident(other, game.World.Nations[other].Leader.name, "merchant", false, false, false, d.Rng, d.Hero.CastleCell, null, d.TickCount);
                yield return null;
                var envoyPill = root.Q<Button>("envoy-alert-pill");
                Assert.NotNull(envoyPill);
                Assert.AreEqual(DisplayStyle.Flex, envoyPill.style.display.value);
                Press(root, "envoy-alert-pill");
                yield return null;
                Assert.AreEqual(DisplayStyle.Flex, root.Q("diplomatic-incident-modal").style.display.value);
                Press(root, "incident-choice-0");
                yield return null;
                Assert.IsFalse(prog.HasPendingIncident);
                Assert.AreEqual(1, prog.TotalIncidentsResolved);

                // 3) Relic Boon 3-choice pill appears, opens modal, and applies chosen boon
                prog.OfferThreeBoons(d.Rng, d.Hero.CastleCell, null, d.TickCount);
                yield return null;
                Press(root, "boon-alert-pill");
                yield return null;
                Assert.AreEqual(DisplayStyle.Flex, root.Q("kingdom-boon-modal").style.display.value);
                Press(root, "boon-choice-0");
                yield return null;
                Assert.IsFalse(prog.HasPendingBoonOffer);
                Assert.AreEqual(1, prog.UnlockedBoonCount);

                // 4) Codex Tech tab exposes the race-exclusive apex technology card
                Press(root, "realm-tech");
                yield return null;
                Assert.NotNull(root.Q<Button>("codex-research-racial_apex"));
                Press(root, "codex-close");
            }
            finally { Object.Destroy(host); }
        }
    }
}
