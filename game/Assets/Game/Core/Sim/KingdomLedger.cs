using System;
using System.Collections.Generic;
using LivingNation.ZeldaDirector;

namespace LivingNation.Core.Sim
{
    // 60 closed game seconds and one open second. Only accepted deposits and paid costs enter.
    [Serializable]
    public sealed class LedgerHistory
    {
        public int cursor, seconds, ticks;
        public string[] ids;
        public long[] incoming, outgoing;
    }

    public sealed class KingdomLedger
    {
        private const int Slots=61;
        private readonly Dictionary<string,int> index=new Dictionary<string,int>();
        private readonly LedgerHistory data;
        private readonly int hz;
        public int Seconds { get { return data.seconds; } }

        internal KingdomLedger(Stockpile stock,double dt,LedgerHistory saved)
        {
            hz=Math.Max(1,(int)Math.Round(1/dt));
            int n=stock.ResourceIds.Count;
            data=new LedgerHistory { ids=new string[n], incoming=new long[n*Slots], outgoing=new long[n*Slots] };
            for(int i=0;i<n;i++)
            {
                data.ids[i]=stock.ResourceIds[i];
                index.Add(data.ids[i],i*Slots);
            }
            if(saved!=null && saved.ids!=null && saved.ids.Length==n && saved.incoming!=null && saved.outgoing!=null &&
                saved.incoming.Length==n*Slots && saved.outgoing.Length==n*Slots && saved.cursor>=0 && saved.cursor<Slots &&
                saved.seconds>=0 && saved.seconds<=60 && saved.ticks>=0 && saved.ticks<hz)
            {
                bool valid=true;
                for(int i=0;i<n;i++) valid &= saved.ids[i]==data.ids[i];
                for(int i=0;i<n*Slots;i++) valid &= saved.incoming[i]>=0 && saved.outgoing[i]>=0 &&
                    saved.incoming[i]<=long.MaxValue/Slots && saved.outgoing[i]<=long.MaxValue/Slots;
                if(valid) data=Copy(saved);
            }
        }

        private static LedgerHistory Copy(LedgerHistory source)
        {
            return new LedgerHistory { ids=(string[])source.ids.Clone(), seconds=source.seconds, cursor=source.cursor,
                ticks=source.ticks, incoming=(long[])source.incoming.Clone(), outgoing=(long[])source.outgoing.Clone() };
        }
        internal LedgerHistory Capture(){return Copy(data);}
        internal void Record(string id,int amount,bool gain)
        {
            int pos=index[id]+data.cursor;
            if(gain) data.incoming[pos]+=amount; else data.outgoing[pos]+=amount;
        }
        internal void Advance()
        {
            if(++data.ticks<hz) return;
            data.ticks=0;
            data.seconds=Math.Min(60,data.seconds+1);
            data.cursor=(data.cursor+1)%Slots;
            for(int i=data.cursor;i<data.incoming.Length;i+=Slots)
                data.incoming[i]=data.outgoing[i]=0;
        }

        public void Totals(string id,out long gained,out long spent)
        {
            gained=spent=0;
            int offset;
            if(!index.TryGetValue(id,out offset)) return;
            for(int j=1;j<=Seconds;j++)
            {
                int pos=offset+(data.cursor+Slots-j)%Slots;
                gained+=data.incoming[pos];
                spent+=data.outgoing[pos];
            }
        }
        public double NetPerMinute(string id)
        {
            long a,b; Totals(id,out a,out b);
            return Seconds==0 ? 0 : (a-b)*60.0/Seconds;
        }
        public double FoodSecondsLeft(int stock)
        {
            if(stock<=0) return 0;
            if(Seconds<15) return double.NaN;
            double rate=NetPerMinute("food");
            return rate<0 ? stock*60.0/-rate : double.PositiveInfinity;
        }
    }

    public sealed partial class IntegratedWorld
    {
        public KingdomLedger Ledger {get;private set;}
        private void BeginLedger(LedgerHistory history)
        {
            var city=Player.City;
            Ledger=new KingdomLedger(city.Stock,city.TickSeconds,history);
            city.Stock.History=Ledger;
        }

        public int ArmyGoldDue
        {
            get
            {
                int due=0;
                foreach(var u in director.Tactical.Units)
                    if(u.Hp>0 && u.FactionIndex==PlayerIndex) due+=director.Tactical.UpkeepGold(u);
                return due;
            }
        }
        public int BuildingGoldDue
        {
            get
            {
                int due=0;
                foreach(var s in director.Civic.Structures)
                    if(!s.IsDestroyed) due+=s.GoldMaintenance;
                return due;
            }
        }
        public string FacilityReport(Building b)
        {
            if(!b.Completed) return "건설 중 "+(int)(b.BuildFraction*100)+"%";
            var stock=Player.City.Stock;
            string id=b.Def.Id;
            if(id=="guild_market")
            {
                if(stock.Amount("food")<44) return "판매 보류 · 식량 40 보존에 "+(44-stock.Amount("food"))+" 부족";
                if(stock.Capacity("gold")-stock.Amount("gold")<9) return "판매 보류 · 금화 저장 공간 부족";
                return Math.Ceiling(12-b.ProductionProgress)+"초 후 식량 4 판매 · 금화 +9";
            }
            var recipe=Definition.Recipe(id);
            if(recipe==null && id!="sun_garden")return "";
            int workers=recipe==null?0:Player.Race.automaticLabor?recipe.maximumWorkers:AssignedWorkers(Player,b.Id);
            if(recipe!=null && workers<recipe.minimumWorkers) return "중단 · 일꾼 "+(recipe.minimumWorkers-workers)+"명 더 필요";
            int space=stock.Capacity("food")-stock.Amount("food");
            if(space<=0)return "창고 가득 참 · 수확분 저장 불가";
            int harvest=recipe==null?HarvestWithBlessing(Player,8):ProductionSystem.Yield(this,Player,b,recipe,workers);
            return (recipe==null || Player.Race.automaticLabor?"자동":"일꾼 "+workers+"명")+" · "+
                Math.Ceiling((recipe==null?12:recipe.seconds)-b.ProductionProgress)+"초 후 식량 +"+Math.Min(space,harvest)+
                (space<harvest?" · 공간 부족":"");
        }
    }
}
