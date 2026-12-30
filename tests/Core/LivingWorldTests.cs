using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;

// The realm and its neighbours must keep living, and the chronicle must be able to say why.
internal static class LivingWorldTests
{
    private static int total, passed;

    private static int Main()
    {
        Run("neighbours_grow_from_hamlets_with_their_own_labour", TestNeighboursGrow);
        Run("neighbours_stay_still_when_ai_is_off", TestAiOff);
        Run("neighbour_at_war_stops_growing_and_says_so", TestWarStallsGrowth);
        Run("starving_neighbour_loses_people_but_never_below_minimum", TestStarvingNeighbour);
        Run("residents_keep_name_trait_and_friend", TestResidentsAreStable);
        Run("departed_resident_is_remembered", TestDeparture);
        Run("chronicle_links_war_to_peace", TestCauseChain);
        Run("peace_offers_and_refusals_are_remembered", TestPeaceOffer);
        Run("chronicle_keeps_important_entries_when_full", TestChronicleLimit);
        Run("homecoming_reports_what_happened_meanwhile", TestHomecoming);
        Run("war_front_opens_against_every_race", TestWarFrontEveryRace);
        Run("market_reports_do_not_push_real_news_out", TestNewsRetention);
        Run("living_state_continues_identically_after_restore", TestRestoreContinues);
        Run("loading_never_heals_wounded_soldiers", TestLoadKeepsWounds);
        Run("relief_envoy_comes_from_a_real_calamity_and_food_arrives", TestReliefEnvoy);
        Run("old_save_without_living_state_starts_a_chronicle", TestOldSave);
        Run("corrupt_living_state_is_rejected", TestCorruptSave);
        Console.WriteLine(passed + "/" + total + " living world tests passed.");
        return passed == total ? 0 : 1;
    }

    private static void Run(string name, Action body)
    {
        total++;
        try { body(); passed++; Console.WriteLine("PASS " + name); }
        catch (Exception ex) { Console.WriteLine("FAIL " + name + ": " + ex.Message); }
    }
    private static void Expect(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    // The shared fixture has no leader on foot; journeys need one.
    private static GameDefinitions Definitions()
    {
        var d = DiplomacyFixture.Definitions(); var units = new List<UnitDef>(d.Units); units.Add(GameSimulation.CreateLeaderHeroDefinition());
        return new GameDefinitions(d.Rules, d.Terrains, d.Resources, units, d.Buildings);
    }
    private static IntegratedWorld Found()
    {
        var world = new IntegratedWorld(DiplomacyFixture.World(), Definitions(), DiplomacyFixture.Map(), 0);
        world.StartCouncil(7031); world.StartDirector(7031);
        world.Player.City.EnsureLeaderHero();
        return world;
    }
    private static void Ticks(IntegratedWorld world, int count) { for (int i = 0; i < count; i++) Step(world); }
    // Nobody defends in these tests; the keep is kept standing so raids do not end the run.
    private static void Step(IntegratedWorld world) { var keep = world.Director.Keep; if (keep != null) keep.Durability = keep.MaxDurability; world.Tick(); }
    private static ChronicleEntry Last(IntegratedWorld world, string kind)
    { ChronicleEntry found = null; foreach (var e in world.Chronicle.Entries) if (e.kind == kind) found = e; return found; }

    private static void TestNeighboursGrow()
    {
        var world = Found(); world.Player.City.AutoGatherIdleWorkers = false;
        Ticks(world, 12000);
        int grown = 0;
        for (int n = 1; n < world.Nations.Count; n++)
        {
            var city = world.Nations[n].City;
            if (city.PopulationUsed > 3 && city.Buildings.Count > 1) grown++;
            Expect(city.PopulationUsed <= city.PopulationCap, "Neighbour exceeded its housing: " + n);
        }
        Expect(grown >= 5, "Only " + grown + " of 7 neighbours grew.");
        Expect(Last(world, "NeighborGrew") != null, "Growth must reach the chronicle.");
        Expect(world.Player.City.PopulationUsed == 3, "Neighbour growth must not act for the player.");
    }

    private static void TestAiOff()
    {
        var world = Found(); world.AiEnabled = false; Ticks(world, 4000);
        for (int n = 1; n < world.Nations.Count; n++) Expect(world.Nations[n].City.PopulationUsed == 3, "Neighbour grew with AI disabled.");
    }

    private static void TestWarStallsGrowth()
    {
        var world = Found(); world.AiEnabled = false;
        DiplomacyEngine.DeclareWar(world, 1, 2, WarCause.Unprovoked);
        world.AiEnabled = true;
        int people = world.Nations[1].City.PopulationUsed;
        for (int i = 0; i < 900 && world.Diplomacy.WarBetween(1, 2) != null; i++) world.Tick();
        Expect(world.Nations[1].City.PopulationUsed <= people, "A realm at war must not train citizens.");
        if (world.Diplomacy.WarBetween(1, 2) != null) Expect(world.NeighborPlan(1).Contains("전쟁"), "Plan must mention the war: " + world.NeighborPlan(1));
    }

    private static void TestStarvingNeighbour()
    {
        var world = Found(); Ticks(world, 9000);
        // Which realms prosper shifts with diplomacy, so take any grown one that is at peace.
        int n = 1; while (n < world.Nations.Count && (world.Nations[n].City.PopulationUsed <= 6 || world.Diplomacy.ActiveWars(n) > 0)) n++;
        Expect(n < world.Nations.Count, "Setup: a peaceful neighbour should have grown.");
        var city = world.Nations[n].City; int before = city.PopulationUsed;
        string missing;
        // A failed harvest: nobody works the farms and the granary stays empty.
        for (int i = 0; i < 24000; i++)
        {
            foreach (var u in city.Units) if (u.ProductionBuildingId != 0) { u.ClearTask(); WorkerBehavior.SetIdle(u); }
             city.Stock.TrySpend(new[] { new ResourceAmount("food", city.Stock.Amount("food")) }, out missing);
            Step(world);
        }
        Expect(city.PopulationUsed < before && city.PopulationUsed >= 3, "People " + before + " -> " + city.PopulationUsed);
        Expect(world.NeighborLosses(n) > 0, "Losses must be counted.");
    }

    private static void TestResidentsAreStable()
    {
        var world = Found();
        Expect(world.Residents.LivingCount == 3, "Three founders expected (the leader is not a resident).");
        var names = new HashSet<string>(); foreach (var r in world.Residents.All) names.Add(r.name + r.trait + "/" + r.friend);
        Expect(names.Count == 3, "Residents must differ.");
        Ticks(world, 300);
        foreach (var r in world.Residents.All)
        {
            Expect(names.Contains(r.name + r.trait + "/" + r.friend), "Identity changed: " + r.name);
            Expect(!string.IsNullOrEmpty(world.ResidentThought(r.unit)), "Every resident must have a thought.");
        }
        Expect(world.ResidentThought(world.Player.City.LeaderHero.Id) == null, "The leader is not on the roll.");
        var again = Found();
        for (int i = 0; i < 3; i++) Expect(again.Residents.All[i].name == world.Residents.All[i].name, "Same seed must give the same people.");
    }

    private static void TestDeparture()
    {
        var world = Found(); Ticks(world, 10);
        var leaver = world.Residents.All[0];
        Expect(world.Player.City.RemoveUnit(leaver.unit).Success, "Setup: removal.");
        Ticks(world, 10);
        Expect(leaver.Gone && world.Residents.LivingCount == 2 && world.Residents.Find(leaver.unit) == null, "Resident must have left.");
        var entry = Last(world, "ResidentLeft");
        Expect(entry != null && entry.text.Contains(leaver.name), "The chronicle must name who left.");
    }

    private static void TestCauseChain()
    {
        var world = Found(); world.AiEnabled = false; Ticks(world, 5);
        var fight = DiplomacyEngine.DeclareWar(world, 1, 0, WarCause.Unprovoked);
        var war = Last(world, "WarDeclared"); Expect(war != null && war.weight == 3, "A war on the player is a major entry.");
        DiplomacyEngine.EndWar(world, fight, "test");
        var peace = Last(world, "PeaceMade"); Expect(peace != null, "Peace must be recorded.");
        var chain = world.Chronicle.Trace(peace);
        Expect(chain.Count >= 2 && chain[0] == peace && chain[1] == war, "Peace must lead back to its war.");
    }

    private static void TestPeaceOffer()
    {
        var world = Found(); world.AiEnabled = false; string message;
        var war = DiplomacyEngine.DeclareWar(world, 3, 0, WarCause.Unprovoked);
        war.PeaceOfferFrom = 3; DiplomacyEngine.Record(world, "PeaceOffered", 3, 0, 0, "offer", true);
        Expect(Last(world, "PeaceOffered").cause == Last(world, "WarDeclared").id, "The offer must point at its war.");
        Expect(world.AnswerPeaceOffer(false, out message), message);
        Expect(Last(world, "PeaceRejected").cause == Last(world, "PeaceOffered").id, "The refusal must point at the offer.");
        Ticks(world, 3100);
        war.PeaceOfferFrom = 3; DiplomacyEngine.Record(world, "PeaceOffered", 3, 0, 0, "offer", true);
        int second = Last(world, "PeaceOffered").id;
        Expect(world.AnswerPeaceOffer(true, out message), message);
        Expect(Last(world, "PeaceMade").cause == second, "Peace must point at the accepted offer.");
    }

    private static void TestChronicleLimit()
    {
        var world = Found(); var founding = Last(world, "Founding");
        // AI treaties, growth and raids over two hours exceed the limit; the founding must survive.
        Ticks(world, 72000);
        Expect(world.Chronicle.Entries.Count <= KingdomChronicle.Limit, "Chronicle must stay bounded.");
        Expect(world.Chronicle.Entries.Contains(founding), "The founding was forgotten.");
        long last = 0; foreach (var e in world.Chronicle.Entries) { Expect(e.id > last && e.cause < e.id, "Order broken."); last = e.id; }
    }

    private static void TestHomecoming()
    {
        // The fixture map is too small to leave home, so use a wide one.
        var rows = new string[24]; for (int i = 0; i < rows.Length; i++) rows[i] = new string('.', 24);
        var small = DiplomacyFixture.Map();
        var map = new MapDef(24, 24, rows, new[] { new Placement("human_castle", new Cell(2, 2)) }, new[] { new Placement("worker", new Cell(5, 5)), new Placement("worker", new Cell(6, 5)), new Placement("worker", new Cell(7, 5)) }, new[] { new ResourceAmount("wood", 100) });
        Expect(small.Width == 8, "Fixture changed.");
        var world = new IntegratedWorld(DiplomacyFixture.World(), Definitions(), map, 0);
        world.StartCouncil(7031); world.StartDirector(7031); world.AiEnabled = false;
        var hero = world.Player.City.EnsureLeaderHero(); var home = hero.Cell;
        Expect(world.Player.City.MoveUnits(new[] { hero.Id }, new Cell(20, 20)).Success, "Hero must be able to leave.");
        for (int i = 0; i < 1200 && hero.Cell.X < 19; i++) world.Tick();
        Expect(Last(world, "Homecoming") == null, "Not home yet.");
        DiplomacyEngine.DeclareWar(world, 1, 0, WarCause.Unprovoked); var war = Last(world, "WarDeclared");
        world.Player.City.MoveUnits(new[] { hero.Id }, home);
        for (int i = 0; i < 1800 && Last(world, "Homecoming") == null; i++) world.Tick();
        var report = Last(world, "Homecoming");
        Expect(report != null, "Returning must produce a report. Hero at " + hero.Cell.X + "," + hero.Cell.Y);
        Expect(report.cause == war.id, "The report must point at the biggest event: " + report.text);
    }

    private static void TestWarFrontEveryRace()
    {
        // Druid and zerg fronts used unit ids that do not exist, so such a war opened with an error and no enemy.
        for (int enemy = 1; enemy < 8; enemy++)
        {
            var world = Found(); world.AiEnabled = false; Ticks(world, 3);
            DiplomacyEngine.DeclareWar(world, enemy, 0, WarCause.Unprovoked);
            Ticks(world, 50);
            Expect(world.Director.WarFront.Active && world.Director.WarFront.EnemyNationIndex == enemy, "No front against " + world.Nations[enemy].Race.id);
            int soldiers = 0; foreach (var u in world.Director.Tactical.Units) if (u.FactionIndex == enemy) soldiers++;
            Expect(soldiers > 0, "Empty front against " + world.Nations[enemy].Race.id);
        }
    }

    private static void TestNewsRetention()
    {
        var world = Found(); Ticks(world, 3000);
        int market = 0, other = 0; foreach (var e in world.News) if (e.kind == "CompanyReport") market++; else other++;
        Expect(world.News.Count <= 64 && other > 0, "News: market " + market + ", other " + other);
        long first = 0; foreach (var e in world.News) { Expect(e.id > first, "News order broken."); first = e.id; }
    }

    private static string Print(IntegratedWorld world)
    {
        var text = new System.Text.StringBuilder();
        foreach (var e in world.Chronicle.Entries) text.Append(e.id).Append('<').Append(e.cause).Append('@').Append(e.tick).Append(e.kind).Append(e.weight).Append(e.text).Append('\n');
        foreach (var r in world.Residents.All) text.Append(r.unit).Append(r.name).Append(r.trait).Append('/').Append(r.mood).Append('/').Append(r.friend).Append('/').Append(r.memory).Append('/').Append(r.gathered).Append('/').Append(r.built).Append('/').Append(r.farmed).Append('/').Append(r.left).Append('\n');
        for (int n = 0; n < world.Nations.Count; n++) text.Append(world.NeighborStage(n)).Append(world.NeighborPlan(n)).Append(world.NeighborLosses(n)).Append('/').Append(world.Nations[n].City.PopulationUsed).Append('/').Append(world.Nations[n].City.Stock.Amount("wood")).Append('/').Append(world.Nations[n].City.Stock.Amount("food")).Append('\n');
        return text.ToString();
    }

    private static void TestRestoreContinues()
    {
        foreach (int at in new[] { 37, 2411, 8203 })
        {
            var a = Found(); Ticks(a, at);
            var b = IntegratedWorld.Restore(DiplomacyFixture.World(), Definitions(), DiplomacyFixture.Map(), a.Capture());
            Expect(Print(a) == Print(b), "Restore changed the living state at " + at);
            Ticks(a, 2500); Ticks(b, 2500);
            Expect(Print(a) == Print(b), "Worlds diverged after restoring at " + at);
        }
    }

    private static void TestLoadKeepsWounds()
    {
        // Druid soldiers have a doctrine health bonus; loading used to hand it out again as healing.
        var a = new IntegratedWorld(DiplomacyFixture.World(), Definitions(), DiplomacyFixture.Map(), 4);
        a.StartCouncil(7031); a.StartDirector(7031); Ticks(a, 20);
        foreach (int hp in new[] { 40, 1000 })
        {
            foreach (var u in a.Director.Tactical.Units) if (u.FactionIndex == 4) u.Hp = Math.Min(hp, u.EffectiveMaxHp);
            var b = IntegratedWorld.Restore(DiplomacyFixture.World(), Definitions(), DiplomacyFixture.Map(), a.Capture());
            int seen = 0;
            for (int step = 0; step < 2; step++)
            {
                foreach (var u in a.Director.Tactical.Units)
                {
                    if (u.FactionIndex != 4) continue;
                    seen++; Expect(b.Director.Tactical.FindUnit(u.Id).Hp == u.Hp, "Health " + u.Hp + " loaded as " + b.Director.Tactical.FindUnit(u.Id).Hp);
                }
                a.Tick(); b.Tick();
            }
            Expect(seen >= 2, "Setup: no soldiers.");
        }
    }

    private static void TestReliefEnvoy()
    {
        var world = Found(); world.AiEnabled = false; Ticks(world, 5);
        world.RecordHappening(5, "NeighborDrought", "test drought"); var drought = Last(world, "NeighborDrought");
        var progress = world.Director.Progression;
        for (int i = 0; i < 1500 && !progress.HasPendingIncident; i++) Step(world);
        Expect(progress.HasPendingIncident && progress.ActiveIncident.NationIndex == 5 && progress.ActiveIncident.Kind == (int)DiplomaticIncidentKind.FamineReliefCall, "The stricken realm must be the one that asks.");
        Expect(progress.ActiveIncident.Dialogue.Contains("가뭄"), "The envoy must name the real reason: " + progress.ActiveIncident.Dialogue);
        world.Player.City.Stock.Deposit("food", 100);
        int ours = world.Player.City.Stock.Amount("food"), theirs = world.Nations[5].City.Stock.Amount("food"); string message;
        Expect(world.TryResolveDiplomaticIncident(0, out message), message);
        Expect(world.Player.City.Stock.Amount("food") == ours - 45 && world.Nations[5].City.Stock.Amount("food") == theirs + 45, "Relief food must reach the neighbour.");
        Expect(Last(world, "RoyalEnvoy").cause == drought.id, "The chronicle must link relief to the drought.");
        Expect(world.NeighborInNeed() != 5, "One calamity asks once.");
        for (int i = 0; i < 40; i++)
        {
            progress.TriggerIncident(5, "x", new[] { "pragmatic", "merchant", "peaceful", "military" }[i % 4], false, false, false, world.Director.Rng, world.Director.Hero.CastleCell, null, 0);
            Expect(progress.ActiveIncident.Kind != (int)DiplomaticIncidentKind.FamineReliefCall, "A realm without need must not beg.");
        }
    }

    private static void TestOldSave()
    {
        var a = Found(); Ticks(a, 700);
        foreach (var living in new[] { null, new LivingSnapshot() })
        {
            var save = a.Capture(); save.living = living;
            var b = IntegratedWorld.Restore(DiplomacyFixture.World(), Definitions(), DiplomacyFixture.Map(), save);
            Expect(b.HasLife && b.Residents.LivingCount == 3 && b.Chronicle.Entries.Count == 1 && b.Chronicle.Entries[0].kind == "ChronicleBegun", "Old save must begin a fresh chronicle.");
            Ticks(b, 20);
            foreach (var e in b.Chronicle.Entries) Expect(e.kind != "FirstBuilding" && e.kind != "Discovery", "Old achievements must not be announced again: " + e.text);
        }
    }

    private static void TestCorruptSave()
    {
        var a = Found(); Ticks(a, 50);
        Rejects(a, s => s.living.entries[0].cause = 5);
        Rejects(a, s => s.living.neighbors = new NeighborLife[2]);
        Rejects(a, s => s.living.residents[0].name = null);
        Rejects(a, s => s.living.residents[1].unit = s.living.residents[0].unit);
        Rejects(a, s => s.living.version = 99);
    }
    private static void Rejects(IntegratedWorld world, Action<WorldSnapshot> damage)
    {
        var save = world.Capture(); damage(save);
        try { IntegratedWorld.Restore(DiplomacyFixture.World(), Definitions(), DiplomacyFixture.Map(), save); }
        catch (ArgumentException) { return; }
        Expect(false, "Damaged save was accepted.");
    }
}
