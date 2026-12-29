using System;
using System.Collections.Generic;
using LivingNation.ZeldaDirector;

namespace LivingNation.Core.Sim
{
    [Serializable] public sealed class NationSnapshot { public string id;public CitySnapshot city;public int produced,consumed;public double consumption; }
    [Serializable] public sealed class RelationSnapshot { public string id,reason;public int friendship,trust,tension;public bool treaty,pending;public long changed,volume; }
    [Serializable] public sealed class CompanySnapshot
    {public string id;public int price,available,holding,liquidity,production,netOrders;public double fundamental,risk;public long basis,realized,sales,costs,trade;public int[] history;}
    // version 1: player↔AI relations only. version 2: full DiplomacyState (relations left empty; v1 is migrated on load).
    [Serializable] public sealed class WorldSnapshot
    {public LedgerHistory history;public LivingSnapshot living;public int version=3,player;public bool hasCouncil;public CouncilSnapshot council;public bool hasDirector;public DirectorWorldSnapshot director;public long tick,nextEvent,exchangeGold,fees;public uint random;public bool ai;public NationSnapshot[] nations;public RelationSnapshot[] relations;public DiplomacySnapshot diplomacy;public CompanySnapshot[] companies;public WorldEvent[] news;public InvestmentTrade[] trades;}
    public sealed partial class IntegratedWorld
    {
        public const int SaveVersion=3;
        public WorldSnapshot Capture()
        {
            var save=new WorldSnapshot{history=Ledger==null?null:Ledger.Capture(),living=CaptureLife(),version=SaveVersion,hasCouncil=HasCouncil,council=CaptureCouncil(),hasDirector=HasDirector,director=CaptureDirector(),player=PlayerIndex,tick=TickCount,nextEvent=nextEvent,exchangeGold=ExchangeGold,fees=FeesCollected,random=random,ai=AiEnabled,nations=new NationSnapshot[Nations.Count],relations=new RelationSnapshot[0],diplomacy=DiplomacySave.Capture(this),companies=new CompanySnapshot[Companies.Count],news=news.ToArray(),trades=trades.ToArray()};
            for(int i=0;i<Nations.Count;i++){var n=Nations[i];save.nations[i]=new NationSnapshot{id=n.Leader.id,city=n.City.Capture(),produced=n.FoodProduced,consumed=n.FoodConsumed,consumption=n.consumptionRemainder};}
            for(int i=0;i<Companies.Count;i++){var c=Companies[i];save.companies[i]=new CompanySnapshot{id=c.Definition.id,price=c.Price,available=c.Available,holding=c.Holding,liquidity=c.LiquidityUsed,netOrders=c.netOrders,fundamental=c.Fundamental,risk=c.PoliticalRisk,basis=c.CostBasis,realized=c.RealizedProfit,sales=c.Sales,costs=c.Costs,production=c.productionAtLastUpdate,trade=c.tradeAtLastUpdate,history=c.history.ToArray()};}
            return save;
        }
        public static IntegratedWorld Restore(WorldDefinition definition,GameDefinitions defs,MapDef map,WorldSnapshot save)
        {
            if(save==null||(save.version<1||save.version>SaveVersion)||save.tick<0||save.tick>1000000000||save.random==0||save.exchangeGold<0||save.exchangeGold>1000000000000L||save.fees<0||save.nations==null||save.nations.Length!=8||(save.version==1&&(save.relations==null||save.relations.Length!=7))||(save.version>=2&&save.diplomacy==null)||save.companies==null||save.companies.Length!=definition.companies.Length||save.news==null||save.news.Length>64||save.trades==null||save.trades.Length>200||save.nextEvent<1)throw new ArgumentException("Invalid or unsupported world save.");
            var world=new IntegratedWorld(definition,defs,map,save.player);world.TickCount=save.tick;world.random=save.random;world.nextEvent=save.nextEvent;world.ExchangeGold=save.exchangeGold;world.FeesCollected=save.fees;world.AiEnabled=save.ai;
            var seen=new HashSet<string>();
            foreach(var s in save.nations)
            {
                var n=s==null?null:world.Nation(s.id);if(n==null||!seen.Add(s.id)||s.produced<0||s.consumed<0||!WorldDefinition.Finite(s.consumption)||s.consumption<0||s.consumption>=1||s.city==null||s.city.tick!=save.tick)throw new ArgumentException("Invalid saved nation.");
                n.City=GameSimulation.Restore(defs,s.city);n.City.RacialRules=n.Race;n.City.AdoptUnstaffedSites();n.FoodProduced=s.produced;n.FoodConsumed=s.consumed;n.consumptionRemainder=s.consumption;
                foreach(var b in n.City.Buildings){var recipe=definition.Recipe(b.Def.Id);if(recipe!=null&&(recipe.race!=n.Race.id||b.ProductionProgress>=recipe.seconds))throw new ArgumentException("Invalid production save.");}
                foreach(var u in n.City.Units)if(u.ProductionBuildingId!=0){var b=n.City.FindBuilding(u.ProductionBuildingId);var recipe=b==null?null:definition.Recipe(b.Def.Id);if(recipe==null||recipe.race!=n.Race.id||u.State!=UnitState.ProductionAssigned)throw new ArgumentException("Invalid labor assignment.");}
            }
            if(save.version==1)DiplomacySave.MigrateV1(world,save.relations,save.tick);else DiplomacySave.Restore(world,save.diplomacy,save.tick);
            seen.Clear();foreach(var s in save.companies)
            {
                var c=s==null?null:world.Company(s.id);if(c==null||!seen.Add(s.id)||s.price<1||s.price>100000||s.available<0||s.holding<0||(long)s.available+s.holding!=c.Definition.floatShares||s.basis<0||(s.holding==0&&s.basis!=0)||s.liquidity<0||s.liquidity>definition.liquidityPerInterval||Math.Abs((long)s.netOrders)>s.liquidity||!WorldDefinition.Finite(s.fundamental)||s.fundamental<1||s.fundamental>100000||!WorldDefinition.Finite(s.risk)||s.risk<0||s.history==null||s.history.Length<1||s.history.Length>120||s.production<0||s.trade<0||s.sales<0||s.costs<0)throw new ArgumentException("Invalid portfolio/market save.");
                foreach(int price in s.history)if(price<1||price>100000)throw new ArgumentException("Invalid price history.");
                c.Price=s.price;c.Available=s.available;c.Holding=s.holding;c.CostBasis=s.basis;c.RealizedProfit=s.realized;c.LiquidityUsed=s.liquidity;c.netOrders=s.netOrders;c.Fundamental=s.fundamental;c.PoliticalRisk=s.risk;c.Sales=s.sales;c.Costs=s.costs;c.productionAtLastUpdate=s.production;c.tradeAtLastUpdate=s.trade;c.history.Clear();c.history.AddRange(s.history);
            }
            long last=0;world.news.Clear();foreach(var e in save.news){if(e==null||e.id<=last||e.id>=save.nextEvent||e.tick<0||e.tick>save.tick||e.cause==null||e.cause.Length>4096)throw new ArgumentException("Invalid world event history.");last=e.id;world.news.Add(e);}
            world.trades.Clear();foreach(var t in save.trades){if(t==null||world.Company(t.company)==null||t.tick<0||t.tick>save.tick||t.quantity<1||t.price<1||t.fee<0)throw new ArgumentException("Invalid transaction history.");world.trades.Add(t);}
            // v1 market snapshots only tracked player-pair volume; align the player's companies with the new all-partner volume
            // so the first market update after migration does not report the player's past trades as a sudden jump.
            if(save.version==1)foreach(var c in world.Companies)if(c.Definition.nation==world.Player.Leader.id)c.tradeAtLastUpdate=world.Diplomacy.TradeVolume(world.PlayerIndex);
            if(save.version>=3 && save.hasCouncil){if(save.council==null)throw new ArgumentException("Missing council.");world.RestoreCouncil(save.council);}
            if(save.version<3)world.AssignCouncil(definition.seed);
            if(save.hasDirector){if(save.director==null)throw new ArgumentException("Missing director state.");world.RestoreDirector(save.director);world.BeginLedger(save.history);world.BeginLife(save.living);}
            return world;
        }
    }
}
