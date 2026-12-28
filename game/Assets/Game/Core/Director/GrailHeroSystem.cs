using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.ZeldaDirector
{
    public enum GrailTier
    {
        Silver = 0,  // 1~3★
        Gold = 1,    // 2~4★
        Diamond = 2  // 5★ guaranteed
    }

    public sealed class GrailHeroUnit
    {
        public readonly int Id;
        public string Name { get; internal set; }
        public string Title { get; internal set; }
        public string ArchetypeId { get; internal set; }
        public int StarGrade { get; internal set; } // 1..5
        public int Hp { get; internal set; }
        public int MaxHp { get; internal set; }
        public int Attack { get; internal set; }
        public int Defense { get; internal set; }
        public double AttackRange { get; internal set; }
        public double MoveSpeed { get; internal set; }
        public double AttackCooldown { get; internal set; }
        public double Recovery { get; internal set; }
        public double CastX, CastY, Flash;
        public bool Healing;
        internal void Wound(int raw)
        {
            Hp = Math.Max(1, Hp - Math.Max(2,raw-Defense));
            if (Hp == 1) Recovery = 12;
        }
        public double X { get; internal set; }
        public double Y { get; internal set; }
        public double PreviousX { get; internal set; }
        public double PreviousY { get; internal set; }
        public int FusionAttempts { get; internal set; }
        public int FusionSuccesses { get; internal set; }

        internal GrailHeroUnit(int id, string name, string title, string archetypeId, int starGrade, double x, double y)
        {
            Id = id;
            Name = name;
            Title = title;
            ArchetypeId = archetypeId;
            StarGrade = Math.Max(1, Math.Min(5, starGrade));
            X = PreviousX = x;
            Y = PreviousY = y;
            RecalculateStats(true);
        }

        public string Discipline
        {
            get
            {
                switch (ArchetypeId)
                {
                    case "sun_paladin": return "불 · 근접  |  타격 시 체력 흡수";
                    case "moon_archer": return "달 · 원거리  |  장거리 저격";
                    case "storm_sage": return "번개 · 광역  |  주변 두 적에게 연쇄";
                    case "earth_titan": return "땅 · 탱커  |  근처 적 도발";
                    case "shadow_blade": return "어둠 · 암살  |  체력 40% 이하에 2배";
                    case "holy_judge": return "빛 · 원거리  |  방어 관통";
                    case "thunder_dragoon": return "번개 · 근접  |  빠른 연격";
                    case "tide_keeper": return "물 · 힐러  |  영웅·병사 치유";
                    default: return "불 · 광역  |  주변 적에게 화염 피해";
                }
            }
        }

        public void RecalculateStats(bool healToFull)
        {
            double mult = StarMultiplier(StarGrade);
            bool ranged = ArchetypeId == "moon_archer" || ArchetypeId == "storm_sage" || ArchetypeId == "holy_judge" || ArchetypeId == "tide_keeper";
            int baseHp = ArchetypeId == "earth_titan" ? 280 : (ranged ? 155 : 210);
            int baseAtk = ArchetypeId == "shadow_blade" ? 32 : (ranged ? 28 : 24);
            int baseDef = ArchetypeId == "sun_paladin" || ArchetypeId == "earth_titan" ? 12 : 6;

            MaxHp = (int)Math.Round(baseHp * mult);
            Attack = (int)Math.Round(baseAtk * mult);
            Defense = (int)Math.Round(baseDef * (0.85 + StarGrade * 0.28));
            AttackRange = ArchetypeId == "moon_archer" ? 5.5 : ranged ? (3.5 + StarGrade * 0.2) : 1.5;
            MoveSpeed = ArchetypeId == "shadow_blade" ? 2.9 : (ArchetypeId == "earth_titan" ? 2.0 : 2.45);
            if (healToFull || Hp > MaxHp) Hp = MaxHp;
        }

        public static double StarMultiplier(int star)
        {
            switch (star)
            {
                case 1: return 1.00;
                case 2: return 1.45;
                case 3: return 2.05;
                case 4: return 2.85;
                case 5: return 4.00;
                default: return 1.00;
            }
        }

        public string StarBadge
        {
            get
            {
                return new string('★', Math.Max(1, Math.Min(5, StarGrade)));
            }
        }
    }

    [Serializable]
    public sealed class GrailHeroEntrySnapshot
    {
        public int Id;
        public string Name;
        public string Title;
        public string ArchetypeId;
        public int StarGrade;
        public int Hp;
        public double X;
        public double Y;
        public int FusionAttempts;
        public double Recovery, AttackCooldown;
        public int FusionSuccesses;
    }

    [Serializable]
    public sealed class GrailHeroSnapshot
    {
        public bool GuardHome;
        public int NextHeroId;
        public int TotalSummons;
        public int TotalFusions;
        public GrailHeroEntrySnapshot[] Heroes;
    }

    // "성배(Holy Grail)" gacha summoning & 1~5★ Hero Fusion system.
    // Silver Grail: 1~3★ | Gold Grail: 2~4★ | Diamond Grail: 5★ guaranteed.
    // Combining 2 heroes rolls an upgrade chance: Success -> +1★, Failure -> -1★.
    public sealed class GrailHeroSystem
    {
        public bool GuardHome { get; set; }
        public const int MaxHeroes = 24;

        public const int SilverGoldCost = 80;
        public const int SilverWoodCost = 20;

        public const int GoldGoldCost = 180;
        public const int GoldIronCost = 15;
        public const int GoldFoodCost = 15;

        public const int DiamondGoldCost = 420;
        public const int DiamondIronCost = 40;
        public const int DiamondStoneCost = 25;

        private struct HeroArchetype
        {
            public readonly string Id;
            public readonly string Name;
            public readonly string Title;
            public HeroArchetype(string id, string name, string title) { Id = id; Name = name; Title = title; }
        }

        private static readonly HeroArchetype[] Archetypes =
        {
            new HeroArchetype("sun_paladin", "태양 성기사", "불굴의 수호자"),
            new HeroArchetype("moon_archer", "은월 궁수", "별빛 저격수"),
            new HeroArchetype("storm_sage", "폭풍 현자", "뇌전의 지배자"),
            new HeroArchetype("earth_titan", "대지 거인", "바위의 선봉"),
            new HeroArchetype("shadow_blade", "그림자 암살자", "침묵의 칼날"),
            new HeroArchetype("holy_judge", "성화 심판관", "심판의 사도"),
            new HeroArchetype("thunder_dragoon", "천둥 드라군", "하늘의 창병"),
            new HeroArchetype("tide_keeper", "조수의 사제", "푸른 샘의 수호자"),
            new HeroArchetype("ancient_wyrm", "고대 수호룡", "왕국의 화신")
        };

        private readonly List<GrailHeroUnit> heroes = new List<GrailHeroUnit>();
        private readonly ReadOnlyCollection<GrailHeroUnit> heroesView;
        private readonly TerrainNavigator navigator = new TerrainNavigator();
        private int nextHeroId = 1;

        internal KingdomProgressionSystem Progression;
        internal string PlayerRaceId = "human";

        public void UseCityNavigation(LivingNation.Core.Sim.GridMap map, LivingNation.Core.Sim.Pathfinder paths)
        {
            navigator.Attach(map, paths);
        }

        public int TotalSummons { get; private set; }
        public int TotalFusions { get; private set; }
        public ReadOnlyCollection<GrailHeroUnit> Heroes { get { return heroesView; } }

        public GrailHeroSystem()
        {
            heroesView = heroes.AsReadOnly();
        }

        public GrailHeroUnit Find(int id)
        {
            for (int i = 0; i < heroes.Count; i++)
                if (heroes[i].Id == id) return heroes[i];
            return null;
        }

        public static string GrailName(GrailTier tier)
        {
            switch (tier)
            {
                case GrailTier.Silver: return "은성배 (1~3★)";
                case GrailTier.Gold: return "금성배 (2~4★)";
                case GrailTier.Diamond: return "다이아 성배 (5★ 확정)";
                default: return "성배";
            }
        }

        public static int RollStarGrade(GrailTier tier, DeterministicRng rng)
        {
            if (tier == GrailTier.Diamond) return 5;
            int roll = rng.NextInt(0, 100);
            if (tier == GrailTier.Silver)
            {
                if (roll < 60) return 1;
                if (roll < 90) return 2;
                return 3;
            }
            // Gold: 2~4★
            if (roll < 50) return 2;
            if (roll < 85) return 3;
            return 4;
        }

        public static int FusionSuccessChancePercent(int currentStar)
        {
            switch (currentStar)
            {
                case 1: return 75;
                case 2: return 60;
                case 3: return 45;
                case 4: return 30;
                default: return 0;
            }
        }

        public bool TrySummon(
            GrailTier tier,
            GridCoord spawnCell,
            IResourceLedger ledger,
            DeterministicRng rng,
            List<DirectorEvent> events,
            long tick,
            out GrailHeroUnit summoned,
            out string message)
        {
            summoned = null;
            if (ledger == null) throw new ArgumentNullException("ledger");
            if (rng == null) throw new ArgumentNullException("rng");
            if (heroes.Count >= MaxHeroes)
            {
                message = "영웅 소환 한도(" + MaxHeroes + "명)에 도달했습니다. 영웅을 조합해 등급을 올리세요!";
                return false;
            }

            LedgerCost[] costs;
            switch (tier)
            {
                case GrailTier.Silver:
                    costs = new[] { new LedgerCost("gold", SilverGoldCost), new LedgerCost("wood", SilverWoodCost) };
                    break;
                case GrailTier.Gold:
                    costs = new[] { new LedgerCost("gold", GoldGoldCost), new LedgerCost("iron", GoldIronCost), new LedgerCost("food", GoldFoodCost) };
                    break;
                default:
                    costs = new[] { new LedgerCost("gold", DiamondGoldCost), new LedgerCost("iron", DiamondIronCost), new LedgerCost("stone", DiamondStoneCost) };
                    break;
            }

            string missing;
            if (!ledger.TrySpend(costs, out missing))
            {
                message = GrailName(tier) + " 소환 자원 부족 (" + missing + ")";
                return false;
            }

            int stars = RollStarGrade(tier, rng);
            HeroArchetype arch = Archetypes[rng.NextInt(0, Archetypes.Length)];
            double ox = (rng.NextDouble() - 0.5) * 2.0;
            double oy = (rng.NextDouble() - 0.5) * 2.0;
            summoned = new GrailHeroUnit(nextHeroId++, arch.Name, arch.Title, arch.Id, stars, spawnCell.X + 0.5 + ox, spawnCell.Y + 0.5 + oy);
            heroes.Add(summoned);
            TotalSummons++;

            message = "[" + GrailName(tier) + "] 소환 성공! " + summoned.StarBadge + " " + summoned.Name + " (" + summoned.Title + ")";
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.HeroSummoned, summoned.Id, spawnCell, stars, message));
            return true;
        }

        public bool TryFuse(
            int primaryHeroId,
            int sacrificeHeroId,
            DeterministicRng rng,
            List<DirectorEvent> events,
            long tick,
            out bool succeeded,
            out string message)
        {
            succeeded = false;
            if (rng == null) throw new ArgumentNullException("rng");
            if (primaryHeroId == sacrificeHeroId)
            {
                message = "서로 다른 영웅 2명을 선택해 조합하세요.";
                return false;
            }
            GrailHeroUnit primary = Find(primaryHeroId);
            GrailHeroUnit sacrifice = Find(sacrificeHeroId);
            if (primary == null || sacrifice == null)
            {
                message = "조합할 영웅을 찾을 수 없습니다.";
                return false;
            }
            if (primary.StarGrade >= 5)
            {
                message = primary.Name + "은(는) 이미 최고 등급(★★★★★)입니다.";
                return false;
            }

            // Consume sacrifice hero
            heroes.Remove(sacrifice);
            TotalFusions++;
            primary.FusionAttempts++;

            int chance = FusionSuccessChancePercent(primary.StarGrade);
            int roll = rng.NextInt(0, 100);
            int beforeStar = primary.StarGrade;
            if (roll < chance)
            {
                succeeded = true;
                primary.StarGrade = Math.Min(5, primary.StarGrade + 1);
                primary.FusionSuccesses++;
                primary.RecalculateStats(true);
                message = "영웅 조합 대성공! " + primary.Name + " " + beforeStar + "★ → " + primary.StarBadge + " (" + primary.Attack + " ATK)";
            }
            else
            {
                succeeded = false;
                primary.StarGrade = Math.Max(1, primary.StarGrade - 1);
                primary.RecalculateStats(true);
                message = "영웅 조합 실패... " + primary.Name + " " + beforeStar + "★ → " + primary.StarBadge + " (하락)";
            }

            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.HeroFused, primary.Id, new GridCoord((int)primary.X, (int)primary.Y), primary.StarGrade, message));
            return true;
        }

        private static double Distance2(double x,double y,double a,double b)
        {
            double dx=x-a,dy=y-b;
            return dx*dx+dy*dy;
        }

        private static void Flash(GrailHeroUnit h,double x,double y,bool healing)
        {
            h.CastX=x; h.CastY=y; h.Healing=healing; h.Flash=.32;
        }

        private static void Hit(CombatUnit enemy,int damage,List<DirectorEvent> events,long tick)
        {
            enemy.Hp=Math.Max(0,enemy.Hp-damage);
            if(enemy.Hp==0 && events!=null)
                events.Add(new DirectorEvent(tick,DirectorEventKind.UnitDefeated,enemy.Id,enemy.Cell,damage,enemy.Def.DisplayName+" 격파"));
        }

        // Only escort deployed squads. A raid temporarily overrides the standing order.
        public void Update(double dt, GridCoord villageCenter, TribulationWaveSystem tribulation, List<DirectorEvent> events, long tick, TacticalCommandSystem troops=null, int faction=0)
        {
            if (dt <= 0.0) return;
            for (int i = 0; i < heroes.Count; i++)
            {
                GrailHeroUnit h = heroes[i];
                h.PreviousX = h.X;
                h.PreviousY = h.Y;
                h.Flash=Math.Max(0,h.Flash-dt);
                if(h.Recovery>0)
                {
                    h.X=villageCenter.X+.5; h.Y=villageCenter.Y+.5;
                    h.Recovery=Math.Max(0,h.Recovery-dt);
                    if(h.Recovery==0) h.Hp=h.MaxHp;
                    continue;
                }
                if (h.AttackCooldown > 0.0) h.AttackCooldown = Math.Max(0.0, h.AttackCooldown - dt);

                if (h.ArchetypeId == "tide_keeper" && h.AttackCooldown <= 0)
                {
                    GrailHeroUnit patient = null;
                    foreach (var ally in heroes)
                    {
                        double ax = ally.X - h.X, ay = ally.Y - h.Y;
                        if (ally.Recovery>0 || ally.Hp >= ally.MaxHp || ax*ax+ay*ay > 25) continue;
                        if (patient == null || ally.Hp * patient.MaxHp < patient.Hp * ally.MaxHp) patient = ally;
                    }
                    CombatUnit soldier=null;
                    double fraction=patient==null ? 1 : (double)patient.Hp/patient.MaxHp;
                    if(troops!=null) for(int j=0;j<troops.Units.Count;j++)
                    {
                        var u=troops.Units[j];
                        if(u.FactionIndex!=faction || u.Hp<=0 || u.Hp>=fraction*u.EffectiveMaxHp || Distance2(u.X,u.Y,h.X,h.Y)>25) continue;
                        soldier=u; fraction=(double)u.Hp/u.EffectiveMaxHp;
                    }
                    if(soldier!=null)
                    {
                        soldier.Hp=Math.Min(soldier.EffectiveMaxHp,soldier.Hp+h.Attack);
                        Flash(h,soldier.X,soldier.Y,true);
                        h.AttackCooldown=1.25;
                        continue;
                    }
                    if (patient != null)
                    {
                        Flash(h,patient.X,patient.Y,true);
                        patient.Hp = Math.Min(patient.MaxHp,patient.Hp + h.Attack);
                        h.AttackCooldown = 1.25;
                        continue;
                    }
                }
                TribulationMonster target = tribulation != null ? tribulation.FindNearestMonster(h.X, h.Y) : null;
                double homeX=villageCenter.X+.5, homeY=villageCenter.Y+.5;
                CombatUnit enemy=null;
                bool raid=tribulation!=null && tribulation.IsWaveActive;
                if(raid)
                {
                    target=tribulation.FindNearestMonster(homeX,homeY);
                    if(target!=null && Distance2(homeX,homeY,target.X,target.Y)>64) target=null;
                }
                if(!raid && target==null && troops!=null)
                {
                    double escort=double.MaxValue, closest=49;
                    for(int j=0;j<troops.Units.Count;j++)
                    {
                        var u=troops.Units[j];
                        if(u.Hp<=0) continue;
                        double d=Distance2(h.X,h.Y,u.X,u.Y);
                        if(u.FactionIndex==faction)
                        {
                            if(!GuardHome && (u.Order==TacticalOrderKind.CaptureZone || u.Order==TacticalOrderKind.FocusTarget) && d<escort)
                            {
                                escort=d; homeX=u.X; homeY=u.Y;
                            }
                        }
                        else if(d<closest && (!GuardHome || Distance2(u.X,u.Y,homeX,homeY)<=36))
                        { enemy=u; closest=d; }
                    }
                }
                if (target != null || enemy!=null)
                {
                    double tx=enemy==null?target.X:enemy.X, ty=enemy==null?target.Y:enemy.Y;
                    double dx = tx - h.X;
                    double dy = ty - h.Y;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    if (dist <= h.AttackRange)
                    {
                        if (h.AttackCooldown <= 0.0)
                        {
                            Flash(h,tx,ty,false);
                            int armor=enemy==null?target.Defense:enemy.EffectiveDefense;
                            double heroAtkMult = Progression != null ? Progression.HeroAttackMultiplier() : 1.0;
                            int scaledAtk = (int)Math.Round(h.Attack * heroAtkMult);
                            int dmg = Math.Max(3, scaledAtk - (h.ArchetypeId == "holy_judge" ? 0 : armor));
                            if (h.ArchetypeId == "shadow_blade" && (enemy==null ? target.Hp*5L<=target.MaxHp*2L : enemy.Hp*5L<=enemy.EffectiveMaxHp*2L)) dmg *= 2;
                            if (h.ArchetypeId == "sun_paladin") h.Hp = Math.Min(h.MaxHp,h.Hp + dmg/5);
                            if (h.ArchetypeId == "storm_sage" || h.ArchetypeId == "ancient_wyrm")
                            {
                                bool chain = h.ArchetypeId == "storm_sage";
                                int hits = 0;
                                if(enemy!=null)
                                {
                                    for(int j=0;j<troops.Units.Count;j++)
                                    {
                                        var other=troops.Units[j];
                                        if(other==enemy || other.Hp<=0 || other.FactionIndex==faction || Distance2(other.X,other.Y,tx,ty)>(chain?9:4)) continue;
                                        Hit(other,Math.Max(1,dmg*3/5),events,tick);
                                        if(chain && ++hits>=2) break;
                                    }
                                }
                                else for (int j = 0; j < tribulation.Monsters.Count; j++)
                                {
                                    var other = tribulation.Monsters[j];
                                    double ox = other.X - target.X, oy = other.Y - target.Y;
                                    if (other == target || other.Hp <= 0 || ox*ox + oy*oy > (chain ? 9 : 4)) continue;
                                    other.Hp -= Math.Max(1,dmg * 3/5);
                                    if (chain && ++hits >= 2) break;
                                }
                            }
                            if(enemy!=null) Hit(enemy,dmg,events,tick);
                            else target.Hp -= dmg;
                            double baseCd = h.ArchetypeId == "thunder_dragoon" ? .4 : Math.Max(0.45, 0.95 - h.StarGrade * 0.08);
                            double cdMult = Progression != null ? Progression.HeroCooldownMultiplier(PlayerRaceId) : 1.0;
                            h.AttackCooldown = Math.Max(0.28, baseCd * cdMult);
                        }
                    }
                    else if (dist > 0.01)
                    {
                        double hx = h.X, hy = h.Y;
                        navigator.StepToward(ref hx, ref hy, tx, ty, h.MoveSpeed, dt);
                        h.X = hx;
                        h.Y = hy;
                    }
                }
                else
                {
                    // Gentle patrol return toward homeland village center when calm (terrain-aware!)
                    double dx = homeX - h.X;
                    double dy = homeY - h.Y;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    if (dist > 3.5)
                    {
                        double hx = h.X, hy = h.Y;
                        navigator.StepToward(ref hx, ref hy, homeX, homeY, h.MoveSpeed * 0.75, dt);
                        h.X = hx;
                        h.Y = hy;
                    }
                }
            }

            // Soft crowd separation across active Grail heroes so multiple heroes don't stack on 1 pixel
            for (int i = 0; i < heroes.Count; i++)
            {
                GrailHeroUnit a = heroes[i];
                if (a.Recovery > 0) continue;
                for (int j = i + 1; j < heroes.Count; j++)
                {
                    GrailHeroUnit b = heroes[j];
                    if (b.Recovery > 0) continue;
                    double ax = a.X, ay = a.Y, bx = b.X, by = b.Y;
                    navigator.ApplyPairSeparation(ref ax, ref ay, ref bx, ref by, 0.76, dt);
                    a.X = ax; a.Y = ay; b.X = bx; b.Y = by;
                }
            }
        }

        public GrailHeroSnapshot Capture()
        {
            var entries = new GrailHeroEntrySnapshot[heroes.Count];
            for (int i = 0; i < heroes.Count; i++)
            {
                GrailHeroUnit h = heroes[i];
                entries[i] = new GrailHeroEntrySnapshot
                {
                    Id = h.Id,
                    Name = h.Name,
                    Title = h.Title,
                    ArchetypeId = h.ArchetypeId,
                    StarGrade = h.StarGrade,
                    Hp = h.Hp,
                    X = h.X,
                    Y = h.Y,
                    Recovery=h.Recovery, AttackCooldown=h.AttackCooldown,
                    FusionAttempts = h.FusionAttempts,
                    FusionSuccesses = h.FusionSuccesses
                };
            }
            return new GrailHeroSnapshot
            {
                GuardHome=GuardHome, NextHeroId = nextHeroId,
                TotalSummons = TotalSummons,
                TotalFusions = TotalFusions,
                Heroes = entries
            };
        }

        public void Restore(GrailHeroSnapshot save)
        {
            if (save == null) return;
            GuardHome=save.GuardHome;
            heroes.Clear();
            nextHeroId = Math.Max(1, save.NextHeroId);
            TotalSummons = Math.Max(0, save.TotalSummons);
            TotalFusions = Math.Max(0, save.TotalFusions);
            if (save.Heroes == null) return;
            for (int i = 0; i < save.Heroes.Length; i++)
            {
                GrailHeroEntrySnapshot e = save.Heroes[i];
                if (e == null) continue;
                var h = new GrailHeroUnit(e.Id, e.Name, e.Title, e.ArchetypeId, e.StarGrade, e.X, e.Y);
                h.Hp = Math.Max(1, Math.Min(h.MaxHp, e.Hp));
                h.Recovery = Math.Max(0,e.Recovery);
                h.AttackCooldown = Math.Max(0,e.AttackCooldown);
                h.FusionAttempts = Math.Max(0, e.FusionAttempts);
                h.FusionSuccesses = Math.Max(0, e.FusionSuccesses);
                heroes.Add(h);
                if (e.Id >= nextHeroId) nextHeroId = e.Id + 1;
            }
        }
    }
}
