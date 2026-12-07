using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // Serializable authoring DTOs. Loaded/validated once; never edited by gameplay UI.
    [Serializable] public sealed class RaceRule
    {
        public string id, name, castle, worker; public string[] buildable;
        public double foodBonus = 1, forestBonus, lakeBonus, diversityBonus, maxBonus = 2;
        public double gatherBonus = 1, buildBonus = 1;
        public bool automaticLabor, consumeBuilder, selfConstruction;
    }
    [Serializable] public sealed class FoodRecipe
    {
        public string building, race;
        public int minimumWorkers, maximumWorkers, output;
        public double seconds;
    }
    [Serializable] public sealed class LeaderDefinition
    { public string id, name, race, gender, personality; public int startFood, startIron, startGold; }
    [Serializable] public sealed class CompanyDefinition
    { public string id, name, nation, industry; public int initialPrice, shares, floatShares; public double productionSensitivity, tradeSensitivity, riskSensitivity; }
    [Serializable] public sealed class WorldDefinition
    {
        public int seed, marketIntervalTicks, aiIntervalTicks, treatyCooldownTicks, feeBasisPoints, maxOrder, liquidityPerInterval, exchangeGold;
        public double foodPerCitizenSecond;
        public double treatyRiskMultiplier = 0.85;
        public RaceRule[] races;
        public FoodRecipe[] recipes;
        public LeaderDefinition[] leaders;
        public CompanyDefinition[] companies;
        // Loaded from Resources/Diplomacy.json (separate file so IntegratedWorld.json stays unchanged).
        [NonSerialized] public DiplomacyRules diplomacy;
        public void Validate(GameDefinitions defs)
        {
            if (diplomacy == null) throw new ArgumentException("Diplomacy rules are required.");
            if (races == null || races.Length != 4 || leaders == null || leaders.Length != 8 || recipes == null || companies == null || companies.Length == 0)
                throw new ArgumentException("Four races and eight unique leaders are required.");
            if (!Finite(treatyRiskMultiplier) || treatyRiskMultiplier < 0 || treatyRiskMultiplier > 1) throw new ArgumentException("Invalid treaty risk multiplier.");
            if (marketIntervalTicks < 1 || aiIntervalTicks < 1 || treatyCooldownTicks < 1 || feeBasisPoints < 0 || feeBasisPoints > 1000 || maxOrder < 1 || liquidityPerInterval < 1 || exchangeGold < 0 || !Finite(foodPerCitizenSecond) || foodPerCitizenSecond < 0)
                throw new ArgumentException("Invalid world rates/limits.");
            foreach (string id in new[] { "food", "gold", "iron" }) if (defs.FindResource(id) == null) throw new ArgumentException("Missing resource " + id);
            var raceIds = new HashSet<string>();
            foreach (RaceRule race in races)
            {
                if (race == null || string.IsNullOrEmpty(race.id) || !raceIds.Add(race.id) || defs.FindBuilding(race.castle) == null || defs.FindUnit(race.worker) == null || !Finite(race.foodBonus) || race.foodBonus <= 0 || !Finite(race.maxBonus) || race.maxBonus < 1 || race.maxBonus > 10 || !Finite(race.forestBonus) || race.forestBonus < 0 || !Finite(race.lakeBonus) || race.lakeBonus < 0 || !Finite(race.diversityBonus) || race.diversityBonus < 0 || !Finite(race.gatherBonus) || race.gatherBonus <= 0 || !Finite(race.buildBonus) || race.buildBonus <= 0)
                    throw new ArgumentException("Invalid race definition.");
            }
            var leadersSeen = new HashSet<string>(); var raceCount = new Dictionary<string,int>();
            foreach (LeaderDefinition leader in leaders)
            {
                if (leader == null || string.IsNullOrEmpty(leader.id) || !leadersSeen.Add(leader.id) || !raceIds.Contains(leader.race) || leader.startFood < 0 || leader.startIron < 0 || leader.startGold < 0) throw new ArgumentException("Invalid leader.");
                int count; raceCount.TryGetValue(leader.race,out count); raceCount[leader.race]=count+1;
            }
            foreach (string id in raceIds) if (!raceCount.ContainsKey(id) || raceCount[id] != 2) throw new ArgumentException("Each race needs two leaders.");
            var recipeIds = new HashSet<string>();
            foreach (FoodRecipe r in recipes)
                if (r == null || !raceIds.Contains(r.race) || defs.FindBuilding(r.building) == null || !recipeIds.Add(r.building) || r.minimumWorkers < 0 || r.maximumWorkers < Math.Max(1,r.minimumWorkers) || r.maximumWorkers > 100 || r.output < 1 || r.output > 10000 || !Finite(r.seconds) || r.seconds <= 0) throw new ArgumentException("Invalid food recipe.");
            var companyIds = new HashSet<string>();
            foreach (CompanyDefinition c in companies)
                if(c == null || string.IsNullOrEmpty(c.id) || !companyIds.Add(c.id) || !leadersSeen.Contains(c.nation) || c.initialPrice < 1 || c.initialPrice > 100000 || c.shares < 1 || c.floatShares < 0 || c.floatShares > c.shares || !Finite(c.productionSensitivity) || !Finite(c.tradeSensitivity) || !Finite(c.riskSensitivity) || c.productionSensitivity < 0 || c.tradeSensitivity < 0 || c.riskSensitivity < 0) throw new ArgumentException("Invalid company.");
            diplomacy.Validate(this);
        }
        internal static bool Finite(double value) { return !double.IsNaN(value) && !double.IsInfinity(value); }
        public RaceRule Race(string id) { foreach(var r in races) if(r.id==id)return r;return null; }
        public FoodRecipe Recipe(string id) { foreach(var r in recipes) if(r.building==id)return r;return null; }
    }
}
