using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;

namespace LivingNation.ZeldaDirector
{
    // Shared terrain-aware A* path step helper + soft crowd separation for Stage 3.
    // Used by GrailHeroSystem and TribulationWaveSystem so heroes and monsters detour
    // around water, cliffs, and buildings just like TacticalCommandSystem squads.
    internal sealed class TerrainNavigator
    {
        private GridMap map;
        private Pathfinder paths;
        private readonly List<Cell> routeScratch = new List<Cell>(64);
        private readonly Cell[] goalScratch = new Cell[1];

        public bool HasMap { get { return map != null && paths != null; } }

        public void Attach(GridMap cityMap, Pathfinder cityPaths)
        {
            map = cityMap;
            paths = cityPaths;
        }

        public bool IsPassable(int cellX, int cellY)
        {
            if (map == null) return true;
            var c = new Cell(cellX, cellY);
            return map.IsPassable(c);
        }

        private int FindMainPassableRegion(int centerX, int centerY)
        {
            if (map == null) return 0;
            for (int r = 0; r <= 6; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (r > 0 && Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                        var c = new Cell(centerX + dx, centerY + dy);
                        if (!map.IsPassable(c)) continue;
                        int reg = map.RegionOf(c);
                        if (reg != 0) return reg;
                    }
                }
            }
            return 0;
        }

        public bool CanReach(int fromX, int fromY, int toX, int toY)
        {
            if (!HasMap) return true;
            var start = new Cell(fromX, fromY);
            if (!map.IsPassable(start)) return false;
            var goal = new Cell(toX, toY);
            if (!map.IsPassable(goal) && !TryFindAdjacentGoalCell(goal, start, out goal)) return false;
            return map.SameRegion(start, goal);
        }

        public bool FindReachableBorderSpawn(int preferredX, int preferredY, int centerX, int centerY, int mapWidth, int mapHeight, out int outX, out int outY)
        {
            outX = preferredX;
            outY = preferredY;
            if (!HasMap) return true;

            int mainRegion = FindMainPassableRegion(centerX, centerY);
            var pref = new Cell(preferredX, preferredY);
            if (map.IsPassable(pref) && (mainRegion == 0 || map.RegionOf(pref) == mainRegion))
                return true;

            int maxRadius = Math.Max(mapWidth, mapHeight);
            for (int r = 1; r <= maxRadius; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                        int cx = preferredX + dx;
                        int cy = preferredY + dy;
                        if (cx < 0 || cy < 0 || cx >= mapWidth || cy >= mapHeight) continue;
                        var c = new Cell(cx, cy);
                        if (!map.IsPassable(c)) continue;
                        if (mainRegion != 0 && map.RegionOf(c) != mainRegion) continue;
                        outX = cx;
                        outY = cy;
                        return true;
                    }
                }
            }
            return false;
        }

        public int MapVersion { get { return map != null ? map.Version : 0; } }

        // The cells a walker crosses from (fromX, fromY) to the wall of the target, in marching order.
        public void CollectRoute(int fromX, int fromY, int toX, int toY, List<GridCoord> into)
        {
            into.Clear();
            if (!HasMap) return;
            var start = new Cell(fromX, fromY);
            var goal = new Cell(toX, toY);
            if (!map.IsPassable(goal) && !TryFindAdjacentGoalCell(goal, start, out goal)) return;
            goalScratch[0] = goal;
            routeScratch.Clear();
            if (!paths.FindPath(start, goalScratch, routeScratch)) return;
            into.Add(new GridCoord(fromX, fromY));
            for (int i = 0; i < routeScratch.Count; i++) into.Add(new GridCoord(routeScratch[i].X, routeScratch[i].Y));
        }

        // Steps (x, y) toward (targetX, targetY) respecting walls/water/buildings.
        // Returns true if the unit actually moved.
        public bool StepToward(ref double x, ref double y, double targetX, double targetY, double speed, double dt)
        {
            double dx = targetX - x;
            double dy = targetY - y;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < 0.01 || speed <= 0.0 || dt <= 0.0) return false;

            double maxStep = Math.Min(dist, speed * dt);

            if (!HasMap)
            {
                x += (dx / dist) * maxStep;
                y += (dy / dist) * maxStep;
                return true;
            }

            Cell start = new Cell((int)Math.Floor(x), (int)Math.Floor(y));
            Cell goal = new Cell((int)Math.Floor(targetX), (int)Math.Floor(targetY));

            // If unit stands inside a building footprint (e.g., hero emerging from castle or newly placed structure),
            // step out onto the nearest passable cell first.
            if (!map.IsPassable(start))
            {
                Cell escape;
                if (TryFindNearestPassable(start, out escape))
                {
                    double ex = escape.X + 0.5 - x;
                    double ey = escape.Y + 0.5 - y;
                    double edist = Math.Sqrt(ex * ex + ey * ey);
                    if (edist > 0.005)
                    {
                        double estep = Math.Min(edist, maxStep);
                        x += (ex / edist) * estep;
                        y += (ey / edist) * estep;
                        return true;
                    }
                }
                x += (dx / dist) * maxStep;
                y += (dy / dist) * maxStep;
                return true;
            }

            if (start.Equals(goal))
            {
                x += (dx / dist) * maxStep;
                y += (dy / dist) * maxStep;
                return true;
            }

            // If target cell itself is blocked (e.g., 3x3 castle footprint), pick nearest reachable cell around it.
            Cell navGoal = goal;
            if (!map.IsPassable(navGoal))
            {
                if (!TryFindAdjacentGoalCell(goal, start, out navGoal))
                    return false;
            }

            // Already on the adjacent perimeter cell next to a blocked target: advance smoothly up to the wall edge.
            if (start.Equals(navGoal))
            {
                double edgeX = x + (dx / dist) * maxStep;
                double edgeY = y + (dy / dist) * maxStep;
                if (map.IsPassable(new Cell((int)Math.Floor(edgeX), (int)Math.Floor(edgeY))))
                {
                    x = edgeX;
                    y = edgeY;
                    return true;
                }
                return false;
            }

            // Note: Pathfinder.FindPath excludes `start`, so routeScratch[0] is the immediate next cell.
            goalScratch[0] = navGoal;
            routeScratch.Clear();
            if (!paths.FindPath(start, goalScratch, routeScratch) || routeScratch.Count == 0)
            {
                // Blocked pass / closed bridge: hold position cleanly instead of walking through cliffs!
                return false;
            }

            Cell next = routeScratch[0];
            double wx = next.X + 0.5;
            double wy = next.Y + 0.5;
            double ndx = wx - x;
            double ndy = wy - y;
            double ndist = Math.Sqrt(ndx * ndx + ndy * ndy);
            if (ndist < 0.05 && routeScratch.Count > 1)
            {
                next = routeScratch[1];
                wx = next.X + 0.5;
                wy = next.Y + 0.5;
                ndx = wx - x;
                ndy = wy - y;
                ndist = Math.Sqrt(ndx * ndx + ndy * ndy);
            }
            if (ndist < 0.005) return false;

            double step = Math.Min(ndist, maxStep);
            double candX = x + (ndx / ndist) * step;
            double candY = y + (ndy / ndist) * step;
            if (map.IsPassable(new Cell((int)Math.Floor(candX), (int)Math.Floor(candY))))
            {
                x = candX;
                y = candY;
                return true;
            }

            // Sub-cell corner recentering fallback if crowd separation pushed the unit against a tile boundary.
            double cx = start.X + 0.5 - x;
            double cy = start.Y + 0.5 - y;
            double cdist = Math.Sqrt(cx * cx + cy * cy);
            if (cdist > 0.01)
            {
                double cstep = Math.Min(cdist, maxStep);
                double rx = x + (cx / cdist) * cstep;
                double ry = y + (cy / cdist) * cstep;
                if (map.IsPassable(new Cell((int)Math.Floor(rx), (int)Math.Floor(ry))))
                {
                    x = rx;
                    y = ry;
                    return true;
                }
            }
            return false;
        }

        private bool TryFindNearestPassable(Cell center, out Cell result)
        {
            for (int r = 1; r <= 4; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                        var c = new Cell(center.X + dx, center.Y + dy);
                        if (map.IsPassable(c)) { result = c; return true; }
                    }
                }
            }
            result = center;
            return false;
        }

        private bool TryFindAdjacentGoalCell(Cell center, Cell moverStart, out Cell result)
        {
            int reqRegion = map.IsPassable(moverStart) ? map.RegionOf(moverStart) : 0;
            bool found = false;
            int bestCenterDistSq = int.MaxValue;
            int bestMoverDistSq = int.MaxValue;
            result = center;

            for (int r = 1; r <= 4; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                        var c = new Cell(center.X + dx, center.Y + dy);
                        if (!map.IsPassable(c)) continue;
                        if (reqRegion != 0 && map.RegionOf(c) != reqRegion) continue;
                        int cDistSq = dx * dx + dy * dy;
                        int mdx = c.X - moverStart.X;
                        int mdy = c.Y - moverStart.Y;
                        int mDistSq = mdx * mdx + mdy * mdy;
                        if (!found || cDistSq < bestCenterDistSq || (cDistSq == bestCenterDistSq && mDistSq < bestMoverDistSq))
                        {
                            found = true;
                            bestCenterDistSq = cDistSq;
                            bestMoverDistSq = mDistSq;
                            result = c;
                        }
                    }
                }
                if (found && r < 3) break;
            }
            return found;
        }

        // Nudges two overlapping units apart gently so battles stay visually crisp.
        public void ApplyPairSeparation(ref double ax, ref double ay, ref double bx, ref double by, double minSpacing, double dt)
        {
            double dx = bx - ax;
            double dy = by - ay;
            double dSq = dx * dx + dy * dy;
            if (dSq >= minSpacing * minSpacing) return;

            double dist = Math.Sqrt(dSq);
            double nx, ny;
            if (dist < 0.001)
            {
                nx = 1.0;
                ny = 0.0;
                dist = 0.001;
            }
            else
            {
                nx = dx / dist;
                ny = dy / dist;
            }

            double push = Math.Min(0.18, (minSpacing - dist) * 0.45 * Math.Min(1.0, dt * 8.0));
            double nax = ax - nx * push;
            double nay = ay - ny * push;
            double nbx = bx + nx * push;
            double nby = by + ny * push;

            if (!HasMap || map.IsPassable(new Cell((int)Math.Floor(nax), (int)Math.Floor(nay))))
            {
                ax = nax;
                ay = nay;
            }
            if (!HasMap || map.IsPassable(new Cell((int)Math.Floor(nbx), (int)Math.Floor(nby))))
            {
                bx = nbx;
                by = nby;
            }
        }
    }
}
