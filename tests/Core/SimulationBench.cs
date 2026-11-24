using System;
using System.Collections.Generic;
using System.Diagnostics;
using LivingNation.Core;
using LivingNation.Core.Sim;

// Core load scenes for "measure before optimising" (docs/17 4장). Run: tools/test-core.ps1 -Benchmark.
// Uses only long-standing public API so the same file can time an older Core for comparison.
// Timings depend on the machine; compare runs on the same PC. Not a pass/fail test.
internal static class SimulationBench
{
    private static GameDefinitions Defs()
    {
        var rules = new GameRules(10, 240, 6, 12, 5);
        var terrains = new[] { new TerrainDef("grass", "Grass", '.', true), new TerrainDef("rock", "Rock", '#', false) };
        var resources = new[] { new ResourceDef("wood", "Wood", 'T', 40), new ResourceDef("stone", "Stone", 'S', 120) };
        var units = new[] { new UnitDef("worker", "Worker", 2.5, 1.0, 10, 1.0, 1, 12.0, new[] { new ResourceAmount("wood", 25) }) };
        var buildings = new[]
        {
            new BuildingDef("center", "Center", 3, new ResourceAmount[0], 60, 500, 100000, true, false, "worker"),
            new BuildingDef("house", "House", 2, new[] { new ResourceAmount("wood", 40) }, 15, 5, 0, false, true, null)
        };
        return new GameDefinitions(rules, terrains, resources, units, buildings);
    }

    private static string[] Rows(int size, Func<int, int, char> cell)
    {
        var rows = new string[size];
        for (int y = 0; y < size; y++)
        {
            var chars = new char[size];
            for (int x = 0; x < size; x++) chars[x] = cell(x, y);
            rows[y] = new string(chars);
        }
        return rows;
    }

    private static void Report(string name, double value, string unit)
    { Console.WriteLine("BENCH " + name + " " + value.ToString("0.0000") + " " + unit); }

    // 64x64, forest blocks in the far half, N workers gathering continuously.
    private static void Economy(int workers)
    {
        string[] rows = Rows(64, delegate(int x, int y) { return (x % 6 == 0 && y % 4 == 0 && (x > 30 || y > 30)) ? 'T' : '.'; });
        var units = new List<Placement>();
        for (int i = 0; i < workers; i++) units.Add(new Placement("worker", new Cell(5 + i % 20, 6 + i / 20)));
        var sim = new GameSimulation(Defs(), new MapDef(64, 64, rows, new[] { new Placement("center", new Cell(1, 1)) }, units.ToArray(), null));
        var events = new List<GameEvent>();
        for (int i = 0; i < sim.Units.Count; i++)
            sim.Gather(new[] { sim.Units[i].Id }, sim.Nodes[(i * 7) % sim.Nodes.Count].Id);
        const int ticks = 3000;
        var watch = Stopwatch.StartNew();
        double worst = 0;
        for (int t = 0; t < ticks; t++)
        {
            long before = watch.ElapsedTicks;
            sim.Tick();
            double ms = (watch.ElapsedTicks - before) * 1000.0 / Stopwatch.Frequency;
            if (ms > worst) worst = ms;
            events.Clear();
            sim.DrainEvents(events);
        }
        Report("economy_" + workers + "_avg_tick", watch.Elapsed.TotalMilliseconds / ticks, "ms");
        Report("economy_" + workers + "_worst_tick", worst, "ms");
    }

    // 128x128 split by a full-height wall: gather orders on the unreachable side.
    private static void UnreachableOrders()
    {
        string[] rows = Rows(128, delegate(int x, int y) { return x == 64 ? '#' : (x > 64 && x % 3 == 0 && y % 3 == 0) ? 'T' : '.'; });
        var sim = new GameSimulation(Defs(), new MapDef(128, 128, rows, new[] { new Placement("center", new Cell(2, 2)) },
            new[] { new Placement("worker", new Cell(10, 60)) }, null));
        var ids = new[] { sim.Units[0].Id };
        var targets = new List<int>();
        for (int i = 0; i < sim.Nodes.Count && targets.Count < 200; i += 3) targets.Add(sim.Nodes[i].Id);
        var watch = Stopwatch.StartNew();
        int accepted = 0;
        foreach (int node in targets) if (sim.Gather(ids, node).Success) accepted++;
        Report("unreachable_gather_order", watch.Elapsed.TotalMilliseconds / targets.Count, "ms/order");
        watch = Stopwatch.StartNew();
        for (int i = 0; i < 200; i++) sim.MoveUnits(ids, new Cell(100, i % 128));
        Report("move_beyond_wall_order", watch.Elapsed.TotalMilliseconds / 200, "ms/order");
        if (accepted != 0) Console.WriteLine("NOTE unreachable orders accepted: " + accepted);
    }

    // Placement preview cost (called every frame while placing) on a 128x128 map with walls.
    private static void PlacementPreview()
    {
        // Wall columns every 16 cells, each with a single 2-cell gap at y = 8..9.
        string[] rows = Rows(128, delegate(int x, int y) { return (x % 16 == 0 && x > 0 && y != 8 && y != 9) ? '#' : '.'; });
        var sim = new GameSimulation(Defs(), new MapDef(128, 128, rows, new[] { new Placement("center", new Cell(2, 2)) },
            new[] { new Placement("worker", new Cell(10, 10)), new Placement("worker", new Cell(40, 70)) }, null));
        BuildingDef house = sim.Definitions.FindBuilding("house");
        var watch = Stopwatch.StartNew();
        int calls = 0;
        for (int y = 1; y < 127; y += 3)
            for (int x = 1; x < 127; x += 3) { sim.ValidatePlacement(house, new Cell(x, y)); calls++; }
        Report("placement_preview_typical", watch.Elapsed.TotalMilliseconds / calls, "ms/call");
        // Worst case: the footprint plugs a wall gap, splitting a region (full flood fill).
        watch = Stopwatch.StartNew();
        for (int i = 0; i < 200; i++) sim.ValidatePlacement(house, new Cell(16 * (1 + i % 7), 8));
        Report("placement_preview_gap", watch.Elapsed.TotalMilliseconds / 200, "ms/call");
    }

    public static int Main()
    {
        Economy(50);
        Economy(200);
        UnreachableOrders();
        PlacementPreview();
        return 0;
    }
}
