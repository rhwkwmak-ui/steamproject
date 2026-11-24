using System.Collections;
using LivingNation.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
namespace LivingNation.Tests
{
    public sealed class IntegratedUiTests
    {
        private static void Press(VisualElement root,string caption)
        {
            Button found=null;foreach(var b in root.Query<Button>().ToList())if(b.text==caption){found=b;break;}
            Assert.That(found,Is.Not.Null,caption);found.Focus();using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=found;found.SendEvent(submit);}
        }
        [UnityTest] public IEnumerator PoliticsMarketOrderAndPauseUseLiveWorld()
        {
            var host=new GameObject("IntegratedUiTest");
            try
            {
                var game=host.AddComponent<PrototypeBootstrap>();yield return null;yield return null;
                Assert.That(game.Ready,Is.True);Assert.That(game.World.Nations.Count,Is.EqualTo(8));
                var root=host.GetComponent<UIDocument>().rootVisualElement;
                Press(root,"정치 · 국제경제");yield return null;
                Assert.That(root.Q("politics-modal").resolvedStyle.display,Is.EqualTo(DisplayStyle.Flex));
                Press(root,"국제 주식시장");yield return null;
                int before=game.World.Player.City.Stock.Amount("gold");
                Press(root,"매수 주문 검토");Press(root,"확인 · 실행");yield return null;
                Assert.That(game.World.Companies[0].Holding,Is.EqualTo(1));
                Assert.That(game.World.Player.City.Stock.Amount("gold"),Is.LessThan(before));
                game.Clock.SetPaused(true);long tick=game.World.TickCount;yield return new WaitForSecondsRealtime(.25f);
                Assert.That(game.World.TickCount,Is.EqualTo(tick));foreach(var n in game.World.Nations)Assert.That(n.City.TickCount,Is.EqualTo(tick));
                Press(root,"닫기 (Esc)");yield return null;
                Assert.That(root.Q("politics-modal").resolvedStyle.display,Is.EqualTo(DisplayStyle.None));
                game.Clock.SetSpeed(5);yield return new WaitForSecondsRealtime(.25f);Assert.That(game.World.TickCount,Is.GreaterThan(tick));
                LogAssert.NoUnexpectedReceived();
            }
            finally{Object.Destroy(host);}yield return null;LogAssert.NoUnexpectedReceived();
        }
    }
}