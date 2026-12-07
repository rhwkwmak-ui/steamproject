using LivingNation.Core.Sim;
using LivingNation.Presentation;
using NUnit.Framework;

namespace LivingNation.Tests
{
    public sealed class CouncilSaveTests
    {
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
