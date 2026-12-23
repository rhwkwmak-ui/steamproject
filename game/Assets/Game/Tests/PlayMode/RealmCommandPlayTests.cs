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
