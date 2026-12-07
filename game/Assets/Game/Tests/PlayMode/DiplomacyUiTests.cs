using System.Collections;
using LivingNation.Core.Sim;
using LivingNation.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace LivingNation.Tests
{
    // Drives the real diplomacy screen through its buttons (docs/35). Not a substitute for human play.
    public sealed class DiplomacyUiTests
    {
        private static void Press(VisualElement root, string caption)
        {
            Button found = null; foreach (var b in root.Query<Button>().ToList()) if (b.text == caption) { found = b; break; }
            Assert.That(found, Is.Not.Null, caption); found.Focus();
            using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = found; found.SendEvent(submit); }
        }

        [UnityTest] public IEnumerator DeclareWarThroughPanelChangesWorldAndShowsStatus()
        {
            var host = new GameObject("DiplomacyUiTest");
            try
            {
                var game = host.AddComponent<PrototypeBootstrap>(); yield return null; yield return null;
                Assert.That(game.Ready, Is.True);
                game.Clock.SetPaused(true);
                var root = host.GetComponent<UIDocument>().rootVisualElement;
                Press(root, "정치 · 국제경제"); yield return new WaitForSecondsRealtime(.15f);
                Assert.That(root.Q("diplomacy-panel").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                int before = game.World.Diplomacy.Credibility(game.World.PlayerIndex);
                Press(root, "전쟁·평화"); yield return null;
                Press(root, "선전포고"); Press(root, "확인 · 실행"); yield return new WaitForSecondsRealtime(.15f);
                Assert.That(game.World.Diplomacy.Wars.Count, Is.EqualTo(1));
                Assert.That(game.World.Diplomacy.Credibility(game.World.PlayerIndex), Is.LessThan(before));
                Press(root, "백기 평화 제안"); yield return null; // fresh enemy refuses; the button exists only while at war
                Press(root, "세계 외교 현황"); yield return new WaitForSecondsRealtime(.15f);
                bool summary = false; foreach (var label in root.Query<Label>().ToList()) if (label.text.StartsWith("진행 중인 전쟁 1건")) summary = true;
                Assert.That(summary, Is.True, "World diplomacy summary missing");
                Press(root, "닫기 (Esc)"); yield return null;
                Assert.That(root.Q("politics-modal").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.Destroy(host); }
            yield return null; LogAssert.NoUnexpectedReceived();
        }
    }
}
