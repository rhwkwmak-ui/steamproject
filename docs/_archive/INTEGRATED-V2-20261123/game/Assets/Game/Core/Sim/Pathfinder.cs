using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // 8-direction A* on the square grid. Diagonal steps may not cut blocked corners.
    // Arrays are reused between searches (stamp technique) to avoid per-search allocation.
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
        private readonly List<Cell> goalCells = new List<Cell>();
        private int[] heapNodes;
        private float[] heapPriority;
        private int heapCount;
        private int search;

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
            heapNodes = new int[cells * 2 + 8];
            heapPriority = new float[cells * 2 + 8];
        }

        public int LastSearchExpanded { get; private set; }

        // Finds the cheapest path from start to any passable goal. The resulting path excludes
        // the start cell. Returns true with an empty path if the start is already a goal.
        public bool FindPath(Cell start, IList<Cell> goals, List<Cell> path)
        {
            if (path == null) throw new ArgumentNullException("path");
            path.Clear();
            LastSearchExpanded = 0;
            if (goals == null || !map.InBounds(start)) return false;
            search++;
            goalCells.Clear();
            for (int i = 0; i < goals.Count; i++)
            {
                Cell goal = goals[i];
                if (!map.IsPassable(goal)) continue;
                int goalIndex = Index(goal);
                if (goalStamp[goalIndex] == search) continue;
                goalStamp[goalIndex] = search;
                goalCells.Add(goal);
            }
            if (goalCells.Count == 0) return false;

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
        // cells in distance order. Used to spread move targets and find spawn points.
        public void CollectNearbyPassable(Cell centre, int maxCount, int maxRadius, List<Cell> into)
        {
            into.Clear();
            if (maxCount <= 0 || !map.InBounds(centre)) return;
            search++;
            var queue = new Queue<Cell>();
            queue.Enqueue(centre);
            openStamp[Index(centre)] = search;
            while (queue.Count > 0 && into.Count < maxCount)
            {
                Cell cell = queue.Dequeue();
                if (Math.Abs(cell.X - centre.X) > maxRadius || Math.Abs(cell.Y - centre.Y) > maxRadius) continue;
                if (map.IsPassable(cell)) into.Add(cell);
                for (int d = 0; d < 8; d++)
                {
                    var next = new Cell(cell.X + StepX[d], cell.Y + StepY[d]);
                    if (!map.InBounds(next)) continue;
                    int index = Index(next);
                    if (openStamp[index] == search) continue;
                    openStamp[index] = search;
                    queue.Enqueue(next);
                }
            }
        }

        private int Index(Cell cell) { return cell.Y * map.Width + cell.X; }

        private float Heuristic(int x, int y)
        {
            float best = float.MaxValue;
            for (int i = 0; i < goalCells.Count; i++)
            {
                int dx = Math.Abs(goalCells[i].X - x);
                int dy = Math.Abs(goalCells[i].Y - y);
                int diagonal = Math.Min(dx, dy);
                float estimate = (dx + dy) + (DiagonalCost - 2f) * diagonal;
                if (estimate < best) best = estimate;
            }
            return best;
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
