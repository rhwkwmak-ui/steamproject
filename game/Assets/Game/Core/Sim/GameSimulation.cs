using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.Core.Sim
{
    // Owns the authoritative game state and the command boundary. UI and (later) AI
    // issue the same commands; the simulation validates them against current state.
    public sealed partial class GameSimulation
    {
        // How far around a clicked resource the simulation may substitute a reachable node of the
        // same resource (e.g. a tree inside a forest whose sides are all blocked).
        public const int ClickFallbackRadius = 6;

        private readonly List<Unit> units = new List<Unit>();
        private readonly Dictionary<int, Unit> unitById = new Dictionary<int, Unit>();
        private readonly List<Building> buildings = new List<Building>();
        private readonly Dictionary<int, Building> buildingById = new Dictionary<int, Building>();
        private readonly List<ResourceNode> nodes = new List<ResourceNode>();
        private readonly Dictionary<int, ResourceNode> nodeById = new Dictionary<int, ResourceNode>();
        private readonly List<GameEvent> events = new List<GameEvent>();
        private readonly List<Cell> spreadCells = new List<Cell>();
        private readonly List<Cell> footprintCells = new List<Cell>();
        private readonly List<Cell> trapRing = new List<Cell>();
        private readonly List<Cell> trapSeeds = new List<Cell>();
        private readonly List<Cell> trapTargets = new List<Cell>();
        private readonly List<int> trapRegions = new List<int>();
        private readonly WorkerBehavior behavior;
        private int nextId = 1;

        internal readonly List<Cell> ScratchCells = new List<Cell>();

        public readonly GameDefinitions Definitions;
        public readonly GridMap Map;
        public readonly Pathfinder Paths;
        public readonly Stockpile Stock;
        public readonly double TickSeconds;
        public readonly ReadOnlyCollection<Unit> Units;
        public readonly ReadOnlyCollection<Building> Buildings;
        public readonly ReadOnlyCollection<ResourceNode> Nodes;

        public long TickCount { get; private set; }
        private int housing;
        internal int BonusCapacity;
        internal double ConstructionFactor = 1;
        public int PopulationCap { get { return housing + BonusCapacity; } private set { housing = value; } }
        public bool AutoGatherIdleWorkers { get; set; }

        public GameSimulation(GameDefinitions definitions, MapDef mapDef)
        {
            if (definitions == null) throw new ArgumentNullException("definitions");
            if (mapDef == null) throw new ArgumentNullException("mapDef");
            Definitions = definitions;
            TickSeconds = 1.0 / definitions.Rules.TicksPerSecond;
            Units = units.AsReadOnly();
            Buildings = buildings.AsReadOnly();
            Nodes = nodes.AsReadOnly();
            behavior = new WorkerBehavior(this);

            var terrain = new TerrainDef[mapDef.Width * mapDef.Height];
            var nodeCells = new List<Cell>();
            var nodeDefs = new List<ResourceDef>();
            for (int y = 0; y < mapDef.Height; y++)
            {
                string row = mapDef.Rows[y];
                for (int x = 0; x < mapDef.Width; x++)
                {
                    char symbol = row[x];
                    TerrainDef cellTerrain = definitions.TerrainBySymbol(symbol);
                    if (cellTerrain == null)
                    {
                        ResourceDef resource = definitions.ResourceBySymbol(symbol);
                        if (resource == null) throw new ArgumentException("Unknown map symbol '" + symbol + "' at " + x + ", " + y);
                        cellTerrain = definitions.GroundTerrain;
                        nodeCells.Add(new Cell(x, y));
                        nodeDefs.Add(resource);
                    }
                    terrain[y * mapDef.Width + x] = cellTerrain;
                }
            }
            Map = new GridMap(mapDef.Width, mapDef.Height, terrain);
            Paths = new Pathfinder(Map);
            Stock = new Stockpile(definitions.Resources, Emit);

            for (int i = 0; i < nodeCells.Count; i++)
            {
                var node = new ResourceNode(nextId++, nodeDefs[i], nodeCells[i], nodeDefs[i].NodeAmount);
                nodes.Add(node);
                nodeById.Add(node.Id, node);
                Map.SetNode(node.Cell, node.Id);
            }
            foreach (Placement placement in mapDef.StartBuildings)
            {
                BuildingDef def = definitions.FindBuilding(placement.DefinitionId);
                if (def == null) throw new ArgumentException("Unknown start building " + placement.DefinitionId);
                CommandError error = ValidatePlacement(def, placement.Cell);
                if (error != CommandError.None) throw new ArgumentException("Start building " + def.Id + " cannot be placed: " + error);
                CreateBuilding(def, placement.Cell, true);
            }
            RecomputeCapacities();
            foreach (ResourceAmount amount in mapDef.StartResources)
                Stock.SetStartingAmount(amount.ResourceId, amount.Amount);
            foreach (Placement placement in mapDef.StartUnits)
            {
                UnitDef def = definitions.FindUnit(placement.DefinitionId);
                if (def == null) throw new ArgumentException("Unknown start unit " + placement.DefinitionId);
                if (!Map.IsPassable(placement.Cell)) throw new ArgumentException("Start unit cell is blocked: " + placement.Cell);
                SpawnUnit(def, placement.Cell);
            }
            events.Clear();
        }

        // ---- time ----------------------------------------------------------------------------

        public double ElapsedSeconds { get { return TickCount * TickSeconds; } }

        public int Day
        {
            get
            {
                GameRules rules = Definitions.Rules;
                double days = ElapsedSeconds / rules.SecondsPerDay + rules.StartHour / 24.0;
                return 1 + (int)Math.Floor(days);
            }
        }

        public int MinuteOfDay
        {
            get
            {
                GameRules rules = Definitions.Rules;
                double days = ElapsedSeconds / rules.SecondsPerDay + rules.StartHour / 24.0;
                double fraction = days - Math.Floor(days);
                return (int)Math.Floor(fraction * 24 * 60);
            }
        }

        public void Tick()
        {
            DispatchCrews();
            if (AutoGatherIdleWorkers) DispatchAutoGatherWorkers();
            double dt = TickSeconds;
            for (int i = 0; i < units.Count; i++) behavior.Update(units[i], dt);
            for (int i = 0; i < buildings.Count; i++) UpdateTraining(buildings[i], dt);
            TickCount++;
        }

        private void DispatchAutoGatherWorkers()
        {
            if (nodes.Count == 0) return;
            for (int i = 0; i < units.Count; i++)
            {
                Unit u = units[i];
                if (u.Def.IsLeaderHero || !u.Def.CanGather) continue;
                if (u.State != UnitState.Idle || u.ConstructionId != 0) continue;

                ResourceNode nearest = null;
                int bestDistSq = int.MaxValue;
                Cell uc = u.Cell;
                for (int n = 0; n < nodes.Count; n++)
                {
                    ResourceNode node = nodes[n];
                    if (node.Remaining <= 0) continue;
                    int dx = node.Cell.X - uc.X;
                    int dy = node.Cell.Y - uc.Y;
                    int dSq = dx * dx + dy * dy;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        nearest = node;
                    }
                }
                if (nearest != null)
                {
                    u.GatherResourceId = nearest.Def.Id;
                    u.TargetNodeId = nearest.Id;
                    if (!behavior.GoToNode(u, nearest))
                        behavior.GoToNearestNode(u, nearest.Def.Id, nearest.Cell, ClickFallbackRadius);
                }
            }
        }

        // ---- queries -----------------------------------------------------------------------

        public Unit FindUnit(int id) { Unit value; return unitById.TryGetValue(id, out value) ? value : null; }
        public Building FindBuilding(int id) { Building value; return buildingById.TryGetValue(id, out value) ? value : null; }
        public ResourceNode FindNode(int id) { ResourceNode value; return nodeById.TryGetValue(id, out value) ? value : null; }

        public int PopulationUsed
        {
            get
            {
                int used = 0;
                for (int i = 0; i < units.Count; i++) used += units[i].Def.PopulationCost;
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building building = buildings[i];
                    if (building.QueuedUnits == 0) continue;
                    UnitDef trained = Definitions.FindUnit(building.Def.TrainsUnitId);
                    if (trained != null) used += building.QueuedUnits * trained.PopulationCost;
                }
                return used;
            }
        }

        public void DrainEvents(List<GameEvent> into)
        {
            if (into == null) throw new ArgumentNullException("into");
            into.AddRange(events);
            events.Clear();
        }

        public CommandError ValidatePlacement(BuildingDef def, Cell origin)
        {
            if (def == null) return CommandError.UnknownDefinition;
            for (int y = 0; y < def.Size; y++)
                for (int x = 0; x < def.Size; x++)
                {
                    long cx = (long)origin.X + x;
                    long cy = (long)origin.Y + y;
                    if (cx < 0 || cy < 0 || cx >= Map.Width || cy >= Map.Height) return CommandError.PlacementOutOfBounds;
                    if (!Map.IsPassable(new Cell((int)cx, (int)cy))) return CommandError.PlacementBlocked;
                }
            for (int i = 0; i < units.Count; i++)
            {
                Cell cell = units[i].Cell;
                if (cell.X >= origin.X && cell.X < origin.X + def.Size && cell.Y >= origin.Y && cell.Y < origin.Y + def.Size)
                    return CommandError.PlacementOccupiedByUnit;
            }
            return CheckTrap(def.Size, origin);
        }

        // A footprint may close a gap (walling off empty land is allowed), but it must not cut any
        // unit off from every completed drop-off. Cheap common case: if the passable cells around
        // the footprint stay connected to each other without it, no region is split at all.
        // Regions without any drop-off are not checked (there is no "home" to be cut off from).
        private CommandError CheckTrap(int size, Cell origin)
        {
            Map.CollectRing(origin, size, trapRing);
            for (int i = trapRing.Count - 1; i >= 0; i--)
                if (!Map.IsPassable(trapRing[i])) trapRing.RemoveAt(i);
            if (trapRing.Count < 2) return CommandError.None;

            trapRegions.Clear();
            for (int i = 0; i < trapRing.Count; i++)
            {
                int region = Map.RegionOf(trapRing[i]);
                if (!trapRegions.Contains(region)) trapRegions.Add(region);
            }
            foreach (int region in trapRegions)
            {
                trapSeeds.Clear();
                trapTargets.Clear();
                for (int i = 0; i < trapRing.Count; i++)
                {
                    if (Map.RegionOf(trapRing[i]) != region) continue;
                    if (trapSeeds.Count == 0) trapSeeds.Add(trapRing[i]);
                    trapTargets.Add(trapRing[i]);
                }
                if (trapTargets.Count < 2) continue;
                if (Map.FloodAvoiding(trapSeeds, origin, size, trapTargets) == trapTargets.Count) continue;

                // The footprint splits this region: everyone in it must still reach a drop-off.
                trapSeeds.Clear();
                for (int b = 0; b < buildings.Count; b++)
                {
                    Building building = buildings[b];
                    if (!building.Completed || !building.Def.IsDropOff) continue;
                    Map.CollectRing(building.Origin, building.Def.Size, ScratchCells);
                    for (int i = 0; i < ScratchCells.Count; i++)
                        if (Map.RegionOf(ScratchCells[i]) == region) trapSeeds.Add(ScratchCells[i]);
                }
                if (trapSeeds.Count == 0) continue;
                Map.FloodAvoiding(trapSeeds, origin, size, null);
                for (int i = 0; i < units.Count; i++)
                {
                    Cell cell = units[i].Cell;
                    if (Map.RegionOf(cell) == region && !Map.WasFlooded(cell)) return CommandError.PlacementTrapsUnit;
                }
            }
            return CommandError.None;
        }

        // ---- commands ----------------------------------------------------------------------

        public CommandResult MoveUnits(IList<int> unitIds, Cell target)
        {
            List<Unit> selected = Resolve(unitIds, false, false);
            if (selected.Count == 0) return CommandResult.Fail(CommandError.NoUnits, null);
            if (!Map.InBounds(target)) return CommandResult.Fail(CommandError.OutOfBounds, null);

            // Destinations are spread per connected region, so a click beyond water/rock sends
            // units to the nearest reachable spot on their own side instead of an unreachable cell.
            var used = new HashSet<Cell>();
            int spreadRegion = -1;
            int moved = 0;
            bool anyTarget = false;
            foreach (Unit unit in selected)
            {
                int region = Map.RegionOf(unit.Cell);
                if (region != spreadRegion)
                {
                    Paths.CollectSpreadCells(target, region, selected.Count * 3 + 4, 6, spreadCells);
                    spreadRegion = region;
                }
                if (spreadCells.Count > 0) anyTarget = true;
                unit.ClearTask();
                WorkerBehavior.SetIdle(unit);
                for (int i = 0; i < spreadCells.Count; i++)
                {
                    if (used.Contains(spreadCells[i])) continue;
                    if (!behavior.GoToCell(unit, spreadCells[i])) continue;
                    used.Add(spreadCells[i]);
                    moved++;
                    break;
                }
            }
            if (!anyTarget) return CommandResult.Fail(CommandError.TargetBlocked, null);
            return moved == 0 ? CommandResult.Fail(CommandError.Unreachable, null) : CommandResult.Ok(moved);
        }

        public CommandResult Gather(IList<int> unitIds, int nodeId)
        {
            ResourceNode node = FindNode(nodeId);
            if (node == null) return CommandResult.Fail(CommandError.NodeMissing, null);
            List<Unit> selected = Resolve(unitIds, true, false);
            if (selected.Count == 0) return CommandResult.Fail(CommandError.NoUnits, null);
            int accepted = 0;
            foreach (Unit unit in selected)
            {
                unit.ClearTask();
                unit.GatherResourceId = node.Def.Id;
                unit.TargetNodeId = node.Id;
                bool ok = unit.CarryAmount > 0 && unit.CarryResourceId != node.Def.Id
                    ? behavior.StartReturning(unit)
                    // The clicked node itself, or a reachable node of the same resource near it.
                    : behavior.GoToNode(unit, node) || behavior.GoToNearestNode(unit, node.Def.Id, node.Cell, ClickFallbackRadius);
                if (ok) accepted++;
                else WorkerBehavior.SetIdle(unit);
            }
            return accepted == 0 ? CommandResult.Fail(CommandError.Unreachable, null) : CommandResult.Ok(accepted);
        }

        // Deliver carried resources to a chosen drop-off, then continue the current gather order.
        // Units without cargo are left alone; fails with NoCargo when nobody carries anything.
        public CommandResult ReturnCargo(IList<int> unitIds, int buildingId)
        {
            Building dropOff = FindBuilding(buildingId);
            if (dropOff == null) return CommandResult.Fail(CommandError.BuildingMissing, null);
            if (!dropOff.Completed) return CommandResult.Fail(CommandError.BuildingNotReady, dropOff.Def.Id);
            if (!dropOff.Def.IsDropOff) return CommandResult.Fail(CommandError.NotDropOff, dropOff.Def.Id);
            List<Unit> selected = Resolve(unitIds, false, false);
            if (selected.Count == 0) return CommandResult.Fail(CommandError.NoUnits, null);
            int carriers = 0, accepted = 0;
            foreach (Unit unit in selected)
            {
                if (unit.CarryAmount <= 0) continue;
                carriers++;
                string gather = unit.GatherResourceId;
                int node = unit.TargetNodeId;
                unit.ClearTask();
                unit.GatherResourceId = gather;
                unit.TargetNodeId = node;
                if (behavior.GoToDropOff(unit, dropOff)) accepted++;
                else WorkerBehavior.SetIdle(unit);
            }
            if (carriers == 0) return CommandResult.Fail(CommandError.NoCargo, null);
            return accepted == 0 ? CommandResult.Fail(CommandError.Unreachable, null) : CommandResult.Ok(accepted);
        }

        // New units from this building go to the cell, or gather the node there. Setting the
        // rally on the building itself clears it.
        public CommandResult SetRallyPoint(int buildingId, Cell cell)
        {
            Building building = FindBuilding(buildingId);
            if (building == null) return CommandResult.Fail(CommandError.BuildingMissing, null);
            if (building.Def.TrainsUnitId == null) return CommandResult.Fail(CommandError.CannotTrain, building.Def.Id);
            if (!Map.InBounds(cell)) return CommandResult.Fail(CommandError.OutOfBounds, null);
            if (building.Contains(cell))
            {
                building.HasRally = false;
                building.RallyNodeId = 0;
                building.RallyResourceId = null;
                return CommandResult.Ok(0);
            }
            ResourceNode node = FindNode(Map.NodeAt(cell));
            building.HasRally = true;
            building.RallyCell = cell;
            building.RallyNodeId = node != null ? node.Id : 0;
            building.RallyResourceId = node != null ? node.Def.Id : null;
            return CommandResult.Ok(building.RallyNodeId);
        }

        // Removes an unfinished site and refunds its cost (within storage limits). Its builders
        // move on to another site nearby or back to their previous gather order.
        public CommandResult CancelConstruction(int buildingId)
        {
            Building site = FindBuilding(buildingId);
            if (site == null) return CommandResult.Fail(CommandError.BuildingMissing, null);
            if (site.Completed) return CommandResult.Fail(CommandError.AlreadyComplete, site.Def.Id);
            buildings.Remove(site);
            buildingById.Remove(site.Id);
            site.CollectCells(footprintCells);
            for (int i = 0; i < footprintCells.Count; i++) Map.SetBuilding(footprintCells[i], 0);
            int lost = Stock.Refund(site.Def.Cost);
            Emit(new GameEvent(GameEventKind.BuildingCancelled, site.Id, site.Def.Id, lost));
            return CommandResult.Ok(lost);
        }

        // Removes the last queued unit and refunds it (within storage limits). The unit in
        // progress keeps its progress unless the queue becomes empty.
        public CommandResult CancelTraining(int buildingId)
        {
            Building building = FindBuilding(buildingId);
            if (building == null) return CommandResult.Fail(CommandError.BuildingMissing, null);
            if (building.QueuedUnits == 0) return CommandResult.Fail(CommandError.NothingQueued, building.Def.Id);
            UnitDef def = Definitions.FindUnit(building.Def.TrainsUnitId);
            building.QueuedUnits--;
            if (building.QueuedUnits == 0) building.TrainProgress = 0;
            int lost = def != null ? Stock.Refund(def.Cost) : 0;
            Emit(new GameEvent(GameEventKind.TrainingCancelled, building.Id, def != null ? def.Id : null, lost));
            return CommandResult.Ok(building.QueuedUnits);
        }

        private readonly List<Cell> crewRing = new List<Cell>();

        // Nearest idle, empty-handed builder (straight line, ties by list order) standing in the
        // same connected region as a side of the footprint. Busy units are never drafted: any
        // order, cargo or a production post (IntegratedWorld.AssignWorkers' spare-worker rule).
        private Unit AvailableCrew(Cell origin, int size)
        {
            Map.CollectRing(origin, size, crewRing);
            Unit best = null;
            long distance = long.MaxValue;
            foreach (Unit unit in units)
            {
                bool eligible = unit.State == UnitState.Idle
                    || (AutoGatherIdleWorkers && (unit.State == UnitState.Gathering || unit.State == UnitState.MovingToResource));
                if (!eligible || !unit.Def.CanBuild || unit.CarryAmount != 0 || unit.ProductionBuildingId != 0) continue;
                int region = Map.RegionOf(unit.Cell);
                if (region == 0) continue;
                foreach (Cell cell in crewRing)
                {
                    if (Map.RegionOf(cell) != region) continue;
                    long dx = unit.Cell.X - cell.X, dy = unit.Cell.Y - cell.Y;
                    long candidate = dx * dx + dy * dy;
                    if (candidate < distance || (candidate == distance && best != null && unit.Id < best.Id))
                    { distance = candidate; best = unit; }
                }
            }
            return best;
        }

        public bool HasCrew(int site)
        {
            foreach (Unit unit in units)
                if (unit.ConstructionId == site && (unit.State == UnitState.Building || unit.State == UnitState.MovingToBuild)) return true;
            return false;
        }

        // Display query for an unfinished site: racial self-construction, waiting for a builder,
        // a builder on the way, or being built. Same crew definition as HasCrew/DispatchCrews.
        public ConstructionStatus SiteStatus(int buildingId)
        {
            Building site = FindBuilding(buildingId);
            if (site == null || site.Completed) return ConstructionStatus.None;
            if (RacialRules != null && RacialRules.selfConstruction) return ConstructionStatus.SelfBuilding;
            bool moving = false;
            foreach (Unit unit in units)
            {
                if (unit.ConstructionId != site.Id) continue;
                if (unit.State == UnitState.Building) return ConstructionStatus.Constructing;
                if (unit.State == UnitState.MovingToBuild) moving = true;
            }
            return moving ? ConstructionStatus.CrewMoving : ConstructionStatus.Waiting;
        }

        // Saves from before automatic construction stored unfinished player sites without the auto
        // flag (the old UI could leave a site with no builder). Such a site with nobody on it would
        // wait forever under the indirect-command UI, so on world restore it joins the automatic
        // queue. Sites with a crew keep their manual assignment; self-building races are untouched.
        internal void AdoptUnstaffedSites()
        {
            if (RacialRules != null && RacialRules.selfConstruction) return;
            foreach (Building site in buildings)
                if (!site.Completed && !site.AutoCrew && !HasCrew(site.Id)) site.AutoCrew = true;
        }

        // Auto sites, in registration (list) order, each get at most one reachable idle builder.
        // A site no idle builder can reach is skipped without holding up later sites. Racial
        // self-construction never uses workers.
        private void DispatchCrews()
        {
            if (RacialRules != null && RacialRules.selfConstruction) return;
            foreach (Building site in buildings)
            {
                if (site.Completed || !site.AutoCrew || HasCrew(site.Id)) continue;
                Unit worker = AvailableCrew(site.Origin, site.Def.Size);
                if (worker != null) behavior.GoToConstruction(worker, site);
            }
        }

        // True when some builder could ever walk to a side of the footprint: a builder unit (busy or
        // not) in the same region as a ring cell, or a completed building that trains builders whose
        // own ring shares that region (new workers appear there). Regions are 4-connected passable
        // areas, the same test AvailableCrew and the pathfinder rely on.
        public bool CrewCanReach(Cell origin, int size)
        {
            // Out-of-map origins (extreme ints) would overflow the ring arithmetic; nothing there is reachable.
            if (size < 1 || !Map.InBounds(origin)) return false;
            Map.CollectRing(origin, size, crewRing);
            for (int i = 0; i < units.Count; i++)
                if (units[i].Def.CanBuild && SharesRegion(Map.RegionOf(units[i].Cell))) return true;
            for (int b = 0; b < buildings.Count; b++)
            {
                Building trainer = buildings[b];
                UnitDef trained = trainer.Completed ? Definitions.FindUnit(trainer.Def.TrainsUnitId) : null;
                if (trained == null || !trained.CanBuild) continue;
                Map.CollectRing(trainer.Origin, trainer.Def.Size, ScratchCells);
                for (int i = 0; i < ScratchCells.Count; i++)
                    if (SharesRegion(Map.RegionOf(ScratchCells[i]))) return true;
            }
            return false;
        }

        private bool SharesRegion(int region)
        {
            if (region == 0) return false;
            for (int i = 0; i < crewRing.Count; i++)
                if (Map.RegionOf(crewRing[i]) == region) return true;
            return false;
        }

        // Every check PlaceBuildingAuto makes before spending: footprint, racial building list, a
        // spare idle worker for consuming races, and (prototype rule R02) that a builder can reach
        // the site at all, so an unreachable site is refused instead of taking the cost and waiting
        // forever. The placement preview uses the same query.
        public CommandError ValidateAutoPlacement(BuildingDef def, Cell origin)
        {
            if (def == null) return CommandError.UnknownDefinition;
            if (!def.PlayerBuildable) return CommandError.NotBuildable;
            CommandError error = ValidatePlacement(def, origin);
            if (error != CommandError.None) return error;
            if (RacialRules == null) return CrewCanReach(origin, def.Size) ? CommandError.None : CommandError.Unreachable;
            if (RacialRules.buildable != null && Array.IndexOf(RacialRules.buildable, def.Id) < 0) return CommandError.NotBuildable;
            if (RacialRules.consumeBuilder) return AvailableCrew(origin, def.Size) != null ? CommandError.None : CommandError.NoUnits;
            if (RacialRules.selfConstruction) return CommandError.None;
            return CrewCanReach(origin, def.Size) ? CommandError.None : CommandError.Unreachable;
        }

        // Places a site from building type and position only (no unit selection) and returns its
        // building id like PlaceBuilding. Consuming races spend the nearest reachable idle worker;
        // self-building races need no worker; other sites wait in DispatchCrews' queue.
        public CommandResult PlaceBuildingAuto(string id, Cell origin)
        {
            BuildingDef def = Definitions.FindBuilding(id);
            CommandError refused = ValidateAutoPlacement(def, origin);
            if (refused != CommandError.None) return CommandResult.Fail(refused, id);
            IList<int> crew = null;
            if (def != null && RacialRules != null && RacialRules.consumeBuilder)
            {
                Unit unit = AvailableCrew(origin, def.Size);
                if (unit != null) crew = new int[] { unit.Id };
            }
            CommandResult result = PlaceBuilding(id, origin, crew);
            if (result.Success && (RacialRules == null || !RacialRules.selfConstruction))
            {
                FindBuilding(result.Value).AutoCrew = true;
                DispatchCrews();
            }
            return result;
        }

        public CommandResult PlaceBuilding(string buildingId, Cell origin, IList<int> builderIds)
        {
            BuildingDef def = Definitions.FindBuilding(buildingId);
            if (def == null) return CommandResult.Fail(CommandError.UnknownDefinition, buildingId);
            if (!def.PlayerBuildable) return CommandResult.Fail(CommandError.NotBuildable, buildingId);
            CommandError error = ValidatePlacement(def, origin);
            if (error != CommandError.None) return CommandResult.Fail(error, buildingId);
            Unit consumedBuilder;
            error = ValidateRacialConstruction(def, builderIds, out consumedBuilder);
            if (error != CommandError.None) return CommandResult.Fail(error, buildingId);
            string missing;
            if (!Stock.TrySpend(def.Cost, out missing)) return CommandResult.Fail(CommandError.InsufficientResources, missing);
            Building site = CreateBuilding(def, origin, false);
            Emit(new GameEvent(GameEventKind.BuildingPlaced, site.Id, def.Id, 0));
            if (consumedBuilder != null) RemoveUnit(consumedBuilder.Id);
            if ((RacialRules == null || !RacialRules.selfConstruction) && builderIds != null && builderIds.Count > 0) AssignBuilders(builderIds, site.Id);
            return CommandResult.Ok(site.Id);
        }

        public CommandResult AssignBuilders(IList<int> unitIds, int buildingId)
        {
            Building site = FindBuilding(buildingId);
            if (site == null) return CommandResult.Fail(CommandError.BuildingMissing, null);
            if (site.Completed) return CommandResult.Fail(CommandError.AlreadyComplete, site.Def.Id);
            // Racial self-construction (elf magic, consumed builders) never takes worker labour;
            // workers would otherwise add progress on top of ProductionSystem's magic progress.
            if (RacialRules != null && RacialRules.selfConstruction) return CommandResult.Fail(CommandError.SelfConstruction, site.Def.Id);
            List<Unit> selected = Resolve(unitIds, false, true);
            if (selected.Count == 0) return CommandResult.Fail(CommandError.NoUnits, null);
            int accepted = 0;
            foreach (Unit unit in selected)
            {
                // Remember what the unit was gathering so it can go back to it after building.
                // A unit already busy with construction keeps its original memory.
                bool constructing = unit.State == UnitState.Building || unit.State == UnitState.MovingToBuild;
                string resume = constructing ? unit.ResumeGatherResourceId : unit.GatherResourceId;
                int resumeNode = constructing ? unit.ResumeNodeId : unit.TargetNodeId;
                unit.ClearTask();
                unit.ResumeGatherResourceId = resume;
                unit.ResumeNodeId = resume != null ? resumeNode : 0;
                if (behavior.GoToConstruction(unit, site)) accepted++;
                else WorkerBehavior.SetIdle(unit);
            }
            return accepted == 0 ? CommandResult.Fail(CommandError.Unreachable, null) : CommandResult.Ok(accepted);
        }

        public CommandResult TrainUnit(int buildingId)
        {
            Building building = FindBuilding(buildingId);
            if (building == null) return CommandResult.Fail(CommandError.BuildingMissing, null);
            if (!building.Completed) return CommandResult.Fail(CommandError.BuildingNotReady, building.Def.Id);
            UnitDef unitDef = Definitions.FindUnit(building.Def.TrainsUnitId);
            if (unitDef == null || unitDef.IsLeaderHero) return CommandResult.Fail(CommandError.CannotTrain, building.Def.Id);
            if (building.QueuedUnits >= Definitions.Rules.MaxTrainQueue) return CommandResult.Fail(CommandError.QueueFull, unitDef.Id);
            if (PopulationUsed + unitDef.PopulationCost > PopulationCap) return CommandResult.Fail(CommandError.PopulationFull, unitDef.Id);
            string missing;
            if (!Stock.TrySpend(unitDef.Cost, out missing)) return CommandResult.Fail(CommandError.InsufficientResources, missing);
            building.QueuedUnits++;
            return CommandResult.Ok(building.QueuedUnits);
        }

        public CommandResult RemoveUnit(int unitId)
        {
            Unit unit = FindUnit(unitId);
            if (unit == null) return CommandResult.Fail(CommandError.NoUnits, null);
            if (unit.Def.IsLeaderHero) return CommandResult.Fail(CommandError.ProtectedUnit, unit.Def.Id);
            units.Remove(unit);
            unitById.Remove(unit.Id);
            Emit(new GameEvent(GameEventKind.UnitRemoved, unit.Id, unit.Def.Id, 0));
            return CommandResult.Ok(unit.Id);
        }

        // ---- internal services for behaviours -------------------------------------------------

        internal void Emit(GameEvent gameEvent) { events.Add(gameEvent); }

        internal void DepleteNode(ResourceNode node)
        {
            if (!nodeById.Remove(node.Id)) return;
            nodes.Remove(node);
            Map.SetNode(node.Cell, 0);
            Emit(new GameEvent(GameEventKind.NodeDepleted, node.Id, node.Def.Id, 0));
        }

        internal void CompleteBuilding(Building building)
        {
            if (building.Completed) return;
            building.Completed = true;
            building.BuildProgress = building.Def.BuildSeconds;
            RecomputeCapacities();
            Emit(new GameEvent(GameEventKind.BuildingCompleted, building.Id, building.Def.Id, 0));
        }

        // Nodes of a resource within a square radius of 'around', nearest to it first (ties by id,
        // so the order is deterministic). The behaviour then picks among them by walking distance.
        internal void CollectNodesNear(string resourceId, Cell around, int radius, List<ResourceNode> into)
        {
            into.Clear();
            for (int i = 0; i < nodes.Count; i++)
            {
                ResourceNode node = nodes[i];
                if (node.Def.Id != resourceId || node.Remaining <= 0) continue;
                if (Math.Abs(node.Cell.X - around.X) > radius || Math.Abs(node.Cell.Y - around.Y) > radius) continue;
                into.Add(node);
            }
            into.Sort(delegate(ResourceNode a, ResourceNode b)
            {
                int compare = DistanceSquared(a.Cell, around).CompareTo(DistanceSquared(b.Cell, around));
                return compare != 0 ? compare : a.Id.CompareTo(b.Id);
            });
        }

        // ---- private helpers ---------------------------------------------------------------------

        private static Cell Centre(Building building)
        { return new Cell(building.Origin.X + building.Def.Size / 2, building.Origin.Y + building.Def.Size / 2); }

        private static int DistanceSquared(Cell a, Cell b)
        { int dx = a.X - b.X; int dy = a.Y - b.Y; return dx * dx + dy * dy; }

        private List<Unit> Resolve(IList<int> unitIds, bool mustGather, bool mustBuild)
        {
            var result = new List<Unit>();
            if (unitIds == null) return result;
            var seen = new HashSet<int>();
            for (int i = 0; i < unitIds.Count; i++)
            {
                if (!seen.Add(unitIds[i])) continue;
                Unit unit = FindUnit(unitIds[i]);
                if (unit == null) continue;
                if (mustGather && !unit.Def.CanGather) continue;
                if (mustBuild && !unit.Def.CanBuild) continue;
                result.Add(unit);
            }
            return result;
        }

        private Building CreateBuilding(BuildingDef def, Cell origin, bool completed)
        {
            var building = new Building(nextId++, def, origin, completed);
            buildings.Add(building);
            buildingById.Add(building.Id, building);
            building.CollectCells(footprintCells);
            for (int i = 0; i < footprintCells.Count; i++) Map.SetBuilding(footprintCells[i], building.Id);
            return building;
        }

        private Unit SpawnUnit(UnitDef def, Cell cell)
        {
            if (def.IsLeaderHero && LeaderHero != null) throw new InvalidOperationException("Only one leader hero is allowed per city.");
            var unit = new Unit(nextId++, def, cell);
            units.Add(unit);
            unitById.Add(unit.Id, unit);
            Emit(new GameEvent(GameEventKind.UnitSpawned, unit.Id, def.Id, 0));
            return unit;
        }

        private void UpdateTraining(Building building, double dt)
        {
            if (!building.Completed || building.QueuedUnits == 0) return;
            UnitDef def = Definitions.FindUnit(building.Def.TrainsUnitId);
            if (def == null) { building.QueuedUnits = 0; return; }
            building.TrainProgress = Math.Min(def.TrainSeconds, building.TrainProgress + dt);
            if (building.TrainProgress < def.TrainSeconds) return;
            Map.CollectRing(building.Origin, building.Def.Size, ScratchCells);
            Cell spawn = default(Cell);
            bool found = false;
            for (int i = 0; i < ScratchCells.Count && !found; i++)
                if (Map.IsPassable(ScratchCells[i])) { spawn = ScratchCells[i]; found = true; }
            if (!found)
            {
                Paths.CollectNearbyPassable(Centre(building), 1, 6, spreadCells);
                if (spreadCells.Count == 0) return; // wait until space frees up
                spawn = spreadCells[0];
            }
            Unit unit = SpawnUnit(def, spawn);
            building.QueuedUnits--;
            building.TrainProgress = 0;
            ApplyRally(building, unit);
        }

        private void ApplyRally(Building building, Unit unit)
        {
            if (!building.HasRally) return;
            var single = new[] { unit.Id };
            if (building.RallyResourceId != null && unit.Def.CanGather)
            {
                ResourceNode node = FindNode(building.RallyNodeId);
                if (node != null && Gather(single, node.Id).Success) return;
                // The rally node is gone: gather the same resource near the rally point.
                unit.GatherResourceId = building.RallyResourceId;
                if (behavior.GoToNearestNode(unit, building.RallyResourceId, building.RallyCell, Definitions.Rules.SearchRadius)) return;
                unit.ClearTask();
                WorkerBehavior.SetIdle(unit);
            }
            MoveUnits(single, building.RallyCell);
        }

        private void RecomputeCapacities()
        {
            int population = 0;
            int storage = 0;
            for (int i = 0; i < buildings.Count; i++)
            {
                if (!buildings[i].Completed) continue;
                population += buildings[i].Def.PopulationCapacity;
                storage += buildings[i].Def.StorageCapacity;
            }
            PopulationCap = population;
            foreach (string resourceId in Stock.ResourceIds) Stock.SetCapacity(resourceId, storage);
        }
    }
}
