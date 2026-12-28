using LivingNation.Core.Sim;
using LivingNation.Presentation;
using NUnit.Framework;

namespace LivingNation.Tests
{
    public sealed class CouncilSaveTests
    {
        [Test] public void CampaignWithoutDirectorCanResumeAndSaveAgain()
        {
            var setup=GameDataLoader.LoadFromResources();
            var rules=IntegratedPersistence.LoadDefinition();
            var clock=new SimClock(setup.Definitions.Rules.TicksPerSecond,setup.Config.rules.maxTicksPerFrame);
            bool external=System.Environment.GetEnvironmentVariable("LN_SCHEMA2_QA")=="1";
            string json=external
                ? System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath,"../../artifacts/legacyQA/schema2.json"))
                : IntegratedPersistence.Encode(new IntegratedWorld(rules,setup.Definitions,setup.Map,0),clock);
            var w=IntegratedPersistence.Decode(json,setup,rules,out clock);
            Assert.False(w.HasDirector);
            int sites=w.Player.City.Buildings.Count;
            long ticks=w.TickCount;
            if(external){Assert.AreEqual(1167,ticks);Assert.AreEqual(3,sites);}
            int food=w.Player.City.Stock.Amount("food");
            PrototypeBootstrap.PrepareCampaign(w);
            Assert.NotNull(w.Director.Keep);
            Assert.NotNull(w.Ledger);
            Assert.True(w.Director.Spawners.GlobalAutoSpawnEnabled);
            Assert.AreEqual(food,w.Player.City.Stock.Amount("food"));
            Assert.AreEqual(sites,w.Player.City.Buildings.Count);
            Assert.AreEqual(ticks,w.TickCount);
            var director=w.Director;
            director.Spawners.GlobalAutoSpawnEnabled=false;
            PrototypeBootstrap.PrepareCampaign(w);
            Assert.AreSame(director,w.Director);
            for(int i=0;i<200;i++)w.Tick();
            var reloaded=IntegratedPersistence.Decode(IntegratedPersistence.Encode(w,clock),
                GameDataLoader.LoadFromResources(),rules,out clock);
            Assert.AreEqual(ticks+200,reloaded.TickCount);
            Assert.AreEqual(8,reloaded.Nations.Count);
            Assert.NotNull(reloaded.Player.City.LeaderHero);
            Assert.False(reloaded.Director.Spawners.GlobalAutoSpawnEnabled);
            Assert.AreEqual(w.Player.City.Stock.Amount("food"),reloaded.Player.City.Stock.Amount("food"));
            reloaded.Tick();
            Assert.AreEqual(ticks+201,reloaded.TickCount);
        }

        [Test] public void CampaignPreservesCourtsAndFutureChoicesThroughUnityJson()
        {
            var setup=GameDataLoader.LoadFromResources();
            var rules=IntegratedPersistence.LoadDefinition();
            var world=new IntegratedWorld(rules,setup.Definitions,setup.Map,0);
            world.StartCouncil(7031);
            for(int i=0;i<180;i++)world.Tick();
            var clock=new SimClock(setup.Definitions.Rules.TicksPerSecond,setup.Config.rules.maxTicksPerFrame);
            SimClock otherClock;
            var loaded=IntegratedPersistence.Decode(IntegratedPersistence.Encode(world,clock),setup,rules,out otherClock);
            Assert.IsTrue(loaded.HasCouncil);
            for(int i=0;i<world.Nations.Count;i++)Assert.AreEqual(world.StyleOf(i),loaded.StyleOf(i));
            for(int i=0;i<150;i++){world.Tick();loaded.Tick();}
            Assert.AreEqual(IntegratedPersistence.Encode(world,clock),IntegratedPersistence.Encode(loaded,otherClock));
        }
        [Test] public void TerrainClassificationMatchesNavigation()
        {
            var setup=GameDataLoader.LoadFromResources();var map=setup.CreateSimulation().Map;
            var symbols=new System.Collections.Generic.HashSet<char>();
            for(int y=0;y<map.Height;y++)for(int x=0;x<map.Width;x++){
                var cell=new LivingNation.Core.Cell(x,y);var tile=map.TerrainAt(cell);symbols.Add(tile.Symbol);
                if(tile.Id=="sea" || tile.Id=="water" || tile.Id=="rock")Assert.IsFalse(map.IsPassable(cell));
                if(tile.Id=="desert")Assert.IsTrue(tile.Passable);
            }
            CollectionAssert.IsSubsetOf(new[]{'O','~',':','#','.'},symbols);
        }
    }
}
