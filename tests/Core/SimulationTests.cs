using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;

// Engine-independent tests for the prototype simulation. Built and run by tools/test-core.ps1
// with the .NET Framework C# compiler (C# 5 syntax, warnings as errors).
internal static class SimulationTests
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

    private static GameDefinitions Defs(int ticksPerSecond)
    {
        var rules = new GameRules(ticksPerSecond, 240, 6, 12, 5);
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

    private static MapDef Map(string[] rows, Placement[] buildings, Placement[] units, ResourceAmount[] start)
    { return new MapDef(rows[0].Length, rows.Length, rows, buildings, units, start); }

    private static Placement At(string id, int x, int y) { return new Placement(id, new Cell(x, y)); }

    private static readonly string[] OpenRows =
    {
        "..........",
        "..........",
        ".......T..",
        "..........",
        ".........."
    };

    private static GameSimulation GatherWorld(int wood, int units)
    { return GatherWorld(wood, units, 10); }

    private static GameSimulation GatherWorld(int wood, int units, int ticksPerSecond)
    {
        var placements = new List<Placement>();
        for (int i = 0; i < units; i++) placements.Add(At("worker", 4, i));
        return new GameSimulation(Defs(ticksPerSecond), Map(OpenRows, new[] { At("center", 1, 1) }, placements.ToArray(),
            new[] { new ResourceAmount("wood", wood) }));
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

    public static int Main()
    {
        Run("clock_speed_pause_and_frame_split", delegate
        {
            var clock = new SimClock(8, 100);
            int ticks = 0;
            for (int i = 0; i < 16; i++) ticks += clock.Advance(0.0625);
            Expect(ticks == 8, "1x one second should be 8 ticks, got " + ticks);
            clock.SetSpeed(4);
            Expect(clock.Advance(0.5) == 16, "4x half second should be 16 ticks");
            clock.TogglePause();
            Expect(clock.Advance(1.0) == 0, "Paused clock advanced");
            clock.SetSpeed(2);
            Expect(!clock.Paused && clock.Advance(0.5) == 8, "SetSpeed must unpause and run 2x");
        });

        Run("clock_caps_work_and_preserves_pending_time", delegate
        {
            var clock = new SimClock(10, 5);
            Expect(clock.Advance(10.0) == 5, "Hitch was not capped");
            Expect(clock.Advance(0.1) == 5, "Pending time should continue after cap");
            Expect(clock.PendingSeconds > 9, "Hitch time was discarded");
        });

        Run("path_goes_around_wall_without_corner_cutting", delegate
        {
            var rows = new[] { ".....", ".###.", ".#...", ".#.#.", "....." };
            var sim = new GameSimulation(Defs(10), Map(rows, new Placement[0], new Placement[0], new ResourceAmount[0]));
            var path = new List<Cell>();
            Expect(sim.Paths.FindPath(new Cell(0, 0), new Cell(2, 2), path), "Path not found");
            Cell previous = new Cell(0, 0);
            foreach (Cell cell in path)
            {
                Expect(sim.Map.IsPassable(cell), "Path crosses blocked cell " + cell);
                int dx = cell.X - previous.X, dy = cell.Y - previous.Y;
                Expect(Math.Abs(dx) <= 1 && Math.Abs(dy) <= 1, "Path skips a cell");
                if (dx != 0 && dy != 0)
                    Expect(sim.Map.IsPassable(new Cell(previous.X + dx, previous.Y)) && sim.Map.IsPassable(new Cell(previous.X, previous.Y + dy)),
                        "Diagonal cuts a corner at " + previous + " -> " + cell);
                previous = cell;
            }
            Expect(previous.Equals(new Cell(2, 2)), "Path does not end at goal");
        });

        Run("unreachable_goal_returns_false", delegate
        {
            var rows = new[] { "..#..", "..#..", "..#.." };
            var sim = new GameSimulation(Defs(10), Map(rows, new Placement[0], new Placement[0], new ResourceAmount[0]));
            var path = new List<Cell>();
            Expect(!sim.Paths.FindPath(new Cell(0, 0), new Cell(4, 0), path), "Path through wall");
            Expect(path.Count == 0, "Failed search left a path");
        });

        Run("spend_is_atomic", delegate
        {
            var sim = GatherWorld(12, 1);
            string missing;
            var cost = new[] { new ResourceAmount("wood", 10), new ResourceAmount("stone", 1) };
            Expect(!sim.Stock.TrySpend(cost, out missing), "Spent without stone");
            Expect(missing == "stone", "Wrong missing resource " + missing);
            Expect(sim.Stock.Amount("wood") == 12, "Partial spend changed wood");
        });

        Run("deposit_respects_capacity", delegate
        {
            var sim = GatherWorld(95, 1);
            Expect(sim.Stock.Capacity("wood") == 100, "Center capacity should be 100");
            Expect(sim.Stock.Deposit("wood", 10) == 5, "Deposit exceeded capacity");
            Expect(sim.Stock.Amount("wood") == 100, "Amount above capacity");
        });

        Run("gather_loop_delivers_wood_and_repeats", delegate
        {
            var sim = GatherWorld(0, 1);
            int node = sim.Map.NodeAt(new Cell(7, 2));
            Expect(node != 0, "Tree node missing");
            CommandResult result = sim.Gather(Ids(sim), node);
            Expect(result.Success, "Gather rejected: " + result.Error);
            var seen = new HashSet<UnitState>();
            for (int i = 0; i < 300; i++) { sim.Tick(); seen.Add(sim.Units[0].State); }
            Expect(seen.Contains(UnitState.Gathering) && seen.Contains(UnitState.Returning), "Did not cycle gather/return");
            Expect(sim.Stock.Amount("wood") >= 10, "Wood not delivered, have " + sim.Stock.Amount("wood"));
            var events = new List<GameEvent>();
            sim.DrainEvents(events);
            bool gained = false;
            foreach (GameEvent e in events) if (e.Kind == GameEventKind.ResourceGained) gained = true;
            Expect(gained, "No ResourceGained event");
        });

        Run("depletion_frees_cell_and_unit_stops", delegate
        {
            var sim = GatherWorld(0, 1);
            int node = sim.Map.NodeAt(new Cell(7, 2));
            sim.Gather(Ids(sim), node);
            RunSeconds(sim, 120);
            Expect(sim.FindNode(node) == null, "Node not depleted");
            Expect(sim.Map.IsPassable(new Cell(7, 2)), "Depleted cell still blocked");
            Expect(sim.Stock.Amount("wood") == 20, "Expected all 20 wood delivered, got " + sim.Stock.Amount("wood"));
            Expect(sim.Units[0].State == UnitState.Idle, "Unit should idle with no wood left");
        });

        Run("placement_deducts_cost_and_blocks_cells", delegate
        {
            var sim = GatherWorld(30, 1);
            CommandResult result = sim.PlaceBuilding("house", new Cell(6, 4), null);
            Expect(result.Success, "Placement failed: " + result.Error);
            Expect(sim.Stock.Amount("wood") == 20, "Cost not deducted");
            Expect(!sim.Map.IsPassable(new Cell(6, 4)), "Site cell still passable");
            Expect(!sim.FindBuilding(result.Value).Completed, "Site completed instantly");
        });

        Run("placement_failures_change_nothing", delegate
        {
            var sim = GatherWorld(5, 1);
            Expect(sim.PlaceBuilding("house", new Cell(6, 4), null).Error == CommandError.InsufficientResources, "Placed without wood");
            Expect(sim.Stock.Amount("wood") == 5 && sim.Buildings.Count == 1, "Failed placement changed state");
            var rich = GatherWorld(100, 1);
            Expect(rich.PlaceBuilding("house", new Cell(1, 1), null).Error == CommandError.PlacementBlocked, "Overlapped center");
            Expect(rich.PlaceBuilding("house", new Cell(10, 0), null).Error == CommandError.PlacementOutOfBounds, "Outside map");
            Expect(rich.PlaceBuilding("house", new Cell(4, 0), null).Error == CommandError.PlacementOccupiedByUnit, "Placed on a unit");
            Expect(rich.PlaceBuilding("center", new Cell(6, 3), null).Error == CommandError.NotBuildable, "Center should not be buildable");
            Expect(rich.Stock.Amount("wood") == 100, "Rejected placements spent wood");
        });

        Run("construction_completes_and_raises_population_cap", delegate
        {
            var sim = GatherWorld(30, 1);
            Expect(sim.PopulationCap == 3, "Start cap should be 3");
            CommandResult placed = sim.PlaceBuilding("house", new Cell(6, 4), Ids(sim));
            Expect(placed.Success, "Placement failed");
            RunSeconds(sim, 20);
            Expect(sim.FindBuilding(placed.Value).Completed, "House not completed");
            Expect(sim.PopulationCap == 8, "Cap should be 8, got " + sim.PopulationCap);
        });

        Run("storage_raises_capacity_and_becomes_drop_off", delegate
        {
            var sim = GatherWorld(30, 1);
            CommandResult placed = sim.PlaceBuilding("storage", new Cell(8, 2), Ids(sim));
            RunSeconds(sim, 20);
            Expect(sim.FindBuilding(placed.Value).Completed, "Storage not completed");
            Expect(sim.Stock.Capacity("stone") == 200, "Storage did not raise capacity");
            sim.Gather(Ids(sim), sim.Map.NodeAt(new Cell(7, 2)));
            RunSeconds(sim, 12);
            Expect(sim.Units[0].DropOffId == placed.Value || sim.Stock.Amount("wood") > 15, "Nearest drop-off not used");
        });

        Run("training_respects_population_and_spawns", delegate
        {
            var sim = GatherWorld(100, 3);
            int center = sim.Buildings[0].Id;
            Expect(sim.TrainUnit(center).Error == CommandError.PopulationFull, "Trained above cap");
            CommandResult house = sim.PlaceBuilding("house", new Cell(6, 4), Ids(sim));
            RunSeconds(sim, 20);
            Expect(sim.FindBuilding(house.Value).Completed, "House not built");
            int woodBefore = sim.Stock.Amount("wood");
            Expect(sim.TrainUnit(center).Success, "Training rejected");
            Expect(sim.Stock.Amount("wood") == woodBefore - 10, "Training cost not paid");
            Expect(sim.PopulationUsed == 4, "Queued unit not reserved");
            RunSeconds(sim, 6);
            Expect(sim.Units.Count == 4, "Unit not spawned");
            Expect(sim.Map.IsPassable(sim.Units[3].Cell), "Spawned on blocked cell");
        });

        Run("move_spreads_units_and_rejects_bad_targets", delegate
        {
            var sim = GatherWorld(0, 3);
            CommandResult result = sim.MoveUnits(Ids(sim), new Cell(8, 4));
            Expect(result.Success && result.Value == 3, "Not all units moved");
            RunSeconds(sim, 10);
            var cells = new HashSet<Cell>();
            foreach (Unit unit in sim.Units)
            {
                Expect(unit.State == UnitState.Idle, "Unit still moving");
                Expect(cells.Add(unit.Cell), "Two units share " + unit.Cell);
            }
            Expect(sim.MoveUnits(Ids(sim), new Cell(40, 0)).Error == CommandError.OutOfBounds, "Out of bounds accepted");
            Expect(sim.MoveUnits(new int[0], new Cell(1, 1)).Error == CommandError.NoUnits, "Empty selection accepted");
        });

        Run("remove_unit_frees_population", delegate
        {
            var sim = GatherWorld(0, 3);
            int id = sim.Units[0].Id;
            Expect(sim.RemoveUnit(id).Success, "Remove failed");
            Expect(sim.PopulationUsed == 2 && sim.FindUnit(id) == null, "Unit still counted");
        });

        Run("results_do_not_depend_on_frame_rate", delegate
        {
            // 40 game seconds: 1x at 64 fps versus 4x at 32 fps. 8 ticks/s keeps the arithmetic exact.
            var a = GatherWorld(0, 2, 8);
            var b = GatherWorld(0, 2, 8);
            a.Gather(Ids(a), a.Map.NodeAt(new Cell(7, 2)));
            b.Gather(Ids(b), b.Map.NodeAt(new Cell(7, 2)));
            var clockA = new SimClock(8, 1000);
            var clockB = new SimClock(8, 1000);
            clockB.SetSpeed(4);
            for (int i = 0; i < 2560; i++) { int n = clockA.Advance(1.0 / 64); for (int k = 0; k < n; k++) a.Tick(); }
            for (int i = 0; i < 320; i++) { int n = clockB.Advance(1.0 / 32); for (int k = 0; k < n; k++) b.Tick(); }
            Expect(a.TickCount == 320 && b.TickCount == 320, "Tick counts " + a.TickCount + " vs " + b.TickCount);
            Expect(a.Stock.Amount("wood") > 0, "No wood gathered in 40 seconds");
            Expect(a.Stock.Amount("wood") == b.Stock.Amount("wood"), "Wood differs between frame rates");
            for (int i = 0; i < a.Units.Count; i++)
                Expect(a.Units[i].X == b.Units[i].X && a.Units[i].Y == b.Units[i].Y, "Unit positions differ");
        });

        Run("definitions_reject_bad_data", delegate
        {
            bool threw = false;
            try { new GameDefinitions(new GameRules(10, 240, 6, 12, 5), new[] { new TerrainDef("rock", "Rock", '#', false) },
                new ResourceDef[0], new UnitDef[0], new BuildingDef[0]); }
            catch (ArgumentException) { threw = true; }
            Expect(threw, "No passable terrain accepted");
            threw = false;
            try { new MapDef(3, 2, new[] { "...", ".." }, null, null, null); }
            catch (ArgumentException) { threw = true; }
            Expect(threw, "Ragged map row accepted");
        });

        Console.WriteLine((total - failures) + "/" + total + " simulation tests passed.");
        return failures == 0 ? 0 : 1;
    }
}
