using System;
using System.Collections.Generic;

namespace LivingNation.ZeldaDirector
{
    public struct ActiveChemistryCell
    {
        public GridCoord Cell;
        public CellElementFlags Flags;

        public ActiveChemistryCell(GridCoord cell, CellElementFlags flags)
        {
            Cell = cell;
            Flags = flags;
        }
    }

    [Serializable]
    public sealed class ChemistryCellSnapshot
    {
        public int Index;
        public int Flags;
        public double WetSeconds;
        public double BurnSeconds;
        public double SteamSeconds;
        public double ShockSeconds;
        public double ManaSeconds;
        public double LightSeconds;
    }

    [Serializable]
    public sealed class ChemistrySnapshot
    {
        public int Width;
        public int Height;
        public int Weather;
        public int Phase;
        public double WeatherRemainingSeconds;
        public double AmbientPulseAccumulator;
        public bool[] Flammable;
        public ChemistryCellSnapshot[] ActiveCells;
    }

    public sealed class WorldChemistrySystem
    {
        public readonly int Width;
        public readonly int Height;
        private readonly DirectorRules rules;

        private readonly CellElementFlags[] flags;
        private readonly bool[] flammable;
        private readonly double[] wetSeconds;
        private readonly double[] burnSeconds;
        private readonly double[] steamSeconds;
        private readonly double[] shockSeconds;
        private readonly double[] manaSeconds;
        private readonly double[] lightSeconds;

        private readonly int[] bfsQueue;
        private readonly int[] bfsStamp;
        private int currentStamp;

        public WeatherKind CurrentWeather { get; private set; }
        public TimeOfDayPhase CurrentPhase { get; private set; }
        public double WeatherRemainingSeconds { get; private set; }
        private double ambientPulseAccumulator;

        public WorldChemistrySystem(int width, int height, DirectorRules rules)
        {
            if (width <= 0 || height <= 0 || width > 512 || height > 512)
                throw new ArgumentException("Chemistry grid dimensions must be 1..512.");
            if (rules == null) throw new ArgumentNullException("rules");

            Width = width;
            Height = height;
            this.rules = rules;

            int count = width * height;
            flags = new CellElementFlags[count];
            flammable = new bool[count];
            wetSeconds = new double[count];
            burnSeconds = new double[count];
            steamSeconds = new double[count];
            shockSeconds = new double[count];
            manaSeconds = new double[count];
            lightSeconds = new double[count];
            bfsQueue = new int[count];
            bfsStamp = new int[count];

            CurrentWeather = WeatherKind.Clear;
            CurrentPhase = TimeOfDayPhase.Day;
            WeatherRemainingSeconds = rules.WeatherMinSeconds;
        }

        public bool InBounds(GridCoord cell)
        {
            return cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;
        }

        private int Index(GridCoord cell)
        {
            return cell.Y * Width + cell.X;
        }

        public void SetFlammable(GridCoord cell, bool value)
        {
            if (InBounds(cell)) flammable[Index(cell)] = value;
        }

        public bool IsFlammable(GridCoord cell)
        {
            return InBounds(cell) && flammable[Index(cell)];
        }

        public CellElementFlags FlagsAt(GridCoord cell)
        {
            return InBounds(cell) ? flags[Index(cell)] : CellElementFlags.None;
        }

        public void CollectActiveCells(List<ActiveChemistryCell> into)
        {
            if (into == null) return;
            into.Clear();
            for (int i = 0; i < flags.Length; i++)
            {
                if (flags[i] == CellElementFlags.None) continue;
                into.Add(new ActiveChemistryCell(new GridCoord(i % Width, i / Width), flags[i]));
            }
        }

        public void ForceWeather(WeatherKind weather, double durationSeconds, List<DirectorEvent> events, long tick)
        {
            if (!DirectorValidation.IsFinitePositive(durationSeconds))
                throw new ArgumentException("Weather duration must be positive.");
            CurrentWeather = weather;
            WeatherRemainingSeconds = durationSeconds;
            if (events != null)
            {
                events.Add(new DirectorEvent(tick, DirectorEventKind.WeatherChanged, 0, new GridCoord(0, 0), (int)weather,
                    "기후 변화: " + WeatherLabel(weather)));
            }
        }

        public static TimeOfDayPhase PhaseFromHour(double hourOfDay)
        {
            double h = hourOfDay % 24.0;
            if (h < 0) h += 24.0;
            if (h >= 5.0 && h < 8.0) return TimeOfDayPhase.Dawn;
            if (h >= 8.0 && h < 17.0) return TimeOfDayPhase.Day;
            if (h >= 17.0 && h < 20.0) return TimeOfDayPhase.Dusk;
            return TimeOfDayPhase.Night;
        }

        public static string PhaseShortLabel(TimeOfDayPhase phase)
        {
            switch (phase)
            {
                case TimeOfDayPhase.Dawn: return "새벽";
                case TimeOfDayPhase.Dusk: return "황혼";
                case TimeOfDayPhase.Night: return "밤";
                default: return "낮";
            }
        }

        public static string WeatherShortLabel(WeatherKind weather)
        {
            switch (weather)
            {
                case WeatherKind.Rain: return "단비";
                case WeatherKind.DryWind: return "건조풍";
                case WeatherKind.Mist: return "안개";
                case WeatherKind.ManaTide: return "마나 조류";
                default: return "맑음";
            }
        }

        public static string WeatherLabel(WeatherKind weather)
        {
            switch (weather)
            {
                case WeatherKind.Rain: return "단비 (수분 공급 · 화재 진화)";
                case WeatherKind.DryWind: return "건조풍 (화염 확산 주의 · 시야 청명)";
                case WeatherKind.Mist: return "짙은 안개 (원거리 시야·명중 감소)";
                case WeatherKind.ManaTide: return "마나 조류 (마법·고대 유적 공명)";
                default: return "맑음";
            }
        }

        public int ApplyStimulus(GridCoord center, int radius, ElementStimulus stimulus, List<DirectorEvent> events, long tick)
        {
            if (!InBounds(center) || radius < 0) return 0;
            int affected = 0;
            int rSq = radius * radius;
            int minX = Math.Max(0, center.X - radius);
            int maxX = Math.Min(Width - 1, center.X + radius);
            int minY = Math.Max(0, center.Y - radius);
            int maxY = Math.Min(Height - 1, center.Y + radius);

            if (stimulus == ElementStimulus.Lightning)
            {
                return ApplyLightningWithWetConduction(center, radius, events, tick);
            }

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int dx = x - center.X;
                    int dy = y - center.Y;
                    if (dx * dx + dy * dy > rSq) continue;
                    GridCoord cell = new GridCoord(x, y);
                    if (ApplyCellStimulus(cell, stimulus, events, tick)) affected++;
                }
            }
            return affected;
        }

        private bool ApplyCellStimulus(GridCoord cell, ElementStimulus stimulus, List<DirectorEvent> events, long tick)
        {
            int idx = Index(cell);
            CellElementFlags cur = flags[idx];

            switch (stimulus)
            {
                case ElementStimulus.Fire:
                    if ((cur & CellElementFlags.Wet) != 0)
                    {
                        wetSeconds[idx] = 0;
                        cur &= ~CellElementFlags.Wet;
                        cur |= CellElementFlags.Steam;
                        steamSeconds[idx] = Math.Max(steamSeconds[idx], 8.0);
                        flags[idx] = cur;
                        EmitReaction(events, tick, cell, "수분 증발 · 증기 장막 생성");
                        return true;
                    }
                    if (CurrentWeather == WeatherKind.Rain)
                    {
                        cur |= CellElementFlags.Steam;
                        steamSeconds[idx] = Math.Max(steamSeconds[idx], 5.0);
                        flags[idx] = cur;
                        return true;
                    }
                    cur |= CellElementFlags.Burning;
                    burnSeconds[idx] = Math.Max(burnSeconds[idx], flammable[idx] ? 14.0 : 6.0);
                    flags[idx] = cur;
                    return true;

                case ElementStimulus.Water:
                    if ((cur & CellElementFlags.Burning) != 0)
                    {
                        burnSeconds[idx] = 0;
                        cur &= ~CellElementFlags.Burning;
                        cur |= CellElementFlags.Steam | CellElementFlags.Wet;
                        steamSeconds[idx] = Math.Max(steamSeconds[idx], 10.0);
                        wetSeconds[idx] = Math.Max(wetSeconds[idx], 18.0);
                        flags[idx] = cur;
                        EmitReaction(events, tick, cell, "화재 진화 · 수증기 확산");
                        return true;
                    }
                    cur |= CellElementFlags.Wet;
                    wetSeconds[idx] = Math.Max(wetSeconds[idx], 22.0);
                    flags[idx] = cur;
                    return true;

                case ElementStimulus.Wind:
                    bool changed = false;
                    if ((cur & CellElementFlags.Steam) != 0)
                    {
                        steamSeconds[idx] = 0;
                        cur &= ~CellElementFlags.Steam;
                        changed = true;
                    }
                    if ((cur & CellElementFlags.Wet) != 0)
                    {
                        wetSeconds[idx] = Math.Max(0.0, wetSeconds[idx] - 8.0);
                        if (wetSeconds[idx] <= 0.0) cur &= ~CellElementFlags.Wet;
                        changed = true;
                    }
                    if ((cur & CellElementFlags.Burning) != 0)
                    {
                        TrySpreadFire(cell, new GridCoord(cell.X + 1, cell.Y), events, tick);
                        TrySpreadFire(cell, new GridCoord(cell.X, cell.Y + 1), events, tick);
                        changed = true;
                    }
                    flags[idx] = cur;
                    return changed;

                case ElementStimulus.Mana:
                    cur |= CellElementFlags.ManaCharged;
                    manaSeconds[idx] = Math.Max(manaSeconds[idx], 25.0);
                    flags[idx] = cur;
                    return true;

                case ElementStimulus.SanctuaryLight:
                    cur |= CellElementFlags.SanctuaryLit;
                    lightSeconds[idx] = Math.Max(lightSeconds[idx], 30.0);
                    flags[idx] = cur;
                    return true;
            }
            return false;
        }

        private int ApplyLightningWithWetConduction(GridCoord center, int radius, List<DirectorEvent> events, long tick)
        {
            currentStamp++;
            if (currentStamp == int.MaxValue)
            {
                Array.Clear(bfsStamp, 0, bfsStamp.Length);
                currentStamp = 1;
            }

            int head = 0;
            int tail = 0;
            int shockedCount = 0;
            int rSq = radius * radius;

            for (int y = Math.Max(0, center.Y - radius); y <= Math.Min(Height - 1, center.Y + radius); y++)
            {
                for (int x = Math.Max(0, center.X - radius); x <= Math.Min(Width - 1, center.X + radius); x++)
                {
                    int dx = x - center.X;
                    int dy = y - center.Y;
                    if (dx * dx + dy * dy > rSq) continue;
                    int idx = y * Width + x;
                    flags[idx] |= CellElementFlags.Shocked;
                    shockSeconds[idx] = Math.Max(shockSeconds[idx], 3.5);
                    shockedCount++;
                    if ((flags[idx] & CellElementFlags.Wet) != 0 && bfsStamp[idx] != currentStamp)
                    {
                        bfsStamp[idx] = currentStamp;
                        bfsQueue[tail++] = idx;
                    }
                }
            }

            bool conducted = false;
            while (head < tail && shockedCount < rules.MaxShockChainCells)
            {
                int cur = bfsQueue[head++];
                int cx = cur % Width;
                int cy = cur / Width;
                for (int d = 0; d < 4 && shockedCount < rules.MaxShockChainCells; d++)
                {
                    int nx = cx + (d == 0 ? -1 : d == 1 ? 1 : 0);
                    int ny = cy + (d == 2 ? -1 : d == 3 ? 1 : 0);
                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;
                    int next = ny * Width + nx;
                    if (bfsStamp[next] == currentStamp) continue;
                    if ((flags[next] & CellElementFlags.Wet) == 0) continue;

                    bfsStamp[next] = currentStamp;
                    flags[next] |= CellElementFlags.Shocked;
                    shockSeconds[next] = Math.Max(shockSeconds[next], 3.5);
                    bfsQueue[tail++] = next;
                    shockedCount++;
                    conducted = true;
                }
            }

            if (conducted)
            {
                EmitReaction(events, tick, center, "습윤 연쇄 감전 폭발 (" + shockedCount + "칸 전도)");
            }
            return shockedCount;
        }

        private void TrySpreadFire(GridCoord source, GridCoord target, List<DirectorEvent> events, long tick)
        {
            if (!InBounds(target)) return;
            int idx = Index(target);
            if (!flammable[idx]) return;
            if ((flags[idx] & (CellElementFlags.Wet | CellElementFlags.Burning)) != 0) return;
            flags[idx] |= CellElementFlags.Burning;
            burnSeconds[idx] = 10.0;
            EmitReaction(events, tick, target, "바람을 타고 화염 번짐 (" + source + " -> " + target + ")");
        }

        private static void EmitReaction(List<DirectorEvent> events, long tick, GridCoord cell, string text)
        {
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.ElementReaction, 0, cell, 0, text));
        }

        public void Update(double dt, double hourOfDay, DeterministicRng rng, List<DirectorEvent> events, long tick)
        {
            if (dt <= 0.0) return;
            CurrentPhase = PhaseFromHour(hourOfDay);

            WeatherRemainingSeconds -= dt;
            if (WeatherRemainingSeconds <= 0.0)
            {
                WeatherKind next = PickNextWeather(rng);
                double span = rules.WeatherMinSeconds + rng.NextDouble() * (rules.WeatherMaxSeconds - rules.WeatherMinSeconds);
                ForceWeather(next, span, events, tick);
            }

            double wetDecay = CurrentWeather == WeatherKind.DryWind ? dt * 2.0 : (CurrentWeather == WeatherKind.Rain ? 0.0 : dt);
            int total = flags.Length;
            for (int i = 0; i < total; i++)
            {
                CellElementFlags f = flags[i];
                if (f == CellElementFlags.None) continue;

                if ((f & CellElementFlags.Wet) != 0 && wetDecay > 0.0)
                {
                    wetSeconds[i] -= wetDecay;
                    if (wetSeconds[i] <= 0.0) { wetSeconds[i] = 0.0; f &= ~CellElementFlags.Wet; }
                }
                if ((f & CellElementFlags.Burning) != 0)
                {
                    if (CurrentWeather == WeatherKind.Rain)
                    {
                        burnSeconds[i] = 0.0;
                        f &= ~CellElementFlags.Burning;
                        f |= CellElementFlags.Wet | CellElementFlags.Steam;
                        wetSeconds[i] = Math.Max(wetSeconds[i], 15.0);
                        steamSeconds[i] = Math.Max(steamSeconds[i], 5.0);
                    }
                    else
                    {
                        burnSeconds[i] -= dt;
                        if (burnSeconds[i] <= 0.0) { burnSeconds[i] = 0.0; f &= ~CellElementFlags.Burning; }
                    }
                }
                if ((f & CellElementFlags.Steam) != 0)
                {
                    steamSeconds[i] -= CurrentWeather == WeatherKind.DryWind ? dt * 2.5 : dt;
                    if (steamSeconds[i] <= 0.0) { steamSeconds[i] = 0.0; f &= ~CellElementFlags.Steam; }
                }
                if ((f & CellElementFlags.Shocked) != 0)
                {
                    shockSeconds[i] -= dt;
                    if (shockSeconds[i] <= 0.0) { shockSeconds[i] = 0.0; f &= ~CellElementFlags.Shocked; }
                }
                if ((f & CellElementFlags.ManaCharged) != 0)
                {
                    manaSeconds[i] -= CurrentWeather == WeatherKind.ManaTide ? dt * 0.35 : dt;
                    if (manaSeconds[i] <= 0.0) { manaSeconds[i] = 0.0; f &= ~CellElementFlags.ManaCharged; }
                }
                if ((f & CellElementFlags.SanctuaryLit) != 0)
                {
                    lightSeconds[i] -= dt;
                    if (lightSeconds[i] <= 0.0) { lightSeconds[i] = 0.0; f &= ~CellElementFlags.SanctuaryLit; }
                }
                flags[i] = f;
            }

            ambientPulseAccumulator += dt;
            if (ambientPulseAccumulator >= 2.0)
            {
                ambientPulseAccumulator -= 2.0;
                ApplyAmbientWeatherPulse(rng, events, tick);
            }
        }

        private void ApplyAmbientWeatherPulse(DeterministicRng rng, List<DirectorEvent> events, long tick)
        {
            int samples = Math.Max(2, (Width * Height) / 128);
            if (CurrentWeather == WeatherKind.Rain)
            {
                for (int i = 0; i < samples; i++)
                {
                    GridCoord cell = new GridCoord(rng.NextInt(0, Width), rng.NextInt(0, Height));
                    ApplyCellStimulus(cell, ElementStimulus.Water, events, tick);
                }
            }
            else if (CurrentWeather == WeatherKind.ManaTide)
            {
                for (int i = 0; i < samples / 2 + 1; i++)
                {
                    GridCoord cell = new GridCoord(rng.NextInt(0, Width), rng.NextInt(0, Height));
                    ApplyCellStimulus(cell, ElementStimulus.Mana, null, tick);
                }
            }
            else if (CurrentWeather == WeatherKind.DryWind)
            {
                for (int i = 0; i < flags.Length; i++)
                {
                    if ((flags[i] & CellElementFlags.Burning) != 0 && rng.NextDouble() < 0.25)
                    {
                        GridCoord src = new GridCoord(i % Width, i / Width);
                        TrySpreadFire(src, new GridCoord(src.X + 1, src.Y), events, tick);
                    }
                }
            }
        }

        private WeatherKind PickNextWeather(DeterministicRng rng)
        {
            int roll = rng.NextInt(0, 100);
            if (roll < 38) return WeatherKind.Clear;
            if (roll < 62) return WeatherKind.Rain;
            if (roll < 78) return WeatherKind.DryWind;
            if (roll < 90) return WeatherKind.Mist;
            return WeatherKind.ManaTide;
        }

        public double GetCropYieldMultiplier(GridCoord origin, int size)
        {
            bool anyWet = CurrentWeather == WeatherKind.Rain;
            bool anyBurning = false;
            bool anyMana = CurrentWeather == WeatherKind.ManaTide;

            for (int y = origin.Y; y < origin.Y + Math.Max(1, size); y++)
            {
                for (int x = origin.X; x < origin.X + Math.Max(1, size); x++)
                {
                    GridCoord c = new GridCoord(x, y);
                    if (!InBounds(c)) continue;
                    CellElementFlags f = flags[Index(c)];
                    if ((f & CellElementFlags.Wet) != 0) anyWet = true;
                    if ((f & CellElementFlags.Burning) != 0) anyBurning = true;
                    if ((f & CellElementFlags.ManaCharged) != 0) anyMana = true;
                }
            }

            if (anyBurning) return 0.50;
            double mult = 1.0;
            if (anyWet) mult += 0.20;
            else if (CurrentWeather == WeatherKind.DryWind) mult -= 0.10;
            if (anyMana) mult += 0.15;
            return Math.Max(0.40, Math.Min(1.60, mult));
        }

        public double GetVisionMultiplier(GridCoord cell)
        {
            CellElementFlags f = FlagsAt(cell);
            if ((f & CellElementFlags.SanctuaryLit) != 0) return 1.05;
            double mult = 1.0;
            if (CurrentPhase == TimeOfDayPhase.Night) mult *= 0.72;
            if (CurrentWeather == WeatherKind.Mist || (f & CellElementFlags.Steam) != 0) mult *= 0.70;
            if (CurrentWeather == WeatherKind.DryWind) mult *= 1.08;
            return Math.Max(0.45, Math.Min(1.20, mult));
        }

        public double GetRangedAccuracyMultiplier(GridCoord targetCell)
        {
            CellElementFlags f = FlagsAt(targetCell);
            if ((f & CellElementFlags.Steam) != 0) return 0.60;
            if (CurrentWeather == WeatherKind.Mist) return 0.75;
            return 1.0;
        }

        public double GetMoveSpeedMultiplier(GridCoord cell)
        {
            CellElementFlags f = FlagsAt(cell);
            if ((f & CellElementFlags.Shocked) != 0) return 0.45;
            if (CurrentWeather == WeatherKind.Rain || (f & CellElementFlags.Wet) != 0) return 0.90;
            if (CurrentWeather == WeatherKind.DryWind) return 1.06;
            return 1.0;
        }

        public ChemistrySnapshot Capture()
        {
            var active = new List<ChemistryCellSnapshot>();
            for (int i = 0; i < flags.Length; i++)
            {
                if (flags[i] == CellElementFlags.None) continue;
                active.Add(new ChemistryCellSnapshot
                {
                    Index = i,
                    Flags = (int)flags[i],
                    WetSeconds = wetSeconds[i],
                    BurnSeconds = burnSeconds[i],
                    SteamSeconds = steamSeconds[i],
                    ShockSeconds = shockSeconds[i],
                    ManaSeconds = manaSeconds[i],
                    LightSeconds = lightSeconds[i]
                });
            }

            return new ChemistrySnapshot
            {
                Width = Width,
                Height = Height,
                Weather = (int)CurrentWeather,
                Phase = (int)CurrentPhase,
                WeatherRemainingSeconds = WeatherRemainingSeconds,
                AmbientPulseAccumulator = ambientPulseAccumulator,
                Flammable = (bool[])flammable.Clone(),
                ActiveCells = active.ToArray()
            };
        }

        public void Restore(ChemistrySnapshot save)
        {
            if (save == null || save.Width != Width || save.Height != Height)
                throw new ArgumentException("Invalid chemistry snapshot dimensions.");
            if (!Enum.IsDefined(typeof(WeatherKind), save.Weather) ||
                !Enum.IsDefined(typeof(TimeOfDayPhase), save.Phase) ||
                !DirectorValidation.IsFinitePositive(save.WeatherRemainingSeconds) ||
                !DirectorValidation.IsFiniteNonNegative(save.AmbientPulseAccumulator))
                throw new ArgumentException("Invalid chemistry weather/timer state.");
            if (save.Flammable == null || save.Flammable.Length != flammable.Length || save.ActiveCells == null)
                throw new ArgumentException("Invalid chemistry arrays.");

            Array.Clear(flags, 0, flags.Length);
            Array.Clear(wetSeconds, 0, wetSeconds.Length);
            Array.Clear(burnSeconds, 0, burnSeconds.Length);
            Array.Clear(steamSeconds, 0, steamSeconds.Length);
            Array.Clear(shockSeconds, 0, shockSeconds.Length);
            Array.Clear(manaSeconds, 0, manaSeconds.Length);
            Array.Clear(lightSeconds, 0, lightSeconds.Length);

            for (int i = 0; i < save.ActiveCells.Length; i++)
            {
                ChemistryCellSnapshot c = save.ActiveCells[i];
                if (c == null || c.Index < 0 || c.Index >= flags.Length ||
                    !DirectorValidation.IsFiniteNonNegative(c.WetSeconds) ||
                    !DirectorValidation.IsFiniteNonNegative(c.BurnSeconds) ||
                    !DirectorValidation.IsFiniteNonNegative(c.SteamSeconds) ||
                    !DirectorValidation.IsFiniteNonNegative(c.ShockSeconds) ||
                    !DirectorValidation.IsFiniteNonNegative(c.ManaSeconds) ||
                    !DirectorValidation.IsFiniteNonNegative(c.LightSeconds))
                {
                    throw new ArgumentException("Invalid saved chemistry cell.");
                }
                flags[c.Index] = (CellElementFlags)c.Flags;
                wetSeconds[c.Index] = c.WetSeconds;
                burnSeconds[c.Index] = c.BurnSeconds;
                steamSeconds[c.Index] = c.SteamSeconds;
                shockSeconds[c.Index] = c.ShockSeconds;
                manaSeconds[c.Index] = c.ManaSeconds;
                lightSeconds[c.Index] = c.LightSeconds;
            }

            Array.Copy(save.Flammable, flammable, flammable.Length);
            CurrentWeather = (WeatherKind)save.Weather;
            CurrentPhase = (TimeOfDayPhase)save.Phase;
            WeatherRemainingSeconds = save.WeatherRemainingSeconds;
            ambientPulseAccumulator = save.AmbientPulseAccumulator;
        }
    }
}
