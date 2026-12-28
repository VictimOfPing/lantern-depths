using System;
using System.Collections.Generic;
using LanternDepths.Core.Common;
using LanternDepths.Core.World;

namespace LanternDepths.Core.Pathfinding
{
    /// <summary>Single-target path search, used for travel commands and monsters walking to a known place.</summary>
    public static class AStar
    {
        private const int StraightCost = 10;

        // Both kinds of step take one turn; the tiny surcharge only avoids needless zig-zags.
        private const int DiagonalCost = 11;

        /// <summary>
        /// Returns the cells from the one after <paramref name="start"/> up to <paramref name="goal"/>,
        /// or null when there is no route. <paramref name="extraCost"/> can make cells less attractive
        /// (occupied) or forbid them by returning a negative value.
        /// </summary>
        public static List<GridPos>? FindPath(
            DungeonMap map, GridPos start, GridPos goal, Func<GridPos, int>? extraCost = null)
        {
            if (start == goal)
            {
                return new List<GridPos>();
            }

            var cost = new int[map.CellCount];
            var cameFrom = new int[map.CellCount];
            Array.Fill(cost, int.MaxValue);
            var open = new MinHeap<int>();
            int startIndex = map.IndexOf(start);
            cost[startIndex] = 0;
            open.Push(Heuristic(start, goal), startIndex);

            while (open.Count > 0)
            {
                int index = open.Pop(out int priority);
                GridPos current = map.PositionOf(index);
                if (current == goal)
                {
                    return BuildPath(map, cameFrom, startIndex, index);
                }

                if (priority > cost[index] + Heuristic(current, goal))
                {
                    continue; // a cheaper route to this cell was found after it was queued
                }

                foreach (GridPos direction in GridPos.Directions)
                {
                    GridPos next = current + direction;
                    if (!map.CanStep(current, next))
                    {
                        continue;
                    }

                    int extra = extraCost == null || next == goal ? 0 : extraCost(next);
                    if (extra < 0)
                    {
                        continue;
                    }

                    int stepCost = direction.X != 0 && direction.Y != 0 ? DiagonalCost : StraightCost;
                    int nextCost = cost[index] + stepCost + extra;
                    int nextIndex = map.IndexOf(next);
                    if (nextCost < cost[nextIndex])
                    {
                        cost[nextIndex] = nextCost;
                        cameFrom[nextIndex] = index;
                        open.Push(nextCost + Heuristic(next, goal), nextIndex);
                    }
                }
            }

            return null;
        }

        /// <summary>Chebyshev distance never overestimates because a step costs at least StraightCost.</summary>
        private static int Heuristic(GridPos from, GridPos goal) => from.DistanceTo(goal) * StraightCost;

        private static List<GridPos> BuildPath(DungeonMap map, int[] cameFrom, int start, int goal)
        {
            var path = new List<GridPos>();
            for (int index = goal; index != start; index = cameFrom[index])
            {
                path.Add(map.PositionOf(index));
            }

            path.Reverse();
            return path;
        }
    }
}
