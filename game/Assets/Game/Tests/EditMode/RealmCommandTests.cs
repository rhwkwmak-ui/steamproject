using System;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.Presentation;
using LivingNation.ZeldaDirector;
using NUnit.Framework;

namespace LivingNation.Tests
{
    public sealed class RealmCommandTests
    {
        private static IntegratedWorld Create(int seat = 0,int seed = 708)
        {
            var setup = GameDataLoader.LoadFromResources();
            var w = new IntegratedWorld(IntegratedPersistence.LoadDefinition(),setup.Definitions,setup.Map,seat);
            w.Player.City.EnsureLeaderHero();
            w.StartDirector(seed);
            return w;
        }

        private static IntegratedWorld RoundTrip(IntegratedWorld w)
        {
            SimClock clock;
            return IntegratedPersistence.Decode(IntegratedPersistence.Encode(w,new SimClock(10,8)),
                GameDataLoader.LoadFromResources(),IntegratedPersistence.LoadDefinition(),out clock);
        }

        [Test] public void ThreeSlotsRefundRemovalAndRestore()
        {
            var w=Create();
            var city=w.Player.City;
            int cap=city.PopulationCap, gold=city.Stock.Amount("gold");
            int power=w.Director.Tactical.Units[0].EffectiveAttack;
            string m;
            foreach (var p in new[]{Patron.Marshal,Patron.Steward,Patron.Scholar})
                Assert.IsTrue(w.ChangePatron(p,false,out m),m);
            Assert.IsFalse(w.ChangePatron(Patron.Marshal,false,out m));
            Assert.IsFalse(w.ChangePatron(Patron.Builder,false,out m));
            Assert.AreEqual(gold-300,city.Stock.Amount("gold"));
            Assert.Greater(w.Director.Tactical.Units[0].EffectiveAttack,power);
            Assert.AreEqual(cap+5,city.PopulationCap);
            w=RoundTrip(w);
            Assert.AreEqual(3,w.PatronCount);
            Assert.AreEqual(cap+5,w.Player.City.PopulationCap);
            Assert.IsTrue(w.ChangePatron(Patron.Steward,true,out m),m);
            Assert.AreEqual(gold-240,w.Player.City.Stock.Amount("gold"));
            Assert.AreEqual(cap,w.Player.City.PopulationCap);
            Assert.IsFalse(w.ChangePatron(Patron.Steward,true,out m));
            Assert.IsTrue(w.ChangePatron(Patron.Gardener,false,out m),m);
            var bad=w.Director.Capture();
            bad.Patrons=15;
            Assert.Throws<ArgumentException>(()=>DirectorWorldCoordinator.Restore(w.Director.Rules,bad));
        }

        [Test] public void ResearchFinishesFasterAndAffectsOnlyNewRecruits()
        {
            var w=Create();
            string m;
            Assert.IsTrue(w.ChangePatron(Patron.Scholar,false,out m),m);
            Assert.IsTrue(w.BeginDrill(out m),m);
            Assert.IsFalse(w.BeginDrill(out m));
            for(int i=0;i<60;i++)w.Tick();
            Assert.AreEqual(9000,w.Director.DrillLeft);
            w=RoundTrip(w);
            Assert.AreEqual(9000,w.Director.DrillLeft);
            for(int i=0;i<60;i++)w.Tick();
            Assert.AreEqual(1,w.Director.DrillLevel);
            Assert.IsTrue(w.TryResearchTechnology("military",out m),m);
            int n=w.Director.Tactical.Units.Count;
            w.Director.Spawners.GlobalAutoSpawnEnabled=true;
            var spawn=w.Director.Spawners.Spawners[0];
            int before=spawn.TotalSpawned;
            for(int i=0;i<300 && spawn.TotalSpawned==before;i++)w.Tick();
            Assert.AreEqual(before+1,spawn.TotalSpawned);
            Assert.AreEqual(1,w.Director.Tactical.Units[0].Tier);
            Assert.AreEqual(3,w.Director.Tactical.Units[n].Tier);
        }

        [TestCase("guild_market")]
        [TestCase("sun_garden")]
        [TestCase("study_hall")]
        [TestCase("public_bath")]
        public void DistrictBuildAndRestore(string id)
        {
            var w=Create(2);
            var c=w.Player.City;
            var def=c.Definitions.FindBuilding(id);
            Assert.IsTrue(w.CanBuild(id));
            for(int y=11;y<=22;y++)for(int x=12;x<=23;x++)
            {
                var cell=new Cell(x,y);
                if(c.ValidateAutoPlacement(def,cell)!=CommandError.None)continue;
                var build=c.PlaceBuildingAuto(id,cell);
                Assert.IsTrue(build.Success,build.Error.ToString());
                var b=c.FindBuilding(build.Value);
                for(int i=0;i<400 && !b.Completed;i++)w.Tick();
                Assert.IsTrue(b.Completed);
                string m;
                if(id=="study_hall")Assert.IsTrue(w.BeginDrill(out m),m);
                if(id=="sun_garden")Assert.IsTrue(w.ChangePatron(Patron.Gardener,false,out m),m);
                if(id=="guild_market")
                {
                    c.Stock.Deposit("food",200);
                    Assert.IsTrue(w.ChangePatron(Patron.Builder,false,out m),m);
                }
                int gold=c.Stock.Amount("gold");
                for(int i=0;i<120;i++)w.Tick();
                if(id=="guild_market")Assert.Greater(c.Stock.Amount("gold"),gold);
                if(id=="sun_garden")Assert.AreEqual(10,b.FoodProduced);
                if(id=="study_hall")Assert.AreEqual(1,w.Director.DrillLevel);
                if(id=="public_bath")Assert.AreEqual(6,w.Director.Civic.BathBonus);
                Assert.IsTrue(RoundTrip(w).Player.City.FindBuilding(build.Value).Completed);
                return;
            }
            Assert.Fail("No legal placement");
        }

        [Test] public void RaidReportSurvivesRepairClearAndReload()
        {
            var w=Create();
            w.Tick();
            var d=w.Director;
            var c=d.Hero.CastleCell;
            var raid=RaidAt(c.X+.5,c.Y+.5,40);
            raid.Stage=3;
            raid.Monsters[0].Hp=22;
            d.Tribulation.Restore(raid);
            Assert.True(d.Tribulation.BossWave);
            Assert.AreEqual(9,d.Tribulation.WaveSize);
            d.Tribulation.Update(.1,c,30,30,w.PlayerDirectorLedger,d.Rng,null,null,0,null,0,d.Civic);
            Assert.AreEqual(20,d.Tribulation.KeepDamage);
            string msg;
            Assert.True(d.Civic.RepairStructure(d.Keep.BuildingId,w.PlayerDirectorLedger,null,0,out msg));
            w=RoundTrip(w);
            d=w.Director;
            Assert.False(d.Tribulation.HasReport);
            Assert.AreEqual(20,d.Tribulation.KeepDamage);
            for(int i=0;i<20 && d.Tribulation.IsWaveActive;i++)w.Tick();
            d=RoundTrip(w).Director;
            Assert.True(d.Tribulation.HasReport);
            Assert.AreEqual(20,d.Tribulation.LastKeepDamage);
            Assert.AreEqual(4,d.Tribulation.Stage);
            Assert.False(d.Spawners.GlobalAutoSpawnEnabled);
            d.Tribulation.TriggerWaveNow(c,30,30,d.Rng,null,0);
            Assert.AreEqual(0,d.Tribulation.KeepDamage);
            Assert.AreEqual(d.Tribulation.WaveSize,d.Tribulation.LivingCount);
        }

        [TestCase(false,0)]
        [TestCase(true,0)]
        [TestCase(true,2)]
        [TestCase(true,4)]
        [TestCase(true,6)]
        public void SiegeEndurance(bool defended,int seat)
        {
            bool extended=defended && Environment.GetEnvironmentVariable("LN_LONG_RAIDS")=="1";
            foreach(int seed in extended?new[]{708,1307,2411}:new[]{708})
                RunRaidScenario(defended,seat,seed,extended?216000:108000);
        }

        private static void RunRaidScenario(bool defended,int seat,int seed,int limit)
        {
            var w=Create(seat,seed);
            var d=w.Director;
            d.Spawners.GlobalAutoSpawnEnabled=true;
            if(defended)
            {
                w.SetRealmDirection(RealmDirection.Expansion);
                string message;
                Assert.True(w.ChangePatron(Patron.Mason,false,out message));
                Assert.True(w.ChangePatron(Patron.Marshal,false,out message));
                var heroes=new GrailHeroEntrySnapshot[3];
                string[] types={"earth_titan","storm_sage","tide_keeper"};
                for(int i=0;i<3;i++) heroes[i]=new GrailHeroEntrySnapshot{Id=i+1,ArchetypeId=types[i],
                    Name=types[i],StarGrade=3,Hp=500,X=d.Hero.CastleCell.X+.5+i,Y=d.Hero.CastleCell.Y+.5};
                d.GrailHeroes.Restore(new GrailHeroSnapshot{Heroes=heroes,GuardHome=true});
            }
            var log=new System.Collections.Generic.List<DirectorEvent>();
            var cityLog=new System.Collections.Generic.List<GameEvent>();
            for(int i=0;i<limit && !d.Tribulation.Fallen;i++)
            {
                w.Tick();
                if(i%100==0)
                {
                    log.Clear(); d.DrainEvents(log);
                    foreach(var nation in w.Nations){cityLog.Clear(); nation.City.DrainEvents(cityLog);}
                }
            }
            UnityEngine.Debug.Log("SiegeEndurance defended="+defended+" seed="+seed+" race="+w.Player.Race.id+" seconds="+(w.TickCount/10)+" stage="+d.Tribulation.Stage+
                " fallen="+d.Tribulation.Fallen+" army="+d.Tactical.Units.Count+" keep="+d.Keep.Durability);
            Assert.Greater(d.Tribulation.HighestClearedStage,0);
            if(defended) Assert.GreaterOrEqual(w.TickCount,18000);
            Assert.GreaterOrEqual(d.Keep.Durability,1);
        }

        private static TribulationSnapshot RaidAt(double x,double y,int damage=20)
        {
            return new TribulationSnapshot{Stage=1,IsWaveActive=true,Monsters=new[]{
                new TribulationMonsterSnapshot{Id=1,Hp=300,MaxHp=300,Attack=damage,X=x,Y=y}
            }};
        }

        [Test] public void SoldiersInterceptAndPriestHealsThem()
        {
            var w=Create();
            var d=w.Director;
            var u=d.Tactical.Units[0];
            d.Tribulation.Restore(RaidAt(u.X,u.Y,32));
            int hp=u.Hp;
            w.Tick();
            Assert.Less(u.Hp,hp);
            Assert.Less(d.Tribulation.Monsters[0].Hp,282);
            int injured=u.Hp;
            d.GrailHeroes.Restore(new GrailHeroSnapshot{GuardHome=true, Heroes=new[]{
                new GrailHeroEntrySnapshot{Id=1,ArchetypeId="tide_keeper",StarGrade=1,Hp=155,X=u.X,Y=u.Y}
            }});
            w.Tick();
            Assert.Greater(u.Hp,injured);
            var loaded=RoundTrip(w).Director;
            Assert.IsTrue(loaded.GrailHeroes.GuardHome);
            Assert.Greater(loaded.GrailHeroes.Heroes[0].AttackCooldown,0);
            Assert.Greater(loaded.Tribulation.Monsters[0].AttackCooldown,0);
        }

        [Test] public void FieldHeroStrikesEnemyWithoutHittingAllies()
        {
            var w=Create();
            var d=w.Director;
            var enemy=System.Linq.Enumerable.First(d.Tactical.Units,u=>u.FactionIndex!=w.PlayerIndex);
            var friendly=d.Tactical.Units[0];
            int hp=enemy.Hp,own=friendly.Hp;
            d.GrailHeroes.Restore(new GrailHeroSnapshot{Heroes=new[]{
                new GrailHeroEntrySnapshot{Id=1,ArchetypeId="holy_judge",StarGrade=1,Hp=155,X=enemy.X,Y=enemy.Y}
            }});
            d.GrailHeroes.Update(.1,d.Hero.CastleCell,d.Tribulation,null,0,d.Tactical,w.PlayerIndex);
            Assert.Less(enemy.Hp,hp);
            Assert.AreEqual(own,friendly.Hp);
        }

        [Test] public void KeepIsFortifiedRepairableAndFallStopsWorld()
        {
            var w=Create();
            w.Tick();
            var d=w.Director;
            var c=d.Hero.CastleCell;
            string msg;
            Assert.True(w.ChangePatron(Patron.Mason,false,out msg));
            var raid=RaidAt(c.X+.5,c.Y+.5,80);
            d.Tribulation.Restore(raid);
            int full=d.Keep.Durability;
            d.Tribulation.Update(.1,c,30,30,w.PlayerDirectorLedger,d.Rng,null,null,0,null,0,d.Civic);
            Assert.AreEqual(full-20,d.Keep.Durability);
            Assert.True(d.Civic.RepairStructure(d.Keep.BuildingId,w.PlayerDirectorLedger,null,0,out msg),msg);
            Assert.AreEqual(full,d.Keep.Durability);
            d.Tribulation.Restore(RaidAt(c.X+.5,c.Y+.5,3000));
            d.Tribulation.Update(.1,c,30,30,w.PlayerDirectorLedger,d.Rng,null,null,0,null,0,d.Civic);
            Assert.True(d.Tribulation.Fallen);
            w=RoundTrip(w);
            long t=w.TickCount;
            w.Tick();
            Assert.AreEqual(t,w.TickCount);
        }

        [Test] public void WaterHealingAndChainLightningUseDistinctTargets()
        {
            var w=Create();
            var heroes=w.Director.GrailHeroes;
            heroes.Restore(new GrailHeroSnapshot { Heroes=new[]{
                new GrailHeroEntrySnapshot{Id=1,ArchetypeId="tide_keeper",StarGrade=1,Hp=155,X=10,Y=10},
                new GrailHeroEntrySnapshot{Id=2,ArchetypeId="storm_sage",StarGrade=1,Hp=5,X=10,Y=10}
            }});
            var wave=w.Director.Tribulation;
            wave.Restore(new TribulationSnapshot{ Monsters=new[]{
                new TribulationMonsterSnapshot{Id=1,Hp=100,MaxHp=100,X=11,Y=10},
                new TribulationMonsterSnapshot{Id=2,Hp=100,MaxHp=100,X=12,Y=10},
                new TribulationMonsterSnapshot{Id=3,Hp=100,MaxHp=100,X=18,Y=10}
            }});
            heroes.Update(.1,w.Director.Hero.CastleCell,wave,null,0);
            Assert.Greater(heroes.Heroes[1].Hp,5);
            Assert.Less(wave.Monsters[0].Hp,100);
            Assert.Less(wave.Monsters[1].Hp,100);
            Assert.AreEqual(100,wave.Monsters[2].Hp);
        }
    }
}
