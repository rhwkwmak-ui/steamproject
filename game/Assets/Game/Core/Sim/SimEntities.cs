using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // Runtime state. Every entity has a stable integer id so a future save file can
    // reference it without engine objects. Presentation reads these but never writes them.

    public sealed class ResourceNode
    {
        public readonly int Id;
        public readonly ResourceDef Def;
        public readonly Cell Cell;
        public readonly int Initial;
        public int Remaining { get; internal set; }

        internal ResourceNode(int id, ResourceDef def, Cell cell, int amount)
        {
            Id = id;
            Def = def;
            Cell = cell;
            Initial = amount;
            Remaining = amount;
        }
    }

    public sealed class Building
    {
        public readonly int Id;
        public readonly BuildingDef Def;
        public readonly Cell Origin;
        public bool AutoCrew { get; internal set; }
        public bool Completed { get; internal set; }
        public double BuildProgress { get; internal set; }   // build-seconds of work done
        public int QueuedUnits { get; internal set; }
        public int Level { get; internal set; }
        public double ProductionProgress { get; internal set; }
        public int FoodProduced { get; internal set; }
        public double TrainProgress { get; internal set; }   // seconds into the current unit

        // Where newly trained units go. A rally on a resource makes them gather it (or the
        // nearest node of the same resource once it is gone).
        public bool HasRally { get; internal set; }
        public Cell RallyCell { get; internal set; }
        public int RallyNodeId { get; internal set; }
        public string RallyResourceId { get; internal set; }

        internal Building(int id, BuildingDef def, Cell origin, bool completed)
        {
            Id = id;
            Def = def;
            Origin = origin;
            Level = 1;
            Completed = completed;
            BuildProgress = completed ? def.BuildSeconds : 0;
        }

        public double BuildFraction { get { return Math.Min(1.0, BuildProgress / Def.BuildSeconds); } }

        public bool Contains(Cell cell)
        {
            return cell.X >= Origin.X && cell.X < Origin.X + Def.Size && cell.Y >= Origin.Y && cell.Y < Origin.Y + Def.Size;
        }

        public void CollectCells(List<Cell> into)
        {
            into.Clear();
            for (int y = 0; y < Def.Size; y++)
                for (int x = 0; x < Def.Size; x++)
                    into.Add(new Cell(Origin.X + x, Origin.Y + y));
        }
    }

    // Worker behaviour states. The spec's Idle/Moving/Gathering/Returning/Building are kept;
    // "moving to resource/site" are separate states so each transition is explicit.
    // Append new values only (ordinals stay stable for save files).
    public enum UnitState
    {
        Idle,
        Moving,
        MovingToResource,
        Gathering,
        Returning,
        MovingToBuild,
        Building,
        WaitingToDeposit,   // at a drop-off with cargo while storage is full; resumes when space frees
        ProductionAssigned
    }

    // What an unfinished site is doing right now (GameSimulation.SiteStatus). Display only:
    // derived from unit/race state on every call and never saved.
    public enum ConstructionStatus
    {
        None,           // no such building, or it is already completed
        SelfBuilding,   // the race builds by itself (elf magic); no worker is involved
        Waiting,        // no builder assigned: waits for an idle builder that can reach it
        CrewMoving,     // a builder is walking to the site; no progress is being made yet
        Constructing    // at least one builder is working on the site
    }

    public sealed class Unit
    {
        public readonly int Id;
        public readonly UnitDef Def;
        // Continuous position in cell units; the centre of cell (x, y) is (x + 0.5, y + 0.5).
        public double X { get; internal set; }
        public double Y { get; internal set; }
        public double PreviousX { get; internal set; }
        public double PreviousY { get; internal set; }
        public UnitState State { get; internal set; }
        public string CarryResourceId { get; internal set; }
        public int CarryAmount { get; internal set; }
        public string GatherResourceId { get; internal set; }  // remembered gather order
        public int TargetNodeId { get; internal set; }
        public int ConstructionId { get; internal set; }
        public int ProductionBuildingId { get; internal set; }
        public int DropOffId { get; internal set; }
        // Gather order the unit had before it was sent to build; resumed after construction.
        public string ResumeGatherResourceId { get; internal set; }
        public int ResumeNodeId { get; internal set; }

        internal readonly List<Cell> Path = new List<Cell>();
        internal int PathIndex;
        internal double GatherProgress;
        internal Cell MoveGoal;

        internal Unit(int id, UnitDef def, Cell cell)
        {
            Id = id;
            Def = def;
            X = PreviousX = cell.X + 0.5;
            Y = PreviousY = cell.Y + 0.5;
            State = UnitState.Idle;
        }

        public Cell Cell { get { return new Cell((int)Math.Floor(X), (int)Math.Floor(Y)); } }
        public bool HasPath { get { return PathIndex < Path.Count; } }
        public Cell PathEnd { get { return Path.Count > 0 ? Path[Path.Count - 1] : Cell; } }

        internal void ClearTask()
        {
            ProductionBuildingId = 0;
            TargetNodeId = 0;
            ConstructionId = 0;
            DropOffId = 0;
            GatherResourceId = null;
            ResumeGatherResourceId = null;
            ResumeNodeId = 0;
            GatherProgress = 0;
            Path.Clear();
            PathIndex = 0;
        }

        internal void BeginPath()
        {
            PathIndex = 0;
        }
    }
}
