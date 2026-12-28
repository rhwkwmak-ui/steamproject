using LivingNation.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace LivingNation.Tests
{
    public sealed class CrownAtlasTests
    {
        // A power-of-two resize silently shifts every cell in a runtime-sliced sheet.
        [TestCase("CrownFigures", 96, 96, 20, 28)]
        [TestCase("CrownSeats", 384, 384, 4, 4)]
        [TestCase("CrownHomes", 192, 192, 4, 4)]
        [TestCase("CrownGrove", 128, 160, 4, 1)]
        [TestCase("CrownEmber", 256, 256, 4, 1)]
        [TestCase("CrownIcons", 64, 64, 12, 1)]
        [TestCase("CrownHeroes", 96, 96, 20, 9)]
        [TestCase("CrownPeaks", 144, 152, 4, 1)]
        [TestCase("CrownFrame", 48, 48, 1, 1)]
        [TestCase("DioramaKit", 128, 128, 8, 4)]
        [TestCase("RealmActors", 48, 64, 20, 56)]
        [TestCase("RealmHeroes", 48, 64, 20, 18)]
        [TestCase("RealmDragon", 160, 128, 4, 1)]
        public void ImportPreservesGrid(string resourceName, int width, int height, int columns, int rows)
        {
            var image = Resources.Load<Texture2D>(resourceName);
            Assert.IsNotNull(image, "Missing Resources texture: " + resourceName);
            Assert.AreEqual(width * columns, image.width, resourceName + " width mismatch");
            Assert.AreEqual(height * rows, image.height, resourceName + " height mismatch");
            Assert.AreEqual(FilterMode.Point, image.filterMode, resourceName + " must use Point filter");
            Assert.AreEqual(1, image.mipmapCount, resourceName + " must disable mipmaps");
        }

        [Test]
        public void DioramaKitLoads3DModelsAndEldenLandmarks()
        {
            using (var kit = new DioramaKit())
            {
                Assert.IsTrue(kit.Available, "DioramaKit binary/atlas/shader must load from Resources.");
                Assert.GreaterOrEqual(kit.ModelCount, 68, "Expected 63 base models + 5 Elden Ring landmarks.");
                Assert.IsNotNull(kit.GetMesh("seat0_3"));
                Assert.IsNotNull(kit.GetMesh("seat1_3"));
                Assert.IsNotNull(kit.GetMesh("seat2_3"));
                Assert.IsNotNull(kit.GetMesh("seat3_3"));
                Assert.IsNotNull(kit.GetMesh("grace_shrine"));
                Assert.IsNotNull(kit.GetMesh("ruin_arch"));
                Assert.IsNotNull(kit.GetMesh("gold_vein"));
                Assert.IsNotNull(kit.GetMesh("stone_bridge"));
                Assert.IsNotNull(kit.GetMesh("brazier"));
            }
        }
    }
}
