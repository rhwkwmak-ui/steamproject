using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using LivingNation.Core;

namespace LivingNation.Core.Sim
{
    public sealed class NationState
    {
        public readonly LeaderDefinition Leader;
        public readonly RaceRule Race;
        public GameSimulation City { get; internal set; }
        public int FoodProduced { get; internal set; }
        public int FoodConsumed { get; internal set; }
        internal double consumptionRemainder;
        internal NationState(LeaderDefinition leader,RaceRule race,GameSimulation city) { Leader=leader;Race=race;City=city; }
    }
    // Player-facing view of one player↔AI pair. The values live only in DiplomacyState (single owner);
    // Friendship/Trust are the AI's feelings toward the player.
    public sealed class DiplomaticRelationship
    {
        public readonly string Other;
        public readonly int OtherIndex, PlayerIndex;
        private readonly DiplomacyState state;
        private NationPair Pair { get { return state.Pair(PlayerIndex,OtherIndex); } }
        public int Friendship { get { return state.Opinion(OtherIndex,PlayerIndex); } }
        public int Trust { get { return state.Trust(OtherIndex,PlayerIndex); } }
        public int Tension { get { return Pair.Tension; } }
        public bool TradeTreaty { get { return Pair.Has(TreatyFlags.Trade); } }
        public long LastTreatyChange { get { return Pair.LastChange(TreatyKind.Trade); } }
        public long TradeVolume { get { return Pair.TradeVolume; } }
        public string LastReason { get { return Pair.LastReason; } internal set { Pair.LastReason=value; } }
        public bool PendingFoodRequest { get { return Pair.PendingFoodRequest; } internal set { Pair.PendingFoodRequest=value; } }
        internal DiplomaticRelationship(string other,int otherIndex,int playerIndex,DiplomacyState state) { Other=other;OtherIndex=otherIndex;PlayerIndex=playerIndex;this.state=state; }
    }
    public sealed class CompanyState
    {
        public readonly CompanyDefinition Definition;
        public int Price { get; internal set; }
        public double Fundamental { get; internal set; }
        public int Available { get; internal set; }
        public int Holding { get; internal set; }
        public long CostBasis { get; internal set; }
        public long RealizedProfit { get; internal set; }
        public int LiquidityUsed { get; internal set; }
        internal int netOrders;
        public long Sales { get; internal set; }
        public long Costs { get; internal set; }
        public double PoliticalRisk { get; internal set; }
        internal int productionAtLastUpdate;
        internal long tradeAtLastUpdate;
        internal readonly List<int> history = new List<int>();
        private readonly ReadOnlyCollection<int> historyView;
        public ReadOnlyCollection<int> History { get { return historyView; } }
        public double AverageCost { get { return Holding==0 ? 0 : (double)CostBasis/Holding; } }
        public long UnrealizedProfit { get { return (long)Price*Holding-CostBasis; } }
        internal CompanyState(CompanyDefinition def) { historyView=history.AsReadOnly();Definition=def;Price=def.initialPrice;Fundamental=Price;Available=def.floatShares;history.Add(Price); }
    }
    [Serializable] public sealed class WorldEvent
    { public long id,tick;public string kind,nation,cause;public int amount;public string target; }
    [Serializable] public sealed class InvestmentTrade
    { public long tick;public string company;public bool buy;public int quantity,price,fee;public long realized; }

    // One simulation clock advances all cities, production, diplomacy and market phases.
    public sealed partial class IntegratedWorld
    {
        public readonly WorldDefinition Definition;
        public readonly ReadOnlyCollection<NationState> Nations;
        public readonly ReadOnlyCollection<DiplomaticRelationship> Relationships;
        public readonly ReadOnlyCollection<CompanyState> Companies;
        public readonly ReadOnlyCollection<WorldEvent> News;
        public readonly ReadOnlyCollection<InvestmentTrade> Trades;
        private readonly List<WorldEvent> news = new List<WorldEvent>();
        private readonly List<InvestmentTrade> trades = new List<InvestmentTrade>();
        public readonly int PlayerIndex;
        public NationState Player { get { return Nations[PlayerIndex]; } }
        public DiplomacyState Diplomacy { get; private set; }
        private readonly Dictionary<string,int> nationIndex = new Dictionary<string,int>();
        public long TickCount { get; private set; }
        public long ExchangeGold { get; private set; }
        public long FeesCollected { get; private set; }
        internal uint random;
        internal long nextEvent=1;
        public bool AiEnabled { get; set; }

        public IntegratedWorld(WorldDefinition definition, GameDefinitions definitions, MapDef map, int playerIndex)
        {
            if(definition==null || definitions==null || map==null)throw new ArgumentNullException();
            definition.Validate(definitions);
            if(playerIndex<0 || playerIndex>=definition.leaders.Length)throw new ArgumentOutOfRangeException("playerIndex");
            Definition=definition; PlayerIndex=playerIndex; random=(uint)definition.seed; if(random==0)random=1;
            ExchangeGold=definition.exchangeGold; AiEnabled=true;
            var nations=new List<NationState>();var relations=new List<DiplomaticRelationship>();var companies=new List<CompanyState>();
            foreach(var leader in definition.leaders)
            {
                var race=definition.Race(leader.race);
                var buildings=new List<Placement>();
                foreach(var p in map.StartBuildings)buildings.Add(new Placement(race.castle,p.Cell));
                var units=new List<Placement>();foreach(var p in map.StartUnits)units.Add(new Placement(race.worker,p.Cell));
                var starting=new List<ResourceAmount>();foreach(var r in map.StartResources)if(r.ResourceId!="food"&&r.ResourceId!="iron"&&r.ResourceId!="gold")starting.Add(r);
                starting.Add(new ResourceAmount("food",leader.startFood));starting.Add(new ResourceAmount("iron",leader.startIron));starting.Add(new ResourceAmount("gold",leader.startGold));
                var city=new GameSimulation(definitions,new MapDef(map.Width,map.Height,map.Rows,buildings,units,starting));city.RacialRules=race;
                if(leader.id!=definition.leaders[playerIndex].id)
                    foreach(var recipe in definition.recipes)if(recipe.race==race.id){city.SeedBuilding(recipe.building);break;}
                nationIndex.Add(leader.id,nations.Count);nations.Add(new NationState(leader,race,city));
            }
            foreach(var c in definition.companies)companies.Add(new CompanyState(c));
            Nations=nations.AsReadOnly();
            Diplomacy=new DiplomacyState(nations.Count,definition.diplomacy,definition.seed);DiplomacyEngine.ComputePower(this);
            for(int i=0;i<nations.Count;i++)if(i!=playerIndex)relations.Add(new DiplomaticRelationship(nations[i].Leader.id,i,playerIndex,Diplomacy));
            Relationships=relations.AsReadOnly();Companies=companies.AsReadOnly();News=news.AsReadOnly();Trades=trades.AsReadOnly();
        }
        public NationState Nation(string id){int i;return id!=null&&nationIndex.TryGetValue(id,out i)?Nations[i]:null;}
        public int IndexOf(string id){int i;return id!=null&&nationIndex.TryGetValue(id,out i)?i:-1;}
        public DiplomaticRelationship Relation(string id){foreach(var r in Relationships)if(r.Other==id)return r;return null;}
        public CompanyState Company(string id){foreach(var c in Companies)if(c.Definition.id==id)return c;return null;}
        public void Tick()
        {
            if(HasDirector && director.Tribulation.Fallen) return;
            foreach(var n in Nations){n.City.Tick();ProductionSystem.Update(this,n);}
            TickCount++;
            if(AiEnabled && TickCount%Definition.aiIntervalTicks==0)LeaderDecisionSystem.Update(this);
            // Diplomacy runs before the market so company risk sees this interval's wars and sanctions.
            if(TickCount%Definition.diplomacy.intervalTicks==0){DiplomacySystem.Update(this);if(AiEnabled)DiplomacyAI.Update(this);}
            if(TickCount%Definition.marketIntervalTicks==0){StockMarketSystem.Update(this);DistributeCharterIncome();}
            TickDirector();
            TickLife();
            if(Ledger!=null) Ledger.Advance();
        }
        internal void Event(string kind,string nation,string cause,int amount){Event(kind,nation,cause,amount,null);}
        internal void Event(string kind,string nation,string cause,int amount,string target)
        {
            news.Add(new WorldEvent{id=nextEvent++,tick=TickCount,kind=kind,nation=nation,cause=cause,amount=amount,target=target});
            if(news.Count>64)
            {
                // Market reports arrive eight at a time and would push every real event out within a minute.
                int drop=news.FindIndex(e=>e.kind=="CompanyReport");news.RemoveAt(drop<0?0:drop);
            }
        }
        internal int Noise(){random^=random<<13;random^=random>>17;random^=random<<5;return (int)(random%3)-1;}
        public int AssignedWorkers(NationState n,int building)
        {int count=0;foreach(var u in n.City.Units)if(u.ProductionBuildingId==building)count++;return count;}
        public string AssignWorkers(int buildingId,int delta)
        {
            var city=Player.City;var b=city.FindBuilding(buildingId);var recipe=b==null?null:Definition.Recipe(b.Def.Id);
            if(b==null || !b.Completed || recipe==null || recipe.race!=Player.Race.id)return "완공된 자국 식량 시설을 선택하세요.";
            if(Player.Race.automaticLabor)return "마법으로 자동 가동하며 일꾼을 배정하지 않습니다.";
            int assigned=AssignedWorkers(Player,buildingId);
            if(delta==1)
            {
                if(assigned>=recipe.maximumWorkers)return "최대 일꾼 수입니다.";
                foreach(var unit in city.Units)if(unit.Def.CanGather && unit.State==UnitState.Idle && unit.CarryAmount==0 && unit.ProductionBuildingId==0)
                {unit.ClearTask();unit.ProductionBuildingId=buildingId;unit.State=UnitState.ProductionAssigned;return "일꾼 배정 완료";}
                return "대기 중인 여분 일꾼이 없습니다. 기존 작업을 먼저 중지하세요.";
            }
            if(delta==-1){foreach(var unit in city.Units)if(unit.ProductionBuildingId==buildingId){unit.ClearTask();WorkerBehavior.SetIdle(unit);return "일꾼 회수 완료";}return "배정된 일꾼이 없습니다.";}
            return "올바르지 않은 배정 명령입니다.";
        }
        internal static double FoodSiteBonus(NationState n, Cell origin, int size)
        {
            if (n.Race.forestBonus == 0 && n.Race.lakeBonus == 0) return 0;
            bool forest = false, water = false;
            for (int y = origin.Y - 1; y <= origin.Y + size; y++)
            for (int x = origin.X - 1; x <= origin.X + size; x++)
            {
                var cell = new Cell(x, y);
                var node = n.City.FindNode(n.City.Map.NodeAt(cell));
                var terrain = n.City.Map.TerrainAt(cell);
                if (node != null && node.Def.Id == "wood") forest = true;
                if (terrain != null && terrain.Id == "water") water = true;
            }
            return (forest ? n.Race.forestBonus : 0) + (water ? n.Race.lakeBonus : 0);
        }

        public double ProductionMultiplier(NationState n,Building b)
        {
            double multiplier = n.Race.foodBonus + FoodSiteBonus(n, b.Origin, b.Def.Size);
            if (n.Race.diversityBonus > 0)
                foreach (var other in n.City.Buildings)
                    if (other.Completed && other.Def.Id != b.Def.Id && Definition.Recipe(other.Def.Id) != null)
                    {
                        multiplier += n.Race.diversityBonus;
                        break;
                    }
            return Math.Min(n.Race.maxBonus,multiplier)*DirectorBuildingYieldMultiplier(n,b);
        }
        public bool CanBuild(string id){var r=Definition.Recipe(id);if(r!=null)return r.race==Player.Race.id;foreach(var race in Definition.races)if(race.castle==id)return false;return true;}
        // Existing trade-treaty command, now one case of the shared treaty rules (DiplomacyEngine).
        public bool NegotiateTreaty(string other,bool enable,out string reason)
        {
            int o=IndexOf(other);var r=Relation(other);
            if(o<0||r==null){reason="협상 상대가 없습니다.";return false;}
            if(r.TradeTreaty==enable){reason="이미 같은 상태입니다.";return false;}
            if(TickCount-r.LastTreatyChange<Definition.treatyCooldownTicks){reason="협정 변경 대기 중입니다.";return false;}
            if(enable)
            {
                if(!DiplomacyEngine.Evaluate(this,o,PlayerIndex,TreatyKind.Trade,out reason)){r.LastReason=reason;return false;}
                DiplomacyEngine.Sign(this,PlayerIndex,o,TreatyKind.Trade,false);
            }
            else{int penalty=DiplomacyEngine.Break(this,PlayerIndex,o,TreatyKind.Trade,true,null);reason="협정이 종료되어 신뢰가 감소했습니다."+(penalty>0?" (대외신인도 -"+penalty+")":"");r.LastReason=reason;Event("TreatyCancelled",other,reason,0,Player.Leader.id);return true;}
            r.LastReason=reason;Event("TreatyCreated",other,reason,0,Player.Leader.id);return true;
        }
        public bool Trade(string other,string give,int giveAmount,string receive,int receiveAmount,out string reason)
        {
            int o=IndexOf(other);
            if(o<0||o==PlayerIndex||give==receive||giveAmount<=0||receiveAmount<=0||giveAmount>10000||receiveAmount>10000||Player.City.Definitions.FindResource(give)==null||Player.City.Definitions.FindResource(receive)==null){reason="잘못된 거래입니다.";return false;}
            if(!DiplomacyEngine.Exchange(this,PlayerIndex,o,give,giveAmount,receive,receiveAmount,out reason))return false;
            if(!HasCouncil)Event("TradeExecuted",other,give+" → "+receive,giveAmount+receiveAmount,Player.Leader.id);
            return true;
        }
        // Food below DiplomacyRules.foodShortage counts as a shortage (doubles its value, triggers AI requests).
        internal double Value(NationState n,string resource)
        {double basis=resource=="gold"?1:resource=="iron"?3:resource=="food"?0.6:0.8;return basis*(resource=="food"&&n.City.Stock.Amount("food")<Definition.diplomacy.foodShortage?2:1);}
        public string Greet(string other)
        {
            var r=Relation(other);if(r==null)return "상대가 없습니다.";
            string context=DiplomacyText.Mood(this,r.OtherIndex);
            return r.LastReason+" · "+(context??(r.PendingFoodRequest?"식량이 부족합니다. 식량 20과 철 5를 교환하고 싶습니다.":"현재 자국의 자원과 장기 이익을 고려해 협상하겠습니다."));
        }
        public bool Invest(string companyId,bool buy,int quantity,out string reason)
        {
            var c=Company(companyId);if(c==null||quantity<=0||quantity>Definition.maxOrder){reason="잘못된 주문 수량입니다.";return false;}
            if(c.LiquidityUsed+quantity>Definition.liquidityPerInterval){reason="이번 시장 주기의 유동성 한도를 넘었습니다.";return false;}
            long gross=(long)c.Price*quantity;long fee=(gross*Definition.feeBasisPoints+9999)/10000;var stock=Player.City.Stock;
            if(gross+fee>int.MaxValue){reason="거래 한도를 넘었습니다.";return false;}
            long realized=0;
            if(buy)
            {
                if(quantity>c.Available||gross+fee>stock.Amount("gold")){reason="금화 또는 거래 가능한 주식이 부족합니다.";return false;}
                if(c.CostBasis>long.MaxValue-gross-fee){reason="투자 원가 한도입니다.";return false;}
                string missing;stock.TrySpend(new[]{new ResourceAmount("gold",(int)(gross+fee))},out missing);ExchangeGold+=gross;c.Available-=quantity;c.Holding+=quantity;c.CostBasis+=gross+fee;
            }
            else
            {
                long net=gross-fee;if(quantity>c.Holding||gross>ExchangeGold||net<0||net>stock.Capacity("gold")-stock.Amount("gold")){reason="보유 주식·시장 결제 금화·저장 공간이 부족합니다.";return false;}
                long basis=quantity==c.Holding?c.CostBasis:c.CostBasis*quantity/c.Holding;
                c.CostBasis-=basis;c.Holding-=quantity;c.Available+=quantity;ExchangeGold-=gross;stock.Deposit("gold",(int)net);realized=net-basis;c.RealizedProfit+=realized;
            }
            FeesCollected+=fee;c.LiquidityUsed+=quantity;c.netOrders+=buy?quantity:-quantity;
            trades.Add(new InvestmentTrade{tick=TickCount,company=companyId,buy=buy,quantity=quantity,price=c.Price,fee=(int)fee,realized=realized});if(trades.Count>200)trades.RemoveAt(0);
            reason=(buy?"매수":"매도")+" 완료 · 수수료 "+fee;Event("ShareTrade",c.Definition.nation,reason,quantity);return true;
        }
        internal void AddNews(string kind,string nation,string cause,int amount){Event(kind,nation,cause,amount);}
        internal void AddNews(string kind,string nation,string cause,int amount,string target){Event(kind,nation,cause,amount,target);}
    }
    internal static class ProductionSystem
    {
        internal static int Yield(IntegratedWorld world, NationState nation, Building building, FoodRecipe recipe, int workers)
        {
            double labor = Math.Min(1.5, 1 + (workers - recipe.minimumWorkers) * 0.15);
            double multiplier = Math.Min(nation.Race.maxBonus, labor * world.ProductionMultiplier(nation, building));
            return world.HarvestWithBlessing(nation,(int)Math.Floor(recipe.output * multiplier) + world.AgricultureLevel(world.IndexOf(nation.Leader.id)));
        }

        internal static void Update(IntegratedWorld world,NationState n)
        {
            var city=n.City;
            foreach(var b in city.Buildings)
            {
                if(!b.Completed && n.Race.selfConstruction){b.BuildProgress+=city.TickSeconds*n.Race.buildBonus*city.ConstructionFactor;if(b.BuildProgress>=b.Def.BuildSeconds)city.CompleteBuilding(b);}
                var recipe=world.Definition.Recipe(b.Def.Id);if(!b.Completed||recipe==null||recipe.race!=n.Race.id)continue;
                int workers=n.Race.automaticLabor?recipe.maximumWorkers:world.AssignedWorkers(n,b.Id);
                if(workers<recipe.minimumWorkers||workers==0)continue;
                b.ProductionProgress+=city.TickSeconds;
                if(b.ProductionProgress+1e-9<recipe.seconds)continue;
                // The 1e-9 tolerance above can fire at 7.9999999999 → clamp so progress never turns slightly negative
                // (a negative value made saves fail validation as "Invalid saved building").
                b.ProductionProgress=Math.Max(0,b.ProductionProgress-recipe.seconds);
                int output = Yield(world, n, b, recipe, workers);
                int added=city.Stock.Deposit("food",output);n.FoodProduced+=added;b.FoodProduced+=added;
            }
            n.consumptionRemainder+=city.Units.Count*world.Definition.foodPerCitizenSecond*city.TickSeconds;
            int consume=(int)n.consumptionRemainder;n.consumptionRemainder-=consume;consume=Math.Min(consume,city.Stock.Amount("food"));
            if(consume>0){string missing;city.Stock.TrySpend(new[]{new ResourceAmount("food",consume)},out missing);n.FoodConsumed+=consume;}
        }
    }
    internal static class LeaderDecisionSystem
    {
        internal static void Update(IntegratedWorld world)
        {
            foreach(var relation in world.Relationships)
            {
                var n=world.Nation(relation.Other);
                int shortage=world.Definition.diplomacy.foodShortage;
                if(n.City.Stock.Amount("food")>=shortage&&relation.PendingFoodRequest)
                {relation.PendingFoodRequest=false;relation.LastReason="식량 사정이 나아져 이전 긴급 교환 요청을 철회했습니다.";world.AddNews("AidWithdrawn",n.Leader.id,relation.LastReason,0);}
                // 전쟁·금수 중인 상대에게는 식량을 요청하지 않는다.
                string blocked;bool canAsk=!DiplomacyEngine.TradeBlocked(world,relation.OtherIndex,relation.PlayerIndex,out blocked);
                if(canAsk&&n.City.Stock.Amount("food")<shortage&&!relation.PendingFoodRequest)
                {relation.PendingFoodRequest=true;relation.LastReason="식량 부족으로 철을 제공하는 교환을 요청했습니다.";world.AddNews("AidRequested",n.Leader.id,relation.LastReason,20);}
                // AI citizens use the same workforce assignment/state as the player's citizens.
                foreach(var b in n.City.Buildings)
                {
                    var recipe=world.Definition.Recipe(b.Def.Id);if(recipe==null||!b.Completed||n.Race.automaticLabor)continue;
                    if(world.AssignedWorkers(n,b.Id)>=recipe.minimumWorkers)continue;
                    foreach(var u in n.City.Units)if(u.State==UnitState.Idle&&u.CarryAmount==0){u.ProductionBuildingId=b.Id;u.State=UnitState.ProductionAssigned;break;}
                }
            }
        }
    }
    internal static class StockMarketSystem
    {
        internal static void Update(IntegratedWorld world)
        {
            foreach(var c in world.Companies)
            {
                var nation=world.Nation(c.Definition.nation);var relation=world.Relation(nation.Leader.id);int index=world.IndexOf(nation.Leader.id);
                // Trade volume counts every partner (player and AI-to-AI), so sanctions and wars that block trade show up here.
                int production=nation.FoodProduced-c.productionAtLastUpdate;long volume=world.Diplomacy.TradeVolume(index);
                long trade=volume-c.tradeAtLastUpdate;c.productionAtLastUpdate=nation.FoodProduced;c.tradeAtLastUpdate=volume;
                c.PoliticalRisk=relation==null?0:(relation.Tension+(100-relation.Trust)*0.5)/100.0;
                if(relation!=null && relation.TradeTreaty)c.PoliticalRisk*=world.Definition.treatyRiskMultiplier;
                c.PoliticalRisk+=world.Diplomacy.NationRisk(index,world.Definition.diplomacy);
                c.Sales=production+trade;c.Costs=(long)Math.Ceiling(production*0.35);
                double target=c.Definition.initialPrice+production*c.Definition.productionSensitivity+trade*c.Definition.tradeSensitivity-c.PoliticalRisk*c.Definition.riskSensitivity;
                c.Fundamental=Math.Max(1,Math.Min(100000,target));
                double pressure=c.netOrders*0.03;
                int change=(int)Math.Round((c.Fundamental-c.Price)*0.2+world.Noise()+pressure);
                int limit=Math.Max(1,c.Price/10);change=Math.Max(-limit,Math.Min(limit,change));
                c.Price=Math.Max(1,Math.Min(100000,c.Price+change));c.LiquidityUsed=0;c.netOrders=0;c.history.Add(c.Price);if(c.history.Count>120)c.history.RemoveAt(0);
                if(production>0||trade>0)world.AddNews("CompanyReport",nation.Leader.id,c.Definition.name+" · 생산 "+production+" · 실제 교역 "+trade+" · 위험 "+c.PoliticalRisk.ToString("0.00"),change);
            }
        }
    }
}
