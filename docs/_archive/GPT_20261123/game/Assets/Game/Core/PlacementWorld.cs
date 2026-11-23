using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.Core
{
    public struct Cell : IEquatable<Cell>
    {
        public readonly int X;
        public readonly int Y;
        public Cell(int x, int y) { X = x; Y = y; }
        public bool Equals(Cell other) { return X == other.X && Y == other.Y; }
        public override bool Equals(object obj) { return obj is Cell && Equals((Cell)obj); }
        public override int GetHashCode() { unchecked { return (X * 397) ^ Y; } }
        public override string ToString() { return X + ", " + Y; }
    }

    public sealed class BuildingDefinition
    {
        public string Id { get; private set; }
        public string DisplayName { get; private set; }
        public ReadOnlyCollection<Cell> Footprint { get; private set; }

        public BuildingDefinition(string id, string displayName, IEnumerable<Cell> offsets)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Building id is required.");
            if (string.IsNullOrWhiteSpace(displayName)) throw new ArgumentException("Building name is required.");
            if (offsets == null) throw new ArgumentNullException("offsets");
            var cells = new List<Cell>(offsets);
            if (cells.Count == 0) throw new ArgumentException("Footprint must contain a cell.");
            if (new HashSet<Cell>(cells).Count != cells.Count)
                throw new ArgumentException("Footprint contains duplicate cells: " + id);
            Id = id;
            DisplayName = displayName;
            Footprint = cells.AsReadOnly();
        }
    }

    public enum PlacementFailure { None, NoDefinition, OutsideMap, Occupied }

    public sealed class PlacedBuilding
    {
        public int Id { get; private set; }
        public BuildingDefinition Definition { get; private set; }
        public Cell Origin { get; private set; }
        internal PlacedBuilding(int id, BuildingDefinition definition, Cell origin)
        { Id = id; Definition = definition; Origin = origin; }
    }

    public sealed class PlacementWorld
    {
        private readonly Dictionary<Cell, PlacedBuilding> occupancy = new Dictionary<Cell, PlacedBuilding>();
        private readonly List<PlacedBuilding> buildings = new List<PlacedBuilding>();
        private int nextId = 1;
        public int Width { get; private set; }
        public int Height { get; private set; }
        public int OccupiedCellCount { get { return occupancy.Count; } }
        public ReadOnlyCollection<PlacedBuilding> Buildings { get; private set; }

        public PlacementWorld(int width, int height)
        {
            if (width <= 0 || height <= 0) throw new ArgumentException("Map dimensions must be positive.");
            Width = width;
            Height = height;
            Buildings = buildings.AsReadOnly();
        }

        public PlacementFailure Validate(BuildingDefinition definition, Cell origin)
        {
            if (definition == null) return PlacementFailure.NoDefinition;
            // Validate every actual cell, not the bounding rectangle. Use long before adding
            // offsets so an overflowing coordinate cannot wrap back into the map.
            foreach (Cell offset in definition.Footprint)
            {
                long x = (long)origin.X + offset.X;
                long y = (long)origin.Y + offset.Y;
                if (x < 0 || y < 0 || x >= Width || y >= Height) return PlacementFailure.OutsideMap;
                if (occupancy.ContainsKey(new Cell((int)x, (int)y))) return PlacementFailure.Occupied;
            }
            return PlacementFailure.None;
        }

        public PlacementFailure TryPlace(BuildingDefinition definition, Cell origin, out PlacedBuilding placed)
        {
            placed = null;
            PlacementFailure failure = Validate(definition, origin);
            if (failure != PlacementFailure.None) return failure;
            int followingId = checked(nextId + 1);
            placed = new PlacedBuilding(nextId, definition, origin);
            foreach (Cell offset in definition.Footprint)
                occupancy.Add(new Cell(origin.X + offset.X, origin.Y + offset.Y), placed);
            buildings.Add(placed);
            nextId = followingId;
            return PlacementFailure.None;
        }

        public PlacedBuilding Find(Cell cell)
        {
            PlacedBuilding result;
            return occupancy.TryGetValue(cell, out result) ? result : null;
        }
    }

    public sealed class PlacementTool
    {
        private readonly PlacementWorld world;
        public BuildingDefinition Active { get; private set; }
        public PlacementTool(PlacementWorld world)
        { if (world == null) throw new ArgumentNullException("world"); this.world = world; }
        public void Begin(BuildingDefinition definition)
        { if (definition == null) throw new ArgumentNullException("definition"); Active = definition; }
        public void Cancel() { Active = null; }
        public PlacementFailure Confirm(Cell origin, out PlacedBuilding placed)
        { return world.TryPlace(Active, origin, out placed); }
    }
}