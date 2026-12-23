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
        private static IntegratedWorld Create(int seat = 0)
        {
            var setup = GameDataLoader.LoadFromResources();
            var w = new IntegratedWorld(IntegratedPersistence.LoadDefinition(),setup.Definitions,setup.Map,seat);
            w.Player.City.EnsureLeaderHero();
            w.StartDirector(708);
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
