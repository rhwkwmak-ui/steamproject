using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
internal static class WorldTests
{
    private static int total,failures;
    private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
    private static void Test(string name,Action test){total++;try{test();Console.WriteLine("PASS "+name);}catch(Exception e){failures++;Console.WriteLine("FAIL "+name+": "+e.Message);}}
    private static GameDefinitions Definitions()
    {
        var resources=new List<ResourceDef>();int symbol=65;foreach(string id in new[]{"food","gold","iron","wood","stone"})resources.Add(new ResourceDef(id,id,(char)symbol++,100));
        var units=new[]{new UnitDef("worker","Worker",2,1,10,1,1,1,new ResourceAmount[0])};
        var buildings=new List<BuildingDef>();foreach(string race in new[]{"human","elf","druid","zerg"})
        {buildings.Add(new BuildingDef(race+"_castle",race,2,new ResourceAmount[0],1,20,10000,true,false,"worker"));buildings.Add(new BuildingDef(race+"_farm",race+" farm",1,new ResourceAmount[0],1,0,0,false,true,null));}
        return new GameDefinitions(new GameRules(10,240,6,12,5),new[]{new TerrainDef("grass","Grass",'.',true),new TerrainDef("water","Water",'~',false)},resources,units,buildings);
    }
    private static MapDef Map(){return new MapDef(8,8,new[]{"........","........","........","........","........","........","........","........"},new[]{new Placement("human_castle",new Cell(2,2))},new[]{new Placement("worker",new Cell(4,4)),new Placement("worker",new Cell(5,4)),new Placement("worker",new Cell(6,4))},new[]{new ResourceAmount("wood",100)});}
    private static WorldDefinition Rules()
    {
        var races=new List<RaceRule>();var recipes=new List<FoodRecipe>();var leaders=new List<LeaderDefinition>();var companies=new List<CompanyDefinition>();
        foreach(string id in new[]{"human","elf","druid","zerg"})
        {
            races.Add(new RaceRule{id=id,name=id,castle=id+"_castle",worker="worker",foodBonus=1,maxBonus=2,gatherBonus=1,buildBonus=1,automaticLabor=id=="elf",buildable=new[]{id+"_farm"}});
            recipes.Add(new FoodRecipe{building=id+"_farm",race=id,minimumWorkers=id=="elf"?0:1,maximumWorkers=2,output=10,seconds=1});
            foreach(string gender in new[]{"m","f"})
            {string leader=id+"."+gender;leaders.Add(new LeaderDefinition{id=leader,name=leader,race=id,gender=gender,personality=gender=="m"?"merchant":"peaceful",startFood=120,startGold=1000,startIron=100});companies.Add(new CompanyDefinition{id=leader+".co",name=leader+" company",nation=leader,industry=gender=="m"?"food":"trade",initialPrice=20,shares=1000,floatShares=500,productionSensitivity=gender=="m"?1:0,tradeSensitivity=gender=="f"?1:0,riskSensitivity=10});}
        }
        return new WorldDefinition{seed=42,marketIntervalTicks=10,aiIntervalTicks=10,treatyCooldownTicks=30,feeBasisPoints=100,maxOrder=100,liquidityPerInterval=30,exchangeGold=10000,foodPerCitizenSecond=0.1,races=races.ToArray(),recipes=recipes.ToArray(),leaders=leaders.ToArray(),companies=companies.ToArray(),diplomacy=DiplomacyFixture.Rules()};
    }
    private static IntegratedWorld World(int player=0){return new IntegratedWorld(Rules(),Definitions(),Map(),player);}
    private static void Ticks(IntegratedWorld w,int ticks){for(int i=0;i<ticks;i++)w.Tick();}
    private static Building Farm(IntegratedWorld w){w.Player.City.SeedBuilding(w.Player.Race.id+"_farm");foreach(var b in w.Player.City.Buildings)if(b.Def.Id==w.Player.Race.id+"_farm")return b;throw new Exception("No farm");}
    private static long Gold(IntegratedWorld w){long value=w.ExchangeGold+w.FeesCollected;foreach(var n in w.Nations)value+=n.City.Stock.Amount("gold");return value;}
    public static int Main()
    {
        Test("eight_leaders_four_real_race_castles",delegate{var w=World();Check(w.Nations.Count==8,"Expected 8 nations");var races=new HashSet<string>();foreach(var n in w.Nations){races.Add(n.Race.id);Check(n.City.Buildings[0].Def.Id==n.Race.castle,"Wrong castle");}Check(races.Count==4,"Wrong races");});
        Test("production_requires_labor_credits_food",delegate{var w=World();var f=Farm(w);int start=w.Player.City.Stock.Amount("food");Ticks(w,10);Check(f.FoodProduced==0,"Unstaffed output");w.AssignWorkers(f.Id,1);Ticks(w,10);Check(f.FoodProduced>0&&w.Player.City.Stock.Amount("food")>start,"Food not credited");});
        Test("labor_cap_release_and_command_override",delegate{var w=World();var f=Farm(w);w.AssignWorkers(f.Id,1);w.AssignWorkers(f.Id,1);w.AssignWorkers(f.Id,1);Check(w.AssignedWorkers(w.Player,f.Id)==2,"Labor cap ignored");w.AssignWorkers(f.Id,-1);Check(w.AssignedWorkers(w.Player,f.Id)==1,"Release failed");var ids=new List<int>();foreach(var u in w.Player.City.Units)if(u.ProductionBuildingId==f.Id)ids.Add(u.Id);w.Player.City.MoveUnits(ids,new Cell(7,7));Check(w.AssignedWorkers(w.Player,f.Id)==0,"Old assignment survived move");});
        Test("elf_magical_production_no_labor",delegate{var w=World(2);var f=Farm(w);Ticks(w,10);Check(f.FoodProduced>0&&w.AssignedWorkers(w.Player,f.Id)==0,"Elf automation missing");});
        Test("trade_exact_transfers_conserves_gold",delegate{var w=World();w.Nation("elf.m").City.Stock.SetStartingAmount("food",10);int a=w.Player.City.Stock.Amount("food"),b=w.Nation("elf.m").City.Stock.Amount("food");long gold=Gold(w);string reason;Check(w.Trade("elf.m","food",20,"iron",5,out reason),reason);Check(w.Player.City.Stock.Amount("food")==a-20&&w.Nation("elf.m").City.Stock.Amount("food")==b+20,"Food transfer wrong");Check(Gold(w)==gold,"Gold created");});
        Test("negotiation_observes_real_shortage",delegate{var rich=World();var poor=World();poor.Nation("elf.m").City.Stock.SetStartingAmount("food",10);string reason;Check(!rich.Trade("elf.m","food",20,"iron",5,out reason),"Rich merchant accepted");Check(poor.Trade("elf.m","food",20,"iron",5,out reason),"Shortage ignored");});
        Test("trade_failure_atomic",delegate{var w=World();int food=w.Player.City.Stock.Amount("food"),iron=w.Player.City.Stock.Amount("iron");string reason;Check(!w.Trade("elf.f","food",10000,"iron",1,out reason),"Overspend accepted");Check(food==w.Player.City.Stock.Amount("food")&&iron==w.Player.City.Stock.Amount("iron"),"Ledger changed");});
        Test("share_roundtrip_conserves_cash_fees_basis",delegate{var w=World();long totalGold=Gold(w);int cash=w.Player.City.Stock.Amount("gold");string reason;var c=w.Companies[0];Check(w.Invest(c.Definition.id,true,5,out reason),reason);Check(c.Holding==5&&c.Available==495,"Shares wrong");Check(w.Invest(c.Definition.id,false,5,out reason),reason);Check(c.Holding==0&&c.CostBasis==0&&w.Player.City.Stock.Amount("gold")<cash&&Gold(w)==totalGold,"Cash/basis invariant failed");});
        Test("oversell_negative_order_liquidity_rejected",delegate{var w=World();var c=w.Companies[0];string reason;Check(!w.Invest(c.Definition.id,false,1,out reason),"Naked sale");Check(!w.Invest(c.Definition.id,true,31,out reason),"Liquidity ignored");Check(!w.Invest(c.Definition.id,true,-1,out reason),"Negative order");Check(c.Holding==0,"Rejected order changed shares");});
        Test("treaty_toggle_no_direct_price_cash_reward",delegate{var w=World();long gold=Gold(w);int price=w.Companies[2].Price;string reason;Check(w.NegotiateTreaty("elf.m",true,out reason),reason);for(int i=0;i<20;i++)Check(!w.NegotiateTreaty("elf.m",false,out reason),"Cooldown bypassed");Check(w.Companies[2].Price==price&&Gold(w)==gold,"Treaty minted returns");});
        Test("trade_changes_only_relevant_fundamentals",delegate{var a=World();var b=World();a.AiEnabled=b.AiEnabled=false;a.Nation("elf.f").City.Stock.SetStartingAmount("food",10);b.Nation("elf.f").City.Stock.SetStartingAmount("food",10);string reason;Check(a.Trade("elf.f","food",20,"iron",5,out reason),reason);Ticks(a,10);Ticks(b,10);Check(a.Company("elf.f.co").Fundamental>b.Company("elf.f.co").Fundamental,"Trade missing");Check(a.Company("human.f.co").Fundamental==b.Company("human.f.co").Fundamental,"Unrelated company changed");});
        Test("save_continues_economy_market_portfolio",delegate{var a=World();var f=Farm(a);a.AssignWorkers(f.Id,1);string reason;a.Invest(a.Companies[0].Definition.id,true,3,out reason);Ticks(a,17);var b=IntegratedWorld.Restore(a.Definition,a.Player.City.Definitions,Map(),a.Capture());Ticks(a,150);Ticks(b,150);Check(a.TickCount==b.TickCount&&a.Player.City.Stock.Amount("food")==b.Player.City.Stock.Amount("food")&&a.Player.City.Stock.Amount("gold")==b.Player.City.Stock.Amount("gold"),"Economy diverged");for(int i=0;i<a.Companies.Count;i++)Check(a.Companies[i].Price==b.Companies[i].Price&&a.Companies[i].CostBasis==b.Companies[i].CostBasis,"Market diverged");});
        Test("future_save_rejected_current_world_unchanged",delegate{var w=World();var snapshot=w.Capture();snapshot.version=99;int food=w.Player.City.Stock.Amount("food");bool rejected=false;try{IntegratedWorld.Restore(w.Definition,w.Player.City.Definitions,Map(),snapshot);}catch(ArgumentException){rejected=true;}Check(rejected&&w.Player.City.Stock.Amount("food")==food,"Invalid load changed world");});
        Test("ai_requests_food_after_real_shortage",delegate{var w=World();w.Nation("elf.m").City.Stock.SetStartingAmount("food",0);Ticks(w,10);Check(w.Relation("elf.m").PendingFoodRequest,"AI ignored shortage");});
        Test("pause_and_five_speed_same_market_ticks",delegate{var a=World();var b=World();var ca=new SimClock(10,100);var cb=new SimClock(10,100);cb.SetSpeed(5);for(int i=0;i<50;i++){int count=ca.Advance(0.1);for(int k=0;k<count;k++)a.Tick();}for(int i=0;i<10;i++){int count=cb.Advance(0.1);for(int k=0;k<count;k++)b.Tick();}Check(a.TickCount==b.TickCount&&a.Companies[0].Price==b.Companies[0].Price,"Speed changed market");cb.SetPaused(true);Check(cb.Advance(10)==0,"Pause advanced");});
        Test("production_progress_never_negative_every_tick_restores",delegate{var w=World(2);Farm(w);for(int t=0;t<200;t++){w.Tick();foreach(var n in w.Nations)foreach(var b in n.City.Buildings)Check(b.ProductionProgress>=0,"Negative production progress at tick "+w.TickCount);IntegratedWorld.Restore(w.Definition,w.Player.City.Definitions,Map(),w.Capture());}});
        Console.WriteLine((total-failures)+"/"+total+" world tests passed.");return failures==0?0:1;
    }
}
