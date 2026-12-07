using UnityEngine;

namespace LivingNation.Presentation
{
    // Materials for diorama sprites (R03). Returns null when a shader is missing or unsupported,
    // in which case SpriteRenderer keeps Unity's default sprite material.
    internal static class SpriteMaterials
    {
        // Standing pixel sprites: lit by the sun/ambient and casting shadows on the terrain.
        public static Material Stand() { return Create("PixelSpriteLit"); }

        // Shadow-only stand-ins (alpha test queue; transparent materials never cast shadows).
        public static Material Shadow() { return Create("SpriteShadow"); }

        // Ground marks: drawn over terrain depth (sorting order still applies).
        public static Material Overlay() { return Create("OverlaySprite"); }

        private static Material Create(string shaderName)
        {
            Shader shader = Resources.Load<Shader>(shaderName);
            return shader != null && shader.isSupported ? new Material(shader) : null;
        }
    }
}
