using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;

// Engine-independent tests for the control/system improvements of CORE-CONTROL-20261123-Claude:
// trap-safe placement, reachable-region moves, walking-distance target choice, gather fallback,
// worker spreading, storage waiting, construction resume/auto-help, cancel/refund, rally, return.
// Automatic construction (R02): one reachable idle builder per site in registration order, no
// drafting of busy workers, unreachable sites/builders skipped, cancel, racial self-build/consumption.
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
        Run("automatic_sites_finish_in_order_after_restore", delegate
        {
            var sim = Open(100, 1);
            var first = sim.PlaceBuildingAuto("house", new Cell(6, 0));
            var next = sim.PlaceBuildingAuto("house", new Cell(6, 4));
            Expect(first.Success && next.Success, "Placement failed");
            Expect(sim.HasCrew(first.Value) && !sim.HasCrew(next.Value), "Unexpected dispatch order");
            sim = GameSimulation.Restore(Defs(), sim.Capture());
            RunSeconds(sim, 40);
            Expect(sim.FindBuilding(first.Value).Completed && sim.FindBuilding(next.Value).Completed, "Waiting site lost");
            Expect(sim.Stock.Amount("wood") == 80, "Unexpected second payment");
        });

        Run("busy_workers_are_not_drafted_for_waiting_site", delegate
        {
            var sim = Open(100, 2);
            Unit gatherer = sim.Units[0], builder = sim.Units[1];
            Expect(sim.Gather(new[] { gatherer.Id }, sim.Map.NodeAt(new Cell(7, 2))).Success, "Gather rejected");
            CommandResult manual = sim.PlaceBuilding("house", new Cell(6, 4), new[] { builder.Id });
            CommandResult waiting = sim.PlaceBuildingAuto("house", new Cell(1, 4));
            Expect(manual.Success && waiting.Success, "Placement failed");
            Expect(!sim.HasCrew(waiting.Value) && sim.SiteStatus(waiting.Value) == ConstructionStatus.Waiting, "A busy worker was drafted at placement");
            bool sawMoving = false, sawConstructing = false;
            for (int i = 0; i < 400 && !sim.FindBuilding(waiting.Value).Completed; i++)
            {
                sim.Tick();
                Expect(gatherer.ConstructionId == 0 && Gathering(gatherer), "Gatherer was drafted, state " + gatherer.State);
                if (!sim.FindBuilding(manual.Value).Completed)
                    Expect(builder.ConstructionId == manual.Value && sim.FindBuilding(waiting.Value).BuildProgress == 0, "Builder left its site or the waiting site progressed");
                ConstructionStatus status = sim.SiteStatus(waiting.Value);
                if (status == ConstructionStatus.CrewMoving) sawMoving = true;
                if (status == ConstructionStatus.Constructing) sawConstructing = true;
            }
            Expect(sim.FindBuilding(waiting.Value).Completed, "Waiting site never started after the builder was free");
            Expect(sawMoving && sawConstructing, "Status never reported the crew walking and then working");
        });

        Run("cancelling_waiting_and_crewed_sites_keeps_queue_order", delegate
        {
            var sim = Open(100, 1);
            CommandResult first = sim.PlaceBuildingAuto("house", new Cell(6, 0));
            CommandResult waiting = sim.PlaceBuildingAuto("house", new Cell(6, 4));
            CommandResult last = sim.PlaceBuildingAuto("house", new Cell(8, 4));
            Expect(first.Success && waiting.Success && last.Success, "Placement failed");
            Expect(sim.Stock.Amount("wood") == 70, "Each site should be paid once");
            sim = GameSimulation.Restore(Defs(), sim.Capture());
            Unit unit = sim.Units[0];
            RunSeconds(sim, 1);
            Expect(unit.State == UnitState.Building && unit.ConstructionId == first.Value, "Crew did not start the first site: " + unit.State);
            Expect(sim.SiteStatus(waiting.Value) == ConstructionStatus.Waiting && sim.SiteStatus(last.Value) == ConstructionStatus.Waiting, "Later sites should wait");
            CommandResult cancel = sim.CancelConstruction(waiting.Value);
            Expect(cancel.Success && cancel.Value == 0 && sim.Stock.Amount("wood") == 80, "Waiting site not refunded");
            Expect(sim.FindBuilding(waiting.Value) == null && sim.Map.IsPassable(new Cell(6, 4)), "Waiting site not removed");
            Expect(unit.State == UnitState.Building && unit.ConstructionId == first.Value, "Cancelling a waiting site disturbed the crew");
            Expect(sim.CancelConstruction(first.Value).Success && sim.Stock.Amount("wood") == 90, "Started site not refunded");
            for (int i = 0; i < 5 && !sim.HasCrew(last.Value); i++) sim.Tick();
            Expect(unit.ConstructionId == last.Value, "Released crew did not move on to the next waiting site");
            RunSeconds(sim, 12);
            Expect(sim.FindBuilding(last.Value).Completed && sim.Stock.Amount("wood") == 90, "Last site unfinished or paid twice");
            Expect(sim.SiteStatus(last.Value) == ConstructionStatus.None && unit.State == UnitState.Idle, "Finished crew should idle with nothing left to build");
        });

        // Rock wall at x = 5 splits the map into two regions; the centre is on the left.
        string[] walled = { ".....#....", ".....#....", ".....#....", ".....#....", ".....#...." };

        Run("unreachable_placement_is_refused_before_spending", delegate
        {
            var sim = World(walled, new[] { At("center", 1, 1) }, new[] { At("worker", 4, 0) }, 100);
            CommandResult refused = sim.PlaceBuildingAuto("house", new Cell(7, 2));
            Expect(refused.Error == CommandError.Unreachable, "Site behind the wall was accepted: " + refused.Error);
            Expect(sim.Stock.Amount("wood") == 100 && sim.Buildings.Count == 1 && sim.Map.IsPassable(new Cell(7, 2)), "Refused placement changed the city");
            Expect(sim.ValidateAutoPlacement(sim.Definitions.FindBuilding("house"), new Cell(7, 2)) == CommandError.Unreachable, "Preview query disagrees with placement");
            Expect(sim.ValidateAutoPlacement(sim.Definitions.FindBuilding("house"), new Cell(3, 3)) == CommandError.None, "Reachable site rejected by the preview query");
            var empty = World(walled, new[] { At("center", 1, 1) }, new Placement[0], 100);
            Expect(empty.PlaceBuildingAuto("house", new Cell(3, 3)).Success, "Site next to a builder-training centre needs no existing worker");
            Expect(empty.PlaceBuildingAuto("house", new Cell(7, 2)).Error == CommandError.Unreachable, "Nobody can ever reach the far side");
            // Extreme coordinates must fail fast on bounds, before any worker/ring search (all races).
            var zerg = Open(100, 1);
            zerg.RacialRules = new RaceRule { id = "zerg", consumeBuilder = true, selfConstruction = true };
            foreach (Cell far in new[] { new Cell(int.MaxValue, int.MaxValue), new Cell(int.MinValue, 0), new Cell(-1, -1) })
            {
                Expect(zerg.PlaceBuildingAuto("house", far).Error == CommandError.PlacementOutOfBounds, "Out-of-map auto placement not refused: " + far);
                Expect(!sim.CrewCanReach(far, 1), "Out-of-map site reported reachable: " + far);
            }
            Expect(zerg.Units.Count == 1 && zerg.Stock.Amount("wood") == 100, "Refused out-of-map placement consumed a worker or wood");
        });

        Run("site_that_lost_its_only_reachable_builder_is_skipped", delegate
        {
            var sim = World(walled, new[] { At("center", 1, 1) }, new[] { At("worker", 4, 0), At("worker", 8, 0) }, 100);
            Unit unit = sim.Units[0], far = sim.Units[1];
            CommandResult stranded = sim.PlaceBuildingAuto("house", new Cell(7, 2));
            Expect(stranded.Success && far.ConstructionId == stranded.Value, "Far-side worker should take the far-side site");
            Expect(sim.RemoveUnit(far.Id).Success, "Remove failed");
            CommandResult reachable = sim.PlaceBuildingAuto("house", new Cell(3, 3));
            Expect(reachable.Success, "Placement failed");
            Expect(!sim.HasCrew(stranded.Value) && unit.ConstructionId == reachable.Value, "Unreachable first site held the worker");
            RunSeconds(sim, 10);
            Building site = sim.FindBuilding(stranded.Value);
            Expect(sim.FindBuilding(reachable.Value).Completed, "Reachable site not built");
            Expect(!site.Completed && site.BuildProgress == 0 && sim.SiteStatus(site.Id) == ConstructionStatus.Waiting, "Unreachable site changed");
            Expect(unit.State == UnitState.Idle, "Worker should idle instead of chasing an unreachable site, is " + unit.State);
        });

        Run("builder_across_a_wall_is_not_chosen", delegate
        {
            var sim = World(walled, new[] { At("center", 1, 1) }, new[] { At("worker", 0, 4), At("worker", 6, 2) }, 100);
            Unit reachable = sim.Units[0], across = sim.Units[1];
            CommandResult site = sim.PlaceBuildingAuto("house", new Cell(4, 2));
            Expect(site.Success, "Placement failed: " + site.Error);
            Expect(reachable.ConstructionId == site.Value && across.ConstructionId == 0 && across.State == UnitState.Idle, "The closer worker behind the wall was chosen");
            RunSeconds(sim, 10);
            Expect(sim.FindBuilding(site.Value).Completed && across.State == UnitState.Idle, "Site not built by the reachable worker");
        });

        Run("racial_rules_keep_self_build_and_consume_only_idle_worker", delegate
        {
            var elf = Open(100, 1);
            elf.RacialRules = new RaceRule { id = "elf", selfConstruction = true };
            CommandResult magic = elf.PlaceBuildingAuto("house", new Cell(6, 4));
            Expect(magic.Success && elf.FindBuilding(magic.Value) != null && elf.Stock.Amount("wood") == 90, "Elf placement failed or was not paid once");
            Expect(!elf.FindBuilding(magic.Value).AutoCrew && elf.SiteStatus(magic.Value) == ConstructionStatus.SelfBuilding, "Elf site queued for workers");
            RunSeconds(elf, 2);
            Expect(elf.Units[0].State == UnitState.Idle && !elf.HasCrew(magic.Value), "Elf worker was sent to a self-building site");
            var zerg = Open(100, 2);
            zerg.RacialRules = new RaceRule { id = "zerg", consumeBuilder = true, selfConstruction = true };
            Unit busy = zerg.Units[0], idle = zerg.Units[1];
            Expect(zerg.Gather(new[] { busy.Id }, zerg.Map.NodeAt(new Cell(7, 2))).Success, "Gather rejected");
            CommandResult spawned = zerg.PlaceBuildingAuto("house", new Cell(6, 4));
            Expect(spawned.Success && zerg.FindBuilding(spawned.Value) != null && zerg.Stock.Amount("wood") == 90, "Consuming placement failed or was not paid once");
            Expect(zerg.FindUnit(idle.Id) == null && zerg.FindUnit(busy.Id) != null, "Consumed the busy worker instead of the idle one");
            CommandResult refused = zerg.PlaceBuildingAuto("house", new Cell(8, 4));
            Expect(refused.Error == CommandError.NoUnits && zerg.Stock.Amount("wood") == 90 && zerg.Units.Count == 1, "Busy worker consumed or cost spent without a spare worker");
        });

        Run("self_building_sites_refuse_manual_builders", delegate
        {
            var elf = Open(100, 1);
            elf.RacialRules = new RaceRule { id = "elf", selfConstruction = true };
            CommandResult magic = elf.PlaceBuildingAuto("house", new Cell(6, 4));
            Expect(magic.Success, "Elf placement failed");
            Unit worker = elf.Units[0];
            CommandResult assign = elf.AssignBuilders(new[] { worker.Id }, magic.Value);
            Expect(assign.Error == CommandError.SelfConstruction, "Manual builder accepted on a magic site: " + assign.Error);
            Expect(worker.State == UnitState.Idle && worker.ConstructionId == 0 && elf.SiteStatus(magic.Value) == ConstructionStatus.SelfBuilding, "Refused order changed the worker");
        });

        Run("legacy_unstaffed_site_joins_the_automatic_queue_on_restore", delegate
        {
            var sim = Open(100, 2);
            Unit builder = sim.Units[0];
            CommandResult crewed = sim.PlaceBuilding("house", new Cell(6, 0), new[] { builder.Id });
            CommandResult orphan = sim.PlaceBuilding("house", new Cell(6, 4), null);
            Expect(crewed.Success && orphan.Success && !sim.FindBuilding(orphan.Value).AutoCrew, "Manual setup failed");
            sim = GameSimulation.Restore(Defs(), sim.Capture());
            sim.AdoptUnstaffedSites();
            Expect(sim.FindBuilding(orphan.Value).AutoCrew && !sim.FindBuilding(crewed.Value).AutoCrew, "Only the site nobody works on should be adopted");
            sim.Tick();
            Expect(sim.HasCrew(orphan.Value) && sim.Stock.Amount("wood") == 80, "Adopted site got no idle builder or was charged again");
            var elf = Open(100, 1);
            elf.RacialRules = new RaceRule { id = "elf", selfConstruction = true };
            CommandResult magic = elf.PlaceBuilding("house", new Cell(6, 4), null);
            elf.AdoptUnstaffedSites();
            Expect(magic.Success && !elf.FindBuilding(magic.Value).AutoCrew, "Self-building site must not join the worker queue");
        });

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
