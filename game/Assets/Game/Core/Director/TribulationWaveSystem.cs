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
        public bool HasApproach;
        public GridCoord Approach;
        public bool LastRaidLost;
        public TribulationMonsterSnapshot[] Monsters;
    }

    // "고난의 시기 (Time of Trials)" periodic external monster invasion system.
    // Even if the player stays idle, stronger waves arrive each Stage; defeating a wave pays big rewards.
    public sealed class TribulationWaveSystem
    {
        public const double FirstCountdownSeconds = 180.0;

        // First-raid placement experiment (stage 1 only). The band gathers at one announced spot, charges
        // down one road, and leaves with loot once the keep has taken PlunderDamage. Only heroes and soldiers
        // posted by hand stop the charge; it runs straight past everyone else. Values are trial values.
        public const int PlunderDamage = 60;
        public const double AssaultHealth = 4.5, AssaultAttack = 2.25, PostStrike = 1.5;
        public const int LootGoldCap = 120, LootFoodCap = 60;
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

        public bool HasApproach { get; private set; }
        public GridCoord Approach { get; private set; }
        public bool LastRaidLost { get; private set; }
        public bool AssaultActive { get { return IsWaveActive && Stage == 1 && HasApproach; } }
        private readonly List<GridCoord> route = new List<GridCoord>();
        private int routeVersion = -1;

        // Road of the announced first raid, from its camp to the keep wall. Empty when nothing is announced.
        public IList<GridCoord> ApproachRoute(GridCoord keepCell)
        {
            if (!HasApproach || Stage != 1) { route.Clear(); routeVersion = -1; return route; }
            if (routeVersion != navigator.MapVersion)
            {
                routeVersion = navigator.MapVersion;
                navigator.CollectRoute(Approach.X, Approach.Y, keepCell.X, keepCell.Y, route);
            }
            return route;
        }

        internal double StrikeMultiplier(CombatUnit soldier) { return AssaultActive && soldier.HoldsPost ? PostStrike : 1.0; }

        // Peeks at the generator instead of drawing from it, so announcing the road shifts no other roll.
        private void ChooseApproach(GridCoord keepCell, int mapWidth, int mapHeight, DeterministicRng rng)
        {
            var peek = new DeterministicRng(rng != null ? rng.State : 1u);
            int side = peek.NextInt(0, 4);
            int x = side == 0 ? 1 : side == 1 ? mapWidth - 2 : peek.NextInt(mapWidth / 4, Math.Max(mapWidth / 4 + 1, mapWidth * 3 / 4));
            int y = side == 2 ? 1 : side == 3 ? mapHeight - 2 : peek.NextInt(mapHeight / 4, Math.Max(mapHeight / 4 + 1, mapHeight * 3 / 4));
            navigator.FindReachableBorderSpawn(x, y, keepCell.X, keepCell.Y, mapWidth, mapHeight, out x, out y);
            Approach = new GridCoord(x, y);
            HasApproach = true;
            routeVersion = -1;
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
            if (Stage == 1 && !HasApproach) ChooseApproach(villageCenter, mapWidth, mapHeight, rng);
            IsWaveActive = true;
            CountdownSeconds = 0.0;
            bool assault = AssaultActive;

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
                if (assault) { sx = Approach.X + i % 3 - 1; sy = Approach.Y + i / 3 - 1; }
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
                if (assault)
                {
                    hp = (int)Math.Round(hp * AssaultHealth);
                    atk = (int)Math.Round(atk * AssaultAttack);
                }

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
                if (Stage == 1 && !HasApproach) ChooseApproach(villageCenter, mapWidth, mapHeight, rng);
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

                LastRaidLost = false;
                LastKeepDamage=KeepDamage;
                HasReport=true;
                HighestClearedStage = Math.Max(HighestClearedStage, Stage);
                string msg = "[고난 제" + Stage + "기 격퇴!] 보상: 금 +" + goldReward + " · 목재 +" + woodReward + " · 석재 +" + stoneReward + " · 철 +" + ironReward + " · 식량 +" + foodReward;
                if (events != null)
                    events.Add(new DirectorEvent(tick, DirectorEventKind.TribulationCleared, Stage, villageCenter, goldReward, msg));

                if (AssaultActive) StandDown(troops, faction);
                BeginNextCountdown();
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
                // The charge only stops for heroes and posted soldiers; it runs straight past everyone else.
                bool charging = AssaultActive && nearHero == null && (defender == null || !defender.HoldsPost);
                if (charging && defender != null && m.AttackCooldown <= 0)
                {
                    double kx = villageCenter.X + .5 - m.X, ky = villageCenter.Y + .5 - m.Y;
                    if (kx * kx + ky * ky > 2.95 * 2.95) StrikeSoldier(m, defender, events, tick);
                }
                if (!charging && (nearHero != null || defender!=null))
                {
                    if(m.AttackCooldown>0) continue;
                    if(defender!=null) StrikeSoldier(m, defender, events, tick);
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
                    if (AssaultActive && KeepDamage >= PlunderDamage)
                    {
                        StandDown(troops, faction);
                        LoseToPlunder(villageCenter, playerLedger, events, tick);
                        return;
                    }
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

        private void StrikeSoldier(TribulationMonster m, CombatUnit soldier, List<DirectorEvent> events, long tick)
        {
            soldier.Hp = Math.Max(0, soldier.Hp - Math.Max(2, m.Attack - soldier.EffectiveDefense));
            m.AttackCooldown = 1.25;
            if (soldier.Hp == 0 && events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.UnitDefeated, soldier.Id, soldier.Cell, 0, soldier.Def.DisplayName + " 전사"));
        }

        private void BeginNextCountdown()
        {
            Stage++;
            ActiveMutator = TribulationMutatorKind.None;
            IsWaveActive = false;
            double cdMult = Progression != null ? Progression.WaveCountdownMultiplier() : 1.0;
            CountdownSeconds = Math.Min(360, (RepeatCountdownSeconds + (Stage - 2) * 30) * cdMult);
        }

        private static int Loot(IResourceLedger ledger, string resource, int cap)
        {
            if (ledger == null) return 0;
            int taken = Math.Min(cap, ledger.Amount(resource) / 3);
            string missing;
            return taken > 0 && ledger.TrySpend(new[] { new LedgerCost(resource, taken) }, out missing) ? taken : 0;
        }

        // Later raids come from every side. Soldiers left rooted on the empty road would not defend the keep,
        // so posts taken for the first raid return to automatic defence when it ends.
        private static void StandDown(TacticalCommandSystem troops, int faction)
        {
            if (troops == null) return;
            for (int i = 0; i < troops.Units.Count; i++)
            {
                CombatUnit u = troops.Units[i];
                if (u.FactionIndex == faction && u.Order == TacticalOrderKind.DefendPost) u.DirectOrder = false;
            }
        }

        private void LoseToPlunder(GridCoord keepCell, IResourceLedger ledger, List<DirectorEvent> events, long tick)
        {
            int gold = Loot(ledger, "gold", LootGoldCap), food = Loot(ledger, "food", LootFoodCap);
            monsters.Clear();
            LastRaidLost = true;
            LastKeepDamage = KeepDamage;
            HasReport = true;
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.TribulationLost, Stage, keepCell, gold,
                    "[" + Stage + "차 습격 패배] 약탈자가 금 " + gold + " · 식량 " + food + "을 빼앗아 달아났습니다."));
            BeginNextCountdown();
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
                HasApproach = HasApproach, Approach = Approach, LastRaidLost = LastRaidLost,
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
            HasApproach = save.HasApproach;
            Approach = save.Approach;
            LastRaidLost = save.LastRaidLost;
            routeVersion = -1;
            // Saves from before the announced first raid get the full time to prepare for it.
            if (Stage == 1 && !IsWaveActive && !HasApproach)
                CountdownSeconds = Math.Max(CountdownSeconds, FirstCountdownSeconds);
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
