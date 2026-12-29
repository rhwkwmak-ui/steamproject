using System.Collections.Generic;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;

namespace LivingNation.Presentation
{
    // Signs of daily life on the player's own buildings: hearth smoke and lit hearthWindows.
    // Both follow real state: homes cook in the morning and evening unless food is rationed,
    // workshops smoke while they produce or train, hearthWindows glow after dark.
    internal sealed partial class PrototypeMapView
    {
        private const int MaxLifeHearths = 14, LifePuffs = 3;
        private const float LifePuffSeconds = 4.2f;
        private readonly List<SpriteRenderer> hearthPuffs = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> hearthWindows = new List<SpriteRenderer>();
        private static readonly Vector2[] CastleWindows = { new Vector2(-.27f, .38f), new Vector2(.31f, .40f), new Vector2(.83f, 1.20f) };
        private Texture2D lifeDotTexture;
        private Sprite lifeDotSprite;

        private Sprite LifeDot()
        {
            if (lifeDotSprite != null) return lifeDotSprite;
            const int size = 32;
            lifeDotTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "LifeSoftDot" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2f - 1f, dy = (y + .5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            lifeDotTexture.SetPixels32(pixels);
            lifeDotTexture.Apply(false, true);
            lifeDotSprite = Sprite.Create(lifeDotTexture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
            return lifeDotSprite;
        }

        private SpriteRenderer LifeMark(List<SpriteRenderer> pool, int index, string name, int order)
        {
            while (pool.Count <= index)
            {
                SpriteRenderer made = CreateRenderer(name + pool.Count, LifeDot(), Color.clear, order, true);
                made.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pool.Add(made);
            }
            return pool[index];
        }

        public void SyncLife(IntegratedWorld world, float simTime)
        {
            int smoke = 0, lit = 0;
            if (world != null && world.HasDirector)
            {
                float hour = world.Player.City.MinuteOfDay / 60f;
                bool hungry = world.Director.Civic.CurrentFamineStage >= FamineStage.Rationing;
                bool cooking = !hungry && ((hour >= 6f && hour < 9f) || (hour >= 17f && hour < 21f));
                bool dark = hour >= 19f || hour < 5.5f;
                IList<Building> buildings = world.Player.City.Buildings;
                for (int i = 0; i < buildings.Count && smoke < MaxLifeHearths; i++)
                {
                    Building b = buildings[i];
                    if (!b.Completed) continue;
                    bool home = b.Def.PopulationCapacity > 0;
                    bool working = b.ProductionProgress > 0 || b.QueuedUnits > 0;
                    if (!home && !working) continue;
                    float half = b.Def.Size * .5f;
                    Vector3 anchor = IsoProjection.MapToWorld(b.Origin.X + half, b.Origin.Y + half);
                    if ((home && cooking) || working)
                    {
                        Vector3 roof = anchor + new Vector3(half * .22f, .45f + half * .55f, 0f);
                        for (int p = 0; p < LifePuffs; p++)
                        {
                            float age = Mathf.Repeat(simTime / LifePuffSeconds + p / (float)LifePuffs + b.Id * .37f, 1f);
                            SpriteRenderer puff = LifeMark(hearthPuffs, smoke * LifePuffs + p, "HearthSmoke_", BarOrder + 1);
                            puff.enabled = true;
                            Vector3 drift = new Vector3(Mathf.Sin(age * 3f + b.Id) * .10f + age * .28f, age * .95f, 0f);
                            IsoProjection.Float(puff.transform, anchor, roof + drift);
                            float scale = Mathf.Lerp(.16f, .52f, age);
                            puff.transform.localScale = new Vector3(scale, scale, 1f);
                            float shade = dark ? .62f : .90f;
                            puff.color = new Color(shade, shade, shade * 1.03f, .34f * Mathf.Sin(age * Mathf.PI));
                        }
                        smoke++;
                    }
                    if (home && dark && lit < MaxLifeHearths)
                    {
                        // A keep gets a few small lights where its windows are, a cottage just one.
                        int windows = b.Def.Size >= 3 ? CastleWindows.Length : 1;
                        for (int w = 0; w < windows && lit < MaxLifeHearths; w++)
                        {
                            SpriteRenderer glow = LifeMark(hearthWindows, lit++, "WindowGlow_", BarOrder);
                            glow.enabled = true;
                            Vector2 at = windows == 1 ? new Vector2(0f, .16f + half * .22f) : CastleWindows[w];
                            IsoProjection.Float(glow.transform, anchor, anchor + new Vector3(at.x, at.y, 0f));
                            float size = windows == 1 ? .80f : .62f;
                            glow.transform.localScale = new Vector3(size, size * .85f, 1f);
                            glow.color = new Color(1f, .78f, .38f, .58f + .07f * Mathf.Sin(simTime * 2.3f + b.Id + w * 1.7f));
                        }
                    }
                }
            }
            for (int i = smoke * LifePuffs; i < hearthPuffs.Count; i++) hearthPuffs[i].enabled = false;
            for (int i = lit; i < hearthWindows.Count; i++) hearthWindows[i].enabled = false;
        }

        // The renderers belong to the view; only the generated art must be released.
        public void DisposeLife()
        {
            if (lifeDotSprite != null) UnityEngine.Object.Destroy(lifeDotSprite);
            if (lifeDotTexture != null) UnityEngine.Object.Destroy(lifeDotTexture);
        }
    }
}
