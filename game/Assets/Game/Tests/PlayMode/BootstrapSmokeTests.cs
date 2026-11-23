using System.Collections;
using LivingNation.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace LivingNation.Tests
{
    public sealed class BootstrapSmokeTests
    {
        [UnityTest]
        public IEnumerator BootstrapCreatesCameraAndAttachedWorldInput()
        {
            var host = new GameObject("BootstrapSmokeTest");
            try
            {
                var bootstrap = host.AddComponent<PrototypeBootstrap>();
                yield return null;
                yield return null;
                Assert.That(bootstrap.enabled, Is.True, "Initialization logged an error or disabled itself.");
                Assert.That(host.GetComponentsInChildren<Camera>().Length, Is.EqualTo(1));
                var document = host.GetComponent<UIDocument>();
                Assert.That(document, Is.Not.Null);
                Assert.That(document.panelSettings, Is.Not.Null);
                var surface = document.rootVisualElement.Q("world-input");
                Assert.That(surface, Is.Not.Null);
                Assert.That(surface.panel, Is.Not.Null, "Runtime panel was not attached.");
                Assert.That(document.rootVisualElement.Query<Button>().ToList().Count, Is.GreaterThanOrEqualTo(3));
                LogAssert.NoUnexpectedReceived();
            }
            finally { Object.Destroy(host); }
            yield return null;
            LogAssert.NoUnexpectedReceived();
        }
    }
}
