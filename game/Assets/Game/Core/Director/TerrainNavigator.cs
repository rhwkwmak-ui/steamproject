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

        public bool CanReach(int fromX, int fromY, int toX, int toY)
        {
            if (!HasMap) return true;
            var start = new Cell(fromX, fromY);
            if (!map.IsPassable(start)) return false;
            var goal = new Cell(toX, toY);
            if (!map.IsPassable(goal) && !TryFindPassableNeighbor(goal, out goal)) return false;
            routeScratch.Clear();
            return paths.FindPath(start, goal, routeScratch) && routeScratch.Count >= 1;
        }

        public bool FindReachableBorderSpawn(int preferredX, int preferredY, int centerX, int centerY, int mapWidth, int mapHeight, out int outX, out int outY)
        {
            outX = preferredX;
            outY = preferredY;
            if (!HasMap || CanReach(preferredX, preferredY, centerX, centerY)) return true;

            for (int r = 1; r <= Math.Max(mapWidth, mapHeight) / 2; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                        int cx = preferredX + dx;
                        int cy = preferredY + dy;
                        if (cx < 0 || cy < 0 || cx >= mapWidth || cy >= mapHeight) continue;
                        if (CanReach(cx, cy, centerX, centerY))
                        {
                            outX = cx;
                            outY = cy;
                            return true;
                        }
                    }
                }
            }
            return false;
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

            if (start.Equals(goal))
            {
                x += (dx / dist) * maxStep;
                y += (dy / dist) * maxStep;
                return true;
            }

            // If target cell itself is blocked (e.g., castle footprint), pick nearest passable neighbor around it.
            Cell navGoal = goal;
            if (!map.IsPassable(navGoal))
            {
                if (!TryFindPassableNeighbor(goal, out navGoal))
                    return false;
            }

            // If unit somehow spawned on an impassable border cell, allow stepping inward to nearest passable tile.
            if (!map.IsPassable(start))
            {
                x += (dx / dist) * maxStep;
                y += (dy / dist) * maxStep;
                return true;
            }

            routeScratch.Clear();
            if (!paths.FindPath(start, navGoal, routeScratch) || routeScratch.Count < 2)
            {
                // Blocked pass / closed bridge: hold position cleanly instead of walking through cliffs!
                return false;
            }

            Cell next = routeScratch[1];
            double wx = next.X + 0.5;
            double wy = next.Y + 0.5;
            double ndx = wx - x;
            double ndy = wy - y;
            double ndist = Math.Sqrt(ndx * ndx + ndy * ndy);
            if (ndist < 0.01 && routeScratch.Count > 2)
            {
                next = routeScratch[2];
                wx = next.X + 0.5;
                wy = next.Y + 0.5;
                ndx = wx - x;
                ndy = wy - y;
                ndist = Math.Sqrt(ndx * ndx + ndy * ndy);
            }
            if (ndist < 0.01) return false;

            double step = Math.Min(ndist, maxStep);
            double candX = x + (ndx / ndist) * step;
            double candY = y + (ndy / ndist) * step;
            if (map.IsPassable(new Cell((int)Math.Floor(candX), (int)Math.Floor(candY))))
            {
                x = candX;
                y = candY;
                return true;
            }
            return false;
        }

        private bool TryFindPassableNeighbor(Cell center, out Cell result)
        {
            for (int r = 1; r <= 3; r++)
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
