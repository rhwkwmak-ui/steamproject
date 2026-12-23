using NUnit.Framework;
using UnityEngine;

namespace LivingNation.Tests
{
    public sealed class CrownAtlasTests
    {
        // A power-of-two resize silently shifts every cell in a runtime-sliced sheet.
        [TestCase("Figures", 48, 48, 20, 28)]
        [TestCase("Seats", 192, 192, 4, 4)]
        [TestCase("Homes", 96, 96, 4, 4)]
        [TestCase("Grove", 64, 80, 4, 1)]
        [TestCase("Ember", 128, 128, 4, 1)]
        [TestCase("Icons", 32, 32, 12, 1)]
        [TestCase("Frame", 48, 48, 1, 1)]
        public void ImportPreservesGrid(string id, int width, int height, int columns, int rows)
        {
            var image = Resources.Load<Texture2D>("Crown" + id);
            Assert.IsNotNull(image);
            Assert.AreEqual(width * columns, image.width);
            Assert.AreEqual(height * rows, image.height);
            Assert.AreEqual(FilterMode.Point, image.filterMode);
            Assert.AreEqual(1, image.mipmapCount);
        }
    }
}
