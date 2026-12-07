using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;

// Shared Core fixture: diplomacy rules mirroring Resources/Diplomacy.json, plus a small 8-nation world
// whose leader personalities match the real IntegratedWorld.json (pragmatic/merchant/peaceful/military).
internal static class DiplomacyFixture
{
    internal static DiplomacyRules Rules()
    {
        return new DiplomacyRules
        {
            intervalTicks = 10, maxAlliances = 2, maxActiveWars = 3,
            startCredibility = 60, credibilityBaseline = 60, credibilityRecoveryIntervals = 6,
            startOpinion = 40, treatyOpinion = 60, startTrust = 60, opinionDriftIntervals = 4,
            warnBelow = 45, tariffBelow = 35, embargoBelow = 20, sanctionLiftMargin = 5, coalitionSize = 3,
            warningPremium = 0.05, tariffPremium = 0.3, credibilityPremiumPerPoint = 0.005,
            punitiveWarBelow = 15, warTensionMin = 40, borderTension = 2, tensionDecay = 1, powerRatioPercent = 130, warChancePercent = 25,
            warScoreThreshold = 1.6, joinThreshold = 1.4, supportThreshold = 1.0,
            warGoldCost = 6, warFoodCost = 2, wearinessPerInterval = 2, wearinessUnpaid = 3, wearinessRecovery = 2, peaceWeariness = 60, leaveWeariness = 70,
            truceTicks = 3000, nonAggressionTicks = 6000, allianceCallTicks = 300, mediationTicks = 300,
            penaltyUnprovokedWar = 20, penaltyBreakNonAggression = 15, penaltyAttackAlly = 25, penaltyCancelTrade = 2, penaltyCancelNonAggression = 8, penaltyLeaveAlliance = 6, penaltyRefuseCall = 15, penaltyRefuseMediation = 8,
            rewardHonorCall = 4, rewardAidVictim = 2, rewardMediation = 2,
            tradeMinTrust = 20, tradeTreatyTrust = 35, tradeTreatyTension = 65, nonAggressionOpinion = 30, nonAggressionCredibility = 30, allianceOpinion = 60, allianceTrust = 55, allianceCredibility = 50, treatyProposalPercent = 25,
            aidFood = 30, aidGold = 60, aidCooldownTicks = 300, giftValuePerOpinion = 5, giftOpinionCap = 10,
            foodShortage = 40, aiFoodAmount = 20, aiFoodGold = 15,
            powerPerUnit = 10, powerPerIron = 0.4, powerPerGold = 0.05,
            warRisk = 0.6, sanctionRisk = 0.5, credibilityRisk = 0.8,
            personalities = new[]
            {
                P("merchant", 0.2, 0.8, 0.9, 0.7, 0.9, 1.4, 1.05),
                P("military", 1.5, 1.2, 0.4, 1.0, 0.3, 0.5, 1.0),
                P("peaceful", 0.0, 1.0, 1.3, 0.9, 1.4, 1.0, 0.9),
                P("pragmatic", 0.7, 0.7, 0.6, 0.8, 0.7, 1.0, 1.0)
            }
        };
    }
    private static PersonalityWeights P(string id, double aggression, double loyalty, double generosity, double zeal, double mediation, double trade, double threshold)
    { return new PersonalityWeights { id = id, aggression = aggression, loyalty = loyalty, generosity = generosity, sanctionZeal = zeal, mediation = mediation, tradeAppetite = trade, tradeThreshold = threshold }; }

    internal static GameDefinitions Definitions()
    {
        var resources = new List<ResourceDef>(); int symbol = 65;
        foreach (string id in new[] { "food", "gold", "iron", "wood", "stone" }) resources.Add(new ResourceDef(id, id, (char)symbol++, 100));
        var units = new[] { new UnitDef("worker", "Worker", 2, 1, 10, 1, 1, 1, new ResourceAmount[0]) };
        var buildings = new List<BuildingDef>();
        foreach (string race in new[] { "human", "elf", "druid", "zerg" })
        {
            buildings.Add(new BuildingDef(race + "_castle", race, 2, new ResourceAmount[0], 1, 20, 100000, true, false, "worker"));
            buildings.Add(new BuildingDef(race + "_farm", race + " farm", 1, new ResourceAmount[0], 1, 0, 0, false, true, null));
        }
        return new GameDefinitions(new GameRules(10, 240, 6, 12, 5), new[] { new TerrainDef("grass", "Grass", '.', true), new TerrainDef("water", "Water", '~', false) }, resources, units, buildings);
    }
    internal static MapDef Map()
    {
        return new MapDef(8, 8, new[] { "........", "........", "........", "........", "........", "........", "........", "........" },
            new[] { new Placement("human_castle", new Cell(2, 2)) },
            new[] { new Placement("worker", new Cell(4, 4)), new Placement("worker", new Cell(5, 4)), new Placement("worker", new Cell(6, 4)) },
            new[] { new ResourceAmount("wood", 100) });
    }
    // Leader order: human.m(pragmatic) human.f(merchant) elf.m(peaceful) elf.f(military) druid.m(pragmatic) druid.f(merchant) zerg.m(peaceful) zerg.f(military)
    internal static readonly string[] RealPersonalities = { "pragmatic", "merchant", "peaceful", "military", "pragmatic", "merchant", "peaceful", "military" };
    internal static WorldDefinition World() { return World(RealPersonalities); }
    // personalities: 8 entries in leader order (index 0 is the default player).
    internal static WorldDefinition World(string[] personalities)
    {
        var races = new List<RaceRule>(); var recipes = new List<FoodRecipe>(); var leaders = new List<LeaderDefinition>(); var companies = new List<CompanyDefinition>();
        var personality = new Dictionary<string, string>(); int slot = 0;
        foreach (string id in new[] { "human", "elf", "druid", "zerg" }) foreach (string gender in new[] { "m", "f" }) personality[id + "." + gender] = personalities[slot++];
        foreach (string id in new[] { "human", "elf", "druid", "zerg" })
        {
            races.Add(new RaceRule { id = id, name = id, castle = id + "_castle", worker = "worker", foodBonus = 1, maxBonus = 2, gatherBonus = 1, buildBonus = 1, automaticLabor = id == "elf", buildable = new[] { id + "_farm" } });
            recipes.Add(new FoodRecipe { building = id + "_farm", race = id, minimumWorkers = id == "elf" ? 0 : 1, maximumWorkers = 2, output = 10, seconds = 1 });
            foreach (string gender in new[] { "m", "f" })
            {
                string leader = id + "." + gender;
                leaders.Add(new LeaderDefinition { id = leader, name = leader, race = id, gender = gender, personality = personality[leader], startFood = 400, startGold = 1000, startIron = 100 });
                companies.Add(new CompanyDefinition { id = leader + ".co", name = leader + " company", nation = leader, industry = gender == "m" ? "food" : "trade", initialPrice = 20, shares = 1000, floatShares = 500, productionSensitivity = gender == "m" ? 1 : 0, tradeSensitivity = gender == "f" ? 1 : 0, riskSensitivity = 10 });
            }
        }
        return new WorldDefinition { seed = 42, marketIntervalTicks = 10, aiIntervalTicks = 10, treatyCooldownTicks = 30, feeBasisPoints = 100, maxOrder = 100, liquidityPerInterval = 30, exchangeGold = 10000, foodPerCitizenSecond = 0, races = races.ToArray(), recipes = recipes.ToArray(), leaders = leaders.ToArray(), companies = companies.ToArray(), diplomacy = Rules() };
    }
}
