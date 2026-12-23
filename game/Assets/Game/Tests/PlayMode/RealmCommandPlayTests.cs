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
    }
}
