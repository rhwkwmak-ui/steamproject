using System;
using LivingNation.Core.Sim;

internal static class CourtTests
{
    private static void Check(bool condition,string issue){if(!condition)throw new Exception(issue);}
    private static IntegratedWorld World(int seed){
        var w=new IntegratedWorld(DiplomacyFixture.World(),DiplomacyFixture.Definitions(),DiplomacyFixture.Map(),0);
        w.StartCouncil(seed);w.AiEnabled=false;return w;
    }
    public static int Main(){try{Exercise();return 0;}catch(Exception e){Console.Error.WriteLine("FAIL "+e.Message);return 1;}}
    private static void Exercise(){
        var found=new bool[6];
        for(int seed=0;seed<128;seed++){
            var w=World(seed);const int target=3;var style=w.StyleOf(target);if(found[(int)style])continue;
            found[(int)style]=true;
            var result=w.AssessOffer(0,target,"food",20,"iron",5);
            var expected=new[]{Concession.Iron,Concession.None,Concession.Port,Concession.Pact,Concession.Equity,Concession.Gold};
            Check(result.Term==expected[(int)style] && result.Decision!=OfferDecision.Refuse,style+" "+result.Explanation);
            string reason;
            if(result.Decision==OfferDecision.Counter){
                Check(!w.Trade(w.Nations[target].Leader.id,"food",20,"iron",5,out reason),"unapproved transfer");
                Check(w.Player.City.Stock.Amount("food")==400,"stock mutated on quote");
            }
            Check(w.SettleOffer(0,target,"food",20,"iron",5,result.Term,result.Amount,out reason),reason);
            Check(w.Player.City.Stock.Amount("food")==380,"food settlement");
            if(style==CourtStyle.Khan)Check(w.Player.City.Stock.Amount("iron")==105-result.Amount,"military contribution");
            if(style==CourtStyle.CaoCao)Check(w.PortExpiry(0,target)>0,"port right");
            if(style==CourtStyle.Bismarck)Check(w.Diplomacy.Pact(0,target),"bilateral pact");
            if(style==CourtStyle.Medici){
                Check(w.FounderStake(0,target)==100,"10% shares"); w.Companies[0].Sales=100;
                int before=w.Nations[target].City.Stock.Amount("gold");w.DistributeCharterIncome();
                Check(w.Nations[target].City.Stock.Amount("gold")==before+10,"real dividend");
            }
            if(style==CourtStyle.Sejong){w.FundAgriculture(target);Check(w.AgricultureLevel(target)==1,"research investment");}
            if(style==CourtStyle.LiuBei){
                var pantry=w.Nations[target].City.Stock;
                pantry.TrySpend(new[]{new ResourceAmount("food",pantry.Amount("food")-9)},out reason);
                Check(w.AssessOffer(0,target,"gold",20,"food",5).Decision==OfferDecision.Refuse,"famine veto");
                DiplomacyEngine.Sign(w,0,target,TreatyKind.Alliance,false);DiplomacyEngine.Break(w,0,target,TreatyKind.Alliance,true,"test");
                Check(w.Caution(target)>0,"betrayal memory");
            }
            if(style==CourtStyle.Khan){
                w.RememberDefeat(target);
                Check(w.AssessOffer(0,target,"food",20,"iron",5).Term!=Concession.Iron,"recovery shifts priorities");
            }
            var copy=IntegratedWorld.Restore(w.Definition,DiplomacyFixture.Definitions(),DiplomacyFixture.Map(),w.Capture());
            Check(copy.StyleOf(target)==style && copy.Caution(target)==w.Caution(target) && copy.Rebuilding(target)==w.Rebuilding(target) &&
                copy.AgricultureLevel(target)==w.AgricultureLevel(target) && copy.FounderStake(0,target)==w.FounderStake(0,target) &&
                copy.PortExpiry(0,target)==w.PortExpiry(0,target),"restored court");
            if(style==CourtStyle.Khan || style==CourtStyle.LiuBei){
                for(int k=0;k<18*w.Definition.diplomacy.intervalTicks;k++)copy.Tick();
                Check(!copy.Rebuilding(target) && copy.Caution(target)==0,"memory expiry");
            }
            Console.WriteLine("PASS "+style+" "+result.Decision+" "+result.Term+" "+result.Amount);
        }
        foreach(bool value in found)Check(value,"missing archetype on same elven seat");
    }
}
