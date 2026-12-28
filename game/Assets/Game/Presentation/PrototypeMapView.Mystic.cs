using System.Collections.Generic;
using LivingNation.ZeldaDirector;
using UnityEngine;

namespace LivingNation.Presentation
{
    // R28 motion and dream magic: arrows and spell orbs that really fly, blossom and light motes on
    // impact, and dust under walking feet. Presentation only; damage is decided by the simulation.
    // Everything is pooled and driven by simulation time, so pause and speed-up apply here too.
    internal sealed partial class PrototypeMapView
    {
        private const float WalkFramesPerSecond = 12f;
        private const float AttackFramesPerSecond = 15f;
        private const int MaxShots = 40;
        private const int MaxPetals = 120;
        private const int TrailLength = 4;

        private sealed class FlyingShot
        {
            public SpriteRenderer Body;
            public readonly SpriteRenderer[] Trail = new SpriteRenderer[TrailLength];
            public Vector3 From;
            public Vector3 To;
            public Vector2 ToMap;
            public Color Tint;
            public float Start;
            public float Duration;
            public float Arc;
            public float Size;
            public bool Spell;
            public bool Active;
        }

        private sealed class DriftingPetal
        {
            public SpriteRenderer Body;
            public Vector3 Ground;
            public Vector2 Velocity;
            public Color Tint;
            public float Start;
            public float Duration;
            public float Size;
            public float Growth;
            public float Spin;
            public float Gravity;
            public bool Active;
        }

        private readonly List<FlyingShot> shots = new List<FlyingShot>(MaxShots);
        private readonly List<DriftingPetal> petals = new List<DriftingPetal>(MaxPetals);
        private int shotCursor;
        private int petalCursor;
        private int petalSeed;

        private static int AttackFrame(float started, float simTime)
        {
            float elapsed = simTime - started;
            return elapsed >= 0f && elapsed < 8f / AttackFramesPerSecond ? (int)(elapsed * AttackFramesPerSecond) : -1;
        }

        private static int ArrowKind(string raceId)
        {
            return raceId == "elf" ? 1 : raceId == "druid" || raceId == "zerg" ? 2 : 0;
        }

        private static Color ArrowColor(string raceId)
        {
            switch (raceId)
            {
                case "elf": return new Color(0.62f, 1f, 0.95f, 0.8f);
                case "druid": return new Color(0.72f, 1f, 0.55f, 0.8f);
                case "zerg": return new Color(0.80f, 0.62f, 1f, 0.8f);
                default: return new Color(1f, 0.93f, 0.76f, 0.6f);
            }
        }

        // The simulation stores a target id only for squad-versus-squad attacks. Raid monsters and
        // grail heroes are found again by distance, which is how the simulation picks them.
        private static bool TryAttackTarget(DirectorWorldCoordinator dir, CombatUnit unit, int playerFaction, out double x, out double y)
        {
            x = unit.X;
            y = unit.Y;
            if (unit.LastTargetId != 0)
            {
                CombatUnit rival = dir.Tactical.FindUnit(unit.LastTargetId);
                if (rival == null) return false;
                x = rival.X;
                y = rival.Y;
                return true;
            }
            double reach = unit.EffectiveAttackRangeCells + 1.6;
            double best = reach * reach;
            bool found = false;
            if (unit.FactionIndex == playerFaction)
            {
                if (dir.Tribulation == null) return false;
                TribulationMonster monster = dir.Tribulation.FindNearestMonster(unit.X, unit.Y);
                if (monster == null) return false;
                double dx = monster.X - unit.X, dy = monster.Y - unit.Y;
                if (dx * dx + dy * dy > best) return false;
                x = monster.X;
                y = monster.Y;
                return true;
            }
            if (dir.GrailHeroes == null) return false;
            IList<GrailHeroUnit> heroes = dir.GrailHeroes.Heroes;
            for (int i = 0; i < heroes.Count; i++)
            {
                double dx = heroes[i].X - unit.X, dy = heroes[i].Y - unit.Y;
                double distance = dx * dx + dy * dy;
                if (distance > best) continue;
                best = distance;
                x = heroes[i].X;
                y = heroes[i].Y;
                found = true;
            }
            return found;
        }

        private void LaunchShot(float fromX, float fromY, float toX, float toY, int kind, Color tint, float startTime)
        {
            bool spell = kind == 3;
            FlyingShot shot;
            if (shots.Count < MaxShots)
            {
                shot = new FlyingShot();
                int index = shots.Count;
                for (int i = 0; i < TrailLength; i++)
                {
                    shot.Trail[i] = CreateRenderer("ShotTrail_" + index + "_" + i, CrownArt.Mystic(10), Color.white, BarOrder + 7, true);
                    shot.Trail[i].enabled = false;
                }
                shot.Body = CreateRenderer("Shot_" + index, CrownArt.Mystic(0), Color.white, BarOrder + 8, true);
                shot.Body.enabled = false;
                shots.Add(shot);
            }
            else
            {
                shot = shots[shotCursor];
                shotCursor = (shotCursor + 1) % MaxShots;
            }
            float distance = Mathf.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY));
            shot.From = IsoProjection.MapToGround(fromX, fromY) + IsoProjection.Up * (spell ? 0.72f : 0.42f);
            shot.To = IsoProjection.MapToGround(toX, toY) + IsoProjection.Up * 0.36f;
            shot.ToMap = new Vector2(toX, toY);
            shot.Tint = tint;
            shot.Start = startTime;
            shot.Duration = (spell ? 0.30f : 0.16f) + distance * (spell ? 0.055f : 0.040f);
            shot.Arc = spell ? 0.22f + distance * 0.05f : 0.10f + distance * 0.09f;
            shot.Size = spell ? 0.62f : kind == 0 ? 0.52f : 0.60f;
            shot.Spell = spell;
            shot.Body.sprite = CrownArt.Mystic(kind);
            shot.Body.enabled = false;
            shot.Active = true;
        }

        private static Vector3 ShotPoint(FlyingShot shot, float t)
        {
            return Vector3.Lerp(shot.From, shot.To, t) + IsoProjection.Up * (Mathf.Sin(t * Mathf.PI) * shot.Arc);
        }

        private void UpdateMystic(float simTime)
        {
            for (int i = 0; i < shots.Count; i++)
            {
                FlyingShot shot = shots[i];
                if (!shot.Active) continue;
                float t = (simTime - shot.Start) / shot.Duration;
                bool hidden = HideCharactersInMapView || t < 0f;
                if (t >= 1f)
                {
                    shot.Active = false;
                    hidden = true;
                    if (!HideCharactersInMapView)
                    {
                        if (shot.Spell) ScatterPetals(shot.ToMap.x, shot.ToMap.y, shot.Tint, 1.2f, simTime);
                        else SpawnImpactBurst(shot.ToMap.x, shot.ToMap.y, shot.Tint, 0.7f, 0.18f, false, simTime);
                    }
                }
                shot.Body.enabled = !hidden;
                for (int k = 0; k < TrailLength; k++) shot.Trail[k].enabled = false;
                if (hidden) continue;

                Vector3 here = ShotPoint(shot, t);
                Vector3 ahead = ShotPoint(shot, Mathf.Min(1f, t + 0.04f)) - ShotPoint(shot, Mathf.Max(0f, t - 0.04f));
                float angle = shot.Spell
                    ? simTime * 140f
                    : Mathf.Atan2(Vector3.Dot(ahead, IsoProjection.Up), Vector3.Dot(ahead, IsoProjection.Right)) * Mathf.Rad2Deg;
                shot.Body.transform.localPosition = here;
                shot.Body.transform.localRotation = IsoProjection.Billboard * Quaternion.Euler(0f, 0f, angle);
                shot.Body.transform.localScale = Vector3.one * shot.Size * (shot.Spell ? 1f + 0.14f * Mathf.Sin(simTime * 22f) : 1f);
                shot.Body.color = shot.Spell ? Color.Lerp(Color.white, shot.Tint, 0.55f) : Color.white;
                for (int k = 0; k < TrailLength; k++)
                {
                    float past = t - (k + 1) * (shot.Spell ? 0.085f : 0.055f);
                    if (past <= 0f) continue;
                    SpriteRenderer mote = shot.Trail[k];
                    float fade = 1f - (k + 1f) / (TrailLength + 1f);
                    mote.enabled = true;
                    mote.transform.localPosition = ShotPoint(shot, past);
                    mote.transform.localScale = Vector3.one * (shot.Spell ? 0.42f : 0.16f) * (0.5f + 0.5f * fade);
                    mote.color = new Color(shot.Tint.r, shot.Tint.g, shot.Tint.b, shot.Tint.a * fade * 0.8f);
                }
            }

            for (int i = 0; i < petals.Count; i++)
            {
                DriftingPetal petal = petals[i];
                if (!petal.Active) continue;
                float age = simTime - petal.Start;
                if (age < 0f || age >= petal.Duration || HideCharactersInMapView)
                {
                    petal.Active = false;
                    petal.Body.enabled = false;
                    continue;
                }
                float t = age / petal.Duration;
                float right = petal.Velocity.x * age + Mathf.Sin(age * 5f + i) * 0.05f;
                float up = petal.Velocity.y * age - petal.Gravity * age * age;
                petal.Body.transform.localPosition = petal.Ground + IsoProjection.Right * right + IsoProjection.Up * up;
                petal.Body.transform.localRotation = IsoProjection.Billboard * Quaternion.Euler(0f, 0f, petal.Spin * age);
                petal.Body.transform.localScale = Vector3.one * petal.Size * (1f + petal.Growth * t);
                Color tint = petal.Tint;
                tint.a *= t < 0.15f ? t / 0.15f : 1f - (t - 0.15f) / 0.85f;
                petal.Body.color = tint;
            }
        }

        private DriftingPetal NextPetal(int art, int order)
        {
            DriftingPetal petal;
            if (petals.Count < MaxPetals)
            {
                petal = new DriftingPetal();
                petal.Body = CreateRenderer("Petal_" + petals.Count, CrownArt.Mystic(art), Color.white, order, true);
                petals.Add(petal);
            }
            else
            {
                petal = petals[petalCursor];
                petalCursor = (petalCursor + 1) % MaxPetals;
            }
            petal.Body.sprite = CrownArt.Mystic(art);
            petal.Body.sortingOrder = order;
            petal.Body.color = Color.clear;
            petal.Body.enabled = true;
            petal.Active = true;
            petalSeed++;
            return petal;
        }

        // Petals and light motes rise from a spell and fall back slowly.
        private void ScatterPetals(float mapX, float mapY, Color tint, float spread, float simTime)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(4f + spread * 2.4f), 5, 14);
            Vector3 ground = IsoProjection.MapToGround(mapX, mapY) + IsoProjection.Up * 0.22f;
            for (int i = 0; i < count; i++)
            {
                bool light = (i & 1) == 0;
                DriftingPetal petal = NextPetal(light ? 10 : 4 + (i / 2 & 3), BarOrder + 9);
                float angle = i * 2.399f + petalSeed * 0.37f;
                float speed = (0.35f + 0.13f * (petalSeed % 5)) * Mathf.Sqrt(spread);
                petal.Ground = ground;
                petal.Velocity = new Vector2(Mathf.Cos(angle) * speed, 0.45f + Mathf.Abs(Mathf.Sin(angle)) * speed);
                petal.Tint = light ? new Color(tint.r, tint.g, tint.b, 0.95f) : new Color(1f, 0.92f, 0.98f, 0.92f);
                petal.Start = simTime;
                petal.Duration = 0.75f + 0.11f * (petalSeed % 4);
                petal.Size = light ? 0.20f : 0.13f;
                petal.Growth = light ? -0.4f : 0f;
                petal.Spin = light ? 0f : (petalSeed & 1) == 0 ? 160f : -190f;
                petal.Gravity = light ? 0.05f : 0.42f;
            }
        }

        // One small puff each time a foot lands (two per eight-frame walk cycle).
        private void StepDust(ref int lastStep, int walkFrame, float mapX, float mapY, float simTime)
        {
            int step = walkFrame >> 2;
            if (step == lastStep) return;
            lastStep = step;
            if (HideCharactersInMapView) return;
            DriftingPetal puff = NextPetal(11, IsoProjection.SortOrder(IsoProjection.MapToWorld(mapX, mapY).y, 1));
            puff.Ground = IsoProjection.MapToGround(mapX, mapY) + IsoProjection.Up * 0.05f;
            puff.Velocity = new Vector2((step & 1) == 0 ? 0.10f : -0.10f, 0.12f);
            puff.Tint = new Color(0.96f, 0.90f, 0.80f, 0.42f);
            puff.Start = simTime;
            puff.Duration = 0.42f;
            puff.Size = 0.17f;
            puff.Growth = 1.1f;
            puff.Spin = 0f;
            puff.Gravity = 0f;
        }

        private void CastHeroMagic(string archetypeId, bool healing, float fromX, float fromY, float toX, float toY, float simTime)
        {
            Color tint;
            int kind = 3;
            float bloom = 1.45f;
            bool column = false;
            switch (archetypeId)
            {
                case "moon_archer": tint = new Color(0.72f, 0.80f, 1f, 0.9f); kind = 1; break;
                case "storm_sage": tint = new Color(0.56f, 0.82f, 1f, 0.95f); bloom = 2.4f; column = true; break;
                case "tide_keeper": tint = new Color(0.48f, 0.98f, 0.94f, 0.95f); bloom = 2.2f; break;
                case "holy_judge": tint = new Color(1f, 0.92f, 0.68f, 0.95f); column = true; break;
                case "ancient_wyrm": tint = new Color(1f, 0.58f, 0.62f, 0.95f); bloom = 2.4f; column = true; break;
                case "thunder_dragoon": tint = new Color(0.78f, 0.74f, 1f, 0.95f); kind = 1; break;
                case "earth_titan": tint = new Color(1f, 0.84f, 0.52f, 0.95f); kind = -1; bloom = 1.8f; break;
                case "shadow_blade": tint = new Color(0.86f, 0.52f, 1f, 0.95f); kind = -1; break;
                default: tint = new Color(1f, 0.76f, 0.58f, 0.95f); kind = -1; break;
            }
            if (healing) tint = new Color(0.60f, 1f, 0.80f, 0.95f);
            if (kind >= 0) LaunchShot(fromX, fromY, toX, toY, kind, tint, simTime + 0.20f);
            SpawnImpactBurst(toX, toY, tint, bloom, 0.40f, column, simTime);
        }
    }
}
