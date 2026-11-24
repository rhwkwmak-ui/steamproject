using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;

// Engine-independent tests for the control/system improvements of CORE-CONTROL-20261123-Claude:
// trap-safe placement, reachable-region moves, walking-distance target choice, gather fallback,
// worker spreading, storage waiting, construction resume/auto-help, cancel/refund, rally, return.
// Built and run by tools/test-core.ps1 (C# 5, warnings as errors).
internal static class ControlTests
{
    private static int failures;
    private static int total;

    private static void Expect(bool condition, string message)
    { if (!condition) throw new Exception(message); }

    private static void Run(string name, Action test)
    {
        total++;
        try { test(); Console.WriteLine("PASS " + name); }
        catch (Exception error) { failures++; Console.WriteLine("FAIL " + name + ": " + error.Message); }
    }

    private static GameDefinitions Defs()
    {
        var rules = new GameRules(10, 240, 6, 12, 5);
        var terrains = new[] { new TerrainDef("grass", "Grass", '.', true), new TerrainDef("rock", "Rock", '#', false) };
        var resources = new[] { new ResourceDef("wood", "Wood", 'T', 20), new ResourceDef("stone", "Stone", 'S', 30) };
        var units = new[] { new UnitDef("worker", "Worker", 2.0, 1.0, 5, 1.0, 1, 5.0, new[] { new ResourceAmount("wood", 10) }) };
        var buildings = new[]
        {
            new BuildingDef("center", "Center", 2, new ResourceAmount[0], 10, 3, 100, true, false, "worker"),
            new BuildingDef("house", "House", 1, new[] { new ResourceAmount("wood", 10) }, 5, 5, 0, false, true, null),
            new BuildingDef("storage", "Storage", 1, new[] { new ResourceAmount("wood", 15) }, 5, 0, 100, true, true, null)
        };
        return new GameDefinitions(rules, terrains, resources, units, buildings);
    }

    private static Placement At(string id, int x, int y) { return new Placement(id, new Cell(x, y)); }

    private static GameSimulation World(string[] rows, Placement[] buildings, Placement[] units, int wood)
    {
        return new GameSimulation(Defs(), new MapDef(rows[0].Length, rows.Length, rows, buildings, units,
            new[] { new ResourceAmount("wood", wood) }));
    }

    private static readonly string[] OpenRows =
    {
        "..........",
        "..........",
        ".......T..",
        "..........",
        ".........."
    };

    private static GameSimulation Open(int wood, int workers)
    {
        var units = new List<Placement>();
        for (int i = 0; i < workers; i++) units.Add(At("worker", 4, i));
        return World(OpenRows, new[] { At("center", 1, 1) }, units.ToArray(), wood);
    }

    private static void RunSeconds(GameSimulation sim, double seconds)
    {
        int ticks = (int)Math.Round(seconds / sim.TickSeconds);
        for (int i = 0; i < ticks; i++) sim.Tick();
    }

    private static int[] Ids(GameSimulation sim)
    {
        var ids = new int[sim.Units.Count];
        for (int i = 0; i < ids.Length; i++) ids[i] = sim.Units[i].Id;
        return ids;
    }

    private static bool Gathering(Unit unit)
    {
        return unit.State == UnitState.MovingToResource || unit.State == UnitState.Gathering || unit.State == UnitState.Returning;
    }

    public static int Main()
    {
        // Pocket {(1,1),(2,1),(3,1)} whose only exit is (3,1)-(3,2).
        string[] pocket = { "########", "#...####", "###.....", "........", "........", "........" };

        Run("placement_cannot_trap_a_unit", delegate
        {
            var sim = World(pocket, new[] { At("center", 5, 4) }, new[] { At("worker", 1, 1) }, 100);
            CommandResult result = sim.PlaceBuilding("house", new Cell(3, 1), null);
            Expect(result.Error == CommandError.PlacementTrapsUnit, "Sealing placement accepted: " + result.Error);
            Expect(sim.Stock.Amount("wood") == 100 && sim.Buildings.Count == 1, "Rejected placement changed state");
        });

        Run("walling_off_empty_land_is_allowed", delegate
        {
            var sim = World(pocket, new[] { At("center", 5, 4) }, new[] { At("worker", 0, 4) }, 100);
            Expect(sim.PlaceBuilding("house", new Cell(3, 1), null).Success, "Closing an empty pocket was rejected");
        });

        Run("unreachable_goal_rejected_without_search", delegate
        {
            var sim = World(new[] { "..#..", "..#..", "..#.." }, new Placement[0], new Placement[0], 0);
            var path = new List<Cell>();
            Expect(!sim.Paths.FindPath(new Cell(0, 0), new Cell(4, 0), path), "Path through wall");
            Expect(sim.Paths.LastSearchExpanded == 0, "Unreachable goal still expanded " + sim.Paths.LastSearchExpanded + " nodes");
        });

        Run("move_beyond_wall_stops_on_reachable_side", delegate
        {
            var sim = World(new[] { "...#...", "...#...", "...#..." }, new Placement[0], new[] { At("worker", 0, 1) }, 0);
            CommandResult result = sim.MoveUnits(Ids(sim), new Cell(5, 1));
            Expect(result.Success, "Move rejected: " + result.Error);
            RunSeconds(sim, 5);
            Unit unit = sim.Units[0];
            Expect(unit.State == UnitState.Idle && unit.Cell.X == 2, "Unit should stop next to the wall, at " + unit.Cell);
        });

        Run("gather_interior_node_falls_back_to_reachable_neighbour", delegate
        {
            string[] forest = { "........", "..TTT...", "..TTT...", "..TTT...", "........", "........" };
            var sim = World(forest, new[] { At("center", 5, 4) }, new[] { At("worker", 0, 5) }, 0);
            int interior = sim.Map.NodeAt(new Cell(3, 2));
            CommandResult result = sim.Gather(Ids(sim), interior);
            Expect(result.Success, "Gather on interior tree failed: " + result.Error);
            Expect(sim.Units[0].TargetNodeId != interior && sim.Units[0].GatherResourceId == "wood", "No substitute node chosen");
            RunSeconds(sim, 20);
            Expect(sim.Stock.Amount("wood") > 0, "Substitute node produced no wood");
        });

        Run("gatherers_spread_around_one_node", delegate
        {
            var sim = Open(0, 3);
            Expect(sim.Gather(Ids(sim), sim.Map.NodeAt(new Cell(7, 2))).Success, "Gather rejected");
            RunSeconds(sim, 2.5);
            var cells = new HashSet<Cell>();
            foreach (Unit unit in sim.Units)
            {
                Expect(unit.State == UnitState.Gathering, "Unit not gathering yet: " + unit.State);
                Expect(cells.Add(unit.Cell), "Two gatherers share " + unit.Cell);
            }
        });

        Run("drop_off_chosen_by_walking_distance", delegate
        {
            // Centre A is closer in a straight line but behind a wall; centre B is closer on foot.
            string[] rows = { "T...........", "............", "##########..", "............", "............", "............", "............" };
            var sim = World(rows, new[] { At("center", 1, 4), At("center", 8, 0) }, new[] { At("worker", 2, 1) }, 0);
            int b = sim.Buildings[1].Id;
            Expect(sim.Gather(Ids(sim), sim.Map.NodeAt(new Cell(0, 0))).Success, "Gather rejected");
            bool returning = false;
            for (int i = 0; i < 200 && !returning; i++)
            {
                sim.Tick();
                returning = sim.Units[0].State == UnitState.Returning;
            }
            Expect(returning, "Unit never returned cargo");
            Expect(sim.Units[0].DropOffId == b, "Chose the drop-off behind the wall");
        });

        Run("storage_full_worker_waits_then_resumes", delegate
        {
            var sim = Open(95, 1);
            Unit unit = sim.Units[0];
            sim.Gather(Ids(sim), sim.Map.NodeAt(new Cell(7, 2)));
            bool waited = false;
            for (int i = 0; i < 400 && !waited; i++) { sim.Tick(); waited = unit.State == UnitState.WaitingToDeposit; }
            Expect(waited, "Worker never waited at full storage");
            Expect(unit.CarryAmount > 0 && sim.Stock.Amount("wood") == 100, "Unexpected cargo/stock while waiting");
            RunSeconds(sim, 3);
            Expect(unit.State == UnitState.WaitingToDeposit, "Worker stopped waiting while storage is still full");
            string missing;
            Expect(sim.Stock.TrySpend(new[] { new ResourceAmount("wood", 50) }, out missing), "Spend failed");
            sim.Tick();
            Expect(unit.CarryAmount == 0 && Gathering(unit), "Worker did not deliver and resume, state " + unit.State);
        });

        Run("builder_resumes_previous_gathering_after_completion", delegate
        {
            var sim = Open(30, 1);
            Unit unit = sim.Units[0];
            sim.Gather(Ids(sim), sim.Map.NodeAt(new Cell(7, 2)));
            RunSeconds(sim, 2);
            CommandResult house = sim.PlaceBuilding("house", new Cell(6, 4), Ids(sim));
            Expect(house.Success, "Placement failed: " + house.Error);
            RunSeconds(sim, 12);
            Expect(sim.FindBuilding(house.Value).Completed, "House not completed");
            Expect(Gathering(unit) && unit.GatherResourceId == "wood", "Builder did not return to wood, state " + unit.State);
        });

        Run("builder_helps_next_unfinished_site", delegate
        {
            var sim = Open(30, 1);
            Unit unit = sim.Units[0];
            CommandResult first = sim.PlaceBuilding("house", new Cell(6, 4), Ids(sim));
            CommandResult second = sim.PlaceBuilding("house", new Cell(8, 4), null);
            Expect(first.Success && second.Success, "Placements failed");
            RunSeconds(sim, 12);
            Expect(sim.FindBuilding(first.Value).Completed, "First house not completed");
            Expect(unit.ConstructionId == second.Value || sim.FindBuilding(second.Value).Completed, "Builder idled next to an unfinished site");
        });

        Run("cancel_construction_refunds_and_frees_cells", delegate
        {
            var sim = Open(30, 1);
            CommandResult house = sim.PlaceBuilding("house", new Cell(6, 4), Ids(sim));
            Expect(sim.Stock.Amount("wood") == 20, "Cost not paid");
            RunSeconds(sim, 2);
            CommandResult cancel = sim.CancelConstruction(house.Value);
            Expect(cancel.Success && cancel.Value == 0, "Cancel failed: " + cancel.Error);
            Expect(sim.Stock.Amount("wood") == 30, "Refund missing, wood " + sim.Stock.Amount("wood"));
            Expect(sim.FindBuilding(house.Value) == null && sim.Map.IsPassable(new Cell(6, 4)), "Site not removed");
            sim.Tick();
            Expect(sim.Units[0].State == UnitState.Idle, "Builder of a cancelled site should idle, is " + sim.Units[0].State);
            Expect(sim.CancelConstruction(sim.Buildings[0].Id).Error == CommandError.AlreadyComplete, "Completed building cancelled");
        });

        Run("cancel_training_refunds_last_queued_unit", delegate
        {
            var sim = Open(100, 1);
            int center = sim.Buildings[0].Id;
            Expect(sim.TrainUnit(center).Success && sim.Stock.Amount("wood") == 90, "Training not paid");
            Expect(sim.CancelTraining(center).Success, "Cancel training failed");
            Expect(sim.Stock.Amount("wood") == 100 && sim.Buildings[0].QueuedUnits == 0, "Training not refunded");
            Expect(sim.CancelTraining(center).Error == CommandError.NothingQueued, "Empty queue cancelled");
            Expect(sim.PopulationUsed == 1, "Reserved population not released");
        });

        Run("refund_never_exceeds_storage", delegate
        {
            var sim = Open(100, 1);
            CommandResult house = sim.PlaceBuilding("house", new Cell(6, 4), null);
            string missing;
            sim.Stock.Deposit("wood", 100);
            Expect(sim.Stock.Amount("wood") == 100, "Setup failed");
            Expect(sim.CancelConstruction(house.Value).Value == 10, "Lost refund not reported");
            Expect(sim.Stock.Amount("wood") == 100, "Refund exceeded capacity");
            Expect(!sim.Stock.TrySpend(new[] { new ResourceAmount("wood", 101) }, out missing), "Overspend allowed");
        });

        Run("rally_point_sends_new_unit_to_gather", delegate
        {
            var sim = Open(100, 1);
            int center = sim.Buildings[0].Id;
            Expect(sim.SetRallyPoint(center, new Cell(7, 2)).Success, "Rally rejected");
            Expect(sim.Buildings[0].HasRally && sim.Buildings[0].RallyResourceId == "wood", "Rally not stored as a resource rally");
            Expect(sim.TrainUnit(center).Success, "Training rejected");
            RunSeconds(sim, 6);
            Expect(sim.Units.Count == 2, "Unit not trained");
            Expect(Gathering(sim.Units[1]) && sim.Units[1].GatherResourceId == "wood", "New unit did not go gathering: " + sim.Units[1].State);
            Expect(sim.SetRallyPoint(center, new Cell(1, 1)).Success && !sim.Buildings[0].HasRally, "Rally on own building should clear it");
        });

        Run("return_cargo_delivers_then_continues", delegate
        {
            var sim = Open(0, 1);
            Unit unit = sim.Units[0];
            int center = sim.Buildings[0].Id;
            Expect(sim.ReturnCargo(Ids(sim), center).Error == CommandError.NoCargo, "Return without cargo accepted");
            sim.Gather(Ids(sim), sim.Map.NodeAt(new Cell(7, 2)));
            for (int i = 0; i < 200 && !(unit.State == UnitState.Gathering && unit.CarryAmount >= 2); i++) sim.Tick();
            Expect(unit.CarryAmount >= 2 && unit.CarryAmount < 5, "Setup: expected partial cargo, have " + unit.CarryAmount);
            int carried = unit.CarryAmount;
            Expect(sim.ReturnCargo(Ids(sim), center).Success && unit.State == UnitState.Returning, "Return order rejected");
            RunSeconds(sim, 6);
            Expect(sim.Stock.Amount("wood") >= carried, "Cargo not delivered");
            Expect(Gathering(unit) && unit.GatherResourceId == "wood", "Worker did not continue gathering: " + unit.State);
        });

        Console.WriteLine((total - failures) + "/" + total + " control tests passed.");
        return failures == 0 ? 0 : 1;
    }
}
