using System;
using LivingNation.ZeldaDirector;

namespace LivingNation.Core.Sim
{
    public enum Patron { Builder, Scholar, Gardener, Steward, Mason, Marshal }

    public sealed partial class IntegratedWorld
    {
        public const int PatronCost = 100, PatronRefund = 60;
        public const int DrillCost = 80, DrillDuration = 18000;
        public static string PatronName(Patron p)
        {
            switch (p)
            {
                case Patron.Builder: return "솔 · 축조사";
                case Patron.Scholar: return "미르 · 학자";
                case Patron.Gardener: return "이슬 · 정원사";
                case Patron.Steward: return "루아 · 집사";
                case Patron.Mason: return "바위 · 석공";
                case Patron.Marshal: return "홍련 · 교관";
                default: throw new ArgumentOutOfRangeException("p");
            }
        }
        public static string PatronEffect(Patron p)
        {
            switch (p)
            {
                case Patron.Builder: return "공사 속도 +50%";
                case Patron.Scholar: return "병력 진화 연구 속도 +50%";
                case Patron.Gardener: return "식량 시설 수확량 +25%";
                case Patron.Steward: return "인구 수용 한도 +5";
                case Patron.Mason: return "유지비 미납 내구 피해 절반";
                case Patron.Marshal: return "일반 병력 공격력 +20%";
                default: throw new ArgumentOutOfRangeException("p");
            }
        }

        public bool HasPatron(Patron p)
        {
            return HasDirector && (director.Patrons & (1 << (int)p)) != 0;
        }
        public int PatronCount { get { return HasDirector ? CountPatrons(director.Patrons) : 0; } }
        internal static int CountPatrons(int mask)
        {
            int count = 0;
            while (mask != 0) { mask &= mask - 1; count++; }
            return count;
        }

        public bool ChangePatron(Patron p, bool sell, out string message)
        {
            if (!HasDirector || (uint)p >= 6 || sell != HasPatron(p))
            { message = "소환 상태를 다시 확인하세요."; return false; }
            var city = Player.City;
            if (sell)
            {
                if (p == Patron.Steward && city.PopulationUsed > city.PopulationCap - 5)
                { message = "집을 더 지은 뒤 집사를 판매하세요."; return false; }
                if (city.Stock.Capacity("gold") - city.Stock.Amount("gold") < PatronRefund)
                { message = "금화 저장 공간이 부족합니다."; return false; }
                city.Stock.Deposit("gold",PatronRefund);
                director.Patrons &= ~(1 << (int)p);
                message = PatronName(p) + " 판매 · 금화 +" + PatronRefund;
            }
            else
            {
                if (PatronCount >= 3) { message = "세 자리가 찼습니다. 한 명을 판매하면 새로 소환할 수 있습니다."; return false; }
                string missing;
                if (!playerDirectorLedger.TrySpend(new[]{new LedgerCost("gold",PatronCost)},out missing))
                { message = "소환에 금화 100이 필요합니다."; return false; }
                director.Patrons |= 1 << (int)p;
                message = PatronName(p) + " 합류 · " + PatronEffect(p);
            }
            ApplyPatrons();
            return true;
        }

        private void ApplyPatrons()
        {
            Player.City.ConstructionFactor = HasPatron(Patron.Builder) ? 1.5 : 1;
            Player.City.BonusCapacity = HasPatron(Patron.Steward) ? 5 : 0;
            director.Civic.Fortified = HasPatron(Patron.Mason);
            director.Tactical.SetTrainingBonus(PlayerIndex, HasPatron(Patron.Marshal));
        }

        public bool BeginDrill(out string message)
        {
            if (!HasDirector || director.DrillLeft != 0 || director.DrillLevel >= 1)
            { message = "병력 진화 연구는 한 번만 가능합니다."; return false; }
            string missing;
            if (!playerDirectorLedger.TrySpend(new[]{new LedgerCost("gold",DrillCost)},out missing))
            { message = "금화 80이 필요합니다."; return false; }
            director.DrillLeft = DrillDuration;
            message = "훈련 교범 연구 시작";
            return true;
        }

        internal int HarvestWithBlessing(NationState n,int amount)
        {
            return n == Player && HasPatron(Patron.Gardener) ? amount + amount / 4 : amount;
        }

        private void UpdateDistricts()
        {
            var city = Player.City;
            if (director.DrillLeft > 0)
            {
                int progress = (int)Math.Round(city.TickSeconds * (HasPatron(Patron.Scholar) ? 1500 : 1000));
                director.DrillLeft = Math.Max(0, director.DrillLeft - Math.Max(1,progress));
                if (director.DrillLeft == 0) director.DrillLevel = 1;
            }
            int baths = 0, libraries = 0;
            foreach (var b in city.Buildings)
            {
                if (!b.Completed) continue;
                string id = b.Def.Id;
                if (id == "public_bath") baths++;
                if (id == "study_hall") libraries++;
                if (id != "guild_market" && id != "sun_garden") continue;
                b.ProductionProgress += city.TickSeconds;
                if (b.ProductionProgress + 1e-9 < 12) continue;
                b.ProductionProgress = Math.Max(0,b.ProductionProgress - 12);
                if (id == "sun_garden")
                {
                    int gain = city.Stock.Deposit("food",HarvestWithBlessing(Player,8));
                    Player.FoodProduced += gain;
                    b.FoodProduced += gain;
                }
                else if (city.Stock.Amount("food") >= 44 && city.Stock.Capacity("gold") - city.Stock.Amount("gold") >= 9)
                {
                    string missing;
                    if (city.Stock.TrySpend(MarketMeal,out missing))
                    {
                        city.Stock.Deposit("gold",9);
                        Player.FoodConsumed += 4;
                    }
                }
            }
            director.Civic.BathBonus = Math.Min(2,baths) * 6;
            if (libraries > 0 && director.DrillLeft > 0)
            {
                director.DrillLeft = Math.Max(0,director.DrillLeft - (int)Math.Round(city.TickSeconds*500));
                if (director.DrillLeft == 0) director.DrillLevel = 1;
            }
        }
        private static readonly ResourceAmount[] MarketMeal = { new ResourceAmount("food",4) };
    }
}
