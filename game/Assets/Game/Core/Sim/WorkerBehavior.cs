using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // Lightweight state machine shared by every unit type. Behaviour depends on the
    // unit definition's capabilities (gather/build), not on per-type subclasses.
    //
    // Target choice uses one multi-goal path search over every candidate's free sides, so the
    // nearest node / drop-off / site is chosen by walking distance, not straight-line distance.
    // Units working the same target "claim" the cell they stand on or walk to, so workers spread
    // around a tree or a construction site instead of stacking on one cell.
    internal sealed class WorkerBehavior
    {
        private enum StepResult { Moving, Arrived, Blocked }
        private enum ClaimKind { Node, Site }

        private readonly GameSimulation sim;
        private readonly List<Cell> goals = new List<Cell>();
        private readonly List<Cell> ring = new List<Cell>();
        private readonly HashSet<Cell> claimed = new HashSet<Cell>();
        private readonly List<ResourceNode> nodeCandidates = new List<ResourceNode>();
        private readonly List<Building> siteCandidates = new List<Building>();

        internal WorkerBehavior(GameSimulation sim) { this.sim = sim; }

        internal void Update(Unit unit, double dt)
        {
            unit.PreviousX = unit.X;
            unit.PreviousY = unit.Y;
            switch (unit.State)
            {
                case UnitState.Moving: UpdateMoving(unit, dt); break;
                case UnitState.MovingToResource: UpdateMovingToResource(unit, dt); break;
                case UnitState.Gathering: UpdateGathering(unit, dt); break;
                case UnitState.Returning: UpdateReturning(unit, dt); break;
                case UnitState.WaitingToDeposit: UpdateWaitingToDeposit(unit); break;
                case UnitState.MovingToBuild: UpdateMovingToBuild(unit, dt); break;
                case UnitState.Building: UpdateBuilding(unit, dt); break;
            }
        }

        // ---- transitions used by commands -------------------------------------------------

        internal bool GoToCell(Unit unit, Cell goal)
        {
            unit.MoveGoal = goal;
            if (!sim.Paths.FindPath(unit.Cell, goal, unit.Path)) return false;
            unit.BeginPath();
            unit.State = UnitState.Moving;
            return true;
        }

        // Walk to a free side of one specific node.
        internal bool GoToNode(Unit unit, ResourceNode node)
        {
            CollectClaims(unit, ClaimKind.Node, node.Id);
            if (!PathToRing(unit, node.Cell, 1)) return false;
            AssignNode(unit, node);
            return true;
        }

        // Walk to the reachable node of this resource that is closest on foot, considering the
        // nodes within 'radius' of 'around'. Returns false (state unchanged) when none is reachable.
        internal bool GoToNearestNode(Unit unit, string resourceId, Cell around, int radius)
        {
            sim.CollectNodesNear(resourceId, around, radius, nodeCandidates);
            if (nodeCandidates.Count == 0) return false;
            CollectClaims(unit, ClaimKind.Node, 0);
            bool found = false;
            for (int pass = 0; pass < 2 && !found; pass++)
            {
                goals.Clear();
                for (int i = 0; i < nodeCandidates.Count; i++) AddRing(nodeCandidates[i].Cell, 1, pass == 0);
                found = goals.Count > 0 && PathToGoals(unit);
            }
            if (!found) return false;
            Cell end = unit.PathEnd;
            for (int i = 0; i < nodeCandidates.Count; i++)
            {
                if (!GridMap.IsAdjacentToFootprint(end, nodeCandidates[i].Cell, 1)) continue;
                AssignNode(unit, nodeCandidates[i]);
                return true;
            }
            return false;
        }

        internal bool GoToConstruction(Unit unit, Building site)
        {
            CollectClaims(unit, ClaimKind.Site, site.Id);
            if (!PathToRing(unit, site.Origin, site.Def.Size)) return false;
            unit.ConstructionId = site.Id;
            unit.State = UnitState.MovingToBuild;
            return true;
        }

        // Walk to the nearest drop-off (by walking distance) to deliver the cargo.
        internal bool StartReturning(Unit unit)
        {
            goals.Clear();
            IList<Building> buildings = sim.Buildings;
            for (int i = 0; i < buildings.Count; i++)
                if (buildings[i].Completed && buildings[i].Def.IsDropOff) AddRing(buildings[i].Origin, buildings[i].Def.Size, false);
            if (goals.Count > 0 && PathToGoals(unit))
            {
                Cell end = unit.PathEnd;
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building building = buildings[i];
                    if (!building.Completed || !building.Def.IsDropOff) continue;
                    if (!GridMap.IsAdjacentToFootprint(end, building.Origin, building.Def.Size)) continue;
                    unit.DropOffId = building.Id;
                    unit.State = UnitState.Returning;
                    return true;
                }
            }
            SetIdle(unit);
            sim.Emit(new GameEvent(GameEventKind.NoDropOff, unit.Id, unit.CarryResourceId, unit.CarryAmount));
            return false;
        }

        // Deliver to one chosen drop-off (player order).
        internal bool GoToDropOff(Unit unit, Building dropOff)
        {
            claimed.Clear();
            if (!PathToRing(unit, dropOff.Origin, dropOff.Def.Size)) return false;
            unit.DropOffId = dropOff.Id;
            unit.State = UnitState.Returning;
            return true;
        }

        // ---- per-state updates -------------------------------------------------------------

        private void UpdateMoving(Unit unit, double dt)
        {
            StepResult result = Step(unit, dt);
            if (result == StepResult.Arrived) SetIdle(unit);
            else if (result == StepResult.Blocked && !GoToCell(unit, unit.MoveGoal))
            {
                SetIdle(unit);
                sim.Emit(new GameEvent(GameEventKind.PathBlocked, unit.Id, null, 0));
            }
        }

        private void UpdateMovingToResource(Unit unit, double dt)
        {
            ResourceNode node = sim.FindNode(unit.TargetNodeId);
            if (node == null) { FindAnotherNodeOrStop(unit); return; }
            StepResult result = Step(unit, dt);
            if (result == StepResult.Arrived)
            {
                if (GridMap.IsAdjacentToFootprint(unit.Cell, node.Cell, 1))
                {
                    unit.State = UnitState.Gathering;
                    unit.GatherProgress = 0;
                }
                else if (!GoToNode(unit, node)) FindAnotherNodeOrStop(unit);
            }
            else if (result == StepResult.Blocked && !GoToNode(unit, node)) FindAnotherNodeOrStop(unit);
        }

        private void UpdateGathering(Unit unit, double dt)
        {
            ResourceNode node = sim.FindNode(unit.TargetNodeId);
            if (node == null) { FindAnotherNodeOrStop(unit); return; }
            if (unit.CarryAmount > 0 && unit.CarryResourceId != node.Def.Id) { StartReturning(unit); return; }

            unit.GatherProgress += unit.Def.GatherPerSecond * dt * (sim.RacialRules == null ? 1 : sim.RacialRules.gatherBonus);
            while (unit.GatherProgress >= 1.0 && unit.CarryAmount < unit.Def.CarryCapacity && node.Remaining > 0)
            {
                unit.GatherProgress -= 1.0;
                node.Remaining--;
                unit.CarryAmount++;
                unit.CarryResourceId = node.Def.Id;
            }
            bool depleted = node.Remaining <= 0;
            if (depleted) sim.DepleteNode(node);

            if (unit.CarryAmount >= unit.Def.CarryCapacity) StartReturning(unit);
            else if (depleted) FindAnotherNodeOrStop(unit);
        }

        private void UpdateReturning(Unit unit, double dt)
        {
            Building dropOff = sim.FindBuilding(unit.DropOffId);
            if (dropOff == null || !dropOff.Completed || !dropOff.Def.IsDropOff) { StartReturning(unit); return; }
            StepResult result = Step(unit, dt);
            if (result == StepResult.Blocked) { StartReturning(unit); return; }
            if (result != StepResult.Arrived) return;
            if (!GridMap.IsAdjacentToFootprint(unit.Cell, dropOff.Origin, dropOff.Def.Size)) { StartReturning(unit); return; }

            if (unit.CarryAmount > 0)
            {
                unit.CarryAmount -= sim.Stock.Deposit(unit.CarryResourceId, unit.CarryAmount);
                if (unit.CarryAmount > 0)
                {
                    // Storage is full: wait here and deliver as soon as space frees up
                    // (spending, or a new storage building), then carry on with the gather order.
                    unit.State = UnitState.WaitingToDeposit;
                    unit.Path.Clear();
                    unit.PathIndex = 0;
                    sim.Emit(new GameEvent(GameEventKind.StorageFull, unit.Id, unit.CarryResourceId, unit.CarryAmount));
                    return;
                }
            }
            FinishDelivery(unit);
        }

        private void UpdateWaitingToDeposit(Unit unit)
        {
            Building dropOff = sim.FindBuilding(unit.DropOffId);
            if (dropOff == null || !dropOff.Completed || !dropOff.Def.IsDropOff) { StartReturning(unit); return; }
            int accepted = sim.Stock.Deposit(unit.CarryResourceId, unit.CarryAmount);
            if (accepted == 0) return;
            unit.CarryAmount -= accepted;
            if (unit.CarryAmount == 0) FinishDelivery(unit);
        }

        private void UpdateMovingToBuild(Unit unit, double dt)
        {
            Building site = sim.FindBuilding(unit.ConstructionId);
            if (site == null || site.Completed) { AfterConstruction(unit); return; }
            StepResult result = Step(unit, dt);
            if (result == StepResult.Arrived)
            {
                if (GridMap.IsAdjacentToFootprint(unit.Cell, site.Origin, site.Def.Size)) unit.State = UnitState.Building;
                else if (!GoToConstruction(unit, site)) SetIdle(unit);
            }
            else if (result == StepResult.Blocked && !GoToConstruction(unit, site)) SetIdle(unit);
        }

        private void UpdateBuilding(Unit unit, double dt)
        {
            Building site = sim.FindBuilding(unit.ConstructionId);
            if (site == null || site.Completed) { AfterConstruction(unit); return; }
            site.BuildProgress += sim.ConstructionFactor * unit.Def.BuildPerSecond * dt * (sim.RacialRules == null ? 1 : sim.RacialRules.buildBonus);
            if (site.BuildProgress >= site.Def.BuildSeconds)
            {
                sim.CompleteBuilding(site);
                AfterConstruction(unit);
            }
        }

        // ---- helpers ---------------------------------------------------------------------

        private void FinishDelivery(Unit unit)
        {
            unit.CarryResourceId = null;
            unit.DropOffId = 0;
            ContinueGathering(unit);
        }

        // A finished (or cancelled) site: help another unfinished site nearby, otherwise go back
        // to the gather order the unit had before it was sent to build, otherwise deliver cargo.
        private void AfterConstruction(Unit unit)
        {
            unit.ConstructionId = 0;
            int radius = sim.Definitions.Rules.SearchRadius;
            if (GoToNearestSite(unit, radius)) return;

            string resume = unit.ResumeGatherResourceId;
            int resumeNode = unit.ResumeNodeId;
            unit.ResumeGatherResourceId = null;
            unit.ResumeNodeId = 0;
            if (resume != null && unit.Def.CanGather)
            {
                unit.GatherResourceId = resume;
                ResourceNode node = sim.FindNode(resumeNode);
                if (node != null && GoToNode(unit, node)) return;
                if (GoToNearestNode(unit, resume, unit.Cell, radius)) return;
                unit.GatherResourceId = null;
            }
            if (unit.CarryAmount > 0) { StartReturning(unit); return; }
            SetIdle(unit);
        }

        private bool GoToNearestSite(Unit unit, int radius)
        {
            if (!unit.Def.CanBuild) return false;
            siteCandidates.Clear();
            IList<Building> buildings = sim.Buildings;
            Cell from = unit.Cell;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building building = buildings[i];
                if (building.Completed || building.AutoCrew) continue;
                if (Math.Abs(building.Origin.X - from.X) > radius || Math.Abs(building.Origin.Y - from.Y) > radius) continue;
                siteCandidates.Add(building);
            }
            if (siteCandidates.Count == 0) return false;
            CollectClaims(unit, ClaimKind.Site, 0);
            bool found = false;
            for (int pass = 0; pass < 2 && !found; pass++)
            {
                goals.Clear();
                for (int i = 0; i < siteCandidates.Count; i++) AddRing(siteCandidates[i].Origin, siteCandidates[i].Def.Size, pass == 0);
                found = goals.Count > 0 && PathToGoals(unit);
            }
            if (!found) return false;
            Cell end = unit.PathEnd;
            for (int i = 0; i < siteCandidates.Count; i++)
            {
                Building site = siteCandidates[i];
                if (!GridMap.IsAdjacentToFootprint(end, site.Origin, site.Def.Size)) continue;
                unit.ConstructionId = site.Id;
                unit.State = UnitState.MovingToBuild;
                return true;
            }
            return false;
        }

        private void ContinueGathering(Unit unit)
        {
            if (unit.GatherResourceId == null) { SetIdle(unit); return; }
            ResourceNode node = sim.FindNode(unit.TargetNodeId);
            if (node != null && GoToNode(unit, node)) return;
            FindAnotherNodeOrStop(unit);
        }

        private void FindAnotherNodeOrStop(Unit unit)
        {
            string resourceId = unit.GatherResourceId;
            if (resourceId != null && GoToNearestNode(unit, resourceId, unit.Cell, sim.Definitions.Rules.SearchRadius)) return;
            if (unit.CarryAmount > 0) { StartReturning(unit); return; }
            SetIdle(unit);
            if (resourceId != null) sim.Emit(new GameEvent(GameEventKind.NoWorkNearby, unit.Id, resourceId, 0));
        }

        private static void AssignNode(Unit unit, ResourceNode node)
        {
            unit.TargetNodeId = node.Id;
            unit.GatherResourceId = node.Def.Id;
            unit.State = UnitState.MovingToResource;
        }

        // Cells other units already stand on (working) or walk to for the same kind of target.
        // targetId 0 means "any target of that kind".
        private void CollectClaims(Unit self, ClaimKind kind, int targetId)
        {
            claimed.Clear();
            IList<Unit> units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                Unit other = units[i];
                if (other == self) continue;
                bool working, walking;
                if (kind == ClaimKind.Node)
                {
                    if (targetId != 0 && other.TargetNodeId != targetId) continue;
                    working = other.State == UnitState.Gathering;
                    walking = other.State == UnitState.MovingToResource;
                }
                else
                {
                    if (targetId != 0 && other.ConstructionId != targetId) continue;
                    working = other.State == UnitState.Building;
                    walking = other.State == UnitState.MovingToBuild;
                }
                if (working) claimed.Add(other.Cell);
                else if (walking) claimed.Add(other.PathEnd);
            }
        }

        private void AddRing(Cell origin, int size, bool skipClaimed)
        {
            sim.Map.CollectRing(origin, size, ring);
            for (int i = 0; i < ring.Count; i++)
                if (sim.Map.IsPassable(ring[i]) && !(skipClaimed && claimed.Contains(ring[i]))) goals.Add(ring[i]);
        }

        // Path to a free (unclaimed) side of the footprint, or to any side when all are claimed.
        private bool PathToRing(Unit unit, Cell origin, int size)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                goals.Clear();
                AddRing(origin, size, pass == 0);
                if (goals.Count > 0 && PathToGoals(unit)) return true;
                if (claimed.Count == 0) break;
            }
            return false;
        }

        private bool PathToGoals(Unit unit)
        {
            if (!sim.Paths.FindPath(unit.Cell, goals, unit.Path)) return false;
            unit.BeginPath();
            return true;
        }

        internal static void SetIdle(Unit unit)
        {
            unit.State = UnitState.Idle;
            unit.Path.Clear();
            unit.PathIndex = 0;
        }

        private StepResult Step(Unit unit, double dt)
        {
            double remaining = unit.Def.MoveSpeed * dt;
            while (remaining > 1e-9 && unit.PathIndex < unit.Path.Count)
            {
                Cell next = unit.Path[unit.PathIndex];
                if (!sim.Map.IsPassable(next)) return StepResult.Blocked;
                double targetX = next.X + 0.5;
                double targetY = next.Y + 0.5;
                double dx = targetX - unit.X;
                double dy = targetY - unit.Y;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                if (distance <= remaining)
                {
                    unit.X = targetX;
                    unit.Y = targetY;
                    remaining -= distance;
                    unit.PathIndex++;
                }
                else
                {
                    unit.X += dx / distance * remaining;
                    unit.Y += dy / distance * remaining;
                    remaining = 0;
                }
            }
            return unit.PathIndex >= unit.Path.Count ? StepResult.Arrived : StepResult.Moving;
        }
    }
}
