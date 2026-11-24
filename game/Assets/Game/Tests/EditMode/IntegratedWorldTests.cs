using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.Presentation;
using NUnit.Framework;
using UnityEngine;
namespace LivingNation.Tests
{
    public sealed class IntegratedWorldTests
    {
        private IntegratedWorld Create(int player=0)
        { var s=GameDataLoader.LoadFromResources();return new IntegratedWorld(IntegratedPersistence.LoadDefinition(),s.Definitions,s.Map,player); }
        private Building Build(IntegratedWorld world,string id)
        {
            var city=world.Player.City;var def=city.Definitions.FindBuilding(id);var ids=new List<int>();foreach(var u in city.Units)ids.Add(u.Id);
            for(int y=10;y<26;y++)for(int x=10;x<26;x++)if(city.ValidatePlacement(def,new Cell(x,y))==CommandError.None)
            {
                var result=city.PlaceBuilding(id,new Cell(x,y),ids);Assert.That(result.Success,Is.True,result.Error.ToString());
                for(int t=0;t<1500&&!city.FindBuilding(result.Value).Completed;t++)world.Tick();
                var b=city.FindBuilding(result.Value);Assert.That(b.Completed,Is.True,"Construction timed out");return b;
            }
            Assert.Fail("No site");return null;
        }
        [Test] public void RealDataSupportsAllFourRacesAndEightDistinctLeaders()
        {
            for(int i=0;i<8;i++){var w=Create(i);Assert.That(w.Nations.Count,Is.EqualTo(8));Assert.That(w.Relationships.Count,Is.EqualTo(7));Assert.That(w.Player.City.Buildings[0].Def.Id,Is.EqualTo(w.Player.Race.castle));Assert.That(w.Player.City.Units[0].Def.Id,Is.EqualTo(w.Player.Race.worker));}
        }
        [Test] public void RealCityTradeMarketAndJsonSaveFormOneWorkingLoop()
        {
            var w=Create();var b=Build(w,"human_field");w.AssignWorkers(b.Id,1);
            for(int t=0;t<100;t++)w.Tick();Assert.That(w.Player.FoodProduced,Is.GreaterThan(0));
            string reason;Assert.That(w.NegotiateTreaty("elf.m",true,out reason),Is.True,reason);
            Assert.That(w.Trade("elf.m","food",20,"gold",10,out reason),Is.True,reason);
            Assert.That(w.Invest(w.Companies[2].Definition.id,true,2,out reason),Is.True,reason);
            var setup=GameDataLoader.LoadFromResources();var clock=new SimClock(setup.Definitions.Rules.TicksPerSecond,setup.Config.rules.maxTicksPerFrame);clock.SetSpeed(5);clock.TogglePause();
            string json=IntegratedPersistence.Encode(w,clock);SimClock loadedClock;
            var restored=IntegratedPersistence.Decode(json,setup,w.Definition,out loadedClock);
            Assert.That(loadedClock.Paused,Is.True);Assert.That(loadedClock.Speed,Is.EqualTo(5));
            Assert.That(restored.Companies[2].Holding,Is.EqualTo(2));Assert.That(restored.Relation("elf.m").TradeTreaty,Is.True);
            for(int t=0;t<300;t++){w.Tick();restored.Tick();}
            Assert.That(JsonUtility.ToJson(restored.Capture()),Is.EqualTo(JsonUtility.ToJson(w.Capture())),"Future state diverged after JSON round-trip.");
        }
        [Test] public void ElvesBuildAndProduceWithoutAssignedWorkers()
        {
            var w=Create(2);var b=Build(w,"elf_pool");for(int t=0;t<100;t++)w.Tick();
            Assert.That(w.AssignedWorkers(w.Player,b.Id),Is.Zero);Assert.That(w.Player.FoodProduced,Is.GreaterThan(0));
            Assert.That(w.AssignWorkers(b.Id,1),Does.Contain("마법"));
        }
        [Test] public void ZergConstructionConsumesExactlyOneWorkerAndCompletesItself()
        {
            var w=Create(6);int before=w.Player.City.Units.Count;Build(w,"zerg_nutrient");
            Assert.That(w.Player.City.Units.Count,Is.EqualTo(before-1));
        }
        [Test] public void HumanDiversityBonusIsAppliedOnceAndCapped()
        {
            var w=Create();var field=Build(w,"human_field");double before=w.ProductionMultiplier(w.Player,field);Build(w,"human_pigs");
            Assert.That(w.ProductionMultiplier(w.Player,field),Is.EqualTo(before+w.Player.Race.diversityBonus).Within(.0001));
            Assert.That(w.ProductionMultiplier(w.Player,field),Is.LessThanOrEqualTo(w.Player.Race.maxBonus));
        }
        [Test] public void RallyPointAndMovingCargoSurviveJsonRoundTrip()
        {
            var w=Create();var city=w.Player.City;var ids=new List<int>();foreach(var u in city.Units)ids.Add(u.Id);
            ResourceNode wood=null;foreach(var node in city.Nodes)if(node.Def.Id=="wood"){wood=node;break;}
            Assert.That(city.SetRallyPoint(city.Buildings[0].Id,wood.Cell).Success,Is.True);
            Assert.That(city.Gather(ids,wood.Id).Success,Is.True);for(int t=0;t<25;t++)w.Tick();
            var setup=GameDataLoader.LoadFromResources();var clock=new SimClock(10,10);SimClock restoredClock;
            var restored=IntegratedPersistence.Decode(IntegratedPersistence.Encode(w,clock),setup,w.Definition,out restoredClock);
            var keep=restored.Player.City.Buildings[0];Assert.That(keep.HasRally,Is.True);Assert.That(keep.RallyNodeId,Is.EqualTo(wood.Id));Assert.That(keep.RallyResourceId,Is.EqualTo("wood"));
            for(int t=0;t<700;t++){w.Tick();restored.Tick();}
            Assert.That(JsonUtility.ToJson(restored.Capture()),Is.EqualTo(JsonUtility.ToJson(w.Capture())));
        }
        [Test] public void TreatyChangesOnlyAffectedNationRiskAndOutlook()
        {
            var a=Create();var b=Create();a.AiEnabled=b.AiEnabled=false;string reason;
            Assert.That(a.NegotiateTreaty("elf.m",true,out reason),Is.True,reason);
            for(int t=0;t<50;t++){a.Tick();b.Tick();}
            Assert.That(a.Companies[2].PoliticalRisk,Is.LessThan(b.Companies[2].PoliticalRisk));
            Assert.That(a.Companies[2].Fundamental,Is.GreaterThan(b.Companies[2].Fundamental));
            Assert.That(a.Companies[4].Fundamental,Is.EqualTo(b.Companies[4].Fundamental));
        }
        [Test] public void ElfForestAdjacencyUsesDataBonus()
        {
            var w=Create(2);var city=w.Player.City;var def=city.Definitions.FindBuilding("elf_pool");
            for(int y=1;y<30;y++)for(int x=1;x<30;x++)
            {
                var cell=new Cell(x,y);if(city.ValidatePlacement(def,cell)!=CommandError.None)continue;
                bool forest=false,water=false;
                for(int yy=y-1;yy<=y+def.Size;yy++)for(int xx=x-1;xx<=x+def.Size;xx++)
                {var c=new Cell(xx,yy);var n=city.FindNode(city.Map.NodeAt(c));if(n!=null&&n.Def.Id=="wood")forest=true;var terrain=city.Map.TerrainAt(c);if(terrain!=null&&terrain.Id=="water")water=true;}
                if(!forest)continue;var result=city.PlaceBuilding(def.Id,cell,new List<int>());Assert.That(result.Success,Is.True);
                for(int t=0;t<100;t++)w.Tick();var building=city.FindBuilding(result.Value);
                double expected=Math.Min(w.Player.Race.maxBonus,w.Player.Race.foodBonus+w.Player.Race.forestBonus+(water?w.Player.Race.lakeBonus:0));
                Assert.That(w.ProductionMultiplier(w.Player,building),Is.EqualTo(expected).Within(.00001));return;
            }
            Assert.Fail("No valid forest-adjacent site in real map.");
        }
        [Test] public void JsonPreservesExactProgressNumbersAndRejectsMissingBits()
        {
            var w=Create();var setup=GameDataLoader.LoadFromResources();var clock=new SimClock(10,10);clock.Advance(.073);
            for(int t=0;t<1181;t++)w.Tick();
            string json=IntegratedPersistence.Encode(w,clock);SimClock copyClock;
            var restored=IntegratedPersistence.Decode(json,setup,w.Definition,out copyClock);
            Assert.That(JsonUtility.ToJson(restored.Capture()),Is.EqualTo(JsonUtility.ToJson(w.Capture())));
            Assert.That(BitConverter.DoubleToInt64Bits(copyClock.PendingSeconds),Is.EqualTo(BitConverter.DoubleToInt64Bits(clock.PendingSeconds)));
            var corrupt=JsonUtility.FromJson<IntegratedSave>(json);corrupt.preciseNumbers=new long[0];
            Assert.Throws<System.IO.InvalidDataException>(()=>IntegratedPersistence.Decode(JsonUtility.ToJson(corrupt),setup,w.Definition,out copyClock));
            for(int t=0;t<500;t++){w.Tick();restored.Tick();}
            Assert.That(JsonUtility.ToJson(restored.Capture()),Is.EqualTo(JsonUtility.ToJson(w.Capture())));
        }
        [Test] public void UnsupportedJsonLeavesCurrentWorldUntouched()
        {
            var w=Create();var setup=GameDataLoader.LoadFromResources();var clock=new SimClock(10,5);
            var save=JsonUtility.FromJson<IntegratedSave>(IntegratedPersistence.Encode(w,clock));save.schema=999;
            string before=JsonUtility.ToJson(w.Capture());SimClock ignored;
            Assert.Throws<System.IO.InvalidDataException>(()=>IntegratedPersistence.Decode(JsonUtility.ToJson(save),setup,w.Definition,out ignored));
            Assert.That(JsonUtility.ToJson(w.Capture()),Is.EqualTo(before));
        }
    }
}