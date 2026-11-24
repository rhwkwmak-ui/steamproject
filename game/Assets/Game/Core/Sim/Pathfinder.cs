using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // 8-direction A* on the square grid. Diagonal steps may not cut blocked corners.
    // Arrays are reused between searches (stamp technique) to avoid per-search allocation.
    //
    // Optimisations (measured in tests/Core/SimulationBench.cs):
    //  - goals outside the start's connected region are dropped before searching, so an
    //    unreachable target costs O(goals) instead of expanding the whole reachable area;
    //  - the multi-goal heuristic is the octile distance to the goals' bounding box (O(1) per
    //    node, admissible because every goal lies inside the box).
    public sealed class Pathfinder
    {
        private static readonly int[] StepX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] StepY = { 0, 0, 1, -1, 1, -1, 1, -1 };
        private const float DiagonalCost = 1.41421356f;

        private readonly GridMap map;
        private readonly float[] costSoFar;
        private readonly int[] parent;
        private readonly int[] openStamp;
        private readonly int[] closedStamp;
        private readonly int[] goalStamp;
        private readonly int[] bfsQueue;
        private int[] heapNodes;
        private float[] heapPriority;
        private int heapCount;
        private int search;
        private int goalCount;
        private int goalMinX, goalMinY, goalMaxX, goalMaxY;

        public Pathfinder(GridMap map)
        {
            if (map == null) throw new ArgumentNullException("map");
            this.map = map;
            int cells = map.Width * map.Height;
            costSoFar = new float[cells];
            parent = new int[cells];
            openStamp = new int[cells];
            closedStamp = new int[cells];
            goalStamp = new int[cells];
            bfsQueue = new int[cells];
            heapNodes = new int[cells * 2 + 8];
            heapPriority = new float[cells * 2 + 8];
        }

        // Nodes closed by the last FindPath call (0 when it was rejected without searching).
        public int LastSearchExpanded { get; private set; }

        // Finds the cheapest path from start to any passable, reachable goal. The resulting path
        // excludes the start cell. Returns true with an empty path if the start is already a goal.
        public bool FindPath(Cell start, IList<Cell> goals, List<Cell> path)
        {
            if (path == null) throw new ArgumentNullException("path");
            path.Clear();
            LastSearchExpanded = 0;
            if (goals == null || !map.InBounds(start)) return false;
            search++;
            // A unit normally stands on a passable cell; if not (defensive), skip region filtering.
            int startRegion = map.IsPassable(start) ? map.RegionOf(start) : 0;
            goalCount = 0;
            for (int i = 0; i < goals.Count; i++)
            {
                Cell goal = goals[i];
                if (!map.IsPassable(goal)) continue;
                if (startRegion != 0 && map.RegionOf(goal) != startRegion) continue;
                int goalIndex = Index(goal);
                if (goalStamp[goalIndex] == search) continue;
                goalStamp[goalIndex] = search;
                if (goalCount == 0) { goalMinX = goalMaxX = goal.X; goalMinY = goalMaxY = goal.Y; }
                else
                {
                    if (goal.X < goalMinX) goalMinX = goal.X;
                    if (goal.X > goalMaxX) goalMaxX = goal.X;
                    if (goal.Y < goalMinY) goalMinY = goal.Y;
                    if (goal.Y > goalMaxY) goalMaxY = goal.Y;
                }
                goalCount++;
            }
            if (goalCount == 0) return false;

            int startIndex = Index(start);
            if (goalStamp[startIndex] == search) return true;

            heapCount = 0;
            costSoFar[startIndex] = 0f;
            parent[startIndex] = -1;
            openStamp[startIndex] = search;
            Push(startIndex, Heuristic(start.X, start.Y));

            while (heapCount > 0)
            {
                int current = Pop();
                if (closedStamp[current] == search) continue;
                closedStamp[current] = search;
                LastSearchExpanded++;
                if (goalStamp[current] == search)
                {
                    Reconstruct(current, path);
                    return true;
                }
                int cx = current % map.Width;
                int cy = current / map.Width;
                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + StepX[d];
                    int ny = cy + StepY[d];
                    if (!map.IsPassable(new Cell(nx, ny))) continue;
                    if (d >= 4 && (!map.IsPassable(new Cell(nx, cy)) || !map.IsPassable(new Cell(cx, ny)))) continue;
                    int next = ny * map.Width + nx;
                    if (closedStamp[next] == search) continue;
                    float cost = costSoFar[current] + (d >= 4 ? DiagonalCost : 1f);
                    if (openStamp[next] == search && cost >= costSoFar[next]) continue;
                    openStamp[next] = search;
                    costSoFar[next] = cost;
                    parent[next] = current;
                    Push(next, cost + Heuristic(nx, ny));
                }
            }
            return false;
        }

        public bool FindPath(Cell start, Cell goal, List<Cell> path)
        {
            var goals = new List<Cell>(1);
            goals.Add(goal);
            return FindPath(start, goals, path);
        }

        // Breadth-first search outward from the centre (through any terrain) collecting passable
        // cells in distance order. Used to find spawn points next to a blocked footprint.
        public void CollectNearbyPassable(Cell centre, int maxCount, int maxRadius, List<Cell> into)
        {
            into.Clear();
            if (maxCount <= 0 || !map.InBounds(centre)) return;
            search++;
            int head = 0, tail = 0;
            bfsQueue[tail++] = Index(centre);
            openStamp[Index(centre)] = search;
            while (head < tail && into.Count < maxCount)
            {
                int index = bfsQueue[head++];
                var cell = new Cell(index % map.Width, index / map.Width);
                if (Math.Abs(cell.X - centre.X) > maxRadius || Math.Abs(cell.Y - centre.Y) > maxRadius) continue;
                if (map.IsPassable(cell)) into.Add(cell);
                for (int d = 0; d < 8; d++)
                {
                    var next = new Cell(cell.X + StepX[d], cell.Y + StepY[d]);
                    if (!map.InBounds(next)) continue;
                    int nextIndex = Index(next);
                    if (openStamp[nextIndex] == search) continue;
                    openStamp[nextIndex] = search;
                    bfsQueue[tail++] = nextIndex;
                }
            }
        }

        // Destination cells for a group move: starts at the target (or, if the target is blocked
        // or in another region, the nearest cell of the given region within maxRadius) and spreads
        // only through passable cells of that region, so every result is actually reachable.
        public void CollectSpreadCells(Cell target, int region, int maxCount, int maxRadius, List<Cell> into)
        {
            into.Clear();
            if (maxCount <= 0 || region == 0 || !map.InBounds(target)) return;
            Cell seed = target;
            bool found = map.RegionOf(target) == region;
            for (int radius = 1; radius <= maxRadius && !found; radius++)
            {
                int best = int.MaxValue;
                for (int y = target.Y - radius; y <= target.Y + radius; y++)
                    for (int x = target.X - radius; x <= target.X + radius; x++)
                    {
                        if (Math.Abs(x - target.X) != radius && Math.Abs(y - target.Y) != radius) continue;
                        var cell = new Cell(x, y);
                        if (map.RegionOf(cell) != region) continue;
                        int dx = x - target.X, dy = y - target.Y, distance = dx * dx + dy * dy;
                        if (distance < best) { best = distance; seed = cell; found = true; }
                    }
            }
            if (!found) return;

            search++;
            int head = 0, tail = 0;
            bfsQueue[tail++] = Index(seed);
            openStamp[Index(seed)] = search;
            while (head < tail && into.Count < maxCount)
            {
                int index = bfsQueue[head++];
                var cell = new Cell(index % map.Width, index / map.Width);
                into.Add(cell);
                for (int d = 0; d < 8; d++)
                {
                    int nx = cell.X + StepX[d], ny = cell.Y + StepY[d];
                    var next = new Cell(nx, ny);
                    if (!map.IsPassable(next)) continue;
                    if (d >= 4 && (!map.IsPassable(new Cell(nx, cell.Y)) || !map.IsPassable(new Cell(cell.X, ny)))) continue;
                    if (Math.Abs(nx - seed.X) > maxRadius || Math.Abs(ny - seed.Y) > maxRadius) continue;
                    int nextIndex = Index(next);
                    if (openStamp[nextIndex] == search) continue;
                    openStamp[nextIndex] = search;
                    bfsQueue[tail++] = nextIndex;
                }
            }
        }

        private int Index(Cell cell) { return cell.Y * map.Width + cell.X; }

        private float Heuristic(int x, int y)
        {
            int dx = x < goalMinX ? goalMinX - x : x > goalMaxX ? x - goalMaxX : 0;
            int dy = y < goalMinY ? goalMinY - y : y > goalMaxY ? y - goalMaxY : 0;
            int diagonal = Math.Min(dx, dy);
            return (dx + dy) + (DiagonalCost - 2f) * diagonal;
        }

        private void Reconstruct(int goalIndex, List<Cell> path)
        {
            int node = goalIndex;
            while (parent[node] != -1)
            {
                path.Add(new Cell(node % map.Width, node / map.Width));
                node = parent[node];
            }
            path.Reverse();
        }

        private void Push(int node, float priority)
        {
            if (heapCount == heapNodes.Length)
            {
                Array.Resize(ref heapNodes, heapNodes.Length * 2);
                Array.Resize(ref heapPriority, heapPriority.Length * 2);
            }
            int i = heapCount++;
            heapNodes[i] = node;
            heapPriority[i] = priority;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (heapPriority[up] <= heapPriority[i]) break;
                Swap(i, up);
                i = up;
            }
        }

        private int Pop()
        {
            int result = heapNodes[0];
            heapCount--;
            if (heapCount > 0)
            {
                heapNodes[0] = heapNodes[heapCount];
                heapPriority[0] = heapPriority[heapCount];
                int i = 0;
                while (true)
                {
                    int left = i * 2 + 1;
                    int right = left + 1;
                    int smallest = i;
                    if (left < heapCount && heapPriority[left] < heapPriority[smallest]) smallest = left;
                    if (right < heapCount && heapPriority[right] < heapPriority[smallest]) smallest = right;
                    if (smallest == i) break;
                    Swap(i, smallest);
                    i = smallest;
                }
            }
            return result;
        }

        private void Swap(int a, int b)
        {
            int node = heapNodes[a]; heapNodes[a] = heapNodes[b]; heapNodes[b] = node;
            float priority = heapPriority[a]; heapPriority[a] = heapPriority[b]; heapPriority[b] = priority;
        }
    }
}
