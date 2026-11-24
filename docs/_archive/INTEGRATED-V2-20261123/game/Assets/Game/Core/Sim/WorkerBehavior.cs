using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // Lightweight state machine shared by every unit type. Behaviour depends on the
    // unit definition's capabilities (gather/build), not on per-type subclasses.
    internal sealed class WorkerBehavior
    {
        private enum StepResult { Moving, Arrived, Blocked }
        private const int CandidateAttempts = 4;

        private readonly GameSimulation sim;
        private readonly List<ResourceNode> nodeCandidates = new List<ResourceNode>();
        private readonly List<Building> dropOffCandidates = new List<Building>();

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

        internal bool GoToNode(Unit unit, ResourceNode node)
        {
            if (!PathToFootprint(unit, node.Cell, 1)) return false;
            unit.TargetNodeId = node.Id;
            unit.GatherResourceId = node.Def.Id;
            unit.State = UnitState.MovingToResource;
            return true;
        }

        internal bool GoToConstruction(Unit unit, Building site)
        {
            if (!PathToFootprint(unit, site.Origin, site.Def.Size)) return false;
            unit.ConstructionId = site.Id;
            unit.State = UnitState.MovingToBuild;
            return true;
        }

        internal bool StartReturning(Unit unit)
        {
            sim.CollectDropOffsByDistance(unit.Cell, dropOffCandidates);
            int attempts = Math.Min(CandidateAttempts, dropOffCandidates.Count);
            for (int i = 0; i < attempts; i++)
            {
                Building dropOff = dropOffCandidates[i];
                if (!PathToFootprint(unit, dropOff.Origin, dropOff.Def.Size)) continue;
                unit.DropOffId = dropOff.Id;
                unit.State = UnitState.Returning;
                return true;
            }
            SetIdle(unit);
            sim.Emit(new GameEvent(GameEventKind.NoDropOff, unit.Id, unit.CarryResourceId, unit.CarryAmount));
            return false;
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

            unit.GatherProgress += unit.Def.GatherPerSecond * dt;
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
                int accepted = sim.Stock.Deposit(unit.CarryResourceId, unit.CarryAmount);
                unit.CarryAmount -= accepted;
                if (unit.CarryAmount > 0)
                {
                    sim.Emit(new GameEvent(GameEventKind.StorageFull, unit.Id, unit.CarryResourceId, unit.CarryAmount));
                    SetIdle(unit);
                    return;
                }
                unit.CarryResourceId = null;
            }
            unit.DropOffId = 0;
            ContinueGathering(unit);
        }

        private void UpdateMovingToBuild(Unit unit, double dt)
        {
            Building site = sim.FindBuilding(unit.ConstructionId);
            if (site == null || site.Completed) { SetIdle(unit); return; }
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
            if (site == null || site.Completed) { SetIdle(unit); return; }
            site.BuildProgress += unit.Def.BuildPerSecond * dt;
            if (site.BuildProgress >= site.Def.BuildSeconds)
            {
                sim.CompleteBuilding(site);
                SetIdle(unit);
            }
        }

        // ---- helpers ---------------------------------------------------------------------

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
            if (resourceId != null)
            {
                sim.CollectNodesByDistance(resourceId, unit.Cell, nodeCandidates);
                int attempts = Math.Min(CandidateAttempts, nodeCandidates.Count);
                for (int i = 0; i < attempts; i++)
                    if (GoToNode(unit, nodeCandidates[i])) return;
            }
            if (unit.CarryAmount > 0) { StartReturning(unit); return; }
            SetIdle(unit);
            if (resourceId != null) sim.Emit(new GameEvent(GameEventKind.NoWorkNearby, unit.Id, resourceId, 0));
        }

        private bool PathToFootprint(Unit unit, Cell origin, int size)
        {
            sim.Map.CollectRing(origin, size, sim.ScratchCells);
            if (!sim.Paths.FindPath(unit.Cell, sim.ScratchCells, unit.Path)) return false;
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
