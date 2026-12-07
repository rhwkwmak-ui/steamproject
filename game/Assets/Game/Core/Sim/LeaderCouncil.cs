using System;

namespace LivingNation.Core.Sim
{
    public enum CourtStyle { Khan, LiuBei, CaoCao, Bismarck, Medici, Sejong }
    public enum OfferDecision { Accept, Counter, Refuse }
    public enum Concession { None, Iron, Port, Pact, Equity, Gold }

    public sealed class CourtOffer
    {
        public readonly OfferDecision Decision;
        public readonly Concession Term;
        public readonly int Amount;
        public readonly string Explanation;
        internal CourtOffer(OfferDecision decision,string reason,Concession term=Concession.None,int amount=0)
        { Decision=decision;Term=term;Amount=amount;Explanation=reason; }
    }

    [Serializable] public sealed class CouncilSnapshot
    {
        public int version=1;
        public string[] seats;
        public int[] styles;
        public int[] agriculture;
        public long[] waryUntil, rebuildUntil, portUntil;
        // Founder shares transferred by the issuing nation to other courts (outside the public float).
        public int[] equity;
    }

    public sealed partial class IntegratedWorld
    {
        private CouncilSnapshot court;
        private const int MemoryIntervals=18;
        private static readonly string[] CourtNames={"칭기즈 칸형","유비형","조조형","비스마르크형","메디치형","세종형"};
        public bool HasCouncil {get{return court!=null;}}
        public CourtStyle StyleOf(int nation){return (CourtStyle)court.styles[nation];}
        public string CourtName(int nation){return HasCouncil?CourtNames[court.styles[nation]]:Nations[nation].Leader.personality;}
        private int Slot(int a,int b){return a*Nations.Count+b;}
        private long MemorySpan {get{return (long)Definition.diplomacy.intervalTicks*MemoryIntervals;}}
        private long RightsSpan {get{return (long)Definition.diplomacy.intervalTicks*36;}}
        public bool Rebuilding(int n){return HasCouncil && court.rebuildUntil[n]>TickCount;}
        public double Caution(int n){return HasCouncil?Math.Max(0,(court.waryUntil[n]-TickCount)/(double)MemorySpan):0;}
        public long PortExpiry(int issuer,int guest){return HasCouncil?court.portUntil[Slot(issuer,guest)]:0;}
        public int FounderStake(int issuer,int holder){return HasCouncil?court.equity[Slot(issuer,holder)]:0;}
        public int AgricultureLevel(int n){return HasCouncil?court.agriculture[n]:0;}

        public void StartCouncil(int campaignSeed)
        {
            if(HasCouncil || TickCount!=0)throw new InvalidOperationException("A council can only be assigned at founding.");
            AssignCouncil(campaignSeed);
        }
        internal void AssignCouncil(int campaignSeed)
        {
            if(HasCouncil)throw new InvalidOperationException("Council already assigned.");
            int n=Nations.Count;
            court=new CouncilSnapshot{seats=new string[n],styles=new int[n],agriculture=new int[n],waryUntil=new long[n],rebuildUntil=new long[n],portUntil=new long[n*n],equity=new int[n*n]};
            var rng=new Random(campaignSeed);
            int offset=rng.Next(6);
            for(int i=0;i<n;i++){court.seats[i]=Nations[i].Leader.id;court.styles[i]=(i+offset)%6;}
            for(int i=n-1;i>0;i--){int k=rng.Next(i+1),swap=court.styles[k];court.styles[k]=court.styles[i];court.styles[i]=swap;}
        }
        internal CouncilSnapshot CaptureCouncil()
        {
            if(!HasCouncil)return null;
            return new CouncilSnapshot{seats=(string[])court.seats.Clone(),styles=(int[])court.styles.Clone(),agriculture=(int[])court.agriculture.Clone(),
                waryUntil=(long[])court.waryUntil.Clone(),rebuildUntil=(long[])court.rebuildUntil.Clone(),
                portUntil=(long[])court.portUntil.Clone(),equity=(int[])court.equity.Clone()};
        }
        internal void RestoreCouncil(CouncilSnapshot s)
        {
            if(s==null)return;
            int n=Nations.Count;
            if(s.version!=1 || s.seats==null || s.seats.Length!=n || s.styles==null || s.styles.Length!=n ||
                s.agriculture==null || s.agriculture.Length!=n || s.waryUntil==null || s.waryUntil.Length!=n || s.rebuildUntil==null || s.rebuildUntil.Length!=n ||
                s.portUntil==null || s.portUntil.Length!=n*n || s.equity==null || s.equity.Length!=n*n)
                throw new ArgumentException("Invalid council dimensions.");
            for(int i=0;i<n;i++){
                if(s.seats[i]!=Nations[i].Leader.id || s.styles[i]<0 || s.styles[i]>=6 || s.agriculture[i]<0 || s.agriculture[i]>3 || s.waryUntil[i]<0 ||
                    s.waryUntil[i]>TickCount+MemorySpan || s.rebuildUntil[i]<0 || s.rebuildUntil[i]>TickCount+MemorySpan)
                    throw new ArgumentException("Invalid leader state.");
                long allocated=0;
                for(int j=0;j<n;j++){
                    int slot=Slot(i,j);
                    if(s.equity[slot]<0 || s.portUntil[slot]<0 || s.portUntil[slot]>TickCount+RightsSpan ||
                        (i==j && (s.equity[slot]!=0 || s.portUntil[slot]!=0)))throw new ArgumentException("Invalid concession.");
                    allocated+=s.equity[slot];
                }
                var company=CharteredCompany(i);
                if(allocated>(company==null?0:company.Definition.shares-company.Definition.floatShares))throw new ArgumentException("Founder shares exceeded.");
            }
            court=s;
            court=CaptureCouncil();
        }
        internal void RememberBetrayal(int victim){if(HasCouncil)court.waryUntil[victim]=TickCount+MemorySpan;}
        internal void RememberDefeat(int loser){if(HasCouncil)court.rebuildUntil[loser]=TickCount+MemorySpan;}

        internal void FundAgriculture(int n)
        {
            if(!HasCouncil || (StyleOf(n)!=CourtStyle.Sejong && !Rebuilding(n)) || court.agriculture[n]>=3)return;
            int level=court.agriculture[n],price=90*(1+level);
            var stock=Nations[n].City.Stock;
            if(stock.Amount("food")<Definition.diplomacy.foodShortage || stock.Amount("gold")<price+150)return;
            string missing;
            if(stock.TrySpend(new[]{new ResourceAmount("gold",price)},out missing)){
                court.agriculture[n]++;
                Event("FarmResearch",Nations[n].Leader.id,"농정 연구 "+(level+1)+"단계 · 수확당 추가 식량",price);
            }
        }

        private static PersonalityWeights Policy(double attack,double loyalty,double aid,double sanctions,double mediation,double trade,double price)
        {return new PersonalityWeights{aggression=attack,loyalty=loyalty,generosity=aid,sanctionZeal=sanctions,mediation=mediation,tradeAppetite=trade,tradeThreshold=price};}
        private static readonly PersonalityWeights[] Policies={
            Policy(1.65,1.15,.45,1,.30,.60,1.32),Policy(.12,1.55,1.45,.65,1.25,1.1,.82),
            Policy(1.05,.72,.55,1.12,.78,1.18,1.35),Policy(.48,1.18,.78,1.28,1.65,1,1.06),
            Policy(.19,.82,.83,.65,.95,1.65,1.38),Policy(.08,1.1,1.28,.91,1.22,1.13,.99)};
        internal PersonalityWeights CourtPolicy(int n)
        {return HasCouncil?Policies[court.styles[n]]:Definition.diplomacy.Personality(Nations[n].Leader.personality);}

        private CompanyState CharteredCompany(int issuer)
        {
            foreach(var c in Companies)if(c.Definition.nation==Nations[issuer].Leader.id)return c;
            return null;
        }
        private int FounderSharesFree(int issuer,CompanyState c)
        {
            int free=c.Definition.shares-c.Definition.floatShares;
            for(int j=0;j<Nations.Count;j++)free-=FounderStake(issuer,j);
            return free;
        }
        internal void DistributeCharterIncome()
        {
            if(!HasCouncil)return;
            for(int issuer=0;issuer<Nations.Count;issuer++){
                var c=CharteredCompany(issuer);if(c==null)continue;
                long profit=Math.Max(0,c.Sales-c.Costs);
                for(int holder=0;holder<Nations.Count;holder++){
                    int shares=FounderStake(issuer,holder);if(shares==0)continue;
                    var source=Nations[issuer].City.Stock;var dest=Nations[holder].City.Stock;
                    int pay=(int)Math.Min(Math.Min(source.Amount("gold"),dest.Capacity("gold")-dest.Amount("gold")),profit*shares/c.Definition.shares);
                    if(pay<=0)continue;
                    string missing;source.TrySpend(new[]{new ResourceAmount("gold",pay)},out missing);dest.Deposit("gold",pay);
                    Event("CharterDividend",Nations[holder].Leader.id,c.Definition.name+" · 창업 지분 배당",pay,Nations[issuer].Leader.id);
                }
            }
        }
        private CourtOffer Reject(string reason){return new CourtOffer(OfferDecision.Refuse,reason);}
        public CourtOffer AssessOffer(int from,int to,string give,int amount,string take,int count)
        {
            if(!HasCouncil || from<0 || to<0 || from>=Nations.Count || to>=Nations.Count || from==to ||
                amount<1 || amount>10000 || count<1 || count>10000 || give==take ||
                Player.City.Definitions.FindResource(give)==null || Player.City.Definitions.FindResource(take)==null)
                return Reject("유효한 교환 조건을 선택하세요.");
            string blocked;if(DiplomacyEngine.TradeBlocked(this,from,to,out blocked))return Reject(blocked);
            var a=Nations[from].City.Stock;var b=Nations[to].City.Stock;var style=StyleOf(to);
            if(a.Amount(give)<amount || b.Amount(take)<count || a.Capacity(take)-a.Amount(take)<count || b.Capacity(give)-b.Amount(give)<amount)
                return Reject("재고나 보관 공간이 부족합니다.");
            int reserve=Math.Max(1,Definition.diplomacy.foodShortage/2);
            if(take=="food" && b.Amount(take)-count<reserve)
                return Reject("식량을 내주면 백성이 먹을 비축분 "+reserve+"을 지킬 수 없소.");
            int trust=Diplomacy.Trust(to,from);
            if(trust<Definition.diplomacy.tradeMinTrust+Math.Round(12*Caution(to)))
                return Reject("지금의 신뢰로는 이 계약을 보증하기 어렵소.");
            var pair=Diplomacy.Pair(from,to);
            double value=Value(Nations[to],give)*amount, cost=Value(Nations[to],take)*count;
            double price=CourtPolicy(to).tradeThreshold+DiplomacyEngine.TradePremium(this,to,from)+pair.Tension/250.0+.32*Caution(to);
            if(pair.Has(TreatyFlags.Trade))price-=.08;
            // The visiting nation enjoys better terms when trading back into the port it secured.
            if(PortExpiry(to,from)>TickCount)price-=.20;
            if(PortExpiry(from,to)>TickCount)price+=.20;
            if(style==CourtStyle.LiuBei && (pair.Has(TreatyFlags.Alliance)||trust>=60))price-=.12;
            if(style==CourtStyle.Khan && give=="iron" && !Rebuilding(to))value*=1.45;
            if(Rebuilding(to) && (give=="food" || give=="gold"))value*=1.30;
            if(style==CourtStyle.Sejong && take=="gold" && b.Amount("gold")-count<reserve*2)
                return Reject("연구와 민생에 필요한 재정 비축분을 먼저 지키겠소.");
            if(style==CourtStyle.Bismarck){
                for(int j=0;j<Nations.Count;j++)if(j!=from && j!=to && Diplomacy.Allied(to,j) && Diplomacy.WarBetween(from,j)!=null)
                    return Reject(NationLabel(j)+"은 우리 동맹국이오. 양국이 강화한 뒤 재논의하겠소.");
            }
            if(value>=cost*price)return new CourtOffer(OfferDecision.Accept,style==CourtStyle.LiuBei?"오래 협력할 수 있다면 이 조건을 받아들이겠소.":"우리 나라의 사정에 맞는 조건이오.");
            if(value<cost*price*.42)return Reject("양보를 더해도 손실이 너무 크오.");
            double gap=cost*price-value;
            switch(style){
                case CourtStyle.Khan:
                    if(!Rebuilding(to)){
                        int iron=Math.Max(1,(int)Math.Ceiling(gap/Value(Nations[to],"iron")));
                        return new CourtOffer(OfferDecision.Counter,"원정을 뒷받침할 군수용 철 "+iron+"을 더 보내시오.",Concession.Iron,iron);
                    }
                    break;
                case CourtStyle.CaoCao:
                    if(PortExpiry(from,to)<=TickCount)
                        return new CourtOffer(OfferDecision.Counter,"귀국의 통상항 이용권을 주시오. "+Math.Round(RightsSpan*Player.City.TickSeconds)+"초 동안 우리에게 유리한 교역 조건을 적용하시오.",Concession.Port);
                    break;
                case CourtStyle.Bismarck:
                    string why;
                    if(!Diplomacy.Pact(from,to) && TickCount-pair.LastChange(TreatyKind.NonAggression)>=Definition.treatyCooldownTicks &&
                        DiplomacyEngine.Evaluate(this,to,from,TreatyKind.NonAggression,out why))
                        return new CourtOffer(OfferDecision.Counter,"양국의 안정을 위해 불가침 조약을 함께 맺읍시다.",Concession.Pact);
                    break;
                case CourtStyle.Medici:
                    var c=CharteredCompany(from);
                    if(c!=null && FounderStake(from,to)==0){
                        int stake=(c.Definition.shares+9)/10;
                        if(FounderSharesFree(from,c)>=stake)
                            return new CourtOffer(OfferDecision.Counter,c.Definition.name+"의 창업 지분 "+stake+"주를 주시오. 지분에 따른 배당을 받겠소.",Concession.Equity,stake);
                    }
                    break;
            }
            int gold=Math.Max(1,(int)Math.Ceiling(gap));
            return new CourtOffer(OfferDecision.Counter,(Rebuilding(to)?"전후 내정 복구에 ":style==CourtStyle.Sejong?"민생과 연구 재정에 ":"교역 차액으로 ")+"금화 "+gold+"이 더 필요하오.",Concession.Gold,gold);
        }

        // Re-evaluate at confirmation time. No resource or concession changes before all checks pass.
        public bool SettleOffer(int from,int to,string give,int amount,string take,int count,Concession consent,int consentAmount,out string reason)
        {
            var offer=AssessOffer(from,to,give,amount,take,count);reason=offer.Explanation;
            if(offer.Decision==OfferDecision.Refuse)return false;
            if(consent!=offer.Term || consentAmount!=offer.Amount){
                if(consent!=Concession.None)reason="협상 중 조건이 바뀌었습니다. 다시 제안하세요. "+reason;
                return false;
            }
            string extra=consent==Concession.Gold?"gold":consent==Concession.Iron?"iron":null;
            var resources=Nations[from].City.Stock.ResourceIds;
            var a=Nations[from].City.Stock;var b=Nations[to].City.Stock;
            foreach(string resource in resources){
                int delta=(resource==give?amount:0)-(resource==take?count:0)+(resource==extra?consentAmount:0);
                if(a.Amount(resource)-delta<0 || b.Amount(resource)+delta<0 || a.Amount(resource)-delta>a.Capacity(resource) || b.Amount(resource)+delta>b.Capacity(resource))
                {reason="추가 조건을 포함한 재고 또는 저장 공간이 부족합니다.";return false;}
            }
            foreach(string resource in resources){
                int delta=(resource==give?amount:0)-(resource==take?count:0)+(resource==extra?consentAmount:0);
                if(delta==0)continue;
                var source=delta>0?a:b;var dest=delta>0?b:a;string missing;
                source.TrySpend(new[]{new ResourceAmount(resource,Math.Abs(delta))},out missing);dest.Deposit(resource,Math.Abs(delta));
            }
            if(consent==Concession.Port)court.portUntil[Slot(from,to)]=TickCount+RightsSpan;
            if(consent==Concession.Equity)court.equity[Slot(from,to)]+=consentAmount;
            if(consent==Concession.Pact)DiplomacyEngine.Sign(this,from,to,TreatyKind.NonAggression,true);
            var pair=Diplomacy.Pair(from,to);
            pair.TradeVolume+=amount+count+(extra==null?0:consentAmount);pair.PendingFoodRequest=false;
            DiplomacyEngine.Opinion(this,to,from,1);
            reason=CourtName(to)+" · 계약 체결 · "+offer.Explanation;pair.LastReason=reason;
            DiplomacyEngine.Record(this,"CouncilTrade",from,to,0,reason,false);
            if(from==PlayerIndex)Event("TradeExecuted",Nations[to].Leader.id,reason,amount+count,Nations[from].Leader.id);
            return true;
        }
    }
}
