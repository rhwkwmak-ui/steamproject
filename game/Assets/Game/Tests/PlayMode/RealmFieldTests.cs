using System.Collections;
using System.IO;
using LivingNation.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace LivingNation.Tests
{
    public sealed class RealmFieldTests
    {
        private static void Press(Button b)
        {
            Assert.That(b,Is.Not.Null);b.Focus();
            using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=b;b.SendEvent(submit);}
        }
        [UnityTest] public IEnumerator AtlasUsesLiveCourtsAndReturnsToDiplomacy()
        {
            var host=new GameObject("Field visual test");
            try{
                var game=host.AddComponent<PrototypeBootstrap>();yield return null;yield return null;
                Assert.IsTrue(game.Ready);
                Assert.IsTrue(game.World.HasCouncil);
                var root=host.GetComponent<UIDocument>().rootVisualElement;
                var camera=host.GetComponentInChildren<Camera>();
                var old=camera.transform.position;
                var renderer=host.transform.Find("World/지형").GetComponent<MeshRenderer>();
                Assert.IsTrue(renderer.sharedMaterial.shader.isSupported);
                Capture(camera,"city");
                Press(root.Q<Button>("open-atlas"));yield return null;
                Assert.AreEqual(DisplayStyle.Flex,root.Q("realm-atlas").resolvedStyle.display);
                Assert.AreEqual(8,root.Q("realm-atlas").Query<Button>().Where(b=>b.name!=null&&b.name.StartsWith("capital-")).ToList().Count);
                Assert.Greater(Vector3.Distance(old,camera.transform.position),100);
                Press(root.Q<Button>("capital-3"));yield return null;
                Capture(camera,"continent");
                foreach(var b in root.Q("realm-atlas").Query<Button>().ToList())if(b.text=="지도자와 교섭"){Press(b);break;}
                yield return null;
                Assert.AreEqual(old,camera.transform.position);
                Assert.AreEqual(DisplayStyle.Flex,root.Q("politics-modal").resolvedStyle.display);
                Assert.AreEqual(DisplayStyle.None,root.Q("realm-atlas").resolvedStyle.display);
                LogAssert.NoUnexpectedReceived();
            }finally{Object.Destroy(host);}
            yield return null;
        }
        // Optional world-camera evidence without HUD. CI does not write captures by default.
        private static void Capture(Camera camera,string name){
            string destination=System.Environment.GetEnvironmentVariable("FIELD_CAPTURE_DIR");
            if(string.IsNullOrEmpty(destination))return;
            var target=RenderTexture.GetTemporary(1440,810,24);
            var old=camera.targetTexture;var active=RenderTexture.active;Texture2D photo=null;
            try{
                camera.targetTexture=target;camera.Render();RenderTexture.active=target;
                photo=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                photo.ReadPixels(new Rect(0,0,target.width,target.height),0,0);photo.Apply();
                Directory.CreateDirectory(destination);File.WriteAllBytes(Path.Combine(destination,name+".png"),photo.EncodeToPNG());
            }finally{
                camera.targetTexture=old;RenderTexture.active=active;RenderTexture.ReleaseTemporary(target);
                if(photo!=null)Object.Destroy(photo);
            }
        }
    }
}
