using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.ZeldaDirector
{
    public sealed class TribulationMonster
    {
        public readonly int Id;
        public string Name { get; internal set; }
        public bool IsBoss { get; internal set; }
        public int Hp { get; internal set; }
        public int MaxHp { get; internal set; }
        public int Attack { get; internal set; }
        public int Defense { get; internal set; }
        public double MoveSpeed { get; internal set; }
        public double AttackCooldown { get; internal set; }
        public double X { get; internal set; }
        public double Y { get; internal set; }
        public double PreviousX { get; internal set; }
        public double PreviousY { get; internal set; }

        internal TribulationMonster(int id, string name, bool isBoss, int maxHp, int attack, int defense, double speed, double x, double y)
        {
            Id = id;
            Name = name;
            IsBoss = isBoss;
            MaxHp = Hp = Math.Max(1, maxHp);
            Attack = Math.Max(1, attack);
            Defense = Math.Max(0, defense);
            MoveSpeed = Math.Max(0.4, speed);
            X = PreviousX = x;
            Y = PreviousY = y;
        }
    }

    [Serializable]
    public sealed class TribulationMonsterSnapshot
    {
        public int Id;
        public string Name;
        public bool IsBoss;
        public int Hp;
        public int MaxHp;
        public int Attack;
        public int Defense;
        public double MoveSpeed;
        public double Cooldown;
        public double X;
        public double Y;
    }

    [Serializable]
    public sealed class TribulationSnapshot
    {
        public int Stage;
        public int HighestClearedStage;
        public bool IsWaveActive;
        public double CountdownSeconds;
        public int NextMonsterId;
        public bool Fallen;
        public double Volley;
        public int KeepDamage;
        public int LastKeepDamage;
        public bool HasReport;
        public int TotalMonstersDefeated;
        public int ActiveMutator;
        public TribulationMonsterSnapshot[] Monsters;
    }

    // "고난의 시기 (Time of Trials)" periodic external monster invasion system.
    // Even if the player stays idle, stronger waves arrive each Stage; defeating a wave pays big rewards.
    public sealed class TribulationWaveSystem
    {
        public const double FirstCountdownSeconds = 45.0;
        public const double RepeatCountdownSeconds = 180.0;

        private readonly List<TribulationMonster> monsters = new List<TribulationMonster>();
        private readonly ReadOnlyCollection<TribulationMonster> monstersView;
        private readonly TerrainNavigator navigator = new TerrainNavigator();
        private int nextMonsterId = 1;
        private double mutatorRegenAccum;
        private double keepMendAccum;

        internal KingdomProgressionSystem Progression;
        internal string PlayerRaceId = "human";

        public void UseCityNavigation(LivingNation.Core.Sim.GridMap map, LivingNation.Core.Sim.Pathfinder paths)
        {
            navigator.Attach(map, paths);
        }

        public bool Fallen { get; private set; }
        private double volley;
        public int KeepDamage { get; private set; }
        public int LastKeepDamage { get; private set; }
        public bool HasReport { get; private set; }
        public TribulationMutatorKind ActiveMutator { get; private set; }
        public int WaveSize { get { return Math.Min(18, 3 + Stage * 2); } }
        public bool BossWave { get { return Stage % 3 == 0; } }
        public int LivingCount
        {
            get
            {
                int n=0;
                for(int i=0;i<monsters.Count;i++) if(monsters[i].Hp>0) n++;
                return n;
            }
        }
        public int Stage { get; private set; }
        public int HighestClearedStage { get; private set; }
        public bool IsWaveActive { get; private set; }
        public double CountdownSeconds { get; private set; }
        public int TotalMonstersDefeated { get; private set; }
        public ReadOnlyCollection<TribulationMonster> Monsters { get { return monstersView; } }

        public TribulationWaveSystem()
        {
            monstersView = monsters.AsReadOnly();
            Stage = 1;
            HighestClearedStage = 0;
            IsWaveActive = false;
            CountdownSeconds = FirstCountdownSeconds;
        }

        public TribulationMonster FindNearestMonster(double x, double y)
        {
            TribulationMonster best = null;
            double bestDistSq = double.MaxValue;
            for (int i = 0; i < monsters.Count; i++)
            {
                TribulationMonster m = monsters[i];
                if (m.Hp <= 0) continue;
                double dx = m.X - x;
                double dy = m.Y - y;
                double dSq = dx * dx + dy * dy;
                if (dSq < bestDistSq) { bestDistSq = dSq; best = m; }
            }
            return best;
        }

        public void TriggerWaveNow(GridCoord villageCenter, int mapWidth, int mapHeight, DeterministicRng rng, List<DirectorEvent> events, long tick)
        {
            if (IsWaveActive) return;
            IsWaveActive = true;
            CountdownSeconds = 0.0;

            KeepDamage=0;
            mutatorRegenAccum = 0.0;
            ActiveMutator = RollMutator(Stage, rng);
            int count = WaveSize;
            double oathEnemyMult = Progression != null ? Progression.WaveEnemyStatMultiplier() : 1.0;
            double scale = (1.0 + .14 * Math.Sqrt(Stage-1) + .02 * (Stage-1)) * oathEnemyMult;
            bool hasBoss = BossWave || ActiveMutator == TribulationMutatorKind.ApexOverlord;

            for (int i = 0; i < count; i++)
            {
                int side = rng != null ? rng.NextInt(0, 4) : (i % 4);
                int sx = side == 0 ? 1 : (side == 1 ? mapWidth - 2 : (rng != null ? rng.NextInt(2, Math.Max(3, mapWidth - 2)) : mapWidth / 2));
                int sy = side == 2 ? 1 : (side == 3 ? mapHeight - 2 : (rng != null ? rng.NextInt(2, Math.Max(3, mapHeight - 2)) : mapHeight / 2));
                navigator.FindReachableBorderSpawn(sx, sy, villageCenter.X, villageCenter.Y, mapWidth, mapHeight, out sx, out sy);

                bool isBoss = hasBoss && i == count - 1;
                string mName = isBoss
                    ? (ActiveMutator == TribulationMutatorKind.ApexOverlord ? ("제" + Stage + "기 심연의 대군주") : ("제" + Stage + "기 고난의 마왕수"))
                    : ("고난의 약탈자 Lv." + Stage);
                double hpMult = (isBoss && ActiveMutator == TribulationMutatorKind.ApexOverlord) ? 1.25 : 1.0;
                double defMult = ActiveMutator == TribulationMutatorKind.IronHide ? 1.25 : 1.0;
                double spdMult = ActiveMutator == TribulationMutatorKind.SwiftRaiders ? 1.20 : 1.0;

                int hp = (int)Math.Round((isBoss ? 320 : 85) * scale * hpMult);
                int atk = (int)Math.Round((isBoss ? 28 : 11) * scale);
                int def = (int)Math.Round((isBoss ? 8 : 3) * (1.0 + (Stage - 1) * 0.15) * defMult);
                double speed = (isBoss ? 1.15 : 1.55) * spdMult;

                monsters.Add(new TribulationMonster(nextMonsterId++, mName, isBoss, hp, atk, def, speed, sx + 0.5, sy + 0.5));
            }

            if (events != null)
            {
                string mutTag = ActiveMutator != TribulationMutatorKind.None
                    ? (" · 변이: " + KingdomProgressionSystem.MutatorName(ActiveMutator))
                    : "";
                events.Add(new DirectorEvent(
                    tick,
                    DirectorEventKind.TribulationStarted,
                    Stage,
                    villageCenter,
                    count,
                    "[고난의 시기 제" + Stage + "기" + mutTag + "] 외부 몬스터 " + count + "기가 마을을 습격합니다!"));
            }
        }

        private static TribulationMutatorKind RollMutator(int stage, DeterministicRng rng)
        {
            if (stage < 4) return TribulationMutatorKind.None;
            if (stage % 6 == 0) return TribulationMutatorKind.ApexOverlord;
            int roll = rng != null ? rng.NextInt(1, 5) : (1 + (stage % 4));
            return (TribulationMutatorKind)roll;
        }

        public void Update(
            double dt,
            GridCoord villageCenter,
            int mapWidth,
            int mapHeight,
            IResourceLedger playerLedger,
            DeterministicRng rng,
            GrailHeroSystem grailHeroes,
            List<DirectorEvent> events,
            long tick, TacticalCommandSystem troops=null, int faction=0, CivicVitalityAndMinisterSystem civic=null)
        {
            if (dt <= 0.0 || Fallen) return;

            if (!IsWaveActive)
            {
                CountdownSeconds -= dt;
                if (CountdownSeconds <= 0.0)
                    TriggerWaveNow(villageCenter, mapWidth, mapHeight, rng, events, tick);
                return;
            }

            // Remove defeated monsters
            for (int i = monsters.Count - 1; i >= 0; i--)
            {
                if (monsters[i].Hp <= 0)
                {
                    monsters.RemoveAt(i);
                    TotalMonstersDefeated++;
                }
            }

            if (monsters.Count == 0)
            {
                // Stage cleared! Award escalating rewards (+ Oath / Boon / Mutator bonuses)!
                double rewardMult = Progression != null ? Progression.WaveRewardMultiplier() : 1.0;
                double goldBonus = ActiveMutator == TribulationMutatorKind.BountyCaravan ? 2.0
                    : ActiveMutator == TribulationMutatorKind.SwiftRaiders ? 1.45
                    : ActiveMutator == TribulationMutatorKind.ApexOverlord ? 1.50 : 1.0;
                double mineralBonus = ActiveMutator == TribulationMutatorKind.IronHide ? 1.50
                    : ActiveMutator == TribulationMutatorKind.ApexOverlord ? 1.35 : 1.0;
                double bioBonus = ActiveMutator == TribulationMutatorKind.RegeneratingHorde ? 1.50 : 1.0;

                int goldReward = (int)Math.Round((100 + Stage * 65) * rewardMult * goldBonus);
                int woodReward = (int)Math.Round((35 + Stage * 20) * rewardMult * bioBonus);
                int stoneReward = (int)Math.Round((20 + Stage * 15) * rewardMult * mineralBonus);
                int ironReward = (int)Math.Round((10 + Stage * 12) * rewardMult * mineralBonus);
                int foodReward = (int)Math.Round((25 + Stage * 15) * rewardMult * bioBonus);
                if (playerLedger != null)
                {
                    playerLedger.Deposit("gold", goldReward);
                    playerLedger.Deposit("wood", woodReward);
                    playerLedger.Deposit("stone", stoneReward);
                    playerLedger.Deposit("iron", ironReward);
                    playerLedger.Deposit("food", foodReward);
                }

                LastKeepDamage=KeepDamage;
                HasReport=true;
                HighestClearedStage = Math.Max(HighestClearedStage, Stage);
                string msg = "[고난 제" + Stage + "기 격퇴!] 보상: 금 +" + goldReward + " · 목재 +" + woodReward + " · 석재 +" + stoneReward + " · 철 +" + ironReward + " · 식량 +" + foodReward;
                if (events != null)
                    events.Add(new DirectorEvent(tick, DirectorEventKind.TribulationCleared, Stage, villageCenter, goldReward, msg));

                Stage++;
                ActiveMutator = TribulationMutatorKind.None;
                IsWaveActive = false;
                double cdMult = Progression != null ? Progression.WaveCountdownMultiplier() : 1.0;
                CountdownSeconds = Math.Min(360, (RepeatCountdownSeconds + (Stage - 2) * 30) * cdMult);
                return;
            }

            ManagedStructure keep=null;
            if(civic!=null) foreach(var s in civic.Structures)
                if(s.IsCapitalCastle){keep=s; break;}
            // Passive keep self-repair from CitadelMasonry boon or Druid Apex doctrine
            if (keep != null && keep.Durability < keep.MaxDurability && Progression != null)
            {
                int mendPower = Progression.BoonCount(KingdomBoonKind.CitadelMasonry) * 2
                    + (PlayerRaceId == "druid" ? Progression.RacialApexTier : 0);
                if (mendPower > 0)
                {
                    keepMendAccum += dt;
                    if (keepMendAccum >= 4.0)
                    {
                        keepMendAccum -= 4.0;
                        keep.Durability = Math.Min(keep.MaxDurability, keep.Durability + mendPower);
                    }
                }
            }
            // RegeneratingHorde mutator gentle HP regen
            if (ActiveMutator == TribulationMutatorKind.RegeneratingHorde)
            {
                mutatorRegenAccum += dt;
                if (mutatorRegenAccum >= 1.5)
                {
                    mutatorRegenAccum -= 1.5;
                    for (int ri = 0; ri < monsters.Count; ri++)
                        if (monsters[ri].Hp > 0 && monsters[ri].Hp < monsters[ri].MaxHp)
                            monsters[ri].Hp = Math.Min(monsters[ri].MaxHp, monsters[ri].Hp + (monsters[ri].IsBoss ? 4 : 2));
                }
            }
            volley=Math.Max(0,volley-dt);
            if(keep!=null && volley<=0)
            {
                var front=FindNearestMonster(villageCenter.X+.5,villageCenter.Y+.5);
                if(front!=null)
                {
                    double vx=front.X-villageCenter.X-.5,vy=front.Y-villageCenter.Y-.5;
                    if(vx*vx+vy*vy<=25)
                    {
                        double volleyMult = Progression != null ? Progression.KeepVolleyDamageMultiplier(PlayerRaceId) : 1.0;
                        front.Hp -= (int)Math.Round((18 + 4 * civic.MilitaryResearchTier) * volleyMult);
                        volley=1;
                    }
                }
            }
            for (int i = 0; i < monsters.Count; i++)
            {
                TribulationMonster m = monsters[i];
                if(m.Hp<=0) continue;
                m.PreviousX = m.X;
                m.PreviousY = m.Y;
                if (m.AttackCooldown > 0.0) m.AttackCooldown = Math.Max(0.0, m.AttackCooldown - dt);

                // Look for nearest Grail hero to clash with
                GrailHeroUnit nearHero = null;
                double nearDist = double.MaxValue;
                if (grailHeroes != null)
                {
                    for (int h = 0; h < grailHeroes.Heroes.Count; h++)
                    {
                        GrailHeroUnit hero = grailHeroes.Heroes[h];
                        if(hero.Recovery>0) continue;
                        double dx = hero.X - m.X;
                        double dy = hero.Y - m.Y;
                        double d = Math.Sqrt(dx * dx + dy * dy);
                        double priority = hero.ArchetypeId == "earth_titan" ? d - 3 : d;
                        if (priority < nearDist && d <= 2.2) { nearDist = priority; nearHero = hero; }
                    }
                }

                CombatUnit defender=null;
                if(troops!=null) for(int j=0;j<troops.Units.Count;j++)
                {
                    var u=troops.Units[j];
                    if(u.FactionIndex!=faction || u.Hp<=0) continue;
                    double dx=u.X-m.X,dy=u.Y-m.Y;
                    double distance=Math.Sqrt(dx*dx+dy*dy);
                    if(distance<=1.6 && distance<nearDist){defender=u; nearDist=distance;}
                }
                if (nearHero != null || defender!=null)
                {
                    if(m.AttackCooldown>0) continue;
                    if(defender!=null)
                    {
                        defender.Hp=Math.Max(0,defender.Hp-Math.Max(2,m.Attack-defender.EffectiveDefense));
                        if(defender.Hp==0 && events!=null)
                            events.Add(new DirectorEvent(tick,DirectorEventKind.UnitDefeated,defender.Id,defender.Cell,0,defender.Def.DisplayName+" 전사"));
                    }
                    else nearHero.Wound(m.Attack);
                    m.AttackCooldown = 1.25;
                    continue;
                }

                double tx = villageCenter.X + 0.5;
                double ty = villageCenter.Y + 0.5;
                double ddx = tx - m.X;
                double ddy = ty - m.Y;
                double dist = Math.Sqrt(ddx * ddx + ddy * ddy);
                if (keep!=null && dist<=2.95 && m.AttackCooldown<=0)
                {
                    int damage=Math.Max(1,m.Attack/(civic.Fortified?4:2));
                    KeepDamage+=Math.Min(keep.Durability,damage);
                    Fallen=damage>=keep.Durability;
                    keep.Durability=Math.Max(1,keep.Durability-damage);
                    m.AttackCooldown=2;
                    if(Fallen) return;
                }
                if (dist > 1.8)
                {
                    double mx = m.X, my = m.Y;
                    navigator.StepToward(ref mx, ref my, tx, ty, m.MoveSpeed, dt);
                    m.X = mx;
                    m.Y = my;
                }
            }

            // Stage 3 crowd separation: gently spread overlapping monsters so waves read cleanly.
            for (int i = 0; i < monsters.Count; i++)
            {
                TribulationMonster a = monsters[i];
                if (a.Hp <= 0) continue;
                for (int j = i + 1; j < monsters.Count; j++)
                {
                    TribulationMonster b = monsters[j];
                    if (b.Hp <= 0) continue;
                    double ax = a.X, ay = a.Y, bx = b.X, by = b.Y;
                    navigator.ApplyPairSeparation(ref ax, ref ay, ref bx, ref by, 0.72, dt);
                    a.X = ax; a.Y = ay; b.X = bx; b.Y = by;
                }
            }
        }

        public TribulationSnapshot Capture()
        {
            var entries = new TribulationMonsterSnapshot[monsters.Count];
            for (int i = 0; i < monsters.Count; i++)
            {
                TribulationMonster m = monsters[i];
                entries[i] = new TribulationMonsterSnapshot
                {
                    Id = m.Id,
                    Name = m.Name,
                    IsBoss = m.IsBoss,
                    Hp = m.Hp,
                    MaxHp = m.MaxHp,
                    Attack = m.Attack,
                    Defense = m.Defense,
                    Cooldown=m.AttackCooldown, MoveSpeed = m.MoveSpeed,
                    X = m.X,
                    Y = m.Y
                };
            }
            return new TribulationSnapshot
            {
                Stage = Stage,
                HighestClearedStage = HighestClearedStage,
                IsWaveActive = IsWaveActive,
                CountdownSeconds = CountdownSeconds,
                KeepDamage=KeepDamage, LastKeepDamage=LastKeepDamage, HasReport=HasReport,
                Fallen=Fallen, Volley=volley, NextMonsterId = nextMonsterId,
                TotalMonstersDefeated = TotalMonstersDefeated,
                ActiveMutator = (int)ActiveMutator,
                Monsters = entries
            };
        }

        public void Restore(TribulationSnapshot save)
        {
            if (save == null) return;
            monsters.Clear();
            Fallen=save.Fallen; volley=save.Volley;
            KeepDamage=Math.Max(0,save.KeepDamage);
            LastKeepDamage=Math.Max(0,save.LastKeepDamage);
            HasReport=save.HasReport;
            Stage = Math.Max(1, save.Stage);
            HighestClearedStage = Math.Max(0, save.HighestClearedStage);
            IsWaveActive = save.IsWaveActive;
            CountdownSeconds = Math.Max(0.0, save.CountdownSeconds);
            nextMonsterId = Math.Max(1, save.NextMonsterId);
            TotalMonstersDefeated = Math.Max(0, save.TotalMonstersDefeated);
            ActiveMutator = Enum.IsDefined(typeof(TribulationMutatorKind), save.ActiveMutator)
                ? (TribulationMutatorKind)save.ActiveMutator
                : TribulationMutatorKind.None;
            if (save.Monsters == null) return;
            for (int i = 0; i < save.Monsters.Length; i++)
            {
                TribulationMonsterSnapshot e = save.Monsters[i];
                if (e == null) continue;
                if(e.Hp<=0) { TotalMonstersDefeated++; continue; }
                var m = new TribulationMonster(e.Id, e.Name, e.IsBoss, e.MaxHp, e.Attack, e.Defense, e.MoveSpeed, e.X, e.Y);
                m.AttackCooldown=Math.Max(0,e.Cooldown);
                m.Hp = Math.Max(1, Math.Min(m.MaxHp, e.Hp));
                monsters.Add(m);
                if (e.Id >= nextMonsterId) nextMonsterId = e.Id + 1;
            }
        }
    }
}
