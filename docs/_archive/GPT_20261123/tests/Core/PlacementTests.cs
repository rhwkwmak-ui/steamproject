using System;
using LivingNation.Core;

internal static class PlacementTests
{
    private static int failures;
    private static int total;
    private static BuildingDefinition Single()
    { return new BuildingDefinition("test.single", "Single", new[] { new Cell(0, 0) }); }
    private static BuildingDefinition Corner()
    { return new BuildingDefinition("test.corner", "Corner", new[] { new Cell(0, 0), new Cell(1, 0), new Cell(0, 1) }); }
    private static void Expect(bool condition, string message)
    { if (!condition) throw new Exception(message); }
    private static void Run(string name, Action test)
    {
        total++;
        try { test(); Console.WriteLine("PASS " + name); }
        catch (Exception error) { failures++; Console.WriteLine("FAIL " + name + ": " + error.Message); }
    }
    public static int Main()
    {
        Run("irregular_footprint_preserves_gap", delegate {
            var world = new PlacementWorld(4, 4); PlacedBuilding placed;
            Expect(world.TryPlace(Corner(), new Cell(0, 0), out placed) == PlacementFailure.None, "Corner rejected");
            Expect(world.Find(new Cell(1, 1)) == null, "Bounding box incorrectly occupied");
            Expect(world.TryPlace(Single(), new Cell(1, 1), out placed) == PlacementFailure.None, "Gap rejected");
            Expect(world.OccupiedCellCount == 4, "Wrong occupied count");
        });
        Run("partial_outside_is_atomic", delegate {
            var world = new PlacementWorld(2, 2); PlacedBuilding placed;
            Expect(world.TryPlace(Corner(), new Cell(1, 1), out placed) == PlacementFailure.OutsideMap, "Outside accepted");
            Expect(placed == null && world.Buildings.Count == 0 && world.OccupiedCellCount == 0, "Failed placement changed state");
        });
        Run("partial_overlap_preserves_existing", delegate {
            var world = new PlacementWorld(4, 4); PlacedBuilding first, rejected;
            world.TryPlace(Single(), new Cell(1, 0), out first);
            Expect(world.TryPlace(Corner(), new Cell(0, 0), out rejected) == PlacementFailure.Occupied, "Overlap accepted");
            Expect(world.Buildings.Count == 1 && world.OccupiedCellCount == 1, "Partial placement leaked");
            Expect(world.Find(new Cell(1, 0)) == first, "Existing building changed");
        });
        Run("preview_does_not_mutate", delegate {
            var world = new PlacementWorld(3, 3);
            for (int i = 0; i < 100; i++) world.Validate(Corner(), new Cell(0, 0));
            Expect(world.OccupiedCellCount == 0 && world.Buildings.Count == 0, "Preview changed state");
        });
        Run("cancel_clears_tool_without_placement", delegate {
            var world = new PlacementWorld(3, 3); var tool = new PlacementTool(world); PlacedBuilding placed;
            tool.Begin(Corner()); tool.Cancel();
            Expect(tool.Confirm(new Cell(0, 0), out placed) == PlacementFailure.NoDefinition, "Cancelled tool still places");
            Expect(tool.Active == null && world.Buildings.Count == 0, "Cancel changed world");
        });
        Run("double_confirm_does_not_duplicate", delegate {
            var world = new PlacementWorld(3, 3); var tool = new PlacementTool(world); PlacedBuilding placed;
            tool.Begin(Single()); tool.Confirm(new Cell(0, 0), out placed);
            Expect(tool.Confirm(new Cell(0, 0), out placed) == PlacementFailure.Occupied, "Duplicate accepted");
            Expect(world.Buildings.Count == 1, "Duplicate created");
        });
        Run("coordinate_overflow_rejected", delegate {
            var world = new PlacementWorld(3, 3);
            var farOffset = new BuildingDefinition("test.far", "Far", new[] { new Cell(int.MaxValue, 0) });
            Expect(world.Validate(farOffset, new Cell(int.MaxValue, 0)) == PlacementFailure.OutsideMap, "Overflow wrapped into map");
        });
        Run("duplicate_cells_rejected", delegate {
            bool rejected = false;
            try { new BuildingDefinition("bad", "Bad", new[] { new Cell(0, 0), new Cell(0, 0) }); }
            catch (ArgumentException) { rejected = true; }
            Expect(rejected, "Duplicate offsets accepted");
        });
        Run("definitions_copy_source_data", delegate {
            var cells = new[] { new Cell(0, 0) }; var definition = new BuildingDefinition("copy", "Copy", cells);
            cells[0] = new Cell(200, 200);
            Expect(definition.Footprint[0].Equals(new Cell(0, 0)), "External array mutated definition");
        });
        Run("failed_command_does_not_consume_id", delegate {
            var world = new PlacementWorld(2, 2); PlacedBuilding placed;
            world.TryPlace(Single(), new Cell(-1, 0), out placed);
            world.TryPlace(Single(), new Cell(0, 0), out placed);
            Expect(placed.Id == 1, "Rejected command consumed identifier");
        });
        Console.WriteLine("RESULT " + (total - failures) + "/" + total + " passed");
        return failures == 0 ? 0 : 1;
    }
}