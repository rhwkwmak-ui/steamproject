using System;
using System.Collections.Generic;
using LivingNation.Core;

namespace LivingNation.Core.Sim
{
    [Serializable] public sealed class CellSnapshot { public int x,y; }
    [Serializable] public sealed class ResourceSnapshot { public string id;public int amount; }
    [Serializable] public sealed class NodeSnapshot { public int id,x,y,initial,remaining;public string definition; }
    [Serializable] public sealed class BuildingSnapshot
    { public int id,x,y,queued,level,foodProduced,rallyX,rallyY,rallyNode;public bool hasRally;public string rallyResource;public string definition;public bool completed,autoCrew;public double build,train,production; }
    [Serializable] public sealed class UnitSnapshot
    {
        public int id,state,carry,target,construction,dropoff,pathIndex,farm,resumeNode;public string definition,carryResource,gatherResource,resumeGather;
        public double x,y,previousX,previousY,gather;public int goalX,goalY;public CellSnapshot[] path;
    }
    [Serializable] public sealed class CitySnapshot
    { public int version=1,width,height,nextId;public long tick;public string[] rows;public ResourceSnapshot[] resources;public NodeSnapshot[] nodes;public BuildingSnapshot[] buildings;public UnitSnapshot[] units; }
    public sealed partial class GameSimulation
    {
        public RaceRule RacialRules { get; internal set; }
        private CommandError ValidateRacialConstruction(BuildingDef def,IList<int> builders,out Unit consumed)
        {
            consumed=null;if(RacialRules==null)return CommandError.None;
            if(RacialRules.buildable!=null && Array.IndexOf(RacialRules.buildable,def.Id)<0)return CommandError.NotBuildable;
            if(RacialRules.consumeBuilder)
            {
                var candidates=Resolve(builders,false,true);
                if(candidates.Count==0)return CommandError.NoUnits;
                consumed=candidates[0];
                if(consumed.CarryAmount>0)return CommandError.NoUnits;
            }
            return CommandError.None;
        }
        internal void SeedBuilding(string id)
        {
            var def=Definitions.FindBuilding(id);if(def==null)throw new ArgumentException("Unknown initial building.");
            for(int y=1;y<Map.Height-def.Size;y++)for(int x=1;x<Map.Width-def.Size;x++)
                if(ValidatePlacement(def,new Cell(x,y))==CommandError.None){CreateBuilding(def,new Cell(x,y),true);RecomputeCapacities();return;}
            throw new InvalidOperationException("No room for initial food building.");
        }
        public CitySnapshot Capture()
        {
            var save=new CitySnapshot{width=Map.Width,height=Map.Height,nextId=nextId,tick=TickCount,rows=new string[Map.Height],resources=new ResourceSnapshot[Stock.ResourceIds.Count],nodes=new NodeSnapshot[nodes.Count],buildings=new BuildingSnapshot[buildings.Count],units=new UnitSnapshot[units.Count]};
            for(int y=0;y<Map.Height;y++){var row=new char[Map.Width];for(int x=0;x<Map.Width;x++)row[x]=Map.TerrainAt(new Cell(x,y)).Symbol;save.rows[y]=new string(row);}
            for(int i=0;i<Stock.ResourceIds.Count;i++){string id=Stock.ResourceIds[i];save.resources[i]=new ResourceSnapshot{id=id,amount=Stock.Amount(id)};}
            for(int i=0;i<nodes.Count;i++){var n=nodes[i];save.nodes[i]=new NodeSnapshot{id=n.Id,definition=n.Def.Id,x=n.Cell.X,y=n.Cell.Y,initial=n.Initial,remaining=n.Remaining};}
            for(int i=0;i<buildings.Count;i++){var b=buildings[i];save.buildings[i]=new BuildingSnapshot{id=b.Id,definition=b.Def.Id,x=b.Origin.X,y=b.Origin.Y,completed=b.Completed,autoCrew=b.AutoCrew,build=b.BuildProgress,train=b.TrainProgress,queued=b.QueuedUnits,production=b.ProductionProgress,level=b.Level,foodProduced=b.FoodProduced,hasRally=b.HasRally,rallyX=b.RallyCell.X,rallyY=b.RallyCell.Y,rallyNode=b.RallyNodeId,rallyResource=b.RallyResourceId};}
            for(int i=0;i<units.Count;i++)
            {
                var u=units[i];var s=new UnitSnapshot{id=u.Id,definition=u.Def.Id,x=u.X,y=u.Y,previousX=u.PreviousX,previousY=u.PreviousY,state=(int)u.State,carry=u.CarryAmount,carryResource=u.CarryResourceId,gatherResource=u.GatherResourceId,target=u.TargetNodeId,construction=u.ConstructionId,dropoff=u.DropOffId,pathIndex=u.PathIndex,gather=u.GatherProgress,goalX=u.MoveGoal.X,goalY=u.MoveGoal.Y,farm=u.ProductionBuildingId,resumeNode=u.ResumeNodeId,resumeGather=u.ResumeGatherResourceId,path=new CellSnapshot[u.Path.Count]};
                for(int k=0;k<u.Path.Count;k++)s.path[k]=new CellSnapshot{x=u.Path[k].X,y=u.Path[k].Y};save.units[i]=s;
            }
            return save;
        }
        public static GameSimulation Restore(GameDefinitions definitions,CitySnapshot save)
        {
            if(save==null||save.version!=1||save.tick<0||save.nodes==null||save.buildings==null||save.units==null||save.resources==null||save.nodes.Length+save.buildings.Length+save.units.Length>20000)throw new ArgumentException("Unsupported or invalid city save.");
            var map=new MapDef(save.width,save.height,save.rows,null,null,null);var city=new GameSimulation(definitions,map);var ids=new HashSet<int>();int maxId=0;
            foreach(var s in save.buildings)
            {
                var def=s==null?null:definitions.FindBuilding(s.definition);
                if(def==null||s.id<1||!ids.Add(s.id)||!WorldDefinition.Finite(s.build)||s.build<0||s.build>def.BuildSeconds||!WorldDefinition.Finite(s.train)||s.train<0||s.queued<0||s.queued>definitions.Rules.MaxTrainQueue||s.level!=1||!WorldDefinition.Finite(s.production)||s.production<0||s.foodProduced<0||city.ValidatePlacement(def,new Cell(s.x,s.y))!=CommandError.None)throw new ArgumentException("Invalid saved building.");
                var b=new Building(s.id,def,new Cell(s.x,s.y),s.completed){AutoCrew=s.autoCrew,BuildProgress=s.build,TrainProgress=s.train,QueuedUnits=s.queued,ProductionProgress=s.production,Level=s.level,FoodProduced=s.foodProduced,HasRally=s.hasRally,RallyCell=new Cell(s.rallyX,s.rallyY),RallyNodeId=s.rallyNode,RallyResourceId=s.rallyResource};city.buildings.Add(b);city.buildingById.Add(b.Id,b);b.CollectCells(city.footprintCells);foreach(var cell in city.footprintCells)city.Map.SetBuilding(cell,b.Id);maxId=Math.Max(maxId,b.Id);
            }
            city.RecomputeCapacities();
            foreach(var s in save.nodes)
            {
                var def=s==null?null:definitions.FindResource(s.definition);var cell=s==null?default(Cell):new Cell(s.x,s.y);
                if(def==null||s.id<1||!ids.Add(s.id)||s.initial<1||s.remaining<1||s.remaining>s.initial||!city.Map.IsPassable(cell))throw new ArgumentException("Invalid saved resource node.");
                var n=new ResourceNode(s.id,def,cell,s.initial){Remaining=s.remaining};city.nodes.Add(n);city.nodeById.Add(n.Id,n);city.Map.SetNode(cell,n.Id);maxId=Math.Max(maxId,n.Id);
            }
            foreach(var s in save.units)
            {
                var def=s==null?null:definitions.FindUnit(s.definition);
                if(def==null||s.id<1||!ids.Add(s.id)||!WorldDefinition.Finite(s.x)||!WorldDefinition.Finite(s.y)||s.x<0||s.x>=save.width||s.y<0||s.y>=save.height||!WorldDefinition.Finite(s.previousX)||!WorldDefinition.Finite(s.previousY)||!WorldDefinition.Finite(s.gather)||s.gather<0||!Enum.IsDefined(typeof(UnitState),s.state)||s.carry<0||s.carry>def.CarryCapacity||s.path==null||s.path.Length>save.width*save.height||s.pathIndex<0||s.pathIndex>s.path.Length||(s.carry>0&&definitions.FindResource(s.carryResource)==null))throw new ArgumentException("Invalid saved unit.");
                if(def.IsLeaderHero && (city.LeaderHero!=null || s.farm!=0 || s.construction!=0 || (s.state!=(int)UnitState.Idle && s.state!=(int)UnitState.Moving)))throw new ArgumentException("Invalid saved leader hero.");
                var u=new Unit(s.id,def,new Cell((int)s.x,(int)s.y)){X=s.x,Y=s.y,PreviousX=s.previousX,PreviousY=s.previousY,State=(UnitState)s.state,CarryAmount=s.carry,CarryResourceId=s.carryResource,GatherResourceId=s.gatherResource,TargetNodeId=s.target,ConstructionId=s.construction,DropOffId=s.dropoff,PathIndex=s.pathIndex,GatherProgress=s.gather,MoveGoal=new Cell(s.goalX,s.goalY),ProductionBuildingId=s.farm,ResumeNodeId=s.resumeNode,ResumeGatherResourceId=s.resumeGather};
                if(s.farm!=0 && city.FindBuilding(s.farm)==null)throw new ArgumentException("Saved labor target missing.");
                foreach(var p in s.path){if(p==null||!city.Map.InBounds(new Cell(p.x,p.y)))throw new ArgumentException("Invalid saved path.");u.Path.Add(new Cell(p.x,p.y));}city.units.Add(u);city.unitById.Add(u.Id,u);maxId=Math.Max(maxId,u.Id);
            }
            var resourcesSeen=new HashSet<string>();foreach(var r in save.resources){if(r==null||definitions.FindResource(r.id)==null||!resourcesSeen.Add(r.id)||r.amount<0||r.amount>city.Stock.Capacity(r.id))throw new ArgumentException("Invalid saved ledger.");city.Stock.SetStartingAmount(r.id,r.amount);}
            if(resourcesSeen.Count!=definitions.Resources.Count||save.nextId<=maxId||save.nextId==int.MaxValue)throw new ArgumentException("Invalid save ids/resources.");
            city.nextId=save.nextId;city.TickCount=save.tick;city.events.Clear();return city;
        }
    }
}
