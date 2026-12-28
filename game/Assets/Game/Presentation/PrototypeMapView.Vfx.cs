using System;
using System.Collections.Generic;
using LivingNation.ZeldaDirector;
using UnityEngine;

namespace LivingNation.Presentation
{
    internal sealed partial class PrototypeMapView
    {
        private sealed class CombatBurstFx
        {
            public SpriteRenderer Ring;
            public SpriteRenderer Glow;
            public SpriteRenderer Pillar;
            public Vector3 GroundPos;
            public Color BaseColor;
            public float StartTime;
            public float Duration;
            public float MaxScale;
            public bool ShowPillar;
            public bool Active;
        }

        private const int MaxBurstPool = 28;
        private readonly List<CombatBurstFx> burstPool = new List<CombatBurstFx>(MaxBurstPool);
        private int burstCursor;
        private float lastVfxSimTime;

        // Raised when a combat unit or monster takes damage or receives healing (isoPos, amount, isHeavy, isHeal)
        public Action<Vector3, int, bool, bool> OnCombatFeedback;

        public void SpawnSkillBurst(HeroSkillKind skill, GridCoord cell, float simTime)
        {
            float cx = cell.X + 0.5f;
            float cy = cell.Y + 0.5f;
            switch (skill)
            {
                case HeroSkillKind.RallyBanner:
                    SpawnImpactBurst(cx, cy, new Color(1f, 0.86f, 0.30f, 0.96f), 3.6f, 0.55f, true, simTime);
                    break;
                case HeroSkillKind.TempestSlash:
                    SpawnImpactBurst(cx, cy, new Color(0.45f, 1f, 0.82f, 0.96f), 3.2f, 0.42f, false, simTime);
                    SpawnImpactBurst(cx + 0.3f, cy - 0.2f, new Color(0.92f, 1f, 0.98f, 0.92f), 2.1f, 0.30f, false, simTime);
                    break;
                case HeroSkillKind.RainPrayer:
                    SpawnImpactBurst(cx, cy, new Color(0.32f, 0.78f, 1f, 0.92f), 3.9f, 0.65f, false, simTime);
                    SpawnImpactBurst(cx, cy, new Color(0.70f, 0.94f, 1f, 0.80f), 2.5f, 0.50f, false, simTime);
                    break;
                default: // ThunderSeal
                    SpawnImpactBurst(cx, cy, new Color(0.55f, 0.92f, 1f, 1f), 3.5f, 0.50f, true, simTime);
                    SpawnImpactBurst(cx, cy, new Color(1f, 0.98f, 0.68f, 0.98f), 2.0f, 0.32f, true, simTime);
                    break;
            }
        }

        public void SpawnCelebrationBurst(GridCoord cell, Color color, float simTime)
        {
            SpawnImpactBurst(cell.X + 0.5f, cell.Y + 0.5f, color, 4.2f, 0.72f, true, simTime);
        }

        public void SpawnImpactBurst(float mapX, float mapY, Color color, float maxScale, float duration, bool showPillar, float simTime)
        {
            EnsureDirectorArt();
            if (burstPool.Count < MaxBurstPool)
            {
                var fx = new CombatBurstFx();
                fx.Ring = CreateRenderer("CombatBurstRing_" + burstPool.Count, CrownArt.Mystic(8), color, BarOrder + 6, true);
                fx.Glow = CreateRenderer("CombatBurstGlow_" + burstPool.Count, CrownArt.Mystic(10), color, BarOrder + 5, true);
                fx.Pillar = CreateRenderer("CombatBurstPillar_" + burstPool.Count, CrownArt.Mystic(9), color, BarOrder + 7, true);
                fx.Pillar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fx.Ring.enabled = false;
                fx.Glow.enabled = false;
                fx.Pillar.enabled = false;
                burstPool.Add(fx);
            }

            CombatBurstFx slot = burstPool[burstCursor % burstPool.Count];
            burstCursor = (burstCursor + 1) % MaxBurstPool;
            slot.GroundPos = IsoProjection.MapToGround(mapX, mapY);
            bool spell = maxScale >= 1.4f;   // small hits stay a spark, spells open a rune circle
            Color dream = Color.Lerp(color, new Color(0.82f, 0.74f, 1f, color.a), spell ? 0.32f : 0.12f);
            dream.a = color.a;
            slot.BaseColor = dream;
            slot.StartTime = simTime;
            slot.Duration = Mathf.Max(0.14f, duration) * (spell ? 1.7f : 1f);
            slot.MaxScale = Mathf.Max(0.6f, maxScale);
            slot.ShowPillar = showPillar;
            slot.Active = true;
            slot.Ring.enabled = spell;
            slot.Glow.enabled = true;
            if (spell) ScatterPetals(mapX, mapY, dream, maxScale, simTime);
            slot.Pillar.enabled = showPillar;
        }

        private void UpdateCombatBursts(float simTime)
        {
            lastVfxSimTime = simTime;
            for (int i = 0; i < burstPool.Count; i++)
            {
                CombatBurstFx fx = burstPool[i];
                if (!fx.Active) continue;
                float elapsed = simTime - fx.StartTime;
                if (elapsed < 0f || elapsed >= fx.Duration)
                {
                    fx.Active = false;
                    fx.Ring.enabled = false;
                    fx.Glow.enabled = false;
                    fx.Pillar.enabled = false;
                    continue;
                }

                float t = Mathf.Clamp01(elapsed / fx.Duration);
                float easeOut = 1f - (1f - t) * (1f - t);
                float alpha = (1f - t * t) * fx.BaseColor.a;

                float ringScale = Mathf.Lerp(0.35f, fx.MaxScale, easeOut);
                fx.Ring.transform.localPosition = fx.GroundPos + Vector3.up * 0.06f;
                fx.Ring.transform.localScale = new Vector3(ringScale, ringScale, 1f);
                fx.Ring.color = new Color(fx.BaseColor.r, fx.BaseColor.g, fx.BaseColor.b, alpha);

                float glowScale = Mathf.Lerp(0.55f, fx.MaxScale * 0.85f, easeOut);
                fx.Glow.transform.localPosition = fx.GroundPos + Vector3.up * 0.30f;
                fx.Glow.transform.localScale = new Vector3(glowScale, glowScale, 1f);
                fx.Glow.color = new Color(fx.BaseColor.r, fx.BaseColor.g, fx.BaseColor.b, alpha * 0.65f);

                if (fx.ShowPillar)
                {
                    float width = Mathf.Lerp(1.15f, 0.55f, t);
                    float height = Mathf.Lerp(1.5f, 2.7f, easeOut);
                    fx.Pillar.transform.localPosition = fx.GroundPos;
                    fx.Pillar.transform.localScale = new Vector3(width, height, 1f);
                    fx.Pillar.color = new Color(
                        Mathf.Lerp(1f, fx.BaseColor.r, 0.5f),
                        Mathf.Lerp(1f, fx.BaseColor.g, 0.5f),
                        Mathf.Lerp(1f, fx.BaseColor.b, 0.5f),
                        alpha * 0.85f);
                }
            }
        }
    }
}
